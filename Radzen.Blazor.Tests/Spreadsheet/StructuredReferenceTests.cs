using System.Globalization;
using System.IO;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class StructuredReferenceTests
{
    private readonly Workbook workbook = new();
    private readonly Worksheet sheet;
    private readonly Worksheet other;
    private readonly Table table;

    public StructuredReferenceTests()
    {
        sheet = workbook.AddSheet("S1", 40, 10);
        other = workbook.AddSheet("S2", 40, 10);

        sheet.Cells["A1"].Value = "A";
        sheet.Cells["B1"].Value = "B";
        sheet.Cells["C1"].Value = "Total Hours";
        sheet.Cells["D1"].Value = "q'1[x]#";

        for (var row = 2; row <= 4; row++)
        {
            sheet.Cells[$"A{row}"].Value = row - 1;
            sheet.Cells[$"B{row}"].Value = (row - 1) * 10;
            sheet.Cells[$"C{row}"].Value = (row - 1) * 100;
            sheet.Cells[$"D{row}"].Value = (row - 1) * 1000;
        }

        table = sheet.AddTable("Tb", RangeRef.Parse("A1:D4"));
        table.ShowTotals = true;
        table.Columns[2].TotalsCalculation = TotalsCalculation.Sum;
    }

    private Table AddTableWithoutHeaders()
    {
        other.Cells["A1"].Value = "X";
        other.Cells["A2"].Value = 5;
        other.Cells["A3"].Value = 6;

        var hidden = other.AddTable("Tc", RangeRef.Parse("A1:A3"));
        hidden.ShowHeaderRow = false;

        return hidden;
    }

    [Theory]
    [InlineData("=SUM(Tb[A])", 6d)]
    [InlineData("=Tb[[#Totals],[Total Hours]]", 600d)]
    [InlineData("=Tb[[#Headers],[B]]", "B")]
    [InlineData("=ROWS(Tb[#All])", 5d)]
    [InlineData("=ROWS(Tb)", 3d)]
    [InlineData("=ROWS(Tb[])", 3d)]
    [InlineData("=ROWS(Tb[#Data])", 3d)]
    [InlineData("=ROWS(Tb[[#Headers],[#Data],[A]])", 4d)]
    [InlineData("=ROWS(Tb[[#Data],[#Totals],[A]])", 4d)]
    [InlineData("=COLUMNS(Tb[[A]:[B]])", 2d)]
    [InlineData("=SUM(Tb[[#All],[A]])", 6d)]
    [InlineData("=Tb[[#Totals],[A]]", "Total")]
    [InlineData("=COUNTA(Tb[#Headers])", 4d)]
    [InlineData("=SUM(tb[a])", 6d)]
    [InlineData("=SUM(Tb[q''1'[x']'#])", 6000d)]
    [InlineData("=SUBTOTAL(109,Tb[Total Hours])", 600d)]
    [InlineData("=ROWS(Tb[#Totals])", 1d)]
    [InlineData("=SUM(Tb[[A]])", 6d)]
    public void StructuredReferenceMatchesExcel(string formula, object expected)
    {
        sheet.Cells["H1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["H1"].Value);
    }

    [Theory]
    [InlineData("F2", "=Tb[[#This Row],[A]]", 1d)]
    [InlineData("F3", "=Tb[[#This Row],[Total Hours]]*2", 400d)]
    [InlineData("F1", "=Tb[[#This Row],[A]]", CellError.Value)]
    [InlineData("F5", "=Tb[[#This Row],[A]]", CellError.Value)]
    [InlineData("F8", "=Tb[[#This Row],[A]]", CellError.Value)]
    [InlineData("H24", "=ROWS(Tb[#This Row])", CellError.Value)]
    public void ThisRowMatchesExcel(string address, string formula, object expected)
    {
        sheet.Cells[address].Formula = formula;

        Assert.Equal(expected, sheet.Cells[address].Value);
    }

    [Fact]
    public void ThisRowOnAnotherSheetIsValueError()
    {
        other.Cells["A2"].Formula = "=Tb[[#This Row],[A]]";

        Assert.Equal(CellError.Value, other.Cells["A2"].Value);
    }

    [Fact]
    public void StructuredReferenceToTableOnAnotherSheet()
    {
        other.Cells["D5"].Formula = "=SUM(Tb[Total Hours])+Tb[[#Totals],[Total Hours]]";

        Assert.Equal(1200d, other.Cells["D5"].Value);
    }

    [Theory]
    [InlineData("=SUM(Tc[X])", 11d)]
    [InlineData("=Tc[[#Headers],[X]]", CellError.Ref)]
    [InlineData("=Tc[[#Totals],[X]]", CellError.Ref)]
    public void HiddenHeaderAndTotalsRowsMatchExcel(string formula, object expected)
    {
        AddTableWithoutHeaders();

        sheet.Cells["H1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["H1"].Value);
    }

    [Theory]
    [InlineData("=SUM(Nope[A])")]
    [InlineData("=SUM(Tb[Nope])")]
    public void UnknownTableOrColumnIsRefError(string formula)
    {
        sheet.Cells["H1"].Formula = formula;

        Assert.Equal(CellError.Ref, sheet.Cells["H1"].Value);
    }

    [Theory]
    [InlineData("=SUM(Tb[A)")]
    [InlineData("=SUM(Tb[[#Totals],[#Headers],[A]])")]
    [InlineData("=SUM(Tb[[A],[B]])")]
    public void MalformedStructuredReferenceIsNameError(string formula)
    {
        sheet.Cells["H1"].Formula = formula;

        Assert.Equal(CellError.Name, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void EditorLexerAcceptsUnfinishedStructuredReference()
    {
        var tokens = FormulaLexer.Scan("=SUM(Tb[[#Totals],", strict: false);

        Assert.Equal("Tb[[#Totals],", tokens[^2].Value);
    }

    [Fact]
    public void ChangingTableDataUpdatesFormula()
    {
        sheet.Cells["H1"].Formula = "=SUM(Tb[A])";
        sheet.Cells["H2"].Formula = "=Tb[[#Totals],[Total Hours]]";

        sheet.Cells["A3"].Value = 20;
        sheet.Cells["C3"].Value = 50;

        Assert.Equal(24d, sheet.Cells["H1"].Value);
        Assert.Equal(450d, sheet.Cells["H2"].Value);
    }

    [Fact]
    public void CalculatedColumnInExcelFileFormEvaluatesEveryRow()
    {
        table.Columns[1].Formula = "=Tb[[#This Row],[A]]*7";

        Assert.Equal(7d, sheet.Cells["B2"].Value);
        Assert.Equal(14d, sheet.Cells["B3"].Value);
        Assert.Equal(21d, sheet.Cells["B4"].Value);

        sheet.Cells["A3"].Value = 5;

        Assert.Equal(35d, sheet.Cells["B3"].Value);
    }

    [Fact]
    public void InsertingRowInsideTableGrowsReferences()
    {
        table.Columns[1].Formula = "=Tb[[#This Row],[A]]*7";
        sheet.Cells["H1"].Formula = "=SUM(Tb[A])";

        sheet.InsertRow(2);
        sheet.Cells["A3"].Value = 100;

        Assert.Equal(106d, sheet.Cells["H1"].Value);
        Assert.Equal(14d, sheet.Cells["B4"].Value);

        sheet.Cells["A4"].Value = 3;

        Assert.Equal(21d, sheet.Cells["B4"].Value);
        Assert.Equal("=Tb[[#This Row],[A]]*7", sheet.Cells["B4"].Formula);
    }

    [Fact]
    public void DeletingRowInsideTableShrinksReferences()
    {
        other.Cells["H1"].Formula = "=SUM(Tb[A])";
        other.Cells["H2"].Formula = "=Tb[[#Totals],[Total Hours]]";

        sheet.DeleteRow(1);

        Assert.Equal(5d, other.Cells["H1"].Value);
        Assert.Equal(500d, other.Cells["H2"].Value);
    }

    [Fact]
    public void SortingTableKeepsThisRowFormulasOnTheirRows()
    {
        table.Columns[1].Formula = "=Tb[[#This Row],[A]]*7";

        table.Sort(SortOrder.Descending, 0);

        Assert.Equal(3d, sheet.Cells["A2"].Value);
        Assert.Equal(21d, sheet.Cells["B2"].Value);
        Assert.Equal(7d, sheet.Cells["B4"].Value);

        sheet.Cells["A2"].Value = 10;

        Assert.Equal(70d, sheet.Cells["B2"].Value);
    }

    [Fact]
    public void TogglingTotalsRowUpdatesTotalsReference()
    {
        sheet.Cells["H1"].Formula = "=Tb[[#Totals],[Total Hours]]";

        table.ShowTotals = false;

        Assert.Equal(CellError.Ref, sheet.Cells["H1"].Value);

        table.ShowTotals = true;
        table.Columns[2].TotalsCalculation = TotalsCalculation.Sum;

        Assert.Equal(600d, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void RenamingHeaderCellRebindsColumnReference()
    {
        sheet.Cells["H1"].Formula = "=SUM(Tb[Z])";

        Assert.Equal(CellError.Ref, sheet.Cells["H1"].Value);

        sheet.Cells["A1"].Value = "Z";

        Assert.Equal(6d, sheet.Cells["H1"].Value);

        sheet.Cells["A2"].Value = 11;

        Assert.Equal(16d, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void HidingHeaderRowKeepsColumnNames()
    {
        sheet.Cells["H1"].Formula = "=SUM(Tb[A])";

        table.ShowHeaderRow = false;

        Assert.Equal(6d, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void AddingTableResolvesExistingFormula()
    {
        sheet.Cells["H1"].Formula = "=SUM(Later[N])";
        sheet.Cells["H2"].Formula = "=ROWS(Later)";

        other.Cells["A1"].Value = "N";
        other.Cells["A2"].Value = 4;
        other.AddTable("Later", RangeRef.Parse("A1:A2"));

        Assert.Equal(4d, sheet.Cells["H1"].Value);
        Assert.Equal(1d, sheet.Cells["H2"].Value);
    }

    [Fact]
    public void RemovingSheetWithTableGivesRefError()
    {
        other.Cells["H1"].Formula = "=SUM(Tb[A])";

        workbook.RemoveSheet(sheet);

        Assert.Equal(CellError.Ref, other.Cells["H1"].Value);
    }

    [Fact]
    public void HeaderEditRenamesColumnAfterHidingAndShowingHeaderRow()
    {
        sheet.Cells["H1"].Formula = "=SUM(Tb[Z])";

        table.ShowHeaderRow = false;
        table.ShowHeaderRow = true;
        sheet.Cells["A1"].Value = "Z";

        Assert.Equal(6d, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void HeaderEditRenamesColumnInLoadedWorkbook()
    {
        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0];
        loaded.Cells["H1"].Formula = "=SUM(Tb[Z])";
        loaded.Cells["A1"].Value = "Z";

        Assert.Equal(6d, loaded.Cells["H1"].Value);
    }

    [Fact]
    public void FormulasUseDisplayName()
    {
        sheet.Cells["H1"].Formula = "=SUM(Shown[A])";

        table.DisplayName = "Shown";

        Assert.Equal(6d, sheet.Cells["H1"].Value);

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.Equal(6d, loaded.Cells["H1"].Value);
    }

    [Theory]
    [InlineData(109, 0d)]
    [InlineData(9, 4d)]
    public void SubtotalOverSingleRowTableSkipsHiddenRow(int function, double expected)
    {
        other.Cells["A1"].Value = "N";
        other.Cells["A2"].Value = 4;
        other.AddTable("Single", RangeRef.Parse("A1:A2"));
        other.Rows.Hide(1);

        sheet.Cells["H1"].Formula = $"=SUBTOTAL({function},Single[N])";

        Assert.Equal(expected, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void RemovingTableGivesRefError()
    {
        sheet.Cells["H1"].Formula = "=SUM(Tb[A])";

        sheet.RemoveTable(table);

        Assert.Equal(CellError.Ref, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void RenamingTableRebindsReference()
    {
        sheet.Cells["H1"].Formula = "=SUM(Renamed[A])";

        table.Name = "Renamed";

        Assert.Equal(6d, sheet.Cells["H1"].Value);
    }

    [Fact]
    public void TableNamesAreUniqueAcrossTheWorkbook()
    {
        other.Cells["A1"].Value = "X";

        Assert.Throws<System.ArgumentException>(() => other.AddTable("tb", RangeRef.Parse("A1:A2")));

        var second = other.AddTable("Second", RangeRef.Parse("A1:A2"));

        Assert.Throws<System.ArgumentException>(() => second.Name = "TB");
    }

    [Fact]
    public void StructuredReferencesSurviveSaveAndLoad()
    {
        table.Columns[1].Formula = "=Tb[[#This Row],[A]]*7";
        other.Cells["A1"].Formula = "=SUM(Tb[A])+Tb[[#Totals],[Total Hours]]";

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream);
        var loadedSheet = loaded.Sheets[0];

        Assert.Equal("=Tb[[#This Row],[A]]*7", loaded.Sheets[0].Tables[0].Columns[1].Formula);
        Assert.Equal("=Tb[[#This Row],[A]]*7", loadedSheet.Cells["B3"].Formula);
        Assert.Equal(14d, loadedSheet.Cells["B3"].Value);
        Assert.Equal(606d, loaded.Sheets[1].Cells["A1"].Value);
    }

    [Fact]
    public void CalculatedColumnFormulaIsSavedWithoutEqualsSign()
    {
        table.Columns[1].Formula = "=Tb[[#This Row],[A]]*7";

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        using var archive = new System.IO.Compression.ZipArchive(stream);
        using var reader = new StreamReader(archive.GetEntry("xl/tables/table1.xml")!.Open());

        Assert.Contains("<calculatedColumnFormula>Tb[[#This Row],[A]]*7</calculatedColumnFormula>", reader.ReadToEnd());
    }

    [Fact]
    public void CalculatedColumnCellsAreNotSavedAsSharedFormulas()
    {
        table.Columns[1].Formula = "=Tb[[#This Row],[A]]*7";

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        using var archive = new System.IO.Compression.ZipArchive(stream);
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());

        Assert.DoesNotContain("t=\"shared\"", reader.ReadToEnd());
    }

    [Fact]
    public void FutureFunctionPrefixIsIgnored()
    {
        sheet.Cells["H1"].Formula = "=_xlfn.CONCAT(\"Total \",Tb[[#Headers],[B]])";

        Assert.Equal("Total B", sheet.Cells["H1"].Value);
    }

    [Fact]
    public void FunctionHintSkipsStructuredReference()
    {
        var hint = new FunctionStore().CreateFunctionHint("=IF(Tb[[#Totals],[A]]>0,", 24);

        Assert.NotNull(hint);
        Assert.Equal(1, hint.ArgumentIndex);
    }

    [Theory]
    [InlineData("=IF(Tb[[#Totals],[A]]>0,1.5,0)", "=IF(Tb[[#Totals],[A]]>0;1,5;0)")]
    [InlineData("=SUM(Tb[a'],b])", "=SUM(Tb[a'],b])")]
    public void StructuredReferenceSurvivesLocalization(string invariant, string german)
    {
        var culture = CultureInfo.GetCultureInfo("de-DE");

        Assert.Equal(german, FormulaLocalizer.ToLocalized(invariant, culture));
        Assert.Equal(invariant, FormulaLocalizer.ToInvariant(german, culture));
    }
}
