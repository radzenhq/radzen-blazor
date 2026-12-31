using System;
using System.Linq;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Command that moves a column to another position. The columns between the two positions shift by one and references follow their cells.
/// </summary>
public class MoveColumnCommand : ICommand, IProtectedCommand
{
    private readonly Worksheet sheet;
    private Action? restoreRanges;
    private ReferenceSnapshot? references;

    /// <summary>
    /// Initializes a new instance of the <see cref="MoveColumnCommand"/> class.
    /// </summary>
    /// <param name="sheet">The worksheet to modify.</param>
    /// <param name="fromIndex">The zero-based index of the column to move.</param>
    /// <param name="toIndex">The zero-based index of the column after the move.</param>
    public MoveColumnCommand(Worksheet sheet, int fromIndex, int toIndex)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        sheet.ValidateColumnIndex(fromIndex, nameof(fromIndex));
        sheet.ValidateColumnIndex(toIndex, nameof(toIndex));

        this.sheet = sheet;
        FromIndex = fromIndex;
        ToIndex = toIndex;
    }

    /// <summary>
    /// Gets the zero-based index of the column to move.
    /// </summary>
    public int FromIndex { get; }

    /// <summary>
    /// Gets the zero-based index of the column after the move.
    /// </summary>
    public int ToIndex { get; }

    /// <inheritdoc/>
    public SpreadsheetFeature? Feature => SpreadsheetFeature.Editing;

    /// <inheritdoc/>
    public SheetAction RequiredAction => SheetAction.DeleteColumns;

    /// <inheritdoc/>
    public bool Execute()
    {
        if (sheet.Protection.IsActionBlocked(SheetAction.InsertColumns) || !sheet.CanMoveColumn(FromIndex, ToIndex))
        {
            return false;
        }

        restoreRanges = sheet.CaptureColumnRanges();
        references = new ReferenceSnapshot(sheet, sheet.Workbook.Sheets.SelectMany(worksheet => worksheet.Cells.GetPopulatedCells()));

        sheet.MoveColumn(FromIndex, ToIndex);
        return true;
    }

    /// <inheritdoc/>
    public void Unexecute() => sheet.Batch(() =>
    {
        sheet.MoveColumnCore(new ColumnMove(FromIndex, ToIndex).Inverse);
        restoreRanges?.Invoke();
        references?.Restore();
    });
}
