using System.IO;
using System.IO.Compression;
using System.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

#nullable enable

// Round-trip a workbook with Table metadata through XlsxWriter + XlsxReader.
// Each test saves to a MemoryStream, reloads, and asserts the Table comes back intact.
public class TableXlsxRoundTripTests
{
    private static (Workbook wb, Worksheet ws) Build(string tableName = "Sales", bool hasHeaders = true,
                                                     int rows = 6, int cols = 5)
    {
        var wb = new Workbook();
        // Allocate a few extra rows so toggling ShowTotals on later (which expands
        // the table range) doesn't run off the bottom of the worksheet.
        var ws = wb.AddSheet("Sheet1", rows + 5, cols);
        if (hasHeaders)
        {
            ws.Cells[0, 0].SetValue("Region");
            ws.Cells[0, 1].SetValue("Product");
            ws.Cells[0, 2].SetValue("Q1");
            ws.Cells[0, 3].SetValue("Q2");
            ws.Cells[0, 4].SetValue("Total");
        }
        for (var r = (hasHeaders ? 1 : 0); r < rows - 1; r++)
        {
            ws.Cells[r, 0].SetValue($"R{r}");
            ws.Cells[r, 1].SetValue($"P{r}");
            ws.Cells[r, 2].Value = (double)(r * 100);
            ws.Cells[r, 3].Value = (double)(r * 200);
        }
        ws.AddTable(tableName, new RangeRef(new CellRef(0, 0), new CellRef(rows - 1, cols - 1)), hasHeaders);
        return (wb, ws);
    }

