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

    [Theory]
    [InlineData(TotalsCalculation.Sum, 0d)]
    [InlineData(TotalsCalculation.Count, 0d)]
    [InlineData(TotalsCalculation.CountNumbers, 0d)]
    [InlineData(TotalsCalculation.Min, 0d)]
    [InlineData(TotalsCalculation.Max, 0d)]
    [InlineData(TotalsCalculation.Average, null)]
    [InlineData(TotalsCalculation.StdDev, null)]
    [InlineData(TotalsCalculation.Var, null)]
    public void Total_HasNoFormula_WhenThereAreNoDataRows(TotalsCalculation calculation, object? expected)
    {
        var (sheet, table) = CreateTotalsOnly();

        table.Columns[0].TotalsCalculation = calculation;

        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(expected, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Total_IsCleared_WhenTheCalculationIsRemoved()
    {
        var (sheet, table) = CreateTotalsOnly();
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;

        table.Columns[0].TotalsCalculation = TotalsCalculation.None;

        Assert.Null(sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void ShowTotals_KeepsTheTotalLabel_WhenThereAreNoDataRows()
    {
        var (sheet, table) = CreateSheet();

        table.ShowTotals = true;

        Assert.Equal("Total", sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Total_IncludesARowInsertedLater()
    {
        var (sheet, table) = CreateTotalsOnly();
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;

        sheet.InsertRow(1, 1);
        sheet.Cells[1, 0].Value = 7;

        Assert.Equal("=SUBTOTAL(109,A2:A2)", sheet.Cells[2, 0].Formula);
        Assert.Equal(7d, sheet.Cells[2, 0].Value);
    }

    [Fact]
    public void Total_HasNoFormula_AfterTheLastDataRowIsDeleted()
    {
        var (sheet, _) = CreateWithOneDataRow();

        sheet.DeleteRow(1);

        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void DeletingTheTotalsRow_KeepsTheDataRow()
    {
        var (sheet, _) = CreateWithOneDataRow();

        sheet.DeleteRow(2);

        Assert.Equal(7d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Undo_OfAnInsertedRow_RestoresTheEmptyTotal()
    {
        var (sheet, table) = CreateTotalsOnly();
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        var command = new InsertRowCommand(sheet, 1);

        command.Execute();
        command.Unexecute();

        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Undo_OfADeletedRow_RestoresTheTotalFormula()
    {
        var (sheet, _) = CreateWithOneDataRow();
        var command = new DeleteRowsCommand(sheet, 1, 1);

        command.Execute();
        command.Unexecute();

        Assert.Equal("=SUBTOTAL(109,A2:A2)", sheet.Cells[2, 0].Formula);
        Assert.Equal(7d, sheet.Cells[2, 0].Value);
    }

    [Fact]
    public void InsertingARow_KeepsTheValue_AfterTheTotalsRowWasDeleted()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.DeleteRow(2);

        sheet.InsertRow(1, 1);

        Assert.Equal(7d, sheet.Cells[2, 0].Value);
        Assert.Null(sheet.Cells[2, 0].Formula);
    }

    [Fact]
    public void RemovingTheCalculation_KeepsTheValue_AfterTheTotalsRowWasDeleted()
    {
        var (sheet, table) = CreateWithOneDataRow();
        sheet.DeleteRow(2);

        table.Columns[0].TotalsCalculation = TotalsCalculation.None;

        Assert.Equal(7d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Undo_OfADeletedRow_KeepsATypedTotal()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.Cells[2, 0].Formula = null;
        sheet.Cells[2, 0].Value = "typed";
        var command = new DeleteRowsCommand(sheet, 1, 1);

        command.Execute();
        Assert.Equal("typed", sheet.Cells[1, 0].Value);
        command.Unexecute();

        Assert.Equal("typed", sheet.Cells[2, 0].Value);
    }

    [Fact]
    public void Undo_OfAnInsertedRow_KeepsATypedTotal()
    {
        var (sheet, table) = CreateTotalsOnly();
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        sheet.Cells[1, 0].Value = "typed";
        var command = new InsertRowCommand(sheet, 1);

        command.Execute();
        command.Unexecute();

        Assert.Equal("typed", sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void RowChanges_KeepASubtotalThatTheUserTyped()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.Cells[2, 0].Formula = "=SUBTOTAL(109,B1:B5)";

        sheet.DeleteRow(1);
        sheet.InsertRow(1, 1);

        Assert.Equal("=SUBTOTAL(109,B1:B5)", sheet.Cells[2, 0].Formula);
    }

    [Fact]
    public void Total_HasNoFormula_AfterAllDataRowsAreDeletedAtOnce()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 2);
        sheet.Cells[0, 0].Value = "Amount";
        var table = sheet.AddTable("T1", RangeRef.Parse("A1:A4"), hasHeaders: true, totalsRowShown: true);
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;

        new DeleteRowsCommand(sheet, 1, 2).Execute();

        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void InsertingARow_KeepsAZero_AfterTheTotalsRowWasDeleted()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.Cells[1, 0].Value = 0;
        sheet.DeleteRow(2);

        sheet.InsertRow(1, 1);

        Assert.Null(sheet.Cells[2, 0].Formula);
        Assert.Equal(0d, sheet.Cells[2, 0].Value);
    }

    [Fact]
    public void RemovingTheCalculation_KeepsAZero_AfterTheTotalsRowWasDeleted()
    {
        var (sheet, table) = CreateWithOneDataRow();
        sheet.Cells[1, 0].Value = 0;
        sheet.DeleteRow(2);

        table.Columns[0].TotalsCalculation = TotalsCalculation.None;

        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void Undo_OfADeletedHeader_DoesNotMakeALaterZeroATotal()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.Cells[1, 0].Value = 0;
        var command = new DeleteRowsCommand(sheet, 0, 0);
        command.Execute();
        command.Unexecute();
        Assert.Equal("=SUBTOTAL(109,A2:A2)", sheet.Cells[2, 0].Formula);

        sheet.DeleteRow(2);
        sheet.InsertRow(1, 1);

        Assert.Null(sheet.Cells[2, 0].Formula);
    }

    [Fact]
    public void Total_HasNoFormula_AfterTheHeaderIsDeletedAndTheDataRowBecomesTheHeader()
    {
        var (sheet, table) = CreateWithOneDataRow();

        sheet.DeleteRow(0);

        Assert.Equal(RangeRef.Invalid, table.DataBodyRange);
        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Fact]
    public void DeletingTheLastDataRow_KeepsASubtotalOfAnotherColumn()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.Cells[2, 0].Formula = "=SUBTOTAL(109,B2:B2)";

        sheet.DeleteRow(1);

        Assert.Equal("=SUBTOTAL(109,#REF!)", sheet.Cells[1, 0].Formula);
    }

    [Fact]
    public void Total_HasNoFormula_AfterARowIsAddedAboveTheTotalsAndAllDataRowsAreDeleted()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.InsertRow(2, 1);

        sheet.DeleteRow(1);
        sheet.DeleteRow(1);

        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Total_HasNoFormula_AfterAColumnShiftAndTheLastDataRowIsDeleted(bool insert)
    {
        var sheet = new Workbook().AddSheet("Sheet1", 6, 4);
        for (var row = 0; row < 3; row++)
        {
            sheet.Cells[row, 1].Value = 7;
        }
        var table = sheet.AddTable("T1", RangeRef.Parse("B1:C4"), hasHeaders: true, totalsRowShown: true);
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        sheet.DeleteRow(0);

        if (insert)
        {
            sheet.InsertColumn(0);
        }
        else
        {
            sheet.DeleteColumn(0);
        }

        sheet.DeleteRow(1);

        var column = insert ? 2 : 0;
        Assert.Equal(RangeRef.Invalid, table.DataBodyRange);
        Assert.Null(sheet.Cells[1, column].Formula);
        Assert.Equal(0d, sheet.Cells[1, column].Value);
    }

    [Fact]
    public void Total_FollowsTheDataRows_ThroughInsertDeleteAndUndo()
    {
        var (sheet, table) = CreateTotalsOnly();
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;

        sheet.InsertRow(1, 1);
        sheet.Cells[1, 0].Value = 7;
        Assert.Equal(7d, sheet.Cells[2, 0].Value);

        sheet.InsertRow(2, 1);
        sheet.Cells[2, 0].Value = 5;
        Assert.Equal(12d, sheet.Cells[3, 0].Value);

        var command = new DeleteRowsCommand(sheet, 1, 1);
        command.Execute();
        Assert.Equal(5d, sheet.Cells[2, 0].Value);

        command.Unexecute();
        Assert.Equal(12d, sheet.Cells[3, 0].Value);

        new DeleteRowsCommand(sheet, 1, 2).Execute();
        Assert.Null(sheet.Cells[1, 0].Formula);
        Assert.Equal(0d, sheet.Cells[1, 0].Value);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Undo_OfAnInsertedRow_RestoresTheTotalFormula(int row)
    {
        var (sheet, _) = CreateWithOneDataRow();
        var command = new InsertRowCommand(sheet, row);

        command.Execute();
        Assert.Equal("=SUBTOTAL(109,A2:A3)", sheet.Cells[3, 0].Formula);
        command.Unexecute();

        Assert.Equal("=SUBTOTAL(109,A2:A2)", sheet.Cells[2, 0].Formula);
        Assert.Equal(7d, sheet.Cells[2, 0].Value);
    }

    [Fact]
    public void InsertingARow_KeepsATypedSubtotalOfFewerRows()
    {
        var (sheet, _) = CreateWithOneDataRow();
        sheet.InsertRow(2, 1);
        sheet.Cells[3, 0].Formula = "=SUBTOTAL(109,A2:A2)";

        sheet.InsertRow(3, 1);

        Assert.Equal("=SUBTOTAL(109,A2:A2)", sheet.Cells[4, 0].Formula);
    }

    private static (Worksheet Sheet, Table Table) CreateTotalsOnly()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 2);
        sheet.Cells[0, 0].Value = "Amount";
        return (sheet, sheet.AddTable("T1", RangeRef.Parse("A1:A2"), hasHeaders: true, totalsRowShown: true));
    }

    private static (Worksheet Sheet, Table Table) CreateWithOneDataRow()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 2);
        sheet.Cells[0, 0].Value = "Amount";
        sheet.Cells[1, 0].Value = 7;
        var table = sheet.AddTable("T1", RangeRef.Parse("A1:A3"), hasHeaders: true, totalsRowShown: true);
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        return (sheet, table);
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
