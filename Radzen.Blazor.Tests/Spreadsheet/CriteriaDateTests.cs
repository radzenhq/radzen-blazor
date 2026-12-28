using System;
using System.Globalization;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class CriteriaDateTests
{
    private readonly Worksheet sheet = new(10, 10);

    public CriteriaDateTests()
    {
        sheet.Cells["A2"].Value = new DateTime(2026, 11, 20);
        sheet.Cells["A3"].Value = new DateTime(2026, 12, 5);
        sheet.Cells["A4"].Value = new DateTime(2026, 12, 18);
        sheet.Cells["B2"].Value = 300;
        sheet.Cells["B3"].Value = 500;
        sheet.Cells["B4"].Value = 700;
    }

    private object Evaluate(string formula)
    {
        sheet.Cells["D1"].Formula = formula;

        return sheet.Cells["D1"].Value;
    }

    [Theory]
    [InlineData("=SUMIFS(B2:B4,A2:A4,\">=12/1/2026\",A2:A4,\"<12/18/2026\")", 500d)]
    [InlineData("=AVERAGEIF(A2:A4,\">=12/1/2026\",B2:B4)", 600d)]
    [InlineData("=COUNTIF(A2:A4,\"<>12/5/2026\")", 2d)]
    public void WrittenDateMatchesDates(string formula, double expected)
    {
        Assert.Equal(expected, Evaluate(formula));
    }

    [Fact]
    public void WrittenDateMatchesSerialNumber()
    {
        sheet.Cells["A3"].Value = 46361d;

        Assert.Equal(1d, Evaluate("=COUNTIF(A2:A4,\"12/5/2026\")"));
    }

    [Fact]
    public void TimeOfDayCounts()
    {
        sheet.Cells["A3"].Value = new DateTime(2026, 12, 5, 10, 30, 0);

        Assert.Equal(2d, Evaluate("=COUNTIF(A2:A4,\"<12/5/2026 10:31\")"));
    }

    [Fact]
    public void TextThatLooksLikeDateStaysText()
    {
        sheet.Cells["A2"].SetValue("'12-1");

        Assert.Equal(1d, Evaluate("=COUNTIF(A2:A4,\"12-1\")"));
    }

    [Theory]
    [InlineData(">=1.12.2026")]
    [InlineData("<10:30")]
    [InlineData(">10:30")]
    public void OtherTextMatchesNoDate(string criteria)
    {
        Assert.Equal(0d, Evaluate($"=COUNTIF(A2:A4,\"{criteria}\")"));
    }

    [Fact]
    public void WrittenDateIsMonthFirstInEveryCulture()
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            Assert.Equal(2d, Evaluate("=COUNTIF(A2:A4,\">=12/5/2026\")"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
