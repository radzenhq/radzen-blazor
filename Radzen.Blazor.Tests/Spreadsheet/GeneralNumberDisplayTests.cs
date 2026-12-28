using System.Globalization;
using Bunit;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class GeneralNumberDisplayTests : TestContext
{
    [Theory]
    [InlineData(0, "0")]
    [InlineData(1d / 3, "0.333333333")]
    [InlineData(-1d / 3, "-0.333333333")]
    [InlineData(2000d / 3, "666.6666667")]
    [InlineData(0.1 + 0.2, "0.3")]
    [InlineData(1234567.891234, "1234567.891")]
    [InlineData(1234567890.12, "1234567890")]
    [InlineData(9999999999.95, "10000000000")]
    [InlineData(12345678901.5, "12345678902")]
    [InlineData(99999999999.4, "99999999999")]
    [InlineData(99999999999.9, "1E+11")]
    [InlineData(-123456789012, "-1.23457E+11")]
    [InlineData(1234567890123, "1.23457E+12")]
    [InlineData(1.5E+100, "1.5E+100")]
    [InlineData(1.234567E-100, "1.2346E-100")]
    [InlineData(0.000123456789, "0.000123457")]
    [InlineData(0.0000999999999, "1E-04")]
    [InlineData(0.000012345, "0.000012345")]
    [InlineData(0.0000123456, "1.23456E-05")]
    [InlineData(1E-9, "0.000000001")]
    [InlineData(1E-7 / 100, "0.000000001")]
    [InlineData(1E-10, "1E-10")]
    public void Cell_DisplaysGeneralNumbersAsExcel(double value, string expected)
    {
        var workbook = new Workbook { Culture = CultureInfo.InvariantCulture };
        var sheet = workbook.AddSheet("Sheet1", 1, 1);
        sheet.Cells[0, 0].Value = value;

        var view = RenderComponent<CellView>(p => p.Add(c => c.Worksheet, sheet).Add(c => c.Row, 0).Add(c => c.Column, 0));

        Assert.Equal(expected, sheet.Cells[0, 0].GetDisplayText());
        Assert.Equal(expected, view.Find(".rz-spreadsheet-cell").TextContent.Trim());
        Assert.Equal(value.ToString(CultureInfo.InvariantCulture), sheet.Cells[0, 0].GetValueAsString());
    }

    [Fact]
    public void GetDisplayText_UsesTheDecimalSeparatorOfTheCulture()
    {
        var workbook = new Workbook { Culture = CultureInfo.GetCultureInfo("de-DE") };
        var cells = workbook.AddSheet("Sheet1", 1, 2).Cells;
        cells[0, 0].Value = 1d / 3;
        cells[0, 1].Value = 1234567890123d;

        Assert.Equal("0,333333333", cells[0, 0].GetDisplayText());
        Assert.Equal("1,23457E+12", cells[0, 1].GetDisplayText());
    }
}
