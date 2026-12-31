using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

#nullable enable

// Round-trip column sizing through XlsxWriter + XlsxReader: the default column width via
// sheetFormatPr and the per-font maximum digit width used by the width unit conversion.
public class ColumnWidthXlsxRoundTripTests
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private static Workbook Build()
    {
        var wb = new Workbook();
        wb.AddSheet("Sheet1", 10, 10);
        return wb;
    }

    private static MemoryStream Save(Workbook wb)
    {
        var ms = new MemoryStream();
        wb.SaveToStream(ms);
        ms.Position = 0;
        return ms;
    }

    private static XDocument ReadEntry(MemoryStream ms, string path)
    {
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: true);
        using var stream = zip.GetEntry(path)!.Open();
        var doc = XDocument.Load(stream);
        ms.Position = 0;
        return doc;
    }

    private static MemoryStream PatchEntry(MemoryStream ms, string path, Action<XDocument> patch)
    {
        var doc = ReadEntry(ms, path);
        patch(doc);

        using (var zip = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true))
        {
            zip.GetEntry(path)!.Delete();
            using var output = zip.CreateEntry(path).Open();
            doc.Save(output);
        }

        ms.Position = 0;
        return ms;
    }

    private static MemoryStream PatchNormalFont(MemoryStream ms, string element, string value) =>
        PatchEntry(ms, "xl/styles.xml", doc => doc.Descendants(Ns + "font").First().Element(Ns + element)!.SetAttributeValue("val", value));

    [Fact]
    public void Write_EmitsDefaultColWidth()
    {
        using var ms = Save(Build());

        var sheetFormatPr = ReadEntry(ms, "xl/worksheets/sheet1.xml").Descendants(Ns + "sheetFormatPr").Single();
        var value = double.Parse(sheetFormatPr.Attribute("defaultColWidth")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(100.0 / 7.5, value, 6);
    }

    [Fact]
    public void RoundTrip_PreservesDefaultColumnWidth()
    {
        using var ms = Save(Build());

        var loaded = Workbook.LoadFromStream(ms).Sheets[0];
        Assert.True(Math.Abs(loaded.Columns.Size - 100) < 1, $"default width {loaded.Columns.Size}");
        Assert.True(Math.Abs(loaded.Columns[5] - 100) < 1);
    }

    [Fact]
    public void RoundTrip_PreservesExplicitWidth()
    {
        var wb = Build();
        wb.Sheets[0].Columns[1] = 240;

        using var ms = Save(wb);

        var loaded = Workbook.LoadFromStream(ms).Sheets[0];
        Assert.True(Math.Abs(loaded.Columns[1] - 240) < 1, $"width {loaded.Columns[1]}");
    }

    [Theory]
    [InlineData(64)]
    [InlineData(100)]
    [InlineData(121)]
    public void RoundTrip_WidthsDoNotGrow(double width)
    {
        var wb = Build();
        wb.Sheets[0].Columns.Size = width;
        wb.Sheets[0].Columns[1] = width + 7;

        for (var i = 0; i < 3; i++)
        {
            using var ms = Save(wb);
            wb = Workbook.LoadFromStream(ms);
        }

        Assert.Equal(width, wb.Sheets[0].Columns.Size);
        Assert.Equal(width + 7, wb.Sheets[0].Columns[1]);
    }

    [Theory]
    [InlineData(true, 100)]
    [InlineData(false, 50)]
    public void RoundTrip_WidthEqualToTheDefault_IsKeptWhenItIsCustom(bool isCustom, double expected)
    {
        var wb = Build();
        wb.Sheets[0].Columns[1] = 100;
        using var ms = Save(wb);

        if (!isCustom)
        {
            PatchEntry(ms, "xl/worksheets/sheet1.xml", doc => doc.Descendants(Ns + "col").Single().Attribute("customWidth")!.Remove());
        }

        var loaded = Workbook.LoadFromStream(ms).Sheets[0];
        loaded.Columns.Size = 50;

        Assert.Equal(expected, loaded.Columns[1]);
        Assert.Equal(50, loaded.Columns[2]);
    }

    [Theory]
    [InlineData(null, "8")]
    [InlineData("10", "10")]
    public void RoundTrip_MissingDefaultWidth_IsWrittenOnlyWhenItIsChanged(string? baseColWidth, string expected)
    {
        using var ms = PatchEntry(Save(Build()), "xl/worksheets/sheet1.xml", doc =>
        {
            var format = doc.Descendants(Ns + "sheetFormatPr").Single();
            format.SetAttributeValue("defaultColWidth", null);
            format.SetAttributeValue("baseColWidth", baseColWidth);
        });
        var loaded = Workbook.LoadFromStream(ms);

        (string?, string?) Widths()
        {
            using var saved = Save(loaded);
            var format = ReadEntry(saved, "xl/worksheets/sheet1.xml").Descendants(Ns + "sheetFormatPr").Single();
            return (format.Attribute("baseColWidth")?.Value, format.Attribute("defaultColWidth")?.Value);
        }

        Assert.Equal((expected, null), Widths());

        loaded.Sheets[0].Columns.Size = 75;
        Assert.Equal((null, "10"), Widths());
    }

    [Fact]
    public void Read_CalibriNormalFont_UsesCalibriDigitWidth()
    {
        var wb = Build();
        wb.Sheets[0].Columns[1] = 240;

        using var ms = PatchNormalFont(Save(wb), "name", "Calibri");

        // The stored width is 240 / 7.5 = 32 characters; with Calibri's 7px digit that is 224px.
        var loaded = Workbook.LoadFromStream(ms).Sheets[0];
        Assert.True(Math.Abs(loaded.Columns[1] - 224) < 1, $"width {loaded.Columns[1]}");
        Assert.True(Math.Abs(loaded.Columns.Size - 100.0 / 7.5 * 7) < 1, $"default {loaded.Columns.Size}");
    }

    [Fact]
    public void Read_NormalFontSize_ScalesDigitWidth()
    {
        var wb = Build();
        wb.Sheets[0].Columns[1] = 240;

        using var ms = PatchNormalFont(Save(wb), "sz", "22");

        // Doubled font size doubles the digit width: 32 characters read back as 480px.
        var loaded = Workbook.LoadFromStream(ms).Sheets[0];
        Assert.True(Math.Abs(loaded.Columns[1] - 480) < 2, $"width {loaded.Columns[1]}");
    }

    [Fact]
    public void HiddenColumns_StayHidden_AndKeepTheirWidth()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 5, 5);
        sheet.Columns[1] = 180;
        sheet.Columns[2] = 0;
        sheet.Columns.Hide(1);
        sheet.Columns.Hide(3);
        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var columns = Workbook.LoadFromStream(stream).Sheets[0].Columns;

        Assert.Equal([1, 3], Enumerable.Range(0, 5).Where(columns.IsHidden));
        Assert.Equal((180d, 0d, columns.Size), (columns[1], columns[2], columns[3]));
    }
}
