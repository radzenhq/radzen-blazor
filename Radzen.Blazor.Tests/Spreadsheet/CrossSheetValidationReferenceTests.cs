using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

#nullable enable

public class CrossSheetValidationReferenceTests
{
    private readonly Worksheet data;
    private readonly Worksheet other;
    private readonly DataValidationRule rule = new() { Type = DataValidationType.Custom, Formula1 = "=B2<=Data!$B$2" };

    public CrossSheetValidationReferenceTests()
    {
        var workbook = new Workbook();
        other = workbook.AddSheet("Other", 10, 10);
        data = workbook.AddSheet("Data", 10, 10);
        other.Validation.Add(RangeRef.Parse("B2:B6"), rule);
    }

    [Fact]
    public void Insert_ShiftsRulesOnOtherSheets()
    {
        data.InsertRow(1);
        Assert.Equal("=B2<=Data!$B$3", rule.Formula1);

        data.InsertColumn(0);
        Assert.Equal("=B2<=Data!$C$3", rule.Formula1);
    }

    [Fact]
    public void DeleteRows_ShiftsRulesOnOtherSheets_AndUndoRestoresThem()
    {
        rule.Formula1 = "=B2<=Data!$B$5";
        var stack = new UndoRedoStack(data);

        stack.Execute(new DeleteRowsCommand(data, 1, 2));
        Assert.Equal("=B2<=Data!$B$3", rule.Formula1);

        stack.Undo();
        Assert.Equal("=B2<=Data!$B$5", rule.Formula1);

        stack.Redo();
        Assert.Equal("=B2<=Data!$B$3", rule.Formula1);
    }

    [Theory]
    [InlineData(DataValidationType.List, "S - M")]
    [InlineData(DataValidationType.Custom, "=B2=\"C:\\\\x\"")]
    public void Insert_KeepsTheTextOfRulesWithoutAReferenceToTheSheet(DataValidationType type, string formula)
    {
        rule.Type = type;
        rule.Formula1 = formula;

        data.InsertRow(1);

        Assert.Equal(formula, rule.Formula1);
    }

    [Fact]
    public void DeleteColumn_InvalidatesRulesOnOtherSheets_AndUndoRestoresThem()
    {
        var stack = new UndoRedoStack(data);

        stack.Execute(new DeleteColumnsCommand(data, 1, 1));
        Assert.Contains("#REF!", rule.Formula1);

        stack.Undo();
        Assert.Equal("=B2<=Data!$B$2", rule.Formula1);
    }

    [Fact]
    public void Insert_ShiftsARuleSharedByTwoSheetsOnce()
    {
        rule.Formula1 = "=Data!$B$2>0";
        data.Validation.Add(RangeRef.Parse("D1:D5"), rule);

        data.InsertRow(1);

        Assert.Equal("=Data!$B$3>0", rule.Formula1);
    }

    [Fact]
    public void UndoDelete_KeepsLaterChangesToUnrelatedRules()
    {
        rule.Formula1 = "=B1>0";
        var stack = new UndoRedoStack(data);
        stack.Execute(new DeleteColumnsCommand(data, 1, 1));
        other.InsertColumn(0);

        stack.Undo();

        Assert.Equal("=C1>0", rule.Formula1);
    }
}
