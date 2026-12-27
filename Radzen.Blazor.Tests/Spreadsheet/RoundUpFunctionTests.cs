using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class RoundUpFunctionTests
{
    readonly Worksheet sheet = new(10, 10);

    [Fact]
    public void ShouldRoundUpToZeroDecimalPlaces()
    {
        sheet.Cells["A1"].Formula = "=ROUNDUP(3.2,0)";
        Assert.Equal(4d, sheet.Cells["A1"].Value);

        sheet.Cells["A2"].Formula = "=ROUNDUP(76.9,0)";
        Assert.Equal(77d, sheet.Cells["A2"].Value);
    }

    [Fact]
    public void ShouldRoundUpToSpecifiedDecimalPlaces()
    {
        sheet.Cells["A1"].Formula = "=ROUNDUP(3.14159,3)";
        Assert.Equal(3.142, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldRoundUpNegativeNumbersAwayFromZero()
    {
        sheet.Cells["A1"].Formula = "=ROUNDUP(0-3.14159,1)";
        Assert.Equal(-3.2, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldRoundUpToLeftOfDecimalWhenNegativeDigits()
    {
        sheet.Cells["A1"].Formula = "=ROUNDUP(31415.92654,0-2)";
        Assert.Equal(31500d, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldKeepAmountsThatAreExactToTheCent()
    {
        sheet.Cells["B1"].Formula = "=ROUNDUP(A1,2)";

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
    [InlineData(1.1, 2, 1.1)]
    [InlineData(-1.1, 2, -1.1)]
    [InlineData(1.1001, 2, 1.11)]
    [InlineData(0, -5, 0d)]
    [InlineData(1E-40, 2, 0.01)]
    [InlineData(3333333333.3333335, 5, 3333333333.33333)]
    public void ShouldRoundUpDecimalDigits(double number, double digits, double expected)
    {
        sheet.Cells["A1"].Value = number;
        sheet.Cells["A2"].Value = digits;
        sheet.Cells["B1"].Formula = "=ROUNDUP(A1,A2)";

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldRoundUpFormulaResults()
    {
        sheet.Cells["A1"].Formula = "=ROUNDUP(0.1+0.2,1)";
        Assert.Equal(0.3, sheet.Cells["A1"].Value);

        sheet.Cells["A2"].Formula = "=ROUNDUP(1.1*3,2)";
        Assert.Equal(3.3, sheet.Cells["A2"].Value);
    }
}