using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Represents a command to sort a range in a spreadsheet, supporting undo and redo operations.
/// </summary>
public class SortCommand : RangeSnapshotCommandBase
{
    /// <summary>
    /// Convenience factory for the multi-key sort variant.
    /// </summary>
    public static MultiKeySortCommand MultiKey(Worksheet sheet, RangeRef range, SortKey[] keys, bool skipHeaderRow = false) =>
        new(sheet, range, keys, skipHeaderRow);

    /// <inheritdoc/>
    public override SheetAction RequiredAction => SheetAction.Sort;

    /// <inheritdoc/>
    public override SpreadsheetFeature? Feature => SpreadsheetFeature.Sorting;

    private readonly SortOrder order;
    private readonly int keyIndex;

    /// <summary>
    /// Initializes a new instance of the <see cref="SortCommand"/> class.
    /// </summary>
    /// <param name="sheet">The sheet containing the range to sort.</param>
    /// <param name="range">The range to sort.</param>
    /// <param name="order">The sort order (ascending or descending).</param>
    /// <param name="keyIndex">The column index to sort by.</param>
    /// <param name="skipHeaderRow">If true, skips the first row (header) when sorting.</param>
    public SortCommand(Worksheet sheet, RangeRef range, SortOrder order, int keyIndex, bool skipHeaderRow = false)
        : base(sheet)
    {
        Range = !skipHeaderRow ? range
            : range.Rows > 1 ? new RangeRef(new CellRef(range.Start.Row + 1, range.Start.Column), range.End)
            : RangeRef.Invalid;
        this.order = order;
        this.keyIndex = keyIndex;
    }

    /// <summary>
    /// Gets the range of the rows to sort, without the header row that the command skips.
    /// It is <see cref="RangeRef.Invalid"/> if there are no rows to sort.
    /// </summary>
    public RangeRef Range { get; }

    /// <summary>
    /// Gets the sort order.
    /// </summary>
    public SortOrder Order => order;

    /// <summary>
    /// Gets the index of the column to sort by, counted from the first column of the sheet.
    /// </summary>
    public int Column => keyIndex;

    /// <inheritdoc/>
    protected override bool DoExecute()
    {
        if (Range == RangeRef.Invalid)
        {
            return false;
        }

        for (var row = Range.Start.Row; row <= Range.End.Row; row++)
        {
            for (var column = Range.Start.Column; column <= Range.End.Column; column++)
            {
                Capture(new CellRef(row, column));
            }
        }

        sheet.Sort(Range, order, keyIndex);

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
