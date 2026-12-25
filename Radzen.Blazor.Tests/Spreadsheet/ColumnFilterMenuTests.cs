using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class ColumnFilterMenuTests
{
    private static readonly SheetFilter ColumnA = new(new GreaterThanCriterion { Column = 0, Value = 1 }, RangeRef.Parse("A1:C5"));

    private static readonly SheetFilter ColumnB = new(new GreaterThanCriterion { Column = 1, Value = 2 }, RangeRef.Parse("B1:B5"));

    private static readonly SheetFilter ColumnsAAndB = new(new OrCriterion
    {
        Criteria = [new GreaterThanCriterion { Column = 0, Value = 3 }, new GreaterThanCriterion { Column = 1, Value = 4 }]
    }, RangeRef.Parse("A1:B5"));

    private static TestContext CreateContext()
    {
        var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<VirtualRegion>("Radzen.createVirtualItemContainer", _ => true)
            .SetResult(new VirtualRegion { Width = 800, Height = 600, ScrollWidth = 800, ScrollHeight = 600 });
        ctx.Services.AddRadzenComponents();
        return ctx;
    }

    private static Worksheet CreateSheet(params SheetFilter[] filters)
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 3);
        sheet.AutoFilter.Range = RangeRef.Parse("A1:C5");

        foreach (var filter in filters)
        {
            sheet.AddFilter(filter);
        }

        return sheet;
    }

    private static IRenderedComponent<CellMenu> OpenMenu(TestContext ctx, Worksheet sheet, int column)
    {
        var spreadsheet = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, sheet.Workbook));
        spreadsheet.FindComponents<CellView>().First(view => view.Instance.Row == 0 && view.Instance.Column == column)
            .Find("button.rz-spreadsheet-cell-chevron").Click();
        return spreadsheet.FindComponent<CellMenu>();
    }

    private static void ClickMenuItem(TestContext ctx, Worksheet sheet, int column, string text) =>
        OpenMenu(ctx, sheet, column).FindAll(".rz-navigation-item-link")
            .Single(item => item.TextContent.Contains(text, StringComparison.Ordinal)).Click();

    [Fact]
    public void Clear_RemovesOnlyTheFiltersThatReadTheColumn()
    {
        using var ctx = CreateContext();
        var sheet = CreateSheet(ColumnA, ColumnB, ColumnsAAndB);

        ClickMenuItem(ctx, sheet, 1, "Clear");

        Assert.Equal([ColumnA], sheet.Filters);
    }

    [Fact]
    public void Clear_RemovesAFilterOfTheColumnWhoseCriterionNamesNoColumn()
    {
        using var ctx = CreateContext();
        var sheet = CreateSheet();
        sheet.AutoFilter.ApplyCustomFilter(1, new GreaterThanCriterion { Value = 2 });

        ClickMenuItem(ctx, sheet, 1, "Clear");

        Assert.Empty(sheet.Filters);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    public void Clear_IsDisabledForAColumnThatNoFilterReads(int column, bool disabled)
    {
        using var ctx = CreateContext();
        var menu = OpenMenu(ctx, CreateSheet(ColumnA), column);

        Assert.Equal(disabled, menu.FindComponents<CellMenuItem>().Single(item => item.Instance.Text == "Clear Filter").Instance.Disabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CustomFilter_ShowsTheFilterOfTheColumnFirst(bool hasOwnFilter)
    {
        using var ctx = CreateContext();
        var sheet = hasOwnFilter ? CreateSheet(ColumnA, ColumnsAAndB, ColumnB) : CreateSheet(ColumnA, ColumnsAAndB);
        Dictionary<string, object> opened = null;
        ctx.Services.GetRequiredService<DialogService>().OnOpen += (_, _, parameters, _) => opened = parameters;

        ClickMenuItem(ctx, sheet, 1, "Custom");

        Assert.Same((hasOwnFilter ? ColumnB : ColumnsAAndB).Criterion, opened[nameof(FilterDialog.Filter)]);
    }
}
