using System;
using System.Collections.Generic;
using Radzen.Documents.Spreadsheet;

namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Sort a range using one or more <see cref="SortKey"/> levels. Supports undo/redo by
/// snapshotting affected cells before sorting.
/// </summary>
public class MultiKeySortCommand : RangeSnapshotCommandBase
{
    /// <inheritdoc/>
    public override SheetAction RequiredAction => SheetAction.Sort;

    /// <inheritdoc/>
    public override SpreadsheetFeature? Feature => SpreadsheetFeature.Sorting;

    private readonly SortKey[] keys;

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiKeySortCommand"/> class.
    /// </summary>
    public MultiKeySortCommand(Worksheet sheet, RangeRef range, SortKey[] keys, bool skipHeaderRow = false)
        : base(sheet)
    {
        Range = !skipHeaderRow ? range
            : range.Rows > 1 ? new RangeRef(new CellRef(range.Start.Row + 1, range.Start.Column), range.End)
            : RangeRef.Invalid;
        this.keys = keys ?? throw new ArgumentNullException(nameof(keys));
    }

    /// <summary>
    /// Gets the range of the rows to sort, without the header row that the command skips.
    /// It is <see cref="RangeRef.Invalid"/> if there are no rows to sort.
    /// </summary>
    public RangeRef Range { get; }

    /// <summary>
    /// Gets the sort levels. Their column indices are relative to the first column of <see cref="Range"/>.
    /// </summary>
    public IReadOnlyList<SortKey> Keys => keys;

    /// <inheritdoc/>
    protected override bool DoExecute()
    {
        if (Range == RangeRef.Invalid || keys.Length == 0)
        {
            return false;
        }

        for (var row = Range.Start.Row; row <= Range.End.Row; row++)
        {
            for (var col = Range.Start.Column; col <= Range.End.Column; col++)
            {
                Capture(new CellRef(row, col));
            }
        }

        sheet.Sort(Range, keys);

        return true;
    }

    /// <inheritdoc/>
    public override void Unexecute()
    {
        if (Range == RangeRef.Invalid)
        {
            return;
        }

        RestoreSnapshot();

        // RestoreSnapshot only restores cell content, not row visibility - re-apply filters by value.
        sheet.ReapplyFilters();
    }
}
