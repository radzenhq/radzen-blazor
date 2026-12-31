using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class DeleteRowColumnTests
{
    [Fact]
    public void DeleteColumn_ShiftsDataAndDecreasesColumnCount()
    {
        var sheet = new Worksheet(3, 4);
        sheet.Cells[0, 0].Value = "A";
        sheet.Cells[0, 1].Value = "B";
        sheet.Cells[0, 2].Value = "C";
        sheet.Cells[0, 3].Value = "D";

        sheet.DeleteColumn(1); // delete column B

        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal("A", sheet.Cells[0, 0].Value);
        Assert.Equal("C", sheet.Cells[0, 1].Value);
        Assert.Equal("D", sheet.Cells[0, 2].Value);
    }

    [Fact]
    public void DeleteRow_ShiftsDataAndDecreasesRowCount()
    {
        var sheet = new Worksheet(4, 2);
        sheet.Cells[0, 0].Value = "R1";
        sheet.Cells[1, 0].Value = "R2";
        sheet.Cells[2, 0].Value = "R3";
        sheet.Cells[3, 0].Value = "R4";

        sheet.DeleteRow(1); // delete row 2

        Assert.Equal(3, sheet.RowCount);
        Assert.Equal("R1", sheet.Cells[0, 0].Value);
        Assert.Equal("R3", sheet.Cells[1, 0].Value);
        Assert.Equal("R4", sheet.Cells[2, 0].Value);
    }

    [Fact]
    public void DeleteColumn_ShiftsFormulas_DeletedRefsBecomeError()
    {
        var sheet = new Worksheet(5, 5);
        sheet.Cells[0, 0].Value = 1;   // A1
        sheet.Cells[0, 1].Value = 2;   // B1
        sheet.Cells[0, 2].Value = 3;   // C1

        // Formula in B2 references A1 and C1
        sheet.Cells[1, 1].Formula = "=A1+C1";
        Assert.Equal(4d, sheet.Cells[1, 1].Value);

        // Delete referenced column A -> A1 becomes invalid => #REF!
        sheet.DeleteColumn(0);

        Assert.Equal(CellError.Ref, sheet.Cells[1, 0].Value);
        Assert.Equal("=#REF!+B1", sheet.Cells[1, 0].Formula);
    }

    [Fact]
    public void DeleteRow_ShiftsFormulas_DeletedRefsBecomeError()
    {
        var sheet = new Worksheet(5, 5);
        sheet.Cells[0, 0].Value = 1;   // A1
        sheet.Cells[1, 0].Value = 2;   // A2
        sheet.Cells[2, 0].Value = 3;   // A3

        // Formula in B2 references A1 and A3
        sheet.Cells[1, 1].Formula = "=A1+A3";
        Assert.Equal(4d, sheet.Cells[1, 1].Value);

        // Delete referenced row 1 -> A1 becomes invalid => #REF!
        sheet.DeleteRow(0);

        Assert.Equal(CellError.Ref, sheet.Cells[0, 1].Value);
        Assert.Equal("=#REF!+A2", sheet.Cells[0, 1].Formula);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Undo_RestoresEverythingOnTheDeletedRowsOrColumns(bool rows)
    {
        var sheet = new Workbook().AddSheet("Sheet1", 10, 10);
        var range = RangeRef.Parse("C3:D4");
        var image = new SheetImage { From = new CellAnchor { Row = 2, Column = 2 }, To = new CellAnchor { Row = 6, Column = 6 }, Data = [1] };
        var filter = new SheetFilter(new EqualToCriterion { Column = 2, Value = 5d }, range);
        var axis = rows ? sheet.Rows : sheet.Columns;
        sheet.MergedCells.Add(range);
        sheet.AddImage(image);
        sheet.AddFilter(filter);
        sheet.AutoFilter.Range = range;
        sheet.Validation.Add(range, new DataValidationRule { Type = DataValidationType.Custom, Formula1 = "=TRUE" });
        sheet.ConditionalFormats.Add(range, new GreaterThanRule { Value = -1, Format = new Format { Bold = true } });
        sheet.Cells["C3"].Value = 1;
        axis[2] = 77;
        axis.Hide(3);
        ICommand command = rows ? new DeleteRowsCommand(sheet, 2, 3) : new DeleteColumnsCommand(sheet, 2, 3);

        command.Execute();
        command.Unexecute();

        Assert.Equal([range], sheet.MergedCells.Ranges);
        Assert.Equal((2, 2, 6, 6), (image.From.Row, image.From.Column, image.To!.Row, image.To.Column));
        Assert.Equal((range, range), (Assert.Single(sheet.Filters).Range, sheet.AutoFilter.Range));
        Assert.Single(sheet.Validation.GetValidatorsForCell(CellRef.Parse("D4")));
        Assert.NotNull(sheet.ConditionalFormats.Calculate(sheet.Cells["C3"]));
        Assert.Equal((77d, true), (axis[2], axis.IsHidden(3)));
    }
}
