using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Tests;

public class DataGridExportTests
{
    [Fact]
    public async Task ToWorkbookAsync_ExportsVisibleBoundColumnsWithTypedValuesAndCulture()
    {
        using var context = CreateContext();
        var culture = CultureInfo.GetCultureInfo("de-DE");
        var rows = new[]
        {
            new ExportRow(1, "Alpha", 1234.5m, new DateTime(2024, 8, 17), "X1"),
            new ExportRow(2, "Beta", 9.25m, new DateTime(2024, 8, 18), "X2")
        };
        var component = RenderGrid(context, rows, culture: culture);

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions { Title = "Orders" }));
        var sheet = workbook.Sheets.Single();

        Assert.Same(culture, workbook.Culture);
        Assert.Equal("Orders", sheet.Name);
        Assert.Equal(5, sheet.ColumnCount);
        Assert.Equal("Identifier", sheet.Cells[0, 0].Value);
        Assert.True(sheet.Cells[0, 0].Format.Bold);
        Assert.Equal(CellDataType.Number, sheet.Cells[1, 0].Data.Type);
        Assert.Equal(1234.5d, sheet.Cells[1, 2].Value);
        Assert.Equal("1.234,50", sheet.Cells[1, 2].GetDisplayText());
        Assert.Equal(CellDataType.Date, sheet.Cells[1, 3].Data.Type);
        Assert.Equal("Code: X1", sheet.Cells[1, 4].Value);
        Assert.DoesNotContain("Hidden", Enumerable.Range(0, sheet.ColumnCount).Select(index => sheet.Cells[0, index].Value));
    }

    [Fact]
    public async Task ToWorkbookAsync_RespectsCurrentPageAndAllScopes()
    {
        using var context = CreateContext();
        var rows = Enumerable.Range(1, 5).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), index.ToString(CultureInfo.InvariantCulture))).ToArray();
        var component = RenderGrid(context, rows, allowPaging: true, pageSize: 2);
        await component.InvokeAsync(() => component.Instance.GoToPage(1));

        var current = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var all = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions { Scope = DataGridExportScope.All }));

        Assert.Equal(3, current.Sheets[0].RowCount);
        Assert.Equal(6, all.Sheets[0].RowCount);
        Assert.Equal(3d, current.Sheets[0].Cells[1, 0].Value);
    }

    [Fact]
    public async Task ToWorkbookAsync_LoadDataAllUsesChunksReportsProgressAndRestoresPage()
    {
        using var context = CreateContext();
        var source = Enumerable.Range(1, 6).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var calls = new List<(int Skip, int Top)>();
        IRenderedComponent<RadzenDataGrid<ExportRow>> component = null;
        var initial = source.Take(3).ToArray();
        component = RenderGrid(context, initial, allowPaging: true, pageSize: 3, count: source.Length, loadData: args =>
        {
            var currentSkip = args.Skip ?? 0;
            var currentTop = args.Top ?? 3;
            calls.Add((currentSkip, currentTop));
            if (component != null)
            {
                component.Instance.Count = source.Length;
                component.Instance.Data = source.Skip(currentSkip).Take(currentTop).ToArray();
            }
        });
        await component.InvokeAsync(() => component.Instance.GoToPage(1));
        calls.Clear();
        var progress = new List<int>();

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 2,
            Progress = value => progress.Add(value.Loaded)
        }));

        Assert.Equal(7, workbook.Sheets[0].RowCount);
        Assert.Equal(new[] { 2, 4, 6 }, progress);
        Assert.Equal(new[] { (0, 2), (2, 2), (4, 2), (3, 3) }, calls);
        Assert.Equal(new[] { 4, 5, 6 }, component.Instance.Data.Select(row => row.Id));
    }

    [Fact]
    public async Task ToWorkbookAsync_CancellationStillRestoresLoadDataPage()
    {
        using var context = CreateContext();
        var source = Enumerable.Range(1, 6).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var calls = new List<(int Skip, int Top)>();
        IRenderedComponent<RadzenDataGrid<ExportRow>> component = null;
        component = RenderGrid(context, source.Take(3).ToArray(), allowPaging: true, pageSize: 3, count: source.Length, loadData: args =>
        {
            var currentSkip = args.Skip ?? 0;
            var currentTop = args.Top ?? 3;
            calls.Add((currentSkip, currentTop));
            if (component != null)
            {
                component.Instance.Data = source.Skip(currentSkip).Take(currentTop).ToArray();
            }
        });
        await component.InvokeAsync(() => component.Instance.GoToPage(1));
        calls.Clear();
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAsync<OperationCanceledException>(() => component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 2,
            CancellationToken = cancellation.Token,
            Progress = value => cancellation.Cancel()
        })));

        Assert.Equal(new[] { (0, 2), (3, 3) }, calls);
        Assert.Equal(new[] { 4, 5, 6 }, component.Instance.Data.Select(row => row.Id));
    }

    [Fact]
    public async Task CsvWorkbook_PreservesFormattedStringsSeparatorAndQuoting()
    {
        using var context = CreateContext();
        var rows = new[] { new ExportRow(1, "A;B\nC", 12.5m, new DateTime(2024, 8, 17), "plain") };
        var component = RenderGrid(context, rows, columns: builder =>
        {
            AddColumn(builder, 0, "Name", "Name");
            AddColumn(builder, 3, "Code", "Note");
        });
        var options = new DataGridCsvExportOptions
        {
            CsvOptions = new CsvExportOptions
            {
                Separator = ';',
                Encoding = new UTF8Encoding(false)
            }
        };

        var workbook = await component.InvokeAsync(() => component.Instance.ToCsvWorkbookAsync(options));
        using var stream = new MemoryStream();
        workbook.SaveAsCsv(stream, options.CsvOptions);
        var csv = Encoding.UTF8.GetString(stream.ToArray());

        Assert.Equal("Name;Note\r\n\"A;B\nC\";plain\r\n", csv);
    }

    [Fact]
    public async Task ToWorkbookAsync_ExportsLeafColumnsOfGroupedHeaders()
    {
        using var context = CreateContext();
        var rows = new[] { new ExportRow(1, "Alpha", 2m, new DateTime(2024, 8, 17), "X1") };
        var component = RenderGrid(context, rows, columns: builder =>
        {
            builder.OpenComponent<RadzenDataGridColumn<ExportRow>>(0);
            builder.AddAttribute(1, "Title", "Group");
            builder.AddAttribute(2, "Columns", (RenderFragment)(child =>
            {
                AddColumn(child, 0, "Id", "Identifier");
                AddColumn(child, 3, "Name", "Name");
            }));
            builder.CloseComponent();
            AddColumn(builder, 4, "Amount", "Amount");
        });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal(new object[] { "Identifier", "Name", "Amount" }, Enumerable.Range(0, sheet.ColumnCount).Select(index => sheet.Cells[0, index].Value));
        Assert.Equal(1d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public async Task ToWorkbookAsync_ExportsTemplateColumnsWithExportValue()
    {
        using var context = CreateContext();
        var rows = new[] { new ExportRow(7, "Alpha", 2m, new DateTime(2024, 8, 17), "X1") };
        var component = RenderGrid(context, rows, columns: builder =>
        {
            AddColumn(builder, 0, "Name", "Name");
            builder.OpenComponent<RadzenDataGridColumn<ExportRow>>(3);
            builder.AddAttribute(4, "Title", "Summary");
            builder.AddAttribute(5, "Template", (RenderFragment<ExportRow>)(_ => child => child.AddContent(0, "template")));
            builder.AddAttribute(6, "ExportValue", (Func<ExportRow, object>)(row => $"{row.Id}-{row.Code}"));
            builder.CloseComponent();
        });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("Summary", sheet.Cells[0, 1].Value);
        Assert.Equal("7-X1", sheet.Cells[1, 1].Value);
    }

    [Fact]
    public async Task ToWorkbookAsync_LoadDataAllContinuesWhenHandlerCapsPageSize()
    {
        using var context = CreateContext();
        var source = Enumerable.Range(1, 6).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var calls = new List<(int Skip, int Top)>();
        IRenderedComponent<RadzenDataGrid<ExportRow>> component = null;
        component = RenderGrid(context, source.Take(3).ToArray(), allowPaging: true, pageSize: 3, count: source.Length, loadData: args =>
        {
            calls.Add((args.Skip ?? 0, args.Top ?? 3));
            component.Instance.Data = source.Skip(args.Skip ?? 0).Take(Math.Min(args.Top ?? 3, 2)).ToArray();
        });
        calls.Clear();

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 4
        }));

        Assert.Equal(7, workbook.Sheets[0].RowCount);
        Assert.Equal(new[] { (0, 4), (2, 4), (4, 4), (0, 3) }, calls);
    }

    [Fact]
    public async Task ToWorkbookAsync_ThrowsWhenExportAlreadyInProgress()
    {
        using var context = CreateContext();
        var source = Enumerable.Range(1, 4).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        IRenderedComponent<RadzenDataGrid<ExportRow>> component = null;
        component = RenderGrid(context, source.Take(2).ToArray(), allowPaging: true, pageSize: 2, count: source.Length, loadData: args =>
        {
            component.Instance.Data = source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        });
        Task<Workbook> second = null;

        await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 2,
            Progress = _ => second ??= component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions { Scope = DataGridExportScope.All })
        }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => second);
    }

    [Fact]
    public async Task CsvWorkbook_EscapesFormulaLikeValues()
    {
        using var context = CreateContext();
        var rows = new[] { new ExportRow(1, "=SUM(A1:B1)", -5m, new DateTime(2024, 8, 17), "@cmd") };
        var component = RenderGrid(context, rows, culture: CultureInfo.InvariantCulture, columns: builder =>
        {
            AddColumn(builder, 0, "Name", "Name");
            AddColumn(builder, 3, "Amount", "Amount");
            AddColumn(builder, 6, "Code", "Code");
        });

        var workbook = await component.InvokeAsync(() => component.Instance.ToCsvWorkbookAsync(new DataGridCsvExportOptions()));
        var sheet = workbook.Sheets[0];

        Assert.Equal("'=SUM(A1:B1)", sheet.Cells[1, 0].Value);
        Assert.Equal("-5", sheet.Cells[1, 1].Value);
        Assert.Equal("'@cmd", sheet.Cells[1, 2].Value);
    }

    [Fact]
    public async Task ToWorkbookAsync_CurrencyFormatQuotesSymbol()
    {
        using var context = CreateContext();
        var rows = new[] { new ExportRow(1, "Alpha", 1234.5m, new DateTime(2024, 8, 17), "X1") };
        var component = RenderGrid(context, rows, culture: CultureInfo.GetCultureInfo("de-DE"), columns: builder =>
        {
            AddColumn(builder, 0, "Amount", "Amount", "{0:C2}");
        });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var format = workbook.Sheets[0].Cells[1, 0].Format.NumberFormat;

        Assert.Contains("#,##0.00", format);
        Assert.Contains("\"€\"", format);
        Assert.Equal(string.Format(CultureInfo.GetCultureInfo("de-DE"), "{0:C2}", 1234.5m), workbook.Sheets[0].Cells[1, 0].GetDisplayText());
    }

    [Fact]
    public async Task ToWorkbookAsync_AppliesThemeColorsGridLinesAndFontSize()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[]
        {
            "rgb(37, 49, 60)",
            "#ffffff",
            "rgba(255, 255, 255, 1)",
            "rgb(16, 24, 32)",
            "rgb(242, 244, 247)",
            "1px solid rgb(200, 205, 210)",
            "none",
            "0.875rem",
            "ltr"
        });
        var rows = Enumerable.Range(1, 2).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var component = RenderGrid(context, rows);

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("#25313C", sheet.Cells[0, 0].Format.BackgroundColor);
        Assert.Equal("#FFFFFF", sheet.Cells[0, 0].Format.Color);
        Assert.Equal("#FFFFFF", sheet.Cells[1, 0].Format.BackgroundColor);
        Assert.Equal("#F2F4F7", sheet.Cells[2, 0].Format.BackgroundColor);
        Assert.Equal("#101820", sheet.Cells[1, 0].Format.Color);
        Assert.Equal("#C8CDD2", sheet.Cells[1, 0].Format.BorderBottom?.Color);
        Assert.Null(sheet.Cells[1, 0].Format.BorderLeft);
        Assert.Equal(10.5, sheet.Cells[0, 0].Format.FontSize);
        Assert.Equal(10.5, sheet.Cells[1, 0].Format.FontSize);
    }

    [Fact]
    public async Task ToWorkbookAsync_BlendsTranslucentThemeColorsOverWhite()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[]
        {
            "rgba(255, 255, 255, 0.55)",
            "rgb(16, 24, 32)",
            "rgba(255, 255, 255, 0.45)",
            "rgb(16, 24, 32)",
            "rgba(0, 0, 0, 0.025)",
            null,
            null,
            null,
            "ltr"
        });
        var rows = Enumerable.Range(1, 2).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var component = RenderGrid(context, rows);

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("#FFFFFF", sheet.Cells[0, 0].Format.BackgroundColor);
        Assert.Equal("#FFFFFF", sheet.Cells[1, 0].Format.BackgroundColor);
        Assert.Equal("#F9F9F9", sheet.Cells[2, 0].Format.BackgroundColor);
    }

    [Fact]
    public async Task ToWorkbookAsync_BlendsTranslucentThemeColorsOverTheBackdropOfTheGrid()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[]
        {
            "rgba(255, 255, 255, 0.05)",
            "rgba(255, 255, 255, 0.8)",
            "rgba(24, 24, 24, 0.45)",
            "rgba(255, 255, 255, 0.8)",
            "rgba(255, 255, 255, 0.03)",
            "1px solid rgba(255, 255, 255, 0.1)",
            "none",
            null,
            "ltr"
        });
        context.JSInterop.Setup<string>("Radzen.backdropColor", _ => true).SetResult("rgb(17, 17, 17)");
        var rows = Enumerable.Range(1, 2).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var component = RenderGrid(context, rows);

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("#1D1D1D", sheet.Cells[0, 0].Format.BackgroundColor);
        Assert.Equal("#D2D2D2", sheet.Cells[0, 0].Format.Color);
        Assert.Equal("#141414", sheet.Cells[1, 0].Format.BackgroundColor);
        Assert.Equal("#181818", sheet.Cells[2, 0].Format.BackgroundColor);
        Assert.Equal("#D0D0D0", sheet.Cells[1, 0].Format.Color);
        Assert.Equal("#D1D1D1", sheet.Cells[2, 0].Format.Color);
        Assert.Equal("#343434", sheet.Cells[0, 0].Format.BorderBottom?.Color);
        Assert.Equal("#2C2C2C", sheet.Cells[1, 0].Format.BorderBottom?.Color);
    }

    [Fact]
    public async Task ToWorkbookAsync_UsesTheBackdropForTransparentBackgrounds()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[]
        {
            "transparent",
            "rgba(255, 255, 255, 0.8)",
            "rgba(0, 0, 0, 0)",
            "rgb(230, 230, 230)",
            "rgb(34, 34, 34)",
            null,
            null,
            null,
            "ltr"
        });
        context.JSInterop.Setup<string>("Radzen.backdropColor", _ => true).SetResult("rgb(17, 17, 17)");
        var rows = Enumerable.Range(1, 2).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var component = RenderGrid(context, rows);

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("#111111", sheet.Cells[0, 0].Format.BackgroundColor);
        Assert.Equal("#CFCFCF", sheet.Cells[0, 0].Format.Color);
        Assert.Equal("#111111", sheet.Cells[1, 0].Format.BackgroundColor);
        Assert.Equal("#222222", sheet.Cells[2, 0].Format.BackgroundColor);
    }

    [Fact]
    public async Task ToWorkbookAsync_BlendsOverWhiteWhenTheBackdropCannotBeResolved()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[] { "rgb(37, 49, 60)", "#ffffff", "rgb(255, 255, 255)", "rgb(16, 24, 32)", "rgba(0, 0, 0, 0.025)", null, null, null, "ltr" });
        context.JSInterop.Setup<string>("Radzen.backdropColor", _ => true).SetException(new Microsoft.JSInterop.JSException("Radzen.backdropColor is not a function"));
        var rows = Enumerable.Range(1, 2).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var component = RenderGrid(context, rows);

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("#25313C", sheet.Cells[0, 0].Format.BackgroundColor);
        Assert.Equal("#F9F9F9", sheet.Cells[2, 0].Format.BackgroundColor);
    }

    [Fact]
    public async Task ToWorkbookAsync_UsesTheBackdropForTranslucentRowsWithoutAlternatingRows()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[]
        {
            "rgb(37, 49, 60)",
            "#ffffff",
            "rgba(24, 24, 24, 0.45)",
            "rgb(230, 230, 230)",
            "rgba(24, 24, 24, 0.45)",
            null,
            null,
            null,
            "ltr"
        });
        context.JSInterop.Setup<string>("Radzen.backdropColor", _ => true).SetResult("rgb(17, 17, 17)");
        var rows = Enumerable.Range(1, 2).Select(index => new ExportRow(index, $"Row {index}", index, new DateTime(2024, 1, index), $"X{index}")).ToArray();
        var component = RenderGrid(context, rows);
        component.SetParametersAndRender(parameters => parameters.Add(grid => grid.AllowAlternatingRows, false));

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());
        var sheet = workbook.Sheets[0];

        Assert.Equal("#111111", sheet.Cells[1, 0].Format.BackgroundColor);
        Assert.Equal("#111111", sheet.Cells[2, 0].Format.BackgroundColor);
    }

    [Fact]
    public async Task ToWorkbookAsync_DoesNotResolveTheBackdropForOpaqueThemeColors()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[] { "rgb(37, 49, 60)", "#ffffff", "rgb(255, 255, 255)", "rgb(16, 24, 32)", "rgb(242, 244, 247)", null, null, null, "ltr" });
        var component = RenderGrid(context, new[] { new ExportRow(1, "Alpha", 1m, DateTime.Today, "X") });

        await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());

        Assert.Empty(context.JSInterop.Invocations["Radzen.backdropColor"]);
    }

    [Fact]
    public async Task ToWorkbookAsync_KeepsDefaultFormattingWhenThemeDisabled()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[] { "rgb(1, 2, 3)", null, null, null, null, null, null, null });
        var component = RenderGrid(context, new[] { new ExportRow(1, "Alpha", 1m, DateTime.Today, "X") });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions { UseTheme = false }));
        var sheet = workbook.Sheets[0];

        Assert.True(sheet.Cells[0, 0].Format.Bold);
        Assert.Null(sheet.Cells[0, 0].Format.BackgroundColor);
        Assert.Null(sheet.Cells[1, 0].Format.BackgroundColor);
        Assert.Null(sheet.Cells[1, 0].Format.BorderBottom);
        Assert.Null(sheet.Cells[1, 0].Format.FontSize);
    }

    [Fact]
    public async Task ToWorkbookAsync_FollowsTheRightToLeftDirectionOfTheGrid()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[] { null, null, null, null, null, null, null, null, "rtl" });
        var component = RenderGrid(context, new[] { new ExportRow(1, "Alpha", 1m, DateTime.Today, "X") });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());

        Assert.True(workbook.Sheets[0].RightToLeft);
    }

    [Fact]
    public async Task ToWorkbookAsync_IsLeftToRightForALeftToRightGrid()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[] { null, null, null, null, null, null, null, null, "ltr" });
        var component = RenderGrid(context, new[] { new ExportRow(1, "Alpha", 1m, DateTime.Today, "X") });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync());

        Assert.False(workbook.Sheets[0].RightToLeft);
    }

    [Fact]
    public async Task ToWorkbookAsync_RightToLeftOptionOverridesTheGridDirection()
    {
        using var context = CreateContext();
        var component = RenderGrid(context, new[] { new ExportRow(1, "Alpha", 1m, DateTime.Today, "X") });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions { RightToLeft = true, UseTheme = false }));

        Assert.True(workbook.Sheets[0].RightToLeft);
        Assert.Empty(context.JSInterop.Invocations["Radzen.cssVariables"]);
    }

    [Fact]
    public async Task ToWorkbookAsync_ReadsOnlyTheDirectionWhenThemeDisabled()
    {
        using var context = CreateContext();
        context.JSInterop.Setup<string[]>("Radzen.cssVariables", _ => true).SetResult(new[] { "rtl" });
        var component = RenderGrid(context, new[] { new ExportRow(1, "Alpha", 1m, DateTime.Today, "X") });

        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions { UseTheme = false }));

        Assert.True(workbook.Sheets[0].RightToLeft);
        var invocation = Assert.Single(context.JSInterop.Invocations["Radzen.cssVariables"]);
        Assert.Equal(new[] { "direction" }, Assert.IsAssignableFrom<IEnumerable<string>>(invocation.Arguments[1]));
    }

    [Fact]
    public async Task ToWorkbookAsync_ExportsNullValuesAsEmptyCellsEvenWithFormatString()
    {
        using var context = CreateContext();
        var rows = new[] { new FruitRow("Apple", null, null, null) };
        var component = RenderFruitGrid(context, rows, CultureInfo.GetCultureInfo("cs-CZ"), builder =>
        {
            AddFruitColumn(builder, 0, nameof(FruitRow.Weight), "{0:N2} kg");
            AddFruitColumn(builder, 3, nameof(FruitRow.Harvested), "{0:d}");
            AddFruitColumn(builder, 6, nameof(FruitRow.BestBefore), "{0:d}");
        });

        var sheet = (await component.InvokeAsync(() => component.Instance.ToWorkbookAsync())).Sheets[0];

        Assert.All(Enumerable.Range(0, 3), column => Assert.Equal(CellDataType.Empty, sheet.Cells[1, column].Data.Type));
    }

    [Fact]
    public async Task ToWorkbookAsync_ExportsDateOnlyAsDate()
    {
        using var context = CreateContext();
        var culture = CultureInfo.GetCultureInfo("cs-CZ");
        var bestBefore = new DateOnly(2026, 3, 1);
        var rows = new[] { new FruitRow("Apple", 1.5m, new DateTime(2026, 1, 4, 8, 30, 0), bestBefore) };
        var component = RenderFruitGrid(context, rows, culture, builder =>
        {
            AddFruitColumn(builder, 0, nameof(FruitRow.BestBefore));
            AddFruitColumn(builder, 3, nameof(FruitRow.BestBefore), "{0:d}");
        });

        var sheet = (await component.InvokeAsync(() => component.Instance.ToWorkbookAsync())).Sheets[0];

        var expectedText = string.Format(culture, "{0:d}", bestBefore);
        Assert.Equal(CellDataType.Date, sheet.Cells[1, 0].Data.Type);
        Assert.Equal(new DateTime(2026, 3, 1), sheet.Cells[1, 0].Value);
        Assert.Equal(expectedText, sheet.Cells[1, 0].GetDisplayText());
        Assert.Equal(CellDataType.Date, sheet.Cells[1, 1].Data.Type);
        Assert.Equal(expectedText, sheet.Cells[1, 1].GetDisplayText());
    }

    [Theory]
    [InlineData("en-US", null, "Harvested", "2026-01-04", CellDataType.Date, "dddd, MMMM d, yyyy")]
    [InlineData("en-US", "dddd 'den' d. MMMM yyyy", "Harvested", "2026-01-04", CellDataType.Date, "dddd \"den\" d. MMMM yyyy")]
    [InlineData("en-US", "dddd, d 'de' MMMM 'de' yyyy", "Harvested", "2026-01-04", CellDataType.Date, "dddd, d \"de\" MMMM \"de\" yyyy")]
    [InlineData("en-US", "dddd d MMMM g yyyy", "Harvested", "2026-01-04", CellDataType.String, null)]
    [InlineData("en-US", null, "Harvested", "1850-06-15", CellDataType.String, null)]
    [InlineData("th-TH", null, "Harvested", "2026-01-04", CellDataType.String, null)]
    [InlineData("en-US", null, "BestBefore", "2026-01-04", CellDataType.String, null)]
    [InlineData("cs-CZ", null, "BestBefore", "2026-01-04", CellDataType.String, null)]
    public async Task ToWorkbookAsync_ExportsLongDateOnlyForDateTimeWithExcelLiterals(string cultureName, string longDatePattern, string property, string value, CellDataType expectedType, string expectedFormat)
    {
        using var context = CreateContext();
        var culture = CultureInfo.GetCultureInfo(cultureName);
        if (longDatePattern != null)
        {
            culture = CultureInfo.ReadOnly(CreateCultureWithLongDatePattern(cultureName, longDatePattern));
        }
        var date = DateTime.Parse(value, CultureInfo.InvariantCulture);
        object typedValue = property == nameof(FruitRow.Harvested) ? date : DateOnly.FromDateTime(date);
        var rows = new[] { new FruitRow("Apple", null, typedValue as DateTime?, typedValue as DateOnly?) };
        var component = RenderFruitGrid(context, rows, culture, builder => AddFruitColumn(builder, 0, property, "{0:D}"));

        var cell = (await component.InvokeAsync(() => component.Instance.ToWorkbookAsync())).Sheets[0].Cells[1, 0];

        Assert.Equal(expectedType, cell.Data.Type);
        if (expectedType == CellDataType.Date)
        {
            Assert.Equal(expectedFormat, cell.Format.NumberFormat);
        }
        else
        {
            Assert.Equal(string.Format(culture, "{0:D}", typedValue), cell.GetDisplayText());
        }
    }

    private static CultureInfo CreateCultureWithLongDatePattern(string name, string longDatePattern)
    {
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.LongDatePattern = longDatePattern;
        return culture;
    }

    [Theory]
    [InlineData("cs-CZ", "Harvested", "{0:yyyy-MM-dd HH:mm}", "2026-01-04T08:30:00", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:yyyy-MM-dd HH:mm}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:dd-MM-yyyy}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:dd.MM.yyyy}", "2026-01-04T08:30:00", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:dd/MM/yyyy}", "2026-01-04T08:30:00", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:d}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:g}", "2026-01-04T08:30:00", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:g}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:T}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("de-DE", "Harvested", "{0:G}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("en-GB", "Harvested", "{0:g}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("cs-CZ", "BestBefore", null, "2026-03-01", CellDataType.Date)]
    [InlineData("cs-CZ", "Weight", "{0:0.###}", "1", CellDataType.String)]
    [InlineData("cs-CZ", "Weight", "{0:0.00}", "1.5", CellDataType.String)]
    [InlineData("cs-CZ", "Score", "{0:0.00}", "1234567.9", CellDataType.String)]
    [InlineData("th-TH", "Harvested", "{0:d}", "2026-01-04T08:30:00", CellDataType.String)]
    [InlineData("ar-SA", "BestBefore", null, "2026-03-01", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:mm:ss}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:MM ss}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("en-US", "Harvested", "{0:hh:mm tt}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("en-US", "Harvested", "{0:g}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:dd.MM.yyyy}", "1850-06-15T08:30:00", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:dd.MM.yyyy}", "2026-01-04T08:30:00", CellDataType.String, "en-US")]
    [InlineData("cs-CZ", "Harvested", "{0:yyyy} ({0:MM})", "2026-01-04T08:30:00", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:d} {0:t}", "2026-01-04T08:30:00", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:HH:mm dd.MM.yyyy}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:HH:mm:ss.fff zzz}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:yyyy-MM-dd HH:mm}", "2026-01-04T14:30:59.6", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:dd.MM.yyyy}", "2026-01-04T23:59:59.6", CellDataType.Date)]
    [InlineData("cs-CZ", "Harvested", "{0:dd.MM.yyyy HH:mm:ss}", "9999-12-31T23:59:59.9999999", CellDataType.Date)]
    [InlineData("fi-FI", "Harvested", "{0:t}", "2026-01-04T14:30:05", CellDataType.Date)]
    [InlineData("cs-CZ", "Ratio", "{0:0.00}", "NaN", CellDataType.String)]
    [InlineData("cs-CZ", "Ratio", null, "Infinity", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:'hello'}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:--}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:H}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:/}", "2026-01-04T14:30:05", CellDataType.String)]
    [InlineData("cs-CZ", "BestBefore", "{0:g}", "2026-03-01", CellDataType.String)]
    [InlineData("cs-CZ", "BestBefore", "{0:dd.MM.yyyy HH:mm}", "2026-03-01", CellDataType.String)]
    [InlineData("cs-CZ", "Harvested", "{0:dd/MM/yyyy}", "2026-01-04T08:30:00", CellDataType.String, "cs-CZ-clone")]
    public async Task ToWorkbookAsync_ExportsNativeValuesOnlyForFormatsExcelShowsTheSame(string cultureName, string property, string format, string value, CellDataType expectedType, string formatProviderName = null)
    {
        using var context = CreateContext();
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var formatProvider = formatProviderName switch
        {
            null => null,
            "cs-CZ-clone" => CreateCultureWithDateSeparator("cs-CZ", "/"),
            _ => CultureInfo.GetCultureInfo(formatProviderName)
        };
        object typedValue = property switch
        {
            nameof(FruitRow.Weight) => decimal.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture),
            nameof(FruitRow.Ratio) => double.Parse(value, CultureInfo.InvariantCulture),
            nameof(FruitRow.Score) => float.Parse(value, CultureInfo.InvariantCulture),
            nameof(FruitRow.Harvested) => DateTime.Parse(value, CultureInfo.InvariantCulture),
            _ => DateOnly.Parse(value, CultureInfo.InvariantCulture)
        };
        var row = new FruitRow("Apple", typedValue as decimal?, typedValue as DateTime?, typedValue as DateOnly?, typedValue as double?, typedValue as float?);
        var component = RenderFruitGrid(context, new[] { row }, culture, builder => AddFruitColumn(builder, 0, property, format, formatProvider));

        string expectedText;
        try
        {
            expectedText = format == null ? Convert.ToString(typedValue, culture) : string.Format(formatProvider ?? culture, format, typedValue);
        }
        catch (FormatException)
        {
            await Assert.ThrowsAsync<FormatException>(() => component.InvokeAsync(() => component.Instance.ToWorkbookAsync()));
            return;
        }

        var cell = (await component.InvokeAsync(() => component.Instance.ToWorkbookAsync())).Sheets[0].Cells[1, 0];

        Assert.Equal(expectedType, cell.Data.Type);
        Assert.Equal(expectedText, cell.GetDisplayText());
        if (cell.Value is DateTime stored)
        {
            Assert.Equal(0, stored.Ticks % TimeSpan.TicksPerSecond);
        }
    }

    private static CultureInfo CreateCultureWithDateSeparator(string name, string dateSeparator)
    {
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.DateSeparator = dateSeparator;
        return culture;
    }

    private static IRenderedComponent<RadzenDataGrid<FruitRow>> RenderFruitGrid(TestContext context, IEnumerable<FruitRow> rows, CultureInfo culture, RenderFragment columns)
    {
        return context.RenderComponent<RadzenDataGrid<FruitRow>>(parameters => parameters
            .Add(grid => grid.Data, rows)
            .Add(grid => grid.Columns, columns)
            .Add(grid => grid.Culture, culture));
    }

    private static void AddFruitColumn(RenderTreeBuilder builder, int sequence, string property, string format = null, IFormatProvider formatProvider = null)
    {
        builder.OpenComponent<RadzenDataGridColumn<FruitRow>>(sequence);
        builder.AddAttribute(sequence + 1, "Property", property);
        if (format != null)
        {
            builder.AddAttribute(sequence + 2, "FormatString", format);
        }
        if (formatProvider != null)
        {
            builder.AddAttribute(sequence + 3, "FormatProvider", formatProvider);
        }
        builder.AddAttribute(sequence + 4, "Template", (RenderFragment<FruitRow>)(row => child => child.AddContent(0, row.Name)));
        builder.CloseComponent();
    }

    private sealed record FruitRow(string Name, decimal? Weight, DateTime? Harvested, DateOnly? BestBefore, double? Ratio = null, float? Score = null);
    private static TestContext CreateContext()
    {
        var context = new TestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
        return context;
    }

    private static IRenderedComponent<RadzenDataGrid<ExportRow>> RenderGrid(
        TestContext context,
        IEnumerable<ExportRow> rows,
        CultureInfo culture = null,
        bool allowPaging = false,
        int pageSize = 10,
        int? count = null,
        Action<LoadDataArgs> loadData = null,
        RenderFragment columns = null)
    {
        columns ??= builder =>
        {
            AddColumn(builder, 0, "Id", "Identifier");
            AddColumn(builder, 3, "Name", "Name");
            AddColumn(builder, 6, "Amount", "Amount", "{0:N2}");
            AddColumn(builder, 9, "Date", "Date", "{0:d}");
            AddColumn(builder, 12, "Code", "Code", "Code: {0}");
            AddColumn(builder, 15, "Hidden", "Hidden", visible: false);
            builder.OpenComponent<RadzenDataGridColumn<ExportRow>>(18);
            builder.AddAttribute(19, "Title", "Template only");
            builder.AddAttribute(20, "Template", (RenderFragment<ExportRow>)(_ => child => child.AddContent(0, "template")));
            builder.CloseComponent();
        };

        return context.RenderComponent<RadzenDataGrid<ExportRow>>(parameters =>
        {
            parameters.Add(grid => grid.Data, rows);
            parameters.Add(grid => grid.Columns, columns);
            parameters.Add(grid => grid.AllowPaging, allowPaging);
            parameters.Add(grid => grid.PageSize, pageSize);
            if (culture != null)
            {
                parameters.Add(grid => grid.Culture, culture);
            }
            if (count.HasValue)
            {
                parameters.Add(grid => grid.Count, count.Value);
            }
            if (loadData != null)
            {
                parameters.Add<LoadDataArgs>(grid => grid.LoadData, loadData);
            }
        });
    }

    private static void AddColumn(RenderTreeBuilder builder, int sequence, string property, string title, string format = null, bool? visible = null)
    {
        builder.OpenComponent<RadzenDataGridColumn<ExportRow>>(sequence);
        builder.AddAttribute(sequence + 1, "Property", property);
        builder.AddAttribute(sequence + 2, "Title", title);
        if (format != null)
        {
            builder.AddAttribute(sequence + 3, "FormatString", format);
        }
        if (visible.HasValue)
        {
            builder.AddAttribute(sequence + 4, "Visible", visible.Value);
        }
        builder.CloseComponent();
    }

    private sealed record ExportRow(int Id, string Name, decimal Amount, DateTime Date, string Code)
    {
        public string Hidden => "hidden";
    }
}
