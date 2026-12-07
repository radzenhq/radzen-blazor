using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Bunit;
using Xunit;
using static Radzen.Blazor.Tests.ChartTestHelper;

namespace Radzen.Blazor.Tests
{
    public class ChartSyncTests
    {
        static IRenderedComponent<RadzenChart> RenderSyncedChart(TestContext ctx, string group)
        {
            return ctx.RenderComponent<RadzenChart>(p => p
                .Add(x => x.SyncGroup, group)
                .AddChildContent<RadzenLineSeries<DataItem>>(s => s
                    .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                    .Add(x => x.ValueProperty, nameof(DataItem.Value))
                    .Add(x => x.Data, SampleData)));
        }

        [Fact]
        public async System.Threading.Tasks.Task SyncedHover_OnlyBroadcastsInsidePlotArea()
        {
            using var ctx = CreateChartContext();
            ctx.JSInterop.SetupVoid("Radzen.openChartTooltip", _ => true);
            ctx.RenderComponent<RadzenChartTooltip>();

            // Unique group per test - the sync registry is static.
            var group = $"test-{System.Guid.NewGuid():N}";
            var source = RenderSyncedChart(ctx, group);
            var receiver = RenderSyncedChart(ctx, group);

            await source.InvokeAsync(() => source.Instance.Resize(400, 300));
            await receiver.InvokeAsync(() => receiver.Instance.Resize(400, 300));

            // Cursor over the source's top margin (inside the element, outside the plot):
            // the receiver must show nothing.
            await source.InvokeAsync(() => source.Instance.MouseMove(200, 2));
            Assert.DoesNotContain("rz-chart-category-tooltip", receiver.Markup);
            Assert.DoesNotContain("rz-active-point", receiver.Markup);

            // Cursor inside the source's plot: the receiver shows the synced tooltip box and dot.
            await source.InvokeAsync(() => source.Instance.MouseMove(200, 150));
            Assert.Contains("rz-chart-category-tooltip", receiver.Markup);
            Assert.Contains("rz-active-point", receiver.Markup);

            // Back to the margin: the receiver clears again.
            await source.InvokeAsync(() => source.Instance.MouseMove(200, 2));
            Assert.DoesNotContain("rz-chart-category-tooltip", receiver.Markup);
            Assert.DoesNotContain("rz-active-point", receiver.Markup);
        }

