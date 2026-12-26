using System.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class SortIndicatorTests
{
    private readonly Worksheet sheet = new(4, 3);

    public SortIndicatorTests()
    {
        for (var row = 1; row < 4; row++)
        {
            sheet.Cells[row, 0].Value = row;
        }

        sheet.AutoFilter.Range = RangeRef.Parse("A1:C4");
        sheet.SetSortIndicator(0, 1, SortOrder.Descending);
    }

    private SortOrder?[] Indicators(int row = 0) => [.. Enumerable.Range(0, 3).Select(column => sheet.GetSortIndicator(row, column))];

    [Fact]
    public void SortCommand_MovesTheIndicator_AndUndoRestoresIt()
    {
        var stack = new UndoRedoStack(sheet);

        stack.Execute(new SortCommand(sheet, RangeRef.Parse("A1:C4"), SortOrder.Ascending, 0, skipHeaderRow: true));
        Assert.Equal([SortOrder.Ascending, null, null], Indicators());

        stack.Execute(new MultiKeySortCommand(sheet, RangeRef.Parse("A1:C4"),
            [new SortKey { ColumnIndex = 2 }, new SortKey { ColumnIndex = 0, Order = SortOrder.Descending }], skipHeaderRow: true));
        Assert.Equal([SortOrder.Descending, null, SortOrder.Ascending], Indicators());

        stack.Undo();
        Assert.Equal([SortOrder.Ascending, null, null], Indicators());

        stack.Undo();
        Assert.Equal([null, SortOrder.Descending, null], Indicators());
    }

    [Theory]
    [InlineData("A2:C3")]
    [InlineData("A1:C4")]
    public void Sort_OfOtherRowsThanTheData_RemovesTheIndicators(string range)
    {
        sheet.Sort(RangeRef.Parse(range), SortOrder.Ascending);

        Assert.Equal([null, null, null], Indicators());
    }

    [Fact]
    public void Sort_OfATable_MarksOnlyItsHeader()
    {
        var sheet = new Worksheet(8, 2);
        var upper = sheet.AddTable("Upper", RangeRef.Parse("A1:B3"));
        var lower = sheet.AddTable("Lower", RangeRef.Parse("A5:B8"), totalsRowShown: true);
        sheet.SetSortIndicator(0, 0, SortOrder.Descending);

        sheet.AutoFilter.Range = lower.Range;

        lower.Sort(SortOrder.Ascending, 1);

        Assert.Equal(SortOrder.Descending, sheet.GetSortIndicator(0, 0));
        Assert.Equal(SortOrder.Ascending, sheet.GetSortIndicator(4, 1));

        var stack = new UndoRedoStack(sheet);
        stack.Execute(new SortCommand(sheet, lower.DataBodyRange, SortOrder.Descending, 0));
        sheet.SetSortIndicator(0, 0, SortOrder.Ascending);
        stack.Undo();

        Assert.Equal(SortOrder.Ascending, sheet.GetSortIndicator(0, 0));
        Assert.Equal((null, SortOrder.Ascending), (sheet.GetSortIndicator(4, 0), sheet.GetSortIndicator(4, 1)));

        upper.ShowHeaderRow = false;
        upper.Sort(SortOrder.Ascending, 1);

        Assert.Null(sheet.GetSortIndicator(upper.Range.Start.Row, 1));
    }

    [Fact]
    public void Sort_RemovesTheIndicatorOfAFilterThatIsTurnedOff()
    {
        sheet.AutoFilter.Range = null;

        sheet.Sort(RangeRef.Parse("A2:C4"), SortOrder.Descending);
        sheet.AutoFilter.Range = RangeRef.Parse("A1:C4");

        Assert.Equal([null, null, null], Indicators());
    }

    [Fact]
    public void Indicator_FollowsInsertedAndDeletedRowsAndColumns()
    {
        sheet.InsertColumn(0, 1);
        sheet.InsertRow(0, 1);
        Assert.Equal(SortOrder.Descending, sheet.GetSortIndicator(1, 2));

        sheet.DeleteRow(0);
        sheet.DeleteColumn(0);
        Assert.Equal([null, SortOrder.Descending, null], Indicators());

        sheet.DeleteColumn(1);
        Assert.Equal([null, null, null], Indicators());
    }
}
