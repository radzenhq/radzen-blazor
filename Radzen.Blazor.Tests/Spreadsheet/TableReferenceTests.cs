using System;
using System.IO;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class TableReferenceTests
{
    private readonly Workbook workbook = new();
    private readonly Worksheet sheet;
    private readonly Table table;

    public TableReferenceTests()
    {
        sheet = workbook.AddSheet("Sheet1", 30, 10);
        workbook.AddSheet("Sheet2", 5, 5);
        sheet.Cells["A1"].Value = "Amount";
        sheet.Cells["B1"].Value = "Qty";
        sheet.Cells["A2"].Value = 7;
        sheet.Cells["B2"].Value = 2;
        sheet.Cells["A3"].Value = 5;
        sheet.Cells["B3"].Value = 3;
        table = sheet.AddTable("Deals", RangeRef.Parse("A1:B4"), totalsRowShown: true);
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        sheet.Cells["H1"].Value = "Amount";
        sheet.Cells["H2"].Value = 9;
        sheet.AddTable("Other", RangeRef.Parse("H1:H2"));
    }

    private Cell Enter(string formula)
    {
        var cell = sheet.Cells["E10"];
        cell.Formula = formula;
        return cell;
    }

    [Theory]
    [InlineData("=SUM(Deals[Amount])", "=SUM(Sales[Amount])", 12d)]
    [InlineData("=SUM(Deals[[Amount]:[Qty]])", "=SUM(Sales[[Amount]:[Qty]])", 17d)]
    [InlineData("=SUM(Deals[[#All],[Amount]])", "=SUM(Sales[[#All],[Amount]])", 24d)]
    [InlineData("=SUM(Deals)", "=SUM(Sales)", 17d)]
    [InlineData("=COUNTA(Deals[#Headers])", "=COUNTA(Sales[#Headers])", 2d)]
    [InlineData("=IF(1,\"Deals[Amount]\",Deals[Amount])", "=IF(1,\"Deals[Amount]\",Sales[Amount])", "Deals[Amount]")]
    [InlineData("=Deals[[#Totals],[Amount]]", "=Sales[[#Totals],[Amount]]", 12d)]
    [InlineData("=SUM(Other[Amount])", "=SUM(Other[Amount])", 9d)]
    public void RenamingATable_UpdatesFormulas(string formula, string expected, object value)
    {
        var cell = Enter(formula);

        table.Name = "Sales";

        Assert.Equal(expected, cell.Formula);
        Assert.Equal(value, cell.Value);
    }

    [Theory]
    [InlineData("=SUM(deals[amount])", "=SUM(Deals[Net '[x']'#])", 12d)]
    [InlineData("=SUM(Deals[[Amount]:[Qty]])", "=SUM(Deals[[Net '[x']'#]:[Qty]])", 17d)]
    [InlineData("=SUM(Deals[[#All],[Amount]])", "=SUM(Deals[[#All],[Net '[x']'#]])", 24d)]
    [InlineData("=SUM( Deals[Qty] , 1 )", "=SUM( Deals[Qty] , 1 )", 6d)]
    [InlineData("=SUM(Other[Amount])", "=SUM(Other[Amount])", 9d)]
    public void EditingAHeader_UpdatesFormulas(string formula, string expected, object value)
    {
        var cell = Enter(formula);

        sheet.Cells["A1"].Value = "Net [x]#";

        Assert.Equal(expected, cell.Formula);
        Assert.Equal(value, cell.Value);
        Assert.Equal("=SUBTOTAL(109,Deals[Net '[x']'#])", sheet.Cells["A4"].Formula);
        Assert.Equal(12d, sheet.Cells["A4"].Value);
    }

    [Fact]
    public void Renaming_UpdatesOtherSheetsAndDefinedNames()
    {
        workbook.DefinedNames["Total"] = "Deals[Amount]";
        var other = workbook.Sheets[1].Cells["A1"];
        other.Formula = "=SUM(Total)+SUM(Deals[Amount])";

        sheet.Cells["A1"].Value = "Net";
        table.Name = "Sales";

        Assert.Equal("Sales[Net]", workbook.DefinedNames["Total"]);
        Assert.Equal("=SUM(Total)+SUM(Sales[Net])", other.Formula);
        Assert.Equal(24d, other.Value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SwappingHeaders_UpdatesFormulas(bool batch)
    {
        var cell = Enter("=SUM(Deals[Amount])");

        void Swap()
        {
            sheet.Cells["A1"].Value = "Qty";
            sheet.Cells["B1"].Value = "Amount";
        }

        if (batch)
        {
            sheet.Batch(Swap);
        }
        else
        {
            Swap();
        }

        Assert.Equal("=SUM(Deals[Qty])", cell.Formula);
        Assert.Equal(12d, cell.Value);
    }

    [Fact]
    public void DuplicateHeaders_KeepFormulasOnTheirColumns()
    {
        var cell = Enter("=SUM(Deals[Qty])");

        sheet.Cells["A1"].Value = "Qty";

        Assert.Equal("=SUM(Deals[Qty2])", cell.Formula);
        Assert.Equal(5d, cell.Value);
        Assert.Equal(12d, sheet.Cells["A4"].Value);

        sheet.Cells["A1"].Value = "Amount";

        Assert.Equal("=SUM(Deals[Qty])", cell.Formula);
    }

    [Theory]
    [InlineData("=SUM(Deals[Amount])", "=SUM(Sheet1!$A$2:$A$3)")]
    [InlineData("=SUM(Deals)", "=SUM(Sheet1!$A$2:$B$3)")]
    [InlineData("=COUNTA(Deals[#Headers])", "=COUNTA(Sheet1!$A$1:$B$1)")]
    [InlineData("=Deals[[#Totals],[Amount]]", "=Sheet1!$A$4")]
    public void ConvertingToARange_ReplacesReferences_AndUndoRestoresThem(string formula, string expected)
    {
        var cell = Enter(formula);
        var value = cell.Value;
        var command = new RemoveTableCommand(sheet, table);

        command.Execute();

        Assert.Equal(expected, cell.Formula);
        Assert.Equal(value, cell.Value);
        Assert.Equal("=SUBTOTAL(109,Sheet1!$A$2:$A$3)", sheet.Cells["A4"].Formula);

        command.Unexecute();

        Assert.Equal(formula, cell.Formula);
        Assert.Equal(value, cell.Value);
        Assert.Equal(RangeRef.Parse("A1:B4"), sheet.Tables[^1].Range);
        Assert.Equal(TotalsCalculation.Sum, sheet.Tables[^1].Columns[0].TotalsCalculation);
        Assert.Equal("=SUBTOTAL(109,Deals[Amount])", sheet.Cells["A4"].Formula);
    }

    [Fact]
    public void Total_FollowsDataRows()
    {
        new DeleteRowsCommand(sheet, 1, 2).Execute();

        Assert.Equal("=SUBTOTAL(109,Deals[Amount])", sheet.Cells["A2"].Formula);
        Assert.Equal(0d, sheet.Cells["A2"].Value);

        sheet.InsertRow(1);
        sheet.Cells["A2"].Value = 8;

        Assert.Equal(8d, sheet.Cells["A3"].Value);

        sheet.InsertRow(2);
        sheet.Cells["A3"].Value = 100;

        Assert.Equal(108d, sheet.Cells["A4"].Value);
    }

    [Fact]
    public void Average_IsDivisionByZero_WithoutDataRows()
    {
        table.Columns[0].TotalsCalculation = TotalsCalculation.Average;

        new DeleteRowsCommand(sheet, 1, 2).Execute();

        Assert.Equal(CellError.Div0, sheet.Cells["A2"].Value);
    }

    [Fact]
    public void Total_Works_WhenTheTableNameIsNotValidInAFormula()
    {
        var other = workbook.Sheets[1];
        other.Cells["A1"].Value = "Amount";
        other.Cells["A2"].Value = 4;
        var named = other.AddTable("My Table", RangeRef.Parse("A1:A3"), totalsRowShown: true);
        named.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        table.Name = "My Deals";

        Assert.Equal(4d, other.Cells["A3"].Value);
        Assert.Equal(12d, sheet.Cells["A4"].Value);
    }

    [Fact]
    public void RenamedReferences_SurviveSavingAndLoading()
    {
        Enter("=SUM(Deals[Amount])");
        sheet.Cells["A1"].Value = "Net [x]";
        table.Name = "Sales";
        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0];
        loaded.Cells["A1"].Value = "Gross";

        Assert.Equal("=SUM(Sales[Gross])", loaded.Cells["E10"].Formula);
        Assert.Equal(12d, loaded.Cells["E10"].Value);
        Assert.Equal("=SUBTOTAL(109,Sales[Gross])", loaded.Cells["A4"].Formula);
    }

    [Theory]
    [InlineData("=SUM(Deals[Qty])", "=SUM(#REF!)")]
    [InlineData("=SUM(Deals[[Amount]:[Qty]])", "=SUM(#REF!)")]
    [InlineData("=SUM(Deals[Amount])", "=SUM(Deals[Amount])")]
    [InlineData("=SUM(Deals)", "=SUM(Deals)")]
    public void DeletingAColumn_ReplacesReferencesToIt_AndUndoRestoresThem(string formula, string expected)
    {
        var cell = workbook.Sheets[1].Cells["A1"];
        cell.Formula = formula;
        var value = cell.Value;
        var command = new DeleteColumnsCommand(sheet, 1, 1);

        command.Execute();
        Assert.Equal(expected, cell.Formula);
        command.Unexecute();

        Assert.Equal(formula, cell.Formula);
        Assert.Equal(value, cell.Value);
    }

    [Fact]
    public void Undo_OfADeletedRow_KeepsATableRenamedAfterwards()
    {
        var command = new DeleteRowsCommand(sheet, 10, 10);
        command.Execute();
        table.Name = "Sales";

        command.Unexecute();

        Assert.Equal("=SUBTOTAL(109,Sales[Amount])", sheet.Cells["A4"].Formula);
        Assert.Equal(12d, sheet.Cells["A4"].Value);
    }

    [Fact]
    public void Renaming_UpdatesColumnReferences_WhenADefinedNameHasTheTableName()
    {
        workbook.DefinedNames["Deals"] = "Sheet1!$B$2:$B$3";
        workbook.DefinedNames["Total"] = "=Deals[Amount]";

        table.Name = "Sales";

        Assert.Equal("=SUBTOTAL(109,Sales[Amount])", sheet.Cells["A4"].Formula);
        Assert.Equal("=Sales[Amount]", workbook.DefinedNames["Total"]);
    }

    [Fact]
    public void ANameNoLongerUsedByATable_CanBeUsedAgain()
    {
        table.Name = "My Deals";

        var added = sheet.AddTable("Deals", RangeRef.Parse("D20:D21"));

        Assert.Equal("Deals", added.Name);
        Assert.Equal(12d, sheet.Cells["A4"].Value);
    }

    [Fact]
    public void AFormulaEnteredAfterAHeaderChange_UsesTheNewHeaders()
    {
        sheet.Batch(() =>
        {
            sheet.Cells["A1"].Value = "Qty";
            sheet.Cells["B1"].Value = "Amount";
            sheet.Cells["E10"].Formula = "=SUM(Deals[Amount])";
        });

        Assert.Equal("=SUM(Deals[Amount])", sheet.Cells["E10"].Formula);
        Assert.Equal(5d, sheet.Cells["E10"].Value);
    }

    [Fact]
    public void ADisplayNameThatIsAlreadyUsed_DoesNotRedirectFormulas()
    {
        var cell = Enter("=SUM(Other[Amount])");

        sheet.Tables[1].DisplayName = "Deals";
        sheet.Cells["H1"].Value = "Net";

        Assert.Equal(9d, cell.Value);
    }

    [Fact]
    public void RenamingATableOfAnAddedSheet_KeepsItsFormulas()
    {
        var added = new Workbook().AddSheet("Added", 5, 5);
        added.Cells["A1"].Value = "Amount";
        added.Cells["A2"].Value = 100;
        var duplicate = added.AddTable("Deals", RangeRef.Parse("A1:A3"), totalsRowShown: true);
        duplicate.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        workbook.AddSheet(added);

        duplicate.Name = "Sales";

        Assert.Equal("=SUBTOTAL(109,Sales[Amount])", added.Cells["A3"].Formula);
        Assert.Equal(100d, added.Cells["A3"].Value);
        Assert.Equal(12d, sheet.Cells["A4"].Value);
    }

    [Fact]
    public void Undo_OfADeletedColumnWithADuplicateHeader_RestoresDefinedNames()
    {
        sheet.Cells["A1"].Value = "Qty";
        workbook.DefinedNames["First"] = "Deals[Qty]";
        var command = new DeleteColumnsCommand(sheet, 0, 0);
        command.Execute();

        command.Unexecute();

        Assert.Equal("Deals[Qty]", workbook.DefinedNames["First"]);
    }

    [Fact]
    public void Undo_OfAConversionAndADeletedTotalsRow_RestoresTheTotal()
    {
        var convert = new RemoveTableCommand(sheet, table);
        var delete = new DeleteRowsCommand(sheet, 3, 3);
        convert.Execute();
        delete.Execute();

        delete.Unexecute();
        convert.Unexecute();

        Assert.Equal("=SUBTOTAL(109,Deals[Amount])", sheet.Cells["A4"].Formula);
    }

    [Fact]
    public void Undo_OfAHeaderEditAndADeletedColumn_RestoresFormulas()
    {
        var cell = Enter("=SUM(Deals[Qty])");
        sheet.Cells["B1"].Value = "Units";
        var command = new DeleteColumnsCommand(sheet, 0, 0);

        command.Execute();
        command.Unexecute();
        sheet.Cells["B1"].Value = "Qty";

        Assert.Equal("=SUM(Deals[Qty])", cell.Formula);
        Assert.Equal(5d, cell.Value);
        Assert.Equal("=SUBTOTAL(109,Deals[Amount])", sheet.Cells["A4"].Formula);
        Assert.Equal(12d, sheet.Cells["A4"].Value);
    }
}