        [Fact]
        public async System.Threading.Tasks.Task SyncedHover_SharedTooltipIsClampedToThePlotArea()
        {
            using var ctx = CreateChartContext();
            ctx.JSInterop.SetupVoid("Radzen.openChartTooltip", _ => true);
            ctx.RenderComponent<RadzenChartTooltip>();

            var group = $"test-{System.Guid.NewGuid():N}";
            var source = RenderSyncedChart(ctx, group);

            var data = new[]
            {
                new DataItem { Category = "A", Value = 0, Value2 = 100 },
                new DataItem { Category = "B", Value = 0, Value2 = 100 },
                new DataItem { Category = "C", Value = 0, Value2 = 100 },
            };
            var receiver = ctx.RenderComponent<RadzenChart>(p => p
                .Add(x => x.SyncGroup, group)
                .AddChildContent<RadzenChartTooltipOptions>(t => t.Add(x => x.Shared, true))
                .AddChildContent<RadzenLineSeries<DataItem>>(s => s
                    .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                    .Add(x => x.ValueProperty, nameof(DataItem.Value))
                    .Add(x => x.Data, data))
                .AddChildContent<RadzenLineSeries<DataItem>>(s => s
                    .Add(x => x.CategoryProperty, nameof(DataItem.Category))
                    .Add(x => x.ValueProperty, nameof(DataItem.Value2))
                    .Add(x => x.Data, data))
                .AddChildContent<RadzenValueAxis>(a => a
                    .Add(x => x.Min, 0)
                    .Add(x => x.Max, 100)));

            await source.InvokeAsync(() => source.Instance.Resize(400, 300));
            await receiver.InvokeAsync(() => receiver.Instance.Resize(400, 300));

            await source.InvokeAsync(() => source.Instance.MouseMove(200, 150));

            var markup = receiver.Markup;
            var plotTop = Parse(Regex.Match(markup, @"translate\([\d.]+,\s*([\d.]+)\)").Groups[1].Value);
            var plotHeight = Parse(Regex.Match(markup, @"<clipPath[^>]*>\s*<path d=""M 0 ([\d.]+)").Groups[1].Value);

            var box = receiver.Find(".rz-chart-category-tooltip");
            var shared = box.QuerySelector(".rz-chart-shared-tooltip");
            Assert.NotNull(shared);
            Assert.Equal(2, shared!.QuerySelectorAll(".rz-chart-tooltip-item-content").Length);

            var style = box.GetAttribute("style") ?? "";
            var position = Regex.Match(style,
                @"top: 0; translate: (.+?\)\)) clamp\((-?[\d.]+)px, calc\((-?[\d.]+)px - max\(50%, 32px\)\), calc\((-?[\d.]+)px - max\(100%, 64px\)\)\);");
            Assert.True(position.Success, style);

            Assert.Equal(plotTop, Parse(position.Groups[2].Value), 3);
            Assert.Equal(plotTop + plotHeight, Parse(position.Groups[3].Value), 3);
            Assert.Equal(plotTop + plotHeight, Parse(position.Groups[4].Value), 3);

            var plotLeft = Parse(Regex.Match(markup, @"translate\(([\d.]+),\s*[\d.]+\)").Groups[1].Value);
            var plotWidth = Parse(Regex.Match(markup, @"<clipPath[^>]*>\s*<path d=""M 0 [\d.]+ L (-?[\d.]+)").Groups[1].Value);
            var side = Regex.Match(style, @"(left|right): (-?[\d.]+)px;");
            Assert.True(side.Success, style);
            var offset = Parse(side.Groups[2].Value);

            var horizontal = position.Groups[1].Value;
            if (side.Groups[1].Value == "left")
            {
                var flip = Regex.Match(horizontal, @"^max\((-?[\d.]+)px, -1 \* clamp\(0px, \((-?[\d.]+)px \+ 100%\) \* 9999, 100% \+ 20px\)\)$");
                Assert.True(flip.Success, horizontal);
                Assert.Equal(plotLeft - offset, Parse(flip.Groups[1].Value), 3);
                Assert.Equal(offset - (plotLeft + plotWidth), Parse(flip.Groups[2].Value), 3);
            }
            else
            {
                var edge = 400 - offset;
                var flip = Regex.Match(horizontal, @"^min\((-?[\d.]+)px, clamp\(0px, \((-?[\d.]+)px \+ 100%\) \* 9999, 100% \+ 20px\)\)$");
                Assert.True(flip.Success, horizontal);
                Assert.Equal(plotLeft + plotWidth - edge, Parse(flip.Groups[1].Value), 3);
                Assert.Equal(plotLeft - edge, Parse(flip.Groups[2].Value), 3);
            }
            Assert.DoesNotContain("border", style);
        }

        static double Parse(string value) => double.Parse(value, CultureInfo.InvariantCulture);

        [Fact]
        public async System.Threading.Tasks.Task SyncedHover_DoesNotCrossCircuits()
        {
            using var ctx = CreateChartContext();
            ctx.JSInterop.SetupVoid("Radzen.openChartTooltip", _ => true);
            ctx.RenderComponent<RadzenChartTooltip>();

            using var otherCtx = CreateChartContext();
            otherCtx.JSInterop.SetupVoid("Radzen.openChartTooltip", _ => true);
            otherCtx.RenderComponent<RadzenChartTooltip>();

            var group = $"test-{System.Guid.NewGuid():N}";
            var source = RenderSyncedChart(ctx, group);
            var receiver = RenderSyncedChart(ctx, group);
            var foreign = RenderSyncedChart(otherCtx, group);

            await source.InvokeAsync(() => source.Instance.Resize(400, 300));
            await receiver.InvokeAsync(() => receiver.Instance.Resize(400, 300));
            await foreign.InvokeAsync(() => foreign.Instance.Resize(400, 300));

            await source.InvokeAsync(() => source.Instance.MouseMove(200, 150));

            Assert.Contains("rz-chart-category-tooltip", source.Markup);
            Assert.Contains("rz-chart-category-tooltip", receiver.Markup);
            Assert.DoesNotContain("rz-chart-category-tooltip", foreign.Markup);
            Assert.DoesNotContain("rz-active-point", foreign.Markup);

            await source.InvokeAsync(() => source.Instance.MouseMove(100, 150));

            Assert.Contains("rz-chart-category-tooltip", source.Markup);
            Assert.DoesNotContain("rz-chart-category-tooltip", foreign.Markup);
        }
    }
}
