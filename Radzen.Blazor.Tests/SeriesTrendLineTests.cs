using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;
using static Radzen.Blazor.Tests.ChartTestHelper;

namespace Radzen.Blazor.Tests
{
    public class SeriesTrendLineTests
    {
        private static IRenderedComponent<RadzenChart> Render(TestContext ctx, bool bars, double[] values, double min, double max)
        {
            var data = values.Select((value, index) => new DataItem { Category = $"C{index}", Value = value }).ToArray();
            RenderFragment trendLine = builder =>
            {
                builder.OpenComponent<RadzenSeriesTrendLine>(0);
                builder.AddAttribute(1, nameof(RadzenSeriesTrendLine.Stroke), "trend");
                builder.CloseComponent();
            };

            var chart = ctx.RenderComponent<RadzenChart>(p =>
            {
                p.AddChildContent<RadzenValueAxis>(a => a.Add(x => x.Min, min).Add(x => x.Max, max));

                if (bars)
                {
                    p.AddChildContent<RadzenBarSeries<DataItem>>(s => s
                        .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                        .Add(x => x.ValueProperty, nameof(DataItem.Value))
                        .Add(x => x.Data, data)
                        .Add(x => x.ChildContent, trendLine));
                }
                else
                {
                    p.AddChildContent<RadzenLineSeries<DataItem>>(s => s
                        .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                        .Add(x => x.ValueProperty, nameof(DataItem.Value))
                        .Add(x => x.Data, data)
                        .Add(x => x.ChildContent, trendLine));
                }
            });

            // The trend line registers with its series during the first render
            chart.InvokeAsync(() => chart.Instance.Resize(600, 300)).GetAwaiter().GetResult();

            return chart;
        }

        // The two ends of the trend line as (category index, value)
        private static (double Index, double Value)[] TrendLine(IRenderedComponent<RadzenChart> chart, bool bars)
        {
            var path = chart.FindAll("path").Single(p => (p.GetAttribute("style") ?? string.Empty).Contains("stroke: trend"));
            var pixels = Regex.Matches(path.GetAttribute("d"), @"-?[\d.]+(E-?\d+)?").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
            var categories = bars ? chart.Instance.ValueScale : chart.Instance.CategoryScale;
            var values = bars ? chart.Instance.CategoryScale : chart.Instance.ValueScale;

            double Position(ScaleBase scale, double pixel) => (pixel - scale.Scale(0)) / (scale.Scale(1) - scale.Scale(0));
            // Bars hold their categories in reverse: the last of the five is at 0
            double Index(double pixel) => bars ? 4 - Position(categories, pixel) : Position(categories, pixel);

            return new[] { (pixels[0], pixels[1]), (pixels[2], pixels[3]) }
                .Select(p => bars ? (p.Item2, p.Item1) : p)
                .Select(p => (Index(p.Item1), Position(values, p.Item2)))
                .OrderBy(p => p.Item1)
                .ToArray();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TrendLine_KeepsItsSlope_WhenItLeavesTheChart(bool bars)
        {
            using var ctx = CreateChartContext();

            // -20, 0, 20, 40, 60: below the axis until the second category
            var rising = TrendLine(Render(ctx, bars, new double[] { 0, 0, 0, 0, 100 }, 0, 100), bars);

            Assert.Equal(1, rising[0].Index, 1);
            Assert.Equal(0, rising[0].Value, 1);
            Assert.True(rising[1].Index >= 4);
            Assert.Equal(20 * (rising[1].Index - 1), rising[1].Value, 1);

            // 120, 80, 40, 0, -40: above the axis until 0.5 and below it from the fourth category
            var falling = TrendLine(Render(ctx, bars, new double[] { 200, 0, 0, 0, 0 }, 0, 100), bars);

            Assert.Equal(0.5, falling[0].Index, 1);
            Assert.Equal(100, falling[0].Value, 1);
            Assert.Equal(3, falling[1].Index, 1);
            Assert.Equal(0, falling[1].Value, 1);
        }

        [Fact]
        public void TrendLine_InsideTheChart_CoversItsWidth()
        {
            using var ctx = CreateChartContext();
            var chart = Render(ctx, false, new double[] { 10, 30, 20 }, 0, 40);
            var line = TrendLine(chart, false);

            Assert.True(line[0].Index < 0);
            Assert.True(line[1].Index > 2);
            Assert.Equal(15 + 5 * line[0].Index, line[0].Value, 1);
            Assert.Equal(15 + 5 * line[1].Index, line[1].Value, 1);
        }

        [Theory]
        [InlineData(0.1)]
        [InlineData(0.7)]
        public void TrendLine_AlongTheEdge_IsDrawn(double value)
        {
            using var ctx = CreateChartContext();

            foreach (var (min, max) in new[] { (value, 1d), (0d, value) })
            {
                var line = TrendLine(Render(ctx, false, new[] { value, value, value }, min, max), false);

                Assert.True(line[0].Index < 0 && line[1].Index > 2);
                Assert.Equal(value, line[1].Value, 2);
            }
        }

        [Fact]
        public void TrendLine_OutsideTheChart_IsNotDrawn()
        {
            using var ctx = CreateChartContext();

            Assert.Contains("stroke: trend", Render(ctx, false, new double[] { 5, 6, 7 }, 0, 100).Markup);
            Assert.DoesNotContain("stroke: trend", Render(ctx, false, new double[] { 5, 6, 7 }, 50, 100).Markup);
        }
    }
}
