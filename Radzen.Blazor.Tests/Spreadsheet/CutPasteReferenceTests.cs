using System.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class CutPasteReferenceTests
{
    private static Worksheet CreateSheet()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 20, 12);

        for (var row = 0; row < 5; row++)
        {
            for (var column = 0; column < 7; column++)
            {
                sheet.Cells[row, column].Value = 10d * (column + 1) + row + 1;
            }
        }

        return sheet;
    }

    private static UndoRedoStack CutPaste(Worksheet sheet, string source, string destination, Worksheet? target = null)
    {
        var clipboard = new SpreadsheetClipboard();
        sheet.Selection.Select(RangeRef.Parse(source));
        clipboard.Cut(sheet);

        var stack = new UndoRedoStack(target ?? sheet);
        stack.Execute(new PasteCommand(clipboard, target ?? sheet, RangeRef.Parse(destination), null));
        return stack;
    }

    [Theory]
    [InlineData("B1:B3", "H1", "=B1*2", "=H1*2")]
    [InlineData("B1:B3", "H2", "=$B$1+B$2", "=$H$2+H$3")]
    [InlineData("B1:C3", "H2", "=SUM(B1:C1)", "=SUM(H2:I2)")]
    [InlineData("B1:B3", "H1", "=SUM(B1:C1)", "=SUM(B1:C1)")]
    [InlineData("B1:B3", "H1", "=SUM(A1:B1)", "=SUM(A1:H1)")]
    [InlineData("B1:B3", "H2", "=SUM(A1:B1)", "=SUM(A1:B1)")]
    [InlineData("B1:B3", "D1", "=SUM(B1:D1)", "=SUM(C1:D1)")]
    [InlineData("B1:B3", "D1", "=SUM(A1:E1)", "=SUM(A1:E1)")]
    [InlineData("C1:C3", "A1", "=SUM(C1:E1)", "=SUM(A1:E1)")]
    [InlineData("A3:G3", "A8", "=SUM(B1:B3)", "=SUM(B1:B8)")]
    [InlineData("B1:B3", "H1", "=SUM(B:B)", "=SUM(B:B)")]
    [InlineData("B1:B20", "H1", "=SUM(B:B)", "=SUM(H:H)")]
    [InlineData("A2:L2", "A8", "=SUM(2:2)", "=SUM(8:8)")]
    [InlineData("A1:B3", "C1", "=SUM(B1:D1)", "=SUM(C1:D1)")]
    [InlineData("A1:B3", "D1", "=SUM(B1:F1)", "=SUM(E1:F1)")]
    [InlineData("E1:G3", "B1", "=SUM(B1:E1)", "=SUM(B1:D1)")]
    [InlineData("A1:C3", "C1", "=SUM(C1:D1)", "=SUM(D1:E1)")]
    [InlineData("B1:B3", "D1", "=D1", "=#REF!")]
    [InlineData("B1:B3", "D1", "=SUM(D1:D3)", "=SUM(#REF!)")]
    [InlineData("A1:B3", "B1", "=SUM(C1:D1)", "=SUM(D1:D1)")]
    [InlineData("A1:B3", "C1", "=SUM(D1:F1)", "=SUM(E1:F1)")]
    [InlineData("B1:B3", "H1", "= SUM( C1 , 1 )", "= SUM( C1 , 1 )")]
    public void References_FollowTheCutCellsAsInExcel(string source, string destination, string formula, string expected)
    {
        var sheet = CreateSheet();
        sheet.Cells["J10"].Formula = formula;

        var stack = CutPaste(sheet, source, destination);
        Assert.Equal(expected, sheet.Cells["J10"].Formula);

        stack.Undo();
        Assert.Equal(formula, sheet.Cells["J10"].Formula);

        stack.Redo();
        Assert.Equal(expected, sheet.Cells["J10"].Formula);
    }

    [Fact]
    public void ValuesOfDependentFormulas_StayTheSame()
    {
        var sheet = CreateSheet();
        sheet.Cells["J10"].Formula = "=SUM(B1:B3)";
        sheet.Cells["J11"].Formula = "=J10+B1";

        var stack = CutPaste(sheet, "B1:B3", "H5");
        Assert.Equal((66d, 87d), (sheet.Cells["J10"].Value, sheet.Cells["J11"].Value));

        stack.Undo();
        Assert.Equal((66d, 87d), (sheet.Cells["J10"].Value, sheet.Cells["J11"].Value));
    }

    [Fact]
    public void CutFormulas_FollowTheCellsThatMoveWithThem()
    {
        var sheet = CreateSheet();
        sheet.Cells["C1"].Formula = "=B1+A1";

        var stack = CutPaste(sheet, "B1:C1", "H4");
        Assert.Equal("=H4+A1", sheet.Cells["I4"].Formula);

        stack.Undo();
        Assert.Equal("=B1+A1", sheet.Cells["C1"].Formula);
        Assert.Null(sheet.Cells["I4"].Formula);

        stack.Redo();
        Assert.Equal("=H4+A1", sheet.Cells["I4"].Formula);
        Assert.Null(sheet.Cells["C1"].Formula);
    }

    [Fact]
    public void NamesRulesChartsAndOtherSheets_FollowTheCutCells()
    {
        var sheet = CreateSheet();
        var other = sheet.Workbook.AddSheet("Other", 5, 5);
        var rule = new DataValidationRule { Type = DataValidationType.List, Formula1 = "Sheet1!$B$1:$B$3" };
        var series = new ChartSeries { Values = "Sheet1!$B$1:$B$3" };
        other.Cells["A1"].Formula = "=Sheet1!B1";
        other.Validation.Add(RangeRef.Parse("B1:B1"), rule);
        other.AddChart(new SheetChart { Series = [series] });
        sheet.Workbook.DefinedNames["Rates"] = "Sheet1!$B$1:$B$3";

        void AssertReferences(string cell, string range)
        {
            Assert.Equal($"=Sheet1!{cell}", other.Cells["A1"].Formula);
            Assert.Equal([$"Sheet1!{range}", $"Sheet1!{range}", $"Sheet1!{range}"], new[] { rule.Formula1, series.Values, sheet.Workbook.DefinedNames["Rates"] });
        }

        var stack = CutPaste(sheet, "B1:B3", "H1");
        AssertReferences("H1", "$H$1:$H$3");

        stack.Undo();
        AssertReferences("B1", "$B$1:$B$3");

        stack.Redo();
        AssertReferences("H1", "$H$1:$H$3");
    }

    [Fact]
    public void CutPasteBeyondTheSheet_IsRefused()
    {
        var sheet = CreateSheet();
        sheet.Cells["J10"].Formula = "=C1";

        CutPaste(sheet, "A1:C1", "K1");

        Assert.Equal((11d, 31d, "=C1"), (sheet.Cells["A1"].Value, sheet.Cells["C1"].Value, sheet.Cells["J10"].Formula));
    }

    [Theory]
    [InlineData("A1:C1", "B1")]
    [InlineData("B1:D1", "A1")]
    [InlineData("A1:A3", "A2")]
    [InlineData("A1:B2", "B2")]
    public void CutPasteOverItself_KeepsEveryValue(string source, string destination)
    {
        var sheet = CreateSheet();
        var range = RangeRef.Parse(source);
        var start = CellRef.Parse(destination);
        var original = CreateSheet();

        var stack = CutPaste(sheet, source, destination);

        var target = range.Offset(start.Row - range.Start.Row, start.Column - range.Start.Column);

        Assert.Equal(range.GetCells().Select(cell => original.Cells[cell].Value), target.GetCells().Select(cell => sheet.Cells[cell].Value));
        Assert.All(range.GetCells().Where(cell => !target.Contains(cell)), cell => Assert.Null(sheet.Cells[cell].Value));

        stack.Undo();

        Assert.All(range.GetCells(), cell => Assert.Equal(original.Cells[cell].Value, sheet.Cells[cell].Value));
    }
}
