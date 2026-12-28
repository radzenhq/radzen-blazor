using System;
using System.Globalization;
using System.IO;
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
    [InlineData("=SUMIF(A2:A4,\">=12/1/2026\",B2:B4)", 1200d)]
    [InlineData("=SUMIFS(B2:B4,A2:A4,\">=12/1/2026\")", 1200d)]
    [InlineData("=SUMIFS(B2:B4,A2:A4,\">=12/1/2026\",A2:A4,\"<12/18/2026\")", 500d)]
    [InlineData("=COUNTIF(A2:A4,\">=12/1/2026\")", 2d)]
    [InlineData("=COUNTIFS(A2:A4,\">=12/1/2026\",B2:B4,\">500\")", 1d)]
    [InlineData("=AVERAGEIF(A2:A4,\">=12/1/2026\",B2:B4)", 600d)]
    [InlineData("=AVERAGEIFS(B2:B4,A2:A4,\">=12/1/2026\")", 600d)]
    [InlineData("=MAXIFS(B2:B4,A2:A4,\"<12/18/2026\")", 500d)]
    [InlineData("=MINIFS(B2:B4,A2:A4,\">11/20/2026\")", 500d)]
    public void FunctionsReadWrittenDate(string formula, double expected)
    {
        Assert.Equal(expected, Evaluate(formula));
    }

    [Theory]
    [InlineData("12/5/2026", 1d)]
    [InlineData("=12/5/2026", 1d)]
    [InlineData("<>12/5/2026", 2d)]
    [InlineData(">12/5/2026", 1d)]
    [InlineData(">=12/5/2026", 2d)]
    [InlineData("<12/5/2026", 1d)]
    [InlineData("<=12/5/2026", 2d)]
    [InlineData(">= 12/1/2026", 2d)]
    [InlineData(">=2026-12-01", 2d)]
    [InlineData(">=Dec 1, 2026", 2d)]
    [InlineData(">=46357", 2d)]
    public void DatesAndSerialNumbersMatchWrittenDate(string criteria, double expected)
    {
        Assert.Equal(expected, Evaluate($"=COUNTIF(A2:A4,\"{criteria}\")"));

        sheet.Cells["A2"].Value = 46346d;
        sheet.Cells["A3"].Value = 46361d;
        sheet.Cells["A4"].Value = 46374d;

        Assert.Equal(expected, Evaluate($"=COUNTIF(A2:A4,\"{criteria}\")"));
    }

    [Theory]
    [InlineData("=COUNTIFS(A2:A7,\"<5\",B2:B7,\"<5/3/2011\")")]
    [InlineData("=COUNTIFS(A2:A7,\"<\"&A6,B2:B7,\"<\"&B4)")]
    public void CountIfsDocumentationExample(string formula)
    {
        for (var i = 1; i <= 6; i++)
        {
            sheet.Cells[i, 0].Value = i;
            sheet.Cells[i, 1].Value = new DateTime(2011, 5, i);
        }

        Assert.Equal(2d, Evaluate(formula));
    }

    [Theory]
    [InlineData("12/5/2026", 0d)]
    [InlineData("<>12/5/2026", 3d)]
    [InlineData(">12/5/2026", 2d)]
    [InlineData("<=12/5/2026", 1d)]
    [InlineData("12/5/2026 10:30", 1d)]
    [InlineData("<12/5/2026 10:31", 2d)]
    [InlineData("<12/6/2026", 2d)]
    public void TimeOfDayCounts(string criteria, double expected)
    {
        sheet.Cells["A3"].Value = new DateTime(2026, 12, 5, 10, 30, 0);

        Assert.Equal(expected, Evaluate($"=COUNTIF(A2:A4,\"{criteria}\")"));
    }

    [Theory]
    [InlineData("12-1", 1d)]
    [InlineData("=12-1", 1d)]
    [InlineData("<>12-1", 2d)]
    [InlineData("12/5/2026", 1d)]
    [InlineData("12*", 2d)]
    [InlineData("1?-1", 1d)]
    [InlineData(">=12/1/2026", 0d)]
    [InlineData("<12/31/2026", 0d)]
    public void TextThatLooksLikeDateStaysText(string criteria, double expected)
    {
        sheet.Cells["A2"].SetValue("'12-1");
        sheet.Cells["A3"].SetValue("'12/5/2026");
        sheet.Cells["A4"].SetValue("'AB-1");

        Assert.Equal(expected, Evaluate($"=COUNTIF(A2:A4,\"{criteria}\")"));
    }

    [Theory]
    [InlineData("<12/31/2026", 3d)]
    [InlineData("<>12/5/2026", 3d)]
    [InlineData("", 1d)]
    [InlineData("<>", 3d)]
    public void BlankCellIsNotDate(string criteria, double expected)
    {
        Assert.Equal(expected, Evaluate($"=COUNTIF(A2:A5,\"{criteria}\")"));
    }

    [Theory]
    [InlineData("<10:30", 0d)]
    [InlineData(">10:30", 0d)]
    [InlineData("<>10:30", 3d)]
    [InlineData(">1/1/1850", 0d)]
    [InlineData(">m", 0d)]
    [InlineData("<13/45/2026", 0d)]
    public void TextThatIsNotDateMatchesNoDate(string criteria, double expected)
    {
        Assert.Equal(expected, Evaluate($"=COUNTIF(A2:A4,\"{criteria}\")"));
    }

    [Fact]
    public void WrittenDateIsReadTheSameInEveryCulture()
    {
        var workbook = new Workbook { Culture = CultureInfo.InvariantCulture };
        var source = workbook.AddSheet("Sheet1", 5, 5);
        source.Cells["A1"].Value = new DateTime(2026, 5, 20);
        source.Cells["A2"].Value = new DateTime(2026, 12, 20);
        source.Cells["B1"].Formula = "=COUNTIF(A1:A2,\">=5/12/2026\")";

        Assert.Equal(2d, source.Cells["B1"].Value);

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            var loaded = Workbook.LoadFromStream(stream).Sheets[0];
            loaded.Cells["B2"].Formula = "=COUNTIF(A1:A2,\">=5/12/2026\")";

            Assert.Equal(2d, loaded.Cells["B1"].Value);
            Assert.Equal(2d, loaded.Cells["B2"].Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
