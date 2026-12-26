using System.Collections.Generic;
using System.Linq;
using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Represents a command to add a filter to a sheet, supporting undo and redo operations.
/// </summary>
public class FilterCommand(Worksheet sheet, SheetFilter filter) : ICommand, IProtectedCommand
{
    /// <inheritdoc/>
    public SheetAction RequiredAction => SheetAction.AutoFilter;

    /// <inheritdoc/>
    public SpreadsheetFeature? Feature => SpreadsheetFeature.Filtering;

    private readonly Worksheet sheet = sheet;
    private readonly SheetFilter filter = filter;
    private List<SheetFilter> replaced = [];

    /// <summary>
    /// Gets the filter to apply.
    /// </summary>
    public SheetFilter Filter => filter;

    /// <inheritdoc/>
    public bool Execute()
    {
        replaced = [.. sheet.Filters.Where(IsReplaced)];

        foreach (var existing in replaced)
        {
            sheet.RemoveFilter(existing);
        }

        sheet.AddFilter(filter);
        return true;
    }

    /// <inheritdoc/>
    public void Unexecute()
    {
        sheet.RemoveFilter(filter);

        foreach (var existing in replaced)
        {
            sheet.AddFilter(existing);
        }
    }

    private bool IsReplaced(SheetFilter existing)
    {
        var (start, end) = (filter.Range.Start, filter.Range.End);

        return existing.Range == filter.Range ||
            (start.Column == end.Column && existing.Range.Contains(start.Row, start.Column) && existing.Column == start.Column);
    }
}
