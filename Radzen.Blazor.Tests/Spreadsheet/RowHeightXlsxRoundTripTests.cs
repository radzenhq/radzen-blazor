using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

#nullable enable

public class RowHeightXlsxRoundTripTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private static MemoryStream Save(Workbook workbook)
    {
        var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        return stream;
    }

    private static Workbook SaveAndLoad(Workbook workbook)
    {
        using var stream = Save(workbook);

        return Workbook.LoadFromStream(stream);
    }

    [Theory]
    [InlineData(32, "24")]
    [InlineData(45, "33.75")]
    public void Row_height_is_written_in_points(double pixels, string points)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 2, 1);
        sheet.Cells[0, 0].Value = "x";
        sheet.Rows[0] = pixels;

        using var stream = Save(workbook);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var part = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var row = XDocument.Load(part).Descendants(Main + "row").Single();

        Assert.Equal(points, (string?)row.Attribute("ht"));
    }

    [Fact]
    public void Row_heights_do_not_grow_each_time_a_file_is_loaded_and_saved()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 2, 1);
        sheet.Cells[0, 0].Value = "custom";
        sheet.Cells[1, 0].Value = "default";
        sheet.Rows[0] = 45;

        var first = SaveAndLoad(workbook);
        var third = SaveAndLoad(SaveAndLoad(first));

        Assert.Equal(45, first.Sheets[0].Rows[0]);
        Assert.Equal(45, third.Sheets[0].Rows[0]);
        Assert.Equal(first.Sheets[0].Rows[1], third.Sheets[0].Rows[1]);
    }

    [Fact]
    public void Default_row_height_is_written_in_points()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 2, 1);
        sheet.Cells[0, 0].Value = "x";

        using var stream = Save(workbook);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var part = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var document = XDocument.Load(part);
        var format = document.Descendants(Main + "sheetFormatPr").Single();
        var row = document.Descendants(Main + "row").Single();

        Assert.Equal("16.5", (string?)format.Attribute("defaultRowHeight"));
        Assert.Equal("1", (string?)format.Attribute("customHeight"));
        Assert.Null(row.Attribute("ht"));
    }

    [Fact]
    public void Default_row_height_survives_load_and_save()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 2, 1);
        sheet.Cells[0, 0].Value = "x";

        var loaded = SaveAndLoad(SaveAndLoad(workbook)).Sheets[0];

        Assert.Equal(22, loaded.Rows[0]);
        Assert.Equal(22, loaded.Rows[1]);
    }
}
