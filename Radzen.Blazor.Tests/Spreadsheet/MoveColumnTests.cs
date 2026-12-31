using System;
using System.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class MoveColumnTests
{
    private static Worksheet CreateSheet()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 10, 10);

        for (var column = 0; column < 7; column++)
        {
            sheet.Cells[0, column].Value = ((char)('A' + column)).ToString();

            for (var row = 1; row < 5; row++)
            {
                sheet.Cells[row, column].Value = 10d * column + row;
            }
        }

        return sheet;
    }

    private static string Headers(Worksheet sheet) => string.Concat(Enumerable.Range(0, 7).Select(column => sheet.Cells[0, column].Value));

    private static string Ranges(System.Collections.Generic.IEnumerable<RangeRef> ranges) => string.Join(" ", ranges);

    [Theory]
    [InlineData(1, 3, "ACDBEFG")]
    [InlineData(4, 1, "AEBCDFG")]
    [InlineData(0, 6, "BCDEFGA")]
    [InlineData(2, 2, "ABCDEFG")]
    public void MoveColumn_MovesCellsWidthsAndVisibility(int from, int to, string expected)
    {
        var sheet = CreateSheet();
        sheet.Columns[from] = 200;
        sheet.Columns.Hide(from);

        sheet.MoveColumn(from, to);

        Assert.Equal(expected, Headers(sheet));
        Assert.Equal((200d, true, 10), (sheet.Columns[to], sheet.Columns.IsHidden(to), sheet.ColumnCount));
        Assert.Equal(from == to, sheet.Columns.IsHidden(from));
    }

    [Theory]
    [InlineData(1, 3, "=B2+$C$2", "=D2+$B$2")]
    [InlineData(1, 3, "=SUM(A2:C2)", "=SUM(A2:B2)")]
    [InlineData(1, 3, "=SUM(A2:B2)", "=SUM(A2:D2)")]
    [InlineData(1, 3, "=SUM(B2:D2)", "=SUM(B2:C2)")]
    [InlineData(4, 1, "=SUM(E:E)", "=SUM(B:B)")]
    [InlineData(4, 1, "=SUM(2:3)", "=SUM(2:3)")]
    public void Formulas_AreAdjustedAsInExcel(int from, int to, string formula, string expected)
    {
        var sheet = CreateSheet();
        sheet.Cells["J10"].Formula = formula;
        var stack = new UndoRedoStack(sheet);

        Assert.True(stack.Execute(new MoveColumnCommand(sheet, from, to)));
        Assert.Equal(expected, sheet.Cells["J10"].Formula);

        stack.Undo();
        Assert.Equal((formula, "ABCDEFG"), (sheet.Cells["J10"].Formula, Headers(sheet)));

        stack.Redo();
        Assert.Equal(expected, sheet.Cells["J10"].Formula);
    }

    [Fact]
    public void Lookup_IsRecalculatedWhenItsRangeStaysTheSame()
    {
        var sheet = CreateSheet();
        sheet.Cells["J10"].Formula = "=INDEX(A2:G2,1,3)";

        sheet.MoveColumn(3, 2);

        Assert.Equal(("=INDEX(A2:G2,1,3)", 31d), (sheet.Cells["J10"].Formula, sheet.Cells["J10"].Value));
    }

    [Theory]
    [InlineData("B1:B5", 1, 3, "D1:D5")]
    [InlineData("A1:C5", 1, 3, "A1:B5 D1:D5")]
    [InlineData("A1:C5", 1, 2, "A1:C5")]
    [InlineData("A1:C5", 3, 0, "B1:D5")]
    [InlineData("C1:D5", 1, 2, "B1:D5")]
    [InlineData("C1:D5", 1, 3, "B1:D5")]
    [InlineData("C1:D5", 5, 4, "C1:E5")]
    [InlineData("C1:D5", 5, 2, "D1:E5")]
    [InlineData("C1:D5", 3, 0, "D1:D5 A1:A5")]
    public void RulesAndFormats_FollowTheColumnAsInExcel(string range, int from, int to, string expected)
    {
        var sheet = CreateSheet();
        var rule = new DataValidationRule { Type = DataValidationType.WholeNumber, Formula1 = "1" };
        var format = new GreaterThanRule { Value = 5 };
        sheet.Validation.Add(RangeRef.Parse(range), rule);
        sheet.ConditionalFormats.Add(RangeRef.Parse(range), format);
        var stack = new UndoRedoStack(sheet);

        stack.Execute(new MoveColumnCommand(sheet, from, to));
        Assert.Equal((expected, expected), (Ranges(sheet.Validation.Ranges), Ranges(sheet.ConditionalFormats.Ranges)));

        stack.Undo();
        Assert.Equal((range, range), (Ranges(sheet.Validation.Ranges), Ranges(sheet.ConditionalFormats.Ranges)));
    }

    [Fact]
    public void CustomValidation_StillChecksTheSameCells()
    {
        var sheet = CreateSheet();
        sheet.Validation.Add(RangeRef.Parse("A2:C5"), new DataValidationRule { Type = DataValidationType.Custom, Formula1 = "=A2>10", Error = "error" });

        sheet.MoveColumn(0, 4);

        var errors = Enumerable.Range(0, 5).Select(column => sheet.Validation.Validate(sheet.Cells[1, column]).Count);
        Assert.Equal([0, 0, 0, 0, 1], errors);
    }

    [Fact]
    public void MergedCells_FollowTheColumns()
    {
        var sheet = CreateSheet();
        sheet.MergedCells.Add(RangeRef.Parse("B2:B3"));
        sheet.MergedCells.Add(RangeRef.Parse("C2:C3"));

        sheet.MoveColumn(1, 2);

        Assert.Equal("C2:C3 B2:B3", Ranges(sheet.MergedCells.Ranges));
        Assert.All(["B2", "B3", "C2", "C3"], cell => Assert.True(sheet.MergedCells.Contains(CellRef.Parse(cell))));
    }

    [Theory]
    [InlineData(1, 3, "HCHDHB", "B1:D6")]
    [InlineData(3, 1, "HDHBHC", "B1:D6")]
    [InlineData(5, 1, "HBHCHD", "C1:E6")]
    [InlineData(0, 4, "HBHCHD", "A1:C6")]
    public void Table_KeepsItsColumnsTotalsAndReferences(int from, int to, string columns, string range)
    {
        var sheet = CreateSheet();
        sheet.Cells["B1"].Value = "HB";
        sheet.Cells["C1"].Value = "HC";
        sheet.Cells["D1"].Value = "HD";
        var table = sheet.AddTable("Sales", RangeRef.Parse("B1:D5"));
        table.ShowTotals = true;
        table.Columns[0].TotalsCalculation = TotalsCalculation.Sum;
        table.Columns[2].TotalsCalculation = TotalsCalculation.Max;
        sheet.Cells["J10"].Formula = "=SUM(Sales[HB])";
        var stack = new UndoRedoStack(sheet);

        void AssertTable(string expectedColumns, string expectedRange)
        {
            Assert.Equal((expectedColumns, RangeRef.Parse(expectedRange)), (string.Concat(table.Columns.Select(column => column.Name)), table.Range));
            var sum = table.Columns.Single(column => column.Name == "HB");
            Assert.Equal(TotalsCalculation.Sum, sum.TotalsCalculation);
            Assert.Equal((50d, 50d), (sheet.Cells[5, table.Range.Start.Column + sum.Index].Value, sheet.Cells["J10"].Value));
        }

        stack.Execute(new MoveColumnCommand(sheet, from, to));
        AssertTable(columns, range);

        stack.Undo();
        AssertTable("HBHCHD", "B1:D6");
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(5, 2)]
    [InlineData(6, 5)]
    [InlineData(5, 6)]
    public void MovesThatSplitTablesOrMergedCells_AreRefused(int from, int to)
    {
        var sheet = CreateSheet();
        sheet.AddTable("Sales", RangeRef.Parse("B1:D5"));
        sheet.MergedCells.Add(RangeRef.Parse("F2:G2"));

        Assert.False(new MoveColumnCommand(sheet, from, to).Execute());
        Assert.Throws<InvalidOperationException>(() => sheet.MoveColumn(from, to));
        Assert.Equal("ABCDEFG", Headers(sheet));
    }

    [Fact]
    public void Filter_StaysOnItsColumn()
    {
        var sheet = CreateSheet();
        sheet.AutoFilter.Range = RangeRef.Parse("A1:D5");
        sheet.AutoFilter.ApplyValueFilter(1, [12]);
        var stack = new UndoRedoStack(sheet);

        stack.Execute(new MoveColumnCommand(sheet, 1, 3));
        Assert.Equal((3, RangeRef.Parse("A1:D5")), (Assert.IsType<InListCriterion>(sheet.Filters[0].Criterion).Column, sheet.AutoFilter.Range));

        stack.Undo();
        Assert.Equal(1, Assert.IsType<InListCriterion>(sheet.Filters[0].Criterion).Column);
    }

    [Theory]
    [InlineData(6, 1, 7, 9)]
    [InlineData(2, 7, 5, 7)]
    [InlineData(0, 9, 5, 7)]
    public void Drawings_ReturnToTheirColumnsAfterUndo(int from, int to, int expectedFrom, int expectedTo)
    {
        var sheet = CreateSheet();
        var image = new SheetImage { From = new CellAnchor { Column = 6 }, To = new CellAnchor { Column = 8 }, Data = [1] };
        var chart = new SheetChart { From = new CellAnchor { Column = 6 } };
        sheet.AddImage(image);
        sheet.AddChart(chart);
        var stack = new UndoRedoStack(sheet);

        stack.Execute(new MoveColumnCommand(sheet, from, to));
        Assert.Equal((expectedFrom, expectedTo), (image.From.Column, image.To.Column));

        stack.Undo();
        Assert.Equal((6, 8, 6), (image.From.Column, image.To.Column, chart.From.Column));
    }

    [Fact]
    public void CustomCellTypes_FollowTheColumn()
    {
        var sheet = CreateSheet();
        sheet.Cells.SetCustomType(RangeRef.Parse("B1:B5"), "custom");
        var stack = new UndoRedoStack(sheet);

        stack.Execute(new MoveColumnCommand(sheet, 1, 3));
        Assert.Equal((null, "custom"), (sheet.Cells.GetCustomType(0, 1), sheet.Cells.GetCustomType(0, 3)));

        stack.Undo();
        Assert.Equal(("custom", null), (sheet.Cells.GetCustomType(0, 1), sheet.Cells.GetCustomType(0, 3)));
    }

    [Fact]
    public void MovingAColumnToItsOwnPosition_AddsNoUndoStep()
    {
        var sheet = CreateSheet();
        var stack = new UndoRedoStack(sheet);

        Assert.False(stack.Execute(new MoveColumnCommand(sheet, 2, 2)));
        Assert.False(stack.CanUndo);
    }

    [Fact]
    public void SaveAndLoadAfterAMove_KeepsEverything()
    {
        var sheet = CreateSheet();
        sheet.AddTable("Sales", RangeRef.Parse("A1:C5"));
        sheet.Validation.Add(RangeRef.Parse("B2:B5"), new DataValidationRule { Type = DataValidationType.WholeNumber, Formula1 = "1" });
        sheet.Cells["J10"].Formula = "=SUM(B2:B5)";
        sheet.MoveColumn(1, 0);

        using var stream = new System.IO.MemoryStream();
        sheet.Workbook.SaveToStream(stream);
        stream.Position = 0;
        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.Equal(("BACDEFG", "=SUM(A2:A5)", 50d), (Headers(loaded), loaded.Cells["J10"].Formula, loaded.Cells["J10"].Value));
        Assert.Equal(("A2:A5", "BAC"), (Ranges(loaded.Validation.Ranges), string.Concat(loaded.Tables[0].Columns.Select(column => column.Name))));
    }

    [Fact]
    public void ProtectedSheet_RefusesTheCommand()
    {
        var sheet = CreateSheet();
        sheet.Protection.IsProtected = true;
        sheet.Protection.AllowDeleteColumns = true;

        Assert.False(new MoveColumnCommand(sheet, 1, 3).Execute());
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, 10)]
    public void InvalidIndexes_Throw(int from, int to)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSheet().MoveColumn(from, to));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MoveColumnCommand(CreateSheet(), from, to));
    }
}
