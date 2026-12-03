using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;
using Xunit.Abstractions;

namespace Radzen.Blazor.Tests;

public class ChartTests
{
    private readonly ITestOutputHelper output;
    public ChartTests(ITestOutputHelper output)
    {
        this.output = output;
    }

    [Fact]
    public async Task Chart_Tooltip_Performance()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<Radzen.Blazor.Rendering.Rect>("Radzen.createChart", _ => true).SetResult(new Radzen.Blazor.Rendering.Rect { Left = 0, Top = 0, Width = 200, Height = 200 });
        ctx.Services.AddScoped<TooltipService>();
        ctx.JSInterop.SetupVoid("Radzen.openChartTooltip", _ => true);
        ctx.RenderComponent<RadzenChartTooltip>();

        var formatterCalls = 0;
        var seriesData = Enumerable.Range(0, 5000).Select(i => new Point { X = i, Y = i });
        var chart = ctx.RenderComponent<RadzenChart>(chartParameters =>
            chartParameters
                .AddChildContent<RadzenLineSeries<Point>>(seriesParameters =>
                    seriesParameters
                        .Add(p => p.CategoryProperty, nameof(Point.X))
                        .Add(p => p.ValueProperty, nameof(Point.Y))
                        .Add(p => p.Data, seriesData))
                .AddChildContent<RadzenCategoryAxis>(axisParameters =>
                    axisParameters
                        .Add(p => p.Step, 100)
                        .Add(p => p.Formatter, x =>
                        {
                            formatterCalls++;
                            return $"{x}";
                        })));

        var formatterCallsAfterRender = formatterCalls;
        Assert.True(formatterCallsAfterRender > 0);

        const int invocations = 10;
        foreach (var invocation in Enumerable.Range(0, invocations))
        {
            await chart.InvokeAsync(() => chart.Instance.MouseMove(100, 80));
            Assert.Equal((invocation + 1) * 2, ctx.JSInterop.Invocations.Count(x => x.Identifier == "Radzen.openChartTooltip"));
            await chart.InvokeAsync(() => chart.Instance.MouseMove(0, 0));
            Assert.Equal(invocation + 1, ctx.JSInterop.Invocations.Count(x => x.Identifier == "Radzen.closeTooltip"));
        }

