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

    [Fact]
    public void Changed_default_row_height_is_written_for_the_sheet_and_for_rows_with_data()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 5, 1);
        sheet.Rows.Size = 64;
        sheet.Rows[1] = 30;
        sheet.Cells[0, 0].Value = "x";
        sheet.Cells[1, 0].Value = "y";

        var document = ReadSheet(workbook);

        Assert.Equal("48", (string?)document.Descendants(Main + "sheetFormatPr").Single().Attribute("defaultRowHeight"));
        Assert.Equal([("48", "1"), ("22.5", "1")], RowHeights(document));
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("14.25", null, null)]
    [InlineData("14.25", "1", "14.25")]
    [InlineData("30", null, "30")]
    [InlineData("30", "1", "30")]
    public void Loaded_row_heights_stay_automatic_or_custom(string? height, string? customHeight, string? expected)
    {
        var workbook = new Workbook();
        workbook.AddSheet("Sheet1", 2, 1).Cells[0, 0].Value = "x";

        using var stream = SaveWithDefaultSizes(workbook, "14.25", height, customHeight);
        var loaded = Workbook.LoadFromStream(stream);
        var document = ReadSheet(loaded);

        Assert.Equal(19, loaded.Sheets[0].Rows[1]);
        Assert.Equal("14.25", (string?)document.Descendants(Main + "sheetFormatPr").Single().Attribute("defaultRowHeight"));
        Assert.Equal([(expected, customHeight)], RowHeights(document));
    }

    [Fact]
    public void Automatic_row_height_becomes_custom_when_it_is_changed_and_automatic_again_after_undo()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Sheet1", 2, 1).Cells[0, 0].Value = "x";
        using var stream = SaveWithDefaultSizes(workbook, "14.25", "30");
        var loaded = Workbook.LoadFromStream(stream);
        var sheet = loaded.Sheets[0];
        sheet.InsertRow(0, 1);
        var resize = new ResizeRowCommand(sheet, 1, 40, 60);

        resize.Execute();
        Assert.Equal([("45", "1")], RowHeights(ReadSheet(loaded)));

        resize.Unexecute();
        Assert.Equal([("30", null)], RowHeights(ReadSheet(loaded)));
    }

    [Fact]
    public void Changed_default_row_height_applies_to_blank_rows_after_load()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 5, 1);
        sheet.Rows.Size = 64;
        sheet.Rows[1] = 30;
        sheet.Cells[0, 0].Value = "x";
        sheet.Cells[4, 0].Value = "y";

        var loaded = SaveAndLoad(SaveAndLoad(workbook)).Sheets[0];

        Assert.Equal(64, loaded.Rows.Size);
        Assert.Equal(64, loaded.Rows[0]);
        Assert.Equal(30, loaded.Rows[1]);
        Assert.Equal(64, loaded.Rows[2]);
        Assert.Equal(64, loaded.Rows[4]);
        Assert.Equal([("48", "1"), ("22.5", "1"), ("48", "1")], RowHeights(ReadSheet(loaded.Workbook)));
    }

    [Fact]
    public void Default_row_height_of_a_loaded_sheet_can_be_changed()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Sheet1", 2, 1).Cells[0, 0].Value = "x";

        var loaded = SaveAndLoad(workbook).Sheets[0];
        loaded.Rows.Size = 64;

        Assert.Equal(64, loaded.Rows[0]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("NaN")]
    [InlineData("1.7E308")]
    public void Unusable_default_sizes_in_a_file_are_ignored(string size)
    {
        var workbook = new Workbook();
        workbook.AddSheet("Sheet1", 2, 1).Cells[0, 0].Value = "x";

        using var stream = SaveWithDefaultSizes(workbook, size);
        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.Equal(20, loaded.Rows.Size);
        Assert.Equal(100, loaded.Columns.Size);
    }

    private static MemoryStream SaveWithDefaultSizes(Workbook workbook, string size, string? rowHeight = null, string? customRowHeight = null)
    {
        var stream = Save(workbook);

        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var document = ReadSheet(zip);
            var format = document.Descendants(Main + "sheetFormatPr").Single();
            format.SetAttributeValue("defaultRowHeight", size);
            format.SetAttributeValue("defaultColWidth", size);
            var row = document.Descendants(Main + "row").Single();
            row.SetAttributeValue("ht", rowHeight);
            row.SetAttributeValue("customHeight", customRowHeight);
            zip.GetEntry("xl/worksheets/sheet1.xml")!.Delete();

            using var replacement = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            document.Save(replacement);
        }

        stream.Position = 0;
        return stream;
    }

    private static XDocument ReadSheet(Workbook workbook)
    {
        using var zip = new ZipArchive(Save(workbook), ZipArchiveMode.Read);
        return ReadSheet(zip);
    }

    private static XDocument ReadSheet(ZipArchive zip)
    {
        using var part = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        return XDocument.Load(part);
    }

    private static (string?, string?)[] RowHeights(XDocument document) =>
        [.. document.Descendants(Main + "row").Select(row => ((string?)row.Attribute("ht"), (string?)row.Attribute("customHeight")))];
}
