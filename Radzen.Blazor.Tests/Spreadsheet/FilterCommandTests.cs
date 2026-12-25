using System;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class FilterCommandTests
{
    private readonly Worksheet sheet = new(10, 10);
    private readonly SheetView view;

    public FilterCommandTests()
    {
        view = new SheetView(sheet);
    }

    [Fact]
    public void Should_AddFilterWithCommand()
    {
        // Initially no filters
        Assert.Empty(sheet.Filters);

        // Create a filter
        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "Test" },
            RangeRef.Parse("A1:A5")
        );

        // Execute the command
        var command = new FilterCommand(sheet, filter);
        var result = command.Execute();

        // Command should succeed
        Assert.True(result);

        // Filter should be added
        Assert.Single(sheet.Filters);
        Assert.Contains(filter, sheet.Filters);
    }

    [Fact]
    public void Should_UndoFilterCommand()
    {
        // Initially no filters
        Assert.Empty(sheet.Filters);

        // Create a filter
        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "Test" },
            RangeRef.Parse("A1:A5")
        );

        // Execute the command
        var command = new FilterCommand(sheet, filter);
        command.Execute();

        // Filter should be added
        Assert.Single(sheet.Filters);

        // Undo the command
        command.Unexecute();

        // Filter should be removed
        Assert.Empty(sheet.Filters);
    }

    [Fact]
    public void Should_WorkWithUndoRedoStack()
    {
        // Initially no filters
        Assert.Empty(sheet.Filters);

        // Create a filter
        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "Test" },
            RangeRef.Parse("A1:A5")
        );

        // Execute the command through the undo/redo stack
        var command = new FilterCommand(sheet, filter);
        var result = view.Commands.Execute(command);

        // Command should succeed
        Assert.True(result);

        // Filter should be added
        Assert.Single(sheet.Filters);

        // Undo should be available
        Assert.True(view.Commands.CanUndo);

        // Undo the command
        view.Commands.Undo();

        // Filter should be removed
        Assert.Empty(sheet.Filters);

        // Redo should be available
        Assert.True(view.Commands.CanRedo);

        // Redo the command
        view.Commands.Redo();

        // Filter should be added again
        Assert.Single(sheet.Filters);
    }

    [Fact]
    public void Should_HandleMultipleFilters()
    {
        // Initially no filters
        Assert.Empty(sheet.Filters);

        // Create multiple filters
        var filter1 = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "Test1" },
            RangeRef.Parse("A1:A5")
        );

        var filter2 = new SheetFilter(
            new EqualToCriterion { Column = 1, Value = "Test2" },
            RangeRef.Parse("B1:B5")
        );

        // Execute commands through the undo/redo stack
        var command1 = new FilterCommand(sheet, filter1);
        var command2 = new FilterCommand(sheet, filter2);

        view.Commands.Execute(command1);
        view.Commands.Execute(command2);

        // Both filters should be added
        Assert.Equal(2, sheet.Filters.Count);
        Assert.Contains(filter1, sheet.Filters);
        Assert.Contains(filter2, sheet.Filters);

        // Undo both commands
        view.Commands.Undo(); // Undo filter2
        view.Commands.Undo(); // Undo filter1

        // No filters should remain
        Assert.Empty(sheet.Filters);

        // Redo both commands
        view.Commands.Redo(); // Redo filter1
        view.Commands.Redo(); // Redo filter2

        // Both filters should be back
        Assert.Equal(2, sheet.Filters.Count);
        Assert.Contains(filter1, sheet.Filters);
        Assert.Contains(filter2, sheet.Filters);
    }

    [Fact]
    public void Execute_ReplacesAWiderFilterOfItsColumn_AndUndoRestoresIt()
    {
        SheetFilter Above(int column, int value, string range) => new(new GreaterThanCriterion { Column = column, Value = value }, RangeRef.Parse(range));
        var wide = Above(0, 3, "A1:C5");
        var otherColumn = Above(1, 0, "B1:B5");
        var otherTable = Above(0, 0, "A7:C9");
        var filter = Above(0, 1, "A1:A5");
        sheet.AddFilter(wide);
        sheet.AddFilter(otherColumn);
        sheet.AddFilter(otherTable);

        view.Commands.Execute(new FilterCommand(sheet, filter));
        Assert.Equal([otherColumn, otherTable, filter], sheet.Filters);

        view.Commands.Undo();
        Assert.Equal([otherColumn, otherTable, wide], sheet.Filters);
    }

    [Fact]
    public void Undo_RestoresTheFilterThatWasReplaced()
    {
        for (var row = 1; row < 5; row++)
        {
            sheet.Cells[row, 0].Value = row;
        }

        SheetFilter Above(int value) => new(new GreaterThanCriterion { Column = 0, Value = value }, RangeRef.Parse("A1:A5"));
        bool[] HiddenRows() => [sheet.Rows.IsHidden(1), sheet.Rows.IsHidden(2), sheet.Rows.IsHidden(3), sheet.Rows.IsHidden(4)];
        var first = Above(3);

        view.Commands.Execute(new FilterCommand(sheet, first));
        view.Commands.Execute(new FilterCommand(sheet, Above(1)));
        Assert.Equal([true, false, false, false], HiddenRows());

        view.Commands.Undo();
        Assert.Same(first, Assert.Single(sheet.Filters));
        Assert.Equal([true, true, true, false], HiddenRows());

        view.Commands.Redo();
        Assert.Single(sheet.Filters);
        Assert.Equal([true, false, false, false], HiddenRows());
    }
}
