using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Bunit;
using Xunit;
using static Radzen.Blazor.Tests.ChartTestHelper;

namespace Radzen.Blazor.Tests
{
    public class ChartSelectionZoomTests
    {
        const double Width = 600;

        static readonly DataItem[] Months = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" }
            .Select((month, index) => new DataItem { Category = month, Value = 10 + index })
            .ToArray();

        static async Task<IRenderedComponent<RadzenChart>> RenderChart(TestContext ctx, Action<ComponentParameterCollectionBuilder<RadzenChart>> configure = null)
        {
            var chart = ctx.RenderComponent<RadzenChart>(p =>
            {
                p.Add(x => x.AllowSelectionZoom, true);
                p.AddChildContent<RadzenLineSeries<DataItem>>(s => s
                    .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                    .Add(x => x.ValueProperty, nameof(DataItem.Value))
                    .Add(x => x.Data, Months));
                configure?.Invoke(p);
            });

            await chart.InvokeAsync(() => chart.Instance.Resize(Width, 300));
            return chart;
        }

        static (double Left, double Width) PlotArea(IRenderedComponent<RadzenChart> chart)
        {
            var style = chart.Find(".rz-chart-selection").GetAttribute("style")!;
            double Edge(string name) => double.Parse(Regex.Match(style, $@"(?<![a-z]){name}: ([\d.]+)px").Groups[1].Value, CultureInfo.InvariantCulture);
            return (Edge("left"), Width - Edge("left") - Edge("right"));
        }

        // Selects a range given as fractions of the width of the plot area.
        static Task Select(IRenderedComponent<RadzenChart> chart, double from, double to)
        {
            var plot = PlotArea(chart);
            return chart.InvokeAsync(() => chart.Instance.OnSelectionZoom(plot.Left + from * plot.Width, plot.Left + to * plot.Width));
        }

        [Theory]
        [InlineData(0.25, 0.75)]
        [InlineData(0.75, 0.25)]
        public async Task Selection_ZoomsToSelectedRange_InBothDragDirections(double from, double to)
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx);

            await Select(chart, from, to);

