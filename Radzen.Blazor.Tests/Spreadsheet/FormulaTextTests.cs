using System.IO;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

#nullable enable

public class FormulaTextTests
{
    [Theory]
    [InlineData("\"say \"\"hi\"\"\"", "say \"hi\"")]
    [InlineData("\"\"\"\"", "\"")]
    [InlineData("\"\"", "")]
    [InlineData("\"C:\\temp\"", "C:\\temp")]
    [InlineData("\"C:\\x\"", "C:\\x")]
    [InlineData("\"C:\\\"", "C:\\")]
    [InlineData("\"a\\\\b\"", "a\\\\b")]
    public void TextIsReadAsInExcel_AndSurvivesARowInsertAndARoundTrip(string text, string expected)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 5, 5);
        sheet.Cells["B1"].Formula = $"={text}&A1";

        Assert.Equal(expected, sheet.Cells["B1"].Value);

        sheet.InsertRow(0);

        var shifted = $"={text}&A2";
        Assert.Equal(shifted, sheet.Cells["B2"].Formula);

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0].Cells["B2"];
        Assert.Equal(shifted, loaded.Formula);
        Assert.Equal(expected, loaded.Value);
    }

    [Theory]
    [InlineData("=\"say ", "say ")]
    [InlineData("=\"say \"", "say ")]
    [InlineData("=\"say \"\"", "say \"")]
    [InlineData("=\"C:\\", "C:\\")]
    public void TextIsOneTokenWhileTheUserTypes(string formula, string expected)
    {
        var tokens = FormulaLexer.Scan(formula, strict: false);

        Assert.Equal(3, tokens.Count);
        Assert.Equal(expected, tokens[1].Value);
        Assert.Equal(formula.Length, tokens[1].End);
    }
}