        var formatterCallsDuringTooltips = formatterCalls - formatterCallsAfterRender;
        output.WriteLine($"Formatter calls: {formatterCallsAfterRender} on render, {formatterCallsDuringTooltips} during tooltips");
        Assert.InRange(formatterCallsDuringTooltips, 0, invocations);
    }

    private class MultiAxisItem
    {
        public string Month { get; set; } = "";
        public double Revenue { get; set; }
        public double Rate { get; set; }
    }

    // Tall columns (near the axis max) so the line markers, plotted on a separate 0-100 axis, sit
    // visually inside the columns - the exact overlap that used to make the column win the hover.
    private static readonly MultiAxisItem[] TallBarData =
    {
        new() { Month = "Jan", Revenue = 9000, Rate = 40 },
        new() { Month = "Feb", Revenue = 8000, Rate = 45 },
        new() { Month = "Mar", Revenue = 9500, Rate = 50 },
    };

    private static TestContext CreateChartContext()
    {
        var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<Radzen.Blazor.Rendering.Rect>("Radzen.createChart", _ => true)
            .SetResult(new Radzen.Blazor.Rendering.Rect { Left = 0, Top = 0, Width = 600, Height = 400 });
        ctx.Services.AddScoped<TooltipService>();
        return ctx;
    }

    [Fact]
    public void Line_Marker_On_Top_Of_Column_Wins_Hover_Selection()
    {
        using var ctx = CreateChartContext();

        var chart = ctx.RenderComponent<RadzenChart>(parameters => parameters
            .AddChildContent<RadzenColumnSeries<MultiAxisItem>>(series => series
                .Add(p => p.CategoryProperty, nameof(MultiAxisItem.Month))
                .Add(p => p.ValueProperty, nameof(MultiAxisItem.Revenue))
                .Add(p => p.Data, TallBarData))
            .AddChildContent<RadzenLineSeries<MultiAxisItem>>(series => series
                .Add(p => p.CategoryProperty, nameof(MultiAxisItem.Month))
                .Add(p => p.ValueProperty, nameof(MultiAxisItem.Rate))
                .Add(p => p.ValueAxisName, "rate")
                .Add(p => p.Data, TallBarData))
            .AddChildContent<RadzenValueAxis>(a => a
                .Add(p => p.Min, 0d).Add(p => p.Max, 10000d).Add(p => p.Step, 2000d))
            .AddChildContent<RadzenValueAxis>(a => a
                .Add(p => p.Name, "rate").Add(p => p.Min, 0d).Add(p => p.Max, 100d).Add(p => p.Step, 20d)));

        var instance = chart.Instance;
        var line = instance.Series.Single(s => (s as IChartValueAxisSeries)?.ValueAxisName == "rate");
        var column = instance.Series.Single(s => s is IChartColumnSeries);

        // A line data point that sits well inside the (taller) column for that category.
        var item = TallBarData[2]; // Mar: column at ~95% height, line at 50%
        var linePoint = line.GetTooltipPosition(item);

        // Hovering the marker selects the line, even though the column also contains the point.
        var (hovered, _) = instance.FindClosestSeries(linePoint.X, linePoint.Y, 25);
        Assert.Same(line, hovered);

        // Hovering the bar away from the line (well below the marker) still selects the column.
        var (barHovered, _) = instance.FindClosestSeries(linePoint.X, linePoint.Y + 80, 25);
        Assert.Same(column, barHovered);
    }

    [Fact]
    public void Chart_Renders_AllowZoom_DataAttribute_And_Updates_On_Runtime_Change()
    {
        using var ctx = CreateChartContext();

        var chart = ctx.RenderComponent<RadzenChart>(parameters => parameters
            .AddChildContent<RadzenColumnSeries<MultiAxisItem>>(series => series
                .Add(p => p.CategoryProperty, nameof(MultiAxisItem.Month))
                .Add(p => p.ValueProperty, nameof(MultiAxisItem.Revenue))
                .Add(p => p.Data, TallBarData)));

        var root = chart.Find("[data-allow-zoom]");
        Assert.Equal("false", root.GetAttribute("data-allow-zoom"));
        Assert.Equal("0", root.GetAttribute("data-zoom-start"));
        Assert.Equal("1", root.GetAttribute("data-zoom-end"));

        chart.SetParametersAndRender(parameters => parameters.Add(p => p.AllowZoom, true));
        Assert.Equal("true", chart.Find("[data-allow-zoom]").GetAttribute("data-allow-zoom"));

        chart.SetParametersAndRender(parameters => parameters.Add(p => p.AllowZoom, false));
        Assert.Equal("false", chart.Find("[data-allow-zoom]").GetAttribute("data-allow-zoom"));
    }

    [Fact]
    public async Task Chart_ShowScrollbar_False_Hides_Scrollbar_And_Releases_Its_Space()
    {
        using var ctx = CreateChartContext();

        IRenderedComponent<RadzenChart> Render(bool showScrollbar) => ctx.RenderComponent<RadzenChart>(parameters => parameters
            .Add(p => p.AllowZoom, true)
            .Add(p => p.AllowPan, true)
            .Add(p => p.ShowScrollbar, showScrollbar)
            .Add(p => p.ViewStart, 0.25)
            .Add(p => p.ViewEnd, 0.75)
            .AddChildContent<RadzenLineSeries<MultiAxisItem>>(series => series
                .Add(p => p.CategoryProperty, nameof(MultiAxisItem.Month))
                .Add(p => p.ValueProperty, nameof(MultiAxisItem.Revenue))
                .Add(p => p.Data, TallBarData)));

        var withScrollbar = Render(true);
        var withoutScrollbar = Render(false);

        await withScrollbar.InvokeAsync(() => withScrollbar.Instance.Resize(600, 300));
        await withoutScrollbar.InvokeAsync(() => withoutScrollbar.Instance.Resize(600, 300));

        Assert.Contains("rz-chart-scrollbar", withScrollbar.Markup);
        Assert.DoesNotContain("rz-chart-scrollbar", withoutScrollbar.Markup);

        Assert.Contains("rz-chart-zoomable", withoutScrollbar.Find(".rz-chart").ClassName);
        Assert.Equal("true", withoutScrollbar.Find("[data-allow-zoom]").GetAttribute("data-allow-zoom"));

        static double PlotBottom(IRenderedComponent<RadzenChart> chart) =>
            double.Parse(chart.Find(".rz-category-axis .rz-line").GetAttribute("d")!.Split(' ')[2], System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(20, PlotBottom(withoutScrollbar) - PlotBottom(withScrollbar));

        withoutScrollbar.SetParametersAndRender(parameters => parameters.Add(p => p.ShowScrollbar, true));
        Assert.Contains("rz-chart-scrollbar", withoutScrollbar.Markup);
    }

    [Fact]
    public async Task Chart_ToPng_ReturnsPngData()
    {
        using var ctx = CreateChartContext();
        ctx.JSInterop.Setup<string>("Radzen.chartToSvg", _ => true).SetResult("<svg></svg>");

        var data = new byte[] { 137, 80, 78, 71 };
        ctx.JSInterop.Setup<IJSStreamReference>("Radzen.svgToPng", _ => true).SetResult(new TestJSStreamReference(data));

        var chart = ctx.RenderComponent<RadzenChart>(parameters => parameters
            .AddChildContent<RadzenColumnSeries<MultiAxisItem>>(series => series
                .Add(p => p.CategoryProperty, nameof(MultiAxisItem.Month))
                .Add(p => p.ValueProperty, nameof(MultiAxisItem.Revenue))
                .Add(p => p.Data, TallBarData)));

        var result = await chart.Instance.ToPng(800, 600);

        Assert.Equal(data, result);
    }

    [Fact]
    public async Task Chart_ToPng_PassesSizeToInterop()
    {
        using var ctx = CreateChartContext();
        ctx.JSInterop.Setup<string>("Radzen.chartToSvg", _ => true).SetResult("<svg></svg>");

        var chart = ctx.RenderComponent<RadzenChart>(parameters => parameters
            .AddChildContent<RadzenColumnSeries<MultiAxisItem>>(series => series
                .Add(p => p.CategoryProperty, nameof(MultiAxisItem.Month))
                .Add(p => p.ValueProperty, nameof(MultiAxisItem.Revenue))
                .Add(p => p.Data, TallBarData)));

        await chart.Instance.ToPng("chart.png", 800, 600);

        var invocation = ctx.JSInterop.VerifyInvoke("Radzen.downloadSvgAsPng");
        Assert.Equal("<svg></svg>", invocation.Arguments[0]);
        Assert.Equal("chart.png", invocation.Arguments[1]);
        Assert.Equal(800, invocation.Arguments[2]);
        Assert.Equal(600, invocation.Arguments[3]);
    }
}
