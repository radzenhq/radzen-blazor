using System;
using System.Linq;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class HeaderOnlyTableTests
{
    private static (Worksheet Sheet, Table Table) CreateSheet()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 2);
        sheet.Cells[0, 0].Value = "Z header";
        sheet.Cells[1, 0].Value = "A row";
        return (sheet, sheet.AddTable("Table1", RangeRef.Parse("A1:B1")));
    }

    private static void AssertNotMoved(Worksheet sheet)
    {
        Assert.Equal("Z header", sheet.Cells[0, 0].Value);
        Assert.Equal("A row", sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Sort_KeepsTheRowBelowTheTable()
    {
        var (sheet, table) = CreateSheet();

        table.Sort(SortOrder.Ascending, 0);
        table.Sort(new SortKey { ColumnIndex = 0 });

        AssertNotMoved(sheet);
    }

    [Fact]
    public void Sort_KeepsTheTotalsRow_WhenThereAreNoDataRows()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 2);
        sheet.Cells[0, 0].Value = "Z header";
        sheet.Cells[1, 0].Value = "A row";
        var table = sheet.AddTable("Table1", RangeRef.Parse("A1:B2"), hasHeaders: true, totalsRowShown: true);

        table.Sort(SortOrder.Ascending, 0);

        AssertNotMoved(sheet);
    }

    [Theory]
    [InlineData("=SUM(T1[Amount])", 0d)]
    [InlineData("=COUNT(T1[Amount])", 0d)]
    [InlineData("=COUNTA(T1[Amount])", 0d)]
    [InlineData("=COUNTA(T1[[#Headers],[#Data],[Amount]])", 1d)]
    [InlineData("=COUNTA(T1[[#Data],[#Totals],[Amount]])", 1d)]
    [InlineData("=COUNTA(T1[[#All],[Amount]])", 2d)]
    public void Formula_ReadsNoCells_WhenThereAreNoDataRows(string formula, double expected)
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 3);
        sheet.Cells[0, 0].Value = "Amount";
        sheet.Cells[1, 0].Value = 7;
        sheet.Cells[2, 0].Value = 5;
        sheet.AddTable("T1", RangeRef.Parse("A1:A2"), hasHeaders: true, totalsRowShown: true);

        sheet.Cells[0, 2].Formula = formula;

        Assert.Equal(expected, sheet.Cells[0, 2].Value);
    }

    [Fact]
    public void ColumnFormula_ChangesNoCells_WhenThereAreNoDataRows()
    {
        var (sheet, table) = CreateSheet();

        table.Columns[0].Formula = "=1+1";

        AssertNotMoved(sheet);
        Assert.Equal(RangeRef.Invalid, table.DataBodyRange);
        Assert.Equal(RangeRef.Invalid, table.Columns[0].Range);
    }

    [Fact]
    public void SortFromTheMenu_KeepsTheRowBelowTheTable()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<VirtualRegion>("Radzen.createVirtualItemContainer", _ => true)
            .SetResult(new VirtualRegion { Width = 800, Height = 600, ScrollWidth = 800, ScrollHeight = 600 });
        ctx.Services.AddRadzenComponents();
        var (sheet, _) = CreateSheet();
        var spreadsheet = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, sheet.Workbook));

        spreadsheet.FindComponents<CellView>().First(view => view.Instance.Row == 0 && view.Instance.Column == 0)
            .Find("button.rz-spreadsheet-cell-chevron").Click();
        spreadsheet.FindComponent<CellMenu>().FindAll(".rz-navigation-item-link")
            .Single(item => item.TextContent.Contains("Sort ascending", StringComparison.OrdinalIgnoreCase)).Click();

        AssertNotMoved(sheet);
    }
}
