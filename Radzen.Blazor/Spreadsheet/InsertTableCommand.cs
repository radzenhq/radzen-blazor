using Radzen.Documents.Spreadsheet;

namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Adds a <see cref="Table"/> over the given range. Undo removes the table without
/// touching cell content.
/// </summary>
public class InsertTableCommand(Worksheet sheet, string name, RangeRef range, bool hasHeaders = true) : ICommand
{
    /// <inheritdoc/>
    public SpreadsheetFeature? Feature => SpreadsheetFeature.Tables;

    private readonly Worksheet sheet = sheet;
    private readonly string name = name;
    private readonly RangeRef range = range;
    private readonly bool hasHeaders = hasHeaders;
    private Table? created;

    /// <inheritdoc/>
    public bool Execute()
    {
        created = sheet.AddTable(name, range, hasHeaders);
        return true;
    }

    /// <inheritdoc/>
    public void Unexecute()
    {
        if (created is not null)
        {
            sheet.RemoveTable(created);
            created = null;
        }
    }
}

/// <summary>
/// Removes a <see cref="Table"/> from a sheet. Cell content is preserved (matches
/// Excel's "Convert to Range" behavior). Undo re-adds the table at its original
/// range with its original metadata.
/// </summary>
public class RemoveTableCommand(Worksheet sheet, Table table) : ICommand
{
    /// <inheritdoc/>
    public SpreadsheetFeature? Feature => SpreadsheetFeature.Tables;

    private readonly Worksheet sheet = sheet;
    private readonly Table table = table;
    private ReferenceSnapshot? references;
    private bool removed;

    /// <inheritdoc/>
    public bool Execute()
    {
        references = new ReferenceSnapshot(sheet, sheet.Workbook.GetFormulasThatUseTables());
        removed = sheet.RemoveTable(table);
        references.KeepAndCaptureChanges();
        return removed;
    }

    /// <inheritdoc/>
    public void Unexecute()
    {
        if (removed)
        {
            sheet.Batch(() =>
            {
                sheet.RestoreTable(table);
                references?.Restore();
            });
            removed = false;
        }
    }
}

internal sealed class RenameTableCommand(Table table, string name) : ICommand
{
    private readonly string previous = table.Name;

    public SpreadsheetFeature? Feature => SpreadsheetFeature.Tables;

    public bool Execute()
    {
        table.Name = name;
        return true;
    }

    public void Unexecute() => table.Name = previous;
}
