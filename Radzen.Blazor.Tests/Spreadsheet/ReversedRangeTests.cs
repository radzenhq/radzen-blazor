using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class ReversedRangeTests
{
    [Theory]
    [InlineData("=SUM(C3:A1)", 198d, "=SUM(A2:C4)")]
    [InlineData("=SUM(C1:A3)", 198d, "=SUM(A2:C4)")]
    [InlineData("=SUM(A3:C1)", 198d, "=SUM(A2:C4)")]
    [InlineData("=SUM(C$3:$A1)", 198d, "=SUM($A2:C$4)")]
    [InlineData("=SUM($C1:A$3)", 198d, "=SUM(A2:$C$4)")]
    [InlineData("=SUM(Sheet1!C3:A1)", 198d, "=SUM(Sheet1!A2:C4)")]
    [InlineData("=INDEX(C3:A1,1,2)", 12d, "=INDEX(A2:C4,1,2)")]
    public void CellsAreReadInOrder_AsInExcel(string formula, double expected, string afterInsertingARow)
    {
        var sheet = new Workbook().AddSheet("Sheet1", 10, 6);

        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                sheet.Cells[row, column].Value = (row + 1) * 10 + column + 1;
            }
        }

        sheet.Cells["F6"].Formula = formula;
        Assert.Equal(expected, sheet.Cells["F6"].Value);

        sheet.Cells["B2"].Value = 1022;
        Assert.Equal(formula.StartsWith("=SUM", System.StringComparison.Ordinal) ? expected + 1000 : expected, sheet.Cells["F6"].Value);

        sheet.InsertRow(0);
        Assert.Equal(afterInsertingARow, sheet.Cells["F7"].Formula);
    }
}
