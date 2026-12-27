using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class RoundDownFunctionTests
{
    readonly Worksheet sheet = new(10, 10);

    [Fact]
    public void ShouldRoundDownToZeroDecimalPlaces()
    {
        sheet.Cells["A1"].Formula = "=ROUNDDOWN(3.2,0)";
        Assert.Equal(3d, sheet.Cells["A1"].Value);

        sheet.Cells["A2"].Formula = "=ROUNDDOWN(76.9,0)";
        Assert.Equal(76d, sheet.Cells["A2"].Value);
    }

    [Fact]
    public void ShouldRoundDownToSpecifiedDecimalPlaces()
    {
        sheet.Cells["A1"].Formula = "=ROUNDDOWN(3.14159,3)";
        Assert.Equal(3.141, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldRoundDownNegativeNumbersTowardZero()
    {
        sheet.Cells["A1"].Formula = "=ROUNDDOWN(0-3.14159,1)";
        Assert.Equal(-3.1, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldRoundDownToLeftOfDecimalWhenNegativeDigits()
    {
        sheet.Cells["A1"].Formula = "=ROUNDDOWN(31415.92654,0-2)";
        Assert.Equal(31400d, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldKeepAmountsThatAreExactToTheCent()
    {
        sheet.Cells["B1"].Formula = "=ROUNDDOWN(A1,2)";

        var changed = 0;

        for (var cents = 1; cents <= 10000; cents++)
        {
            var amount = cents / 100.0;
            sheet.Cells["A1"].Value = amount;

            if (!amount.Equals(sheet.Cells["B1"].Value))
            {
                changed++;
            }
        }

        Assert.Equal(0, changed);
    }

    [Theory]
    [InlineData(4.35, 2, 4.35)]
    [InlineData(-4.35, 2, -4.35)]
    [InlineData(4.3499, 2, 4.34)]
    [InlineData(1E-40, 2, 0d)]
    [InlineData(6666666666.666667, 5, 6666666666.66667)]
    [InlineData(1234567890123456, -1, 1234567890123460d)]
    public void ShouldRoundDownDecimalDigits(double number, double digits, double expected)
    {
        sheet.Cells["A1"].Value = number;
        sheet.Cells["A2"].Value = digits;
        sheet.Cells["B1"].Formula = "=ROUNDDOWN(A1,A2)";

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldRoundDownFormulaResults()
    {
        sheet.Cells["A1"].Formula = "=ROUNDDOWN(4.35*100,0)";
        Assert.Equal(435d, sheet.Cells["A1"].Value);
    }
}