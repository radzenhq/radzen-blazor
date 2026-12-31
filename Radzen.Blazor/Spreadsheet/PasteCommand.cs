using System.Collections.Generic;
using Radzen.Documents.Spreadsheet;

namespace Radzen.Blazor.Spreadsheet;

#nullable enable

// Snapshots overwritten destination cells (and, for a same-sheet cut, the cleared source cells)
// before the write, and captures the pasted result so redo can replay it without depending on
// the live clipboard. Batching comes from the UndoRedoStack.
class PasteCommand : RangeSnapshotCommandBase
{
    private readonly SpreadsheetClipboard clipboard;
    private readonly RangeRef destination;
    private readonly string? text;
    private readonly Dictionary<CellRef, Cell?> result = [];
    private bool pasted;
    private ReferenceSnapshot? references;
    private ReferenceSnapshot? movedReferences;

    public override SheetAction RequiredAction => SheetAction.EditCell;

    public PasteCommand(SpreadsheetClipboard clipboard, Worksheet sheet, RangeRef destination, string? text)
        : base(sheet)
    {
        this.clipboard = clipboard;
        this.destination = destination;
        this.text = text;
    }

    protected override bool DoExecute()
    {
        if (pasted)
        {
            // Redo: replay the captured result instead of re-running the (possibly consumed)
            // clipboard. Execute cleared the snapshot, so re-capture it first or the next
            // undo would have nothing to restore.
            foreach (var cellRef in result.Keys)
            {
                Capture(cellRef);
            }

            Restore(result);
            movedReferences?.Restore();
            return true;
        }

        var destinationRange = clipboard.GetPasteRange(sheet, destination, text);

        if (destinationRange == RangeRef.Invalid)
        {
            return false;
        }

        if (!sheet.IsRangeEditable(destinationRange))
        {
            return false;
        }

        var isMove = clipboard.TryGetMoveSource(sheet, out var moveSource);

        if (isMove && (destinationRange.End.Row >= sheet.RowCount || destinationRange.End.Column >= sheet.ColumnCount))
        {
            return false;
        }

        CaptureRange(destinationRange.GetCells());

        if (isMove)
        {
            CaptureRange(moveSource.GetCells());
            references = new ReferenceSnapshot(sheet, sheet.Workbook.GetFormulasThatUse(sheet, moveSource, destinationRange));
        }

        if (text is not null)
        {
            clipboard.Paste(sheet, destination, text);
        }
        else
        {
            clipboard.Paste(sheet, destination);
        }

        CaptureResult();
        movedReferences = references?.KeepAndCaptureChanges();
        pasted = true;
        return true;
    }

    public override void Unexecute() => sheet.Batch(() =>
    {
        RestoreSnapshot();
        references?.Restore();
    });

    private void CaptureResult()
    {
        foreach (var cellRef in snapshot.Keys)
        {
            result[cellRef] = sheet.Cells.TryGet(cellRef.Row, cellRef.Column, out var cell) ? cell.Clone() : null;
        }
    }
}