    private static Workbook Roundtrip(Workbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveToStream(ms);
        ms.Position = 0;
        return Workbook.LoadFromStream(ms);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveTableExistenceAndRange()
    {
        var (wb, _) = Build();
        var loaded = Roundtrip(wb).Sheets[0];
        Assert.Single(loaded.Tables);
        var t = loaded.Tables[0];
        Assert.Equal(new RangeRef(new CellRef(0, 0), new CellRef(5, 4)), t.Range);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveNameAndDisplayName()
    {
        var (wb, ws) = Build("Sales");
        ws.Tables[0].DisplayName = "Sales (Q1-Q2)";
        var t = Roundtrip(wb).Sheets[0].Tables[0];
        Assert.Equal("Sales", t.Name);
        Assert.Equal("Sales (Q1-Q2)", t.DisplayName);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveHeaderRowToggle()
    {
        var (wb, _) = Build("T", hasHeaders: false);
        var t = Roundtrip(wb).Sheets[0].Tables[0];
        Assert.False(t.ShowHeaderRow);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveTotalsRowToggleAndCalculation()
    {
        var (wb, ws) = Build("Sales");
        var t = ws.Tables[0];
        t.ShowTotals = true;
        t.Columns[2].TotalsCalculation = TotalsCalculation.Sum;
        t.Columns[3].TotalsCalculation = TotalsCalculation.Average;

        var loaded = Roundtrip(wb).Sheets[0].Tables[0];
        Assert.True(loaded.ShowTotals);
        Assert.Equal(TotalsCalculation.Sum, loaded.Columns[2].TotalsCalculation);
        Assert.Equal(TotalsCalculation.Average, loaded.Columns[3].TotalsCalculation);
    }

    [Fact]
    public void Save_ShouldNameCountTotalsAsExcelDoes()
    {
        var (wb, ws) = Build("Sales");
        var t = ws.Tables[0];
        t.ShowTotals = true;
        t.Columns[0].TotalsCalculation = TotalsCalculation.Count;
        t.Columns[1].TotalsCalculation = TotalsCalculation.CountNumbers;

        using var ms = new MemoryStream();
        wb.SaveToStream(ms);
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: true))
        using (var reader = new StreamReader(zip.GetEntry("xl/tables/table1.xml")!.Open()))
        {
            var xml = reader.ReadToEnd();
            Assert.Contains("name=\"Region\" totalsRowFunction=\"count\"", xml);
            Assert.Contains("name=\"Product\" totalsRowFunction=\"countNums\"", xml);
        }

        ms.Position = 0;
        var sheet = Workbook.LoadFromStream(ms).Sheets[0];
        var row = sheet.Tables[0].Range.End.Row;
        Assert.Equal(4d, sheet.Cells[row, 0].Value);
        Assert.Equal(0d, sheet.Cells[row, 1].Value);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveStyleAndStripingToggles()
    {
        var (wb, ws) = Build("T");
        var t = ws.Tables[0];
        t.TableStyle = "TableStyleLight15";
        t.ShowBandedRows = false;
        t.ShowBandedColumns = true;
        t.HighlightFirstColumn = true;
        t.HighlightLastColumn = true;

        var loaded = Roundtrip(wb).Sheets[0].Tables[0];
        Assert.Equal("TableStyleLight15", loaded.TableStyle);
        Assert.False(loaded.ShowBandedRows);
        Assert.True(loaded.ShowBandedColumns);
        Assert.True(loaded.HighlightFirstColumn);
        Assert.True(loaded.HighlightLastColumn);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveColumnNames_IncludingRenames()
    {
        var (wb, ws) = Build("T");
        var t = ws.Tables[0];
        t.Columns[2].Name = "First Quarter";

        var loaded = Roundtrip(wb).Sheets[0].Tables[0];
        // header cell still says "Q1" but the column is renamed via XLSX metadata
        Assert.Equal("First Quarter", loaded.Columns[2].Name);
        Assert.Equal("Region", loaded.Columns[0].Name);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveFilterButtonToggle()
    {
        var (wb, ws) = Build("T");
        ws.Tables[0].ShowFilterButton = false;
        var t = Roundtrip(wb).Sheets[0].Tables[0];
        Assert.False(t.ShowFilterButton);
    }

    [Fact]
    public void Package_ShouldContainTablePart_InContentTypesAndArchive()
    {
        var (wb, _) = Build();
        using var ms = new MemoryStream();
        wb.SaveToStream(ms);
        ms.Position = 0;

        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Contains(zip.Entries, e => e.FullName == "xl/tables/table1.xml");

        // Confirm Content_Types Override is present
        var ct = zip.GetEntry("[Content_Types].xml")!;
        using var s = ct.Open();
        var ctText = new StreamReader(s).ReadToEnd();
        Assert.Contains("/xl/tables/table1.xml", ctText, System.StringComparison.Ordinal);
        Assert.Contains("application/vnd.openxmlformats-officedocument.spreadsheetml.table+xml",
            ctText, System.StringComparison.Ordinal);
    }

    [Fact]
    public void RoundTrip_ShouldPreserveMultipleTables()
    {
        var wb = new Workbook();
        var ws = wb.AddSheet("Sheet1", 20, 10);
        ws.AddTable("Sales", new RangeRef(new CellRef(0, 0), new CellRef(5, 4)));
        ws.AddTable("Inventory", new RangeRef(new CellRef(0, 5), new CellRef(5, 9)));

        var loaded = Roundtrip(wb).Sheets[0];
        Assert.Equal(2, loaded.Tables.Count);
        Assert.Contains(loaded.Tables, t => t.Name == "Sales");
        Assert.Contains(loaded.Tables, t => t.Name == "Inventory");
    }

    public static TheoryData<object?, object?, string, string> Headers => new()
    {
        { 2024d, 2024d, "2024", "20242" },
        { null, "Qty", "Column1", "Qty" },
        { "Qty", "qty", "Qty", "qty2" },
        { true, "Qty", "True", "Qty" },
    };

    [Theory]
    [MemberData(nameof(Headers))]
    public void Save_WritesHeadersAsUniqueText_WithoutChangingTheWorkbook(object? first, object? second, string expectedFirst, string expectedSecond)
    {
        var wb = new Workbook();
        var ws = wb.AddSheet("Sheet1", 5, 2);
        ws.Cells["A1"].Value = first;
        ws.Cells["B1"].Value = second;
        ws.Cells["A2"].Value = 7;
        ws.AddTable("Deals", RangeRef.Parse("A1:B3"), totalsRowShown: true).Columns[0].TotalsCalculation = TotalsCalculation.Sum;

        var loaded = Roundtrip(wb).Sheets[0];

        Assert.Equal((expectedFirst, expectedSecond), (loaded.Cells["A1"].Value, loaded.Cells["B1"].Value));
        Assert.Equal([expectedFirst, expectedSecond], loaded.Tables[0].Columns.Select(column => column.Name));
        Assert.Equal(($"=SUBTOTAL(109,Deals[{expectedFirst}])", 7d), (loaded.Cells["A3"].Formula, loaded.Cells["A3"].Value));
        Assert.Equal((first, second), (ws.Cells["A1"].Value, ws.Cells["B1"].Value));
    }

    [Theory]
    [InlineData(false, "A1:B2")]
    [InlineData(true, "A1:B3")]
    public void Save_AddsAnEmptyRow_ToATableWithoutDataRows(bool totals, string expected)
    {
        var wb = new Workbook();
        var ws = wb.AddSheet("Sheet1", 5, 2);
        ws.Cells["A1"].Value = "Amount";
        ws.Cells["B1"].Value = "Qty";
        var range = RangeRef.Parse(totals ? "A1:B2" : "A1:B1");
        ws.AddTable("Deals", range, totalsRowShown: totals);
        ws.Cells[range.End.Row + 1, 0].Value = "below";
        ws.Rows.Hide(4);

        var loaded = Roundtrip(wb).Sheets[0];

        Assert.Equal(RangeRef.Parse(expected), loaded.Tables[0].Range);
        Assert.Equal("below", loaded.Cells[range.End.Row + 2, 0].Value);
        Assert.True(loaded.Rows.IsHidden(5));
        Assert.Equal((range, 5), (ws.Tables[0].Range, ws.RowCount));
    }

    [Fact]
    public void Save_WritesTheCurrentTextOfAHeaderFormula()
    {
        var wb = new Workbook();
        var ws = wb.AddSheet("Sheet1", 5, 5);
        ws.Cells["A1"].Formula = "=\"Q\"&D1";
        ws.Cells["A2"].Value = 7;
        ws.Cells["D1"].Value = 1;
        ws.AddTable("Deals", RangeRef.Parse("A1:A3"), totalsRowShown: true).Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        ws.Cells["D1"].Value = 2;

        var loaded = Roundtrip(wb).Sheets[0];

        Assert.Equal(("Q2", "Q2"), (loaded.Cells["A1"].Value, loaded.Tables[0].Columns[0].Name));
        Assert.Equal(("=SUBTOTAL(109,Deals[Q2])", 7d), (loaded.Cells["A3"].Formula, loaded.Cells["A3"].Value));
        Assert.Equal(("=\"Q\"&D1", 7d), (ws.Cells["A1"].Formula, ws.Cells["A3"].Value));
    }

    private sealed class TwiceFunction : FormulaFunction
    {
        public override string Name => "TWICE";

        public override FunctionParameter[] Parameters => [new("number", ParameterType.Single, isRequired: true)];

        public override CellData Evaluate(FunctionArguments arguments) => CellData.FromNumber(42);
    }

    [Theory]
    [InlineData("A1:A3", 2024d)]
    [InlineData("A1:A2", "Amount")]
    public void Save_KeepsTheResultsOfCustomFunctions(string range, object header)
    {
        var wb = new Workbook();
        var ws = wb.AddSheet("Sheet1", 5, 5);
        ws.FunctionRegistry.Add<TwiceFunction>();
        ws.Cells["A1"].Value = header;
        ws.Cells["D5"].Formula = "=TWICE(1)";
        ws.AddTable("Deals", RangeRef.Parse(range), totalsRowShown: true);
        using var ms = new MemoryStream();

        wb.SaveToStream(ms);

        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        Assert.Contains("<f>TWICE(1)</f><v>42</v>", reader.ReadToEnd(), System.StringComparison.Ordinal);
    }

    [Fact]
    public void Save_OfTablesWithOnlyAHeader_KeepsNeighboursInPlace()
    {
        var wb = new Workbook();
        var ws = wb.AddSheet("Sheet1", 6, 6);
        ws.Cells["A1"].Value = "First";
        ws.Cells["C1"].Value = "Second";
        ws.Cells["E1"].Value = "Third";
        ws.Cells["E2"].Value = 1;
        ws.AddTable("First", RangeRef.Parse("A1:A1"));
        ws.AddTable("Second", RangeRef.Parse("C1:C1"));
        ws.AddTable("Third", RangeRef.Parse("E1:E3"));

        var loaded = Roundtrip(wb).Sheets[0];

        Assert.Equal(["A1:A2", "C1:C2", "E1:E3"], loaded.Tables.Select(table => table.Range.ToString()));
        Assert.Equal(1d, loaded.Cells["E2"].Value);
    }
}
