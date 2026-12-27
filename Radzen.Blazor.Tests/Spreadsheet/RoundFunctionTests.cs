using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class RoundFunctionTests
{
    readonly Worksheet sheet = new(10, 10);

    [Fact]
    public void ShouldRoundToOneDecimalPlace()
    {
        sheet.Cells["A1"].Formula = "=ROUND(2.15,1)";
        Assert.Equal(2.2, sheet.Cells["A1"].Value);

        sheet.Cells["A2"].Formula = "=ROUND(2.149,1)";
        Assert.Equal(2.1, sheet.Cells["A2"].Value);
    }

    [Fact]
    public void ShouldRoundNegativeWithAwayFromZeroMidpoint()
    {
        sheet.Cells["A1"].Formula = "=ROUND(0-1.475,2)";
        Assert.Equal(-1.48, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ShouldRoundWithNegativeDigits()
    {
        sheet.Cells["A1"].Formula = "=ROUND(21.5,0-1)";
        Assert.Equal(20d, sheet.Cells["A1"].Value);

        sheet.Cells["A2"].Formula = "=ROUND(626.3,0-3)";
        Assert.Equal(1000d, sheet.Cells["A2"].Value);

        sheet.Cells["A3"].Formula = "=ROUND(1.98,0-1)";
        Assert.Equal(0d, sheet.Cells["A3"].Value);

        sheet.Cells["A4"].Formula = "=ROUND(0-50.55,0-2)";
        Assert.Equal(-100d, sheet.Cells["A4"].Value);
    }

    [Theory]
    [InlineData(1.005, 2, 1.01)]
    [InlineData(8.325, 2, 8.33)]
    [InlineData(-1.005, 2, -1.01)]
    [InlineData(1.0049, 2, 1d)]
    [InlineData(250, -2, 300d)]
    [InlineData(6666666666.666667, 6, 6666666666.666667)]
    [InlineData(1234567890123456, 0, 1234567890123456d)]
    [InlineData(1E+300, 2, 1E+300)]
    [InlineData(1E-40, 2, 0d)]
    [InlineData(4.35, 1E+10, 4.35)]
    [InlineData(4.35, -1E+10, 0d)]
    public void ShouldRoundDecimalDigits(double number, double digits, double expected)
    {
        sheet.Cells["A1"].Value = number;
        sheet.Cells["A2"].Value = digits;
        sheet.Cells["B1"].Formula = "=ROUND(A1,A2)";

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }
}