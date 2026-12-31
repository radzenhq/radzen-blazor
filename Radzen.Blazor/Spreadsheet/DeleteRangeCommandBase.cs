using System;
using System.Collections.Generic;
using System.Linq;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Base class for row and column delete commands. Captures the cells that will be removed and
/// the text of every reference the delete can rewrite, then performs the delete. Undo re-inserts
/// the blank rows/columns and restores the captured cells and references. Snapshot/restore
/// plumbing is inherited from <see cref="RangeSnapshotCommandBase"/>.
/// </summary>
public abstract class DeleteRangeCommandBase : RangeSnapshotCommandBase
{
    /// <summary>
    /// The first index in the range to delete (inclusive).
    /// </summary>
    protected readonly int startIndex;

    /// <summary>
    /// The last index in the range to delete (inclusive).
    /// </summary>
    protected readonly int endIndex;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteRangeCommandBase"/> class.
    /// </summary>
    /// <param name="sheet">The worksheet to modify.</param>
    /// <param name="startIndex">The first row/column index to delete (inclusive).</param>
    /// <param name="endIndex">The last row/column index to delete (inclusive).</param>
    protected DeleteRangeCommandBase(Worksheet sheet, int startIndex, int endIndex)
        : base(sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        this.startIndex = startIndex;
        this.endIndex = endIndex;
    }

    /// <summary>
    /// Gets the number of indices in the deletion range.
    /// </summary>
    protected int Count => endIndex - startIndex + 1;

    private readonly List<(Table Table, TableState State)> tableStates = [];
    private ReferenceSnapshot? references;

    /// <inheritdoc/>
    protected override bool DoExecute()
    {
        tableStates.Clear();

        foreach (var table in sheet.Tables)
        {
            tableStates.Add((table, table.CaptureState()));
        }

        CaptureAffectedCells();
        DeleteRange();
        references!.KeepAndCaptureChanges();
        return true;
    }

    /// <inheritdoc/>
    public override void Unexecute()
    {
        sheet.Batch(() =>
        {
            ReinsertRange();
            RestoreSnapshot();

            foreach (var (table, state) in tableStates)
            {
                sheet.RestoreTable(table);
                table.RestoreState(state);
            }

            references?.Restore();
        });

        if (tableStates.Count > 0)
        {
            sheet.OnChromeChanged();
        }
    }

    /// <summary>
    /// Returns true when the cell at <paramref name="address"/> falls inside the deletion range.
    /// </summary>
    protected abstract bool IsInsideRange(CellRef address);

    /// <summary>
    /// Deletes the row/column range from the worksheet.
    /// </summary>
    protected abstract void DeleteRange();

    /// <summary>
    /// Re-inserts <see cref="Count"/> blank rows/columns at <see cref="startIndex"/>.
    /// </summary>
    protected abstract void ReinsertRange();

    private void CaptureAffectedCells()
    {
        bool IsDeleted(Cell cell) => cell.Worksheet == sheet && IsInsideRange(cell.Address);

        foreach (var cell in sheet.Cells.GetPopulatedCells().Where(IsDeleted).ToList())
        {
            Capture(cell.Address);
        }

        references = new ReferenceSnapshot(sheet, sheet.Workbook.Sheets.SelectMany(worksheet => worksheet.Cells.GetPopulatedCells()).Where(cell => !IsDeleted(cell)));
    }
}