            Assert.Equal(0.25, chart.Instance.ZoomStart, 10);
            Assert.Equal(0.75, chart.Instance.ZoomEnd, 10);
            Assert.DoesNotContain("Jan", chart.Markup);
            Assert.Contains("Jun", chart.Markup);
            Assert.DoesNotContain("Dec", chart.Markup);
        }

        [Fact]
        public async Task Selection_InZoomedChart_IsRelativeToVisibleRange()
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx, p => p.Add(x => x.ViewStart, 0.2).Add(x => x.ViewEnd, 0.6));

            await Select(chart, 0.5, 1);

            Assert.Equal(0.4, chart.Instance.ZoomStart, 10);
            Assert.Equal(0.6, chart.Instance.ZoomEnd, 10);
        }

        [Fact]
        public async Task Selection_NotifiesOnceWithNewRange()
        {
            using var ctx = CreateChartContext();
            var changes = new List<ChartViewChangeEventArgs>();
            double zoom = 0, start = 0, end = 0;
            var chart = await RenderChart(ctx, p => p
                .Add(x => x.ZoomChanged, value => zoom = value)
                .Add(x => x.ViewStartChanged, value => start = value)
                .Add(x => x.ViewEndChanged, value => end = value)
                .Add(x => x.ViewChange, args => changes.Add(args)));

            await Select(chart, 0.5, 0.75);

            var change = Assert.Single(changes);
            Assert.Equal(400, change.Zoom);
            Assert.Equal(0.5, change.ViewStart, 10);
            Assert.Equal(0.75, change.ViewEnd, 10);
            Assert.Equal((change.Zoom, change.ViewStart, change.ViewEnd), (zoom, start, end));
        }

        [Fact]
        public async Task Selection_OutsidePlotArea_StopsAtItsEdges()
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx);

            await Select(chart, 0.5, 2);

            Assert.Equal(0.5, chart.Instance.ZoomStart, 10);
            Assert.Equal(1, chart.Instance.ZoomEnd, 10);
        }

        [Fact]
        public async Task Selection_AccountsForCategoryAxisPadding()
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx, p => p.AddChildContent<RadzenCategoryAxis>(axis => axis.Add(x => x.Padding, 50)));
            var plot = PlotArea(chart);
            var scale = chart.Instance.CategoryScale;

            await chart.InvokeAsync(() => chart.Instance.OnSelectionZoom(plot.Left + scale.Scale(2, true), plot.Left + scale.Scale(8, true)));

            // The selected categories are now the first and the last one inside the padding.
            Assert.Equal(50, chart.Instance.CategoryScale.Scale(2, true), 6);
            Assert.Equal(PlotArea(chart).Width - 50, chart.Instance.CategoryScale.Scale(8, true), 6);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public async Task Selection_OnReversedCategoryAxis_ZoomsToCategoriesUnderSelection(bool rtl, bool inverted)
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx, p => p.AddChildContent<RadzenCategoryAxis>(axis => axis.Add(x => x.Inverted, inverted)));
            await chart.InvokeAsync(() => chart.Instance.SetRTL(rtl));

            await Select(chart, 0, 0.25);

            Assert.Equal(0.75, chart.Instance.ZoomStart, 10);
            Assert.Equal(1, chart.Instance.ZoomEnd, 10);
            Assert.Contains("Dec", chart.Markup);
            Assert.DoesNotContain("Jan", chart.Markup);
        }

        [Theory]
        [InlineData(0.49, 0.51, 0.375, 0.625)]
        [InlineData(0.98, 1, 0.75, 1)]
        public async Task Selection_SmallerThanMaxZoomAllows_IsWidenedWithinVisibleRange(double from, double to, double start, double end)
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx, p => p.Add(x => x.MaxZoom, 400));

            await Select(chart, from, to);

            Assert.Equal(start, chart.Instance.ZoomStart, 10);
            Assert.Equal(end, chart.Instance.ZoomEnd, 10);
        }

        [Fact]
        public async Task Selection_WhenMaxZoomIsReached_KeepsVisibleRange()
        {
            using var ctx = CreateChartContext();
            var changes = 0;
            var chart = await RenderChart(ctx, p => p.Add(x => x.MaxZoom, 400).Add(x => x.ViewChange, _ => changes++));
            await Select(chart, 0.1, 0.2);
            var view = (chart.Instance.ZoomStart, chart.Instance.ZoomEnd);

            await Select(chart, 0.1, 0.2);

            Assert.Equal(view.ZoomStart, chart.Instance.ZoomStart, 10);
            Assert.Equal(view.ZoomEnd, chart.Instance.ZoomEnd, 10);
            Assert.InRange(chart.Instance.ZoomEnd, 0, 1);
        }

        [Fact]
        public async Task Selection_WithoutAllowZoom_ShowsScrollbarAndKeepsMouseWheelOff()
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx);

            Assert.Equal("false", chart.Find(".rz-chart").GetAttribute("data-allow-zoom"));
            await chart.InvokeAsync(() => chart.Instance.OnWheel(300, -1));
            Assert.Equal((0d, 1d), (chart.Instance.ZoomStart, chart.Instance.ZoomEnd));

            await Select(chart, 0.25, 0.5);
            Assert.NotEmpty(chart.FindAll(".rz-chart-scrollbar"));

            await chart.InvokeAsync(() => chart.Instance.OnPan(0));
            Assert.Equal(0, chart.Instance.ZoomStart);
            Assert.Equal(0.25, chart.Instance.ZoomEnd, 10);

            await chart.InvokeAsync(() => chart.Instance.ResetZoom());
            Assert.Equal((0d, 1d), (chart.Instance.ZoomStart, chart.Instance.ZoomEnd));
        }

        [Fact]
        public async Task Selection_NotAllowed_DoesNothing()
        {
            using var ctx = CreateChartContext();
            var chart = await RenderChart(ctx, p => p.Add(x => x.AllowZoom, true));
            chart.SetParametersAndRender(p => p.Add(x => x.AllowSelectionZoom, false));

            Assert.Empty(chart.FindAll(".rz-chart-selection"));
            await chart.InvokeAsync(() => chart.Instance.OnSelectionZoom(200, 400));

            Assert.Equal((0d, 1d), (chart.Instance.ZoomStart, chart.Instance.ZoomEnd));
        }

        [Fact]
        public async Task Selection_ChartWithoutAxes_HasNoSelectionArea()
        {
            using var ctx = CreateChartContext();
            var chart = ctx.RenderComponent<RadzenChart>(p => p
                .Add(x => x.AllowSelectionZoom, true)
                .AddChildContent<RadzenPieSeries<DataItem>>(s => s
                    .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                    .Add(x => x.ValueProperty, nameof(DataItem.Value))
                    .Add(x => x.Data, Months)));
            await chart.InvokeAsync(() => chart.Instance.Resize(Width, 300));

            Assert.Empty(chart.FindAll(".rz-chart-selection"));
        }
    }
}
