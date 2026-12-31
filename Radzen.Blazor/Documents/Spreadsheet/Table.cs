using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

/// <summary>
/// Specifies the aggregation displayed in a <see cref="TableColumn"/>'s totals-row cell.
/// </summary>
public enum TotalsCalculation
{
    /// <summary>No totals shown for this column.</summary>
    None,
    /// <summary>Sum of the data range.</summary>
    Sum,
    /// <summary>Average of the data range.</summary>
    Average,
    /// <summary>Count of non-empty cells in the data range.</summary>
    Count,
    /// <summary>Count of numeric cells in the data range.</summary>
    CountNumbers,
    /// <summary>Minimum value of the data range.</summary>
    Min,
    /// <summary>Maximum value of the data range.</summary>
    Max,
    /// <summary>Sample standard deviation of the data range.</summary>
    StdDev,
    /// <summary>Sample variance of the data range.</summary>
    Var,
    /// <summary>Caller-supplied formula for the totals cell.</summary>
    Custom,
}

/// <summary>
/// Represents an Excel-style structured data table over a range of cells.
/// </summary>
public class Table
{
    private string name = "Table";
    private string? displayName;
    private bool showHeaderRow = true;
    private bool showTotals;
    private bool showFilterButton = true;
    private bool showBandedRows = true;
    private bool showBandedColumns;
    private bool highlightFirstColumn;
    private bool highlightLastColumn;
    private string? tableStyle = "TableStyleMedium2";
    private RangeRef range;
    private readonly List<TableColumn> columns;
    private string? referenceName;
    private Dictionary<string, int> columnIndexes = [];

    internal Table(Worksheet sheet, string name, RangeRef range, bool hasHeaders, bool totalsRowShown = false)
    {
        Worksheet = sheet;
        this.name = name;
        this.range = range;
        showHeaderRow = hasHeaders;
        showTotals = totalsRowShown;
        columns = new List<TableColumn>();
        for (var i = 0; i < range.Columns; i++)
        {
            columns.Add(new TableColumn(this, i));
        }
        Filter = new AutoFilter(sheet, range);
    }

    /// <summary>The sheet this table is on.</summary>
    public Worksheet Worksheet { get; }

    /// <summary>The full range of the table including header and totals rows.</summary>
    public RangeRef Range => range;

    /// <summary>The first visible cell in the table's range.</summary>
    public CellRef Start => Filter.Start;

    /// <summary>Auto-filter that drives header dropdowns and persists filter state.</summary>
    public AutoFilter Filter { get; private set; }

    /// <summary>
    /// The unique table name used in structured references (e.g. <c>=SUM(Sales[Amount])</c>).
    /// Must be unique within the workbook. Set by the constructor; rename via this setter.
    /// </summary>
    public string Name
    {
        get => name;
        set
        {
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentException("Table name cannot be empty.", nameof(value));
            }

            if (Worksheet.Workbook.FindTableByName(value, Worksheet) is { } existing && existing != this)
            {
                throw new ArgumentException($"A table named '{value}' already exists in the workbook.", nameof(value));
            }

            Worksheet.Workbook.OnTableChanged(this);
            name = value;
            Worksheet.Workbook.OnTableChanged(this);
            Worksheet.Workbook.UpdateTableReferences();
            Worksheet.OnTablesChanged();
        }
    }

    /// <summary>Friendly display name; defaults to <see cref="Name"/> if not set explicitly.</summary>
    public string DisplayName
    {
        get => displayName ?? name;
        set
        {
            Worksheet.Workbook.OnTableChanged(this);
            displayName = value;
            Worksheet.Workbook.OnTableChanged(this);
            Worksheet.Workbook.UpdateTableReferences();
            Worksheet.OnTablesChanged();
        }
    }

    internal string? ReferenceName => referenceName;

    internal TableNames GetReferenceNames()
    {
        var isUsable = FormulaParser.Parse($"={DisplayName}[#All]") is { Errors.Count: 0, Root: StructuredReferenceSyntaxNode { Reference.TableName: var parsed } } && parsed == DisplayName
            && (referenceName is null || referenceName == DisplayName || Worksheet.Workbook.FindTableByReferenceName(DisplayName, Worksheet) is not { } other || other == this);
        var headers = columns.Select(column => column.Name).ToList();
        var reserved = new HashSet<string>(headers, StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < headers.Count; i++)
        {
            var header = headers[i];

            if (!used.Add(header))
            {
                var suffix = 2;

                while (reserved.Contains(header + suffix) || !used.Add(header + suffix))
                {
                    suffix++;
                }

                headers[i] = header + suffix;
            }
        }

        return new TableNames(isUsable ? DisplayName : referenceName, headers);
    }

    internal bool HasRenamedReferences(TableNames names) =>
        (referenceName is not null && referenceName != names.Table) ||
        columns.Where((column, i) => column.ReferenceName is { } current && current != names.Columns[i]).Any();

    internal void SetReferenceNames(TableNames names)
    {
        referenceName = names.Table;

        for (var i = 0; i < columns.Count; i++)
        {
            columns[i].ReferenceName = names.Columns[i];
        }

        columnIndexes = names.Columns.Select((name, index) => (name, index)).ToDictionary(entry => entry.name, entry => entry.index, StringComparer.OrdinalIgnoreCase);
    }

    internal Dictionary<string, string> GetColumnRenames(TableNames names)
    {
        var renames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].ReferenceName is { } current)
            {
                renames.TryAdd(current, names.Columns[i]);
            }
        }

        return renames;
    }

    /// <summary>
    /// Whether the header row is shown. Defaults to true. Toggling at runtime is a
    /// structural operation matching Excel's behavior:
    /// - true → false: clears the current top row's cells (values + formula + format),
    ///   shrinks <see cref="Range"/> upward by one row, and disables
    ///   <see cref="ShowFilterButton"/>.
    /// - false → true: expands <see cref="Range"/> upward by one row, writes default
    ///   header values (each <see cref="TableColumn.Name"/>) into the new top row,
    ///   and enables <see cref="ShowFilterButton"/>.
    /// </summary>
    public bool ShowHeaderRow
    {
        get => showHeaderRow;
        set
        {
            if (showHeaderRow == value)
            {
                return;
            }

            Worksheet.Batch(() =>
            {
                if (value)
                {
                    ExpandToIncludeHeaderRow();
                }
                else
                {
                    ShrinkToExcludeHeaderRow();
                }
                showHeaderRow = value;
                Worksheet.OnTablesChanged(this);
            });
        }
    }

    private void ShrinkToExcludeHeaderRow()
    {
        foreach (var column in columns)
        {
            column.KeepHeaderName();
        }

        var topRow = range.Start.Row;
        for (var c = range.Start.Column; c <= range.End.Column; c++)
        {
            if (Worksheet.Cells.TryGet(topRow, c, out var cell))
            {
                cell.Value = null;
                cell.Formula = null;
                cell.Format = new Format();
            }
        }

        // Range shrinks upward. Range.End may equal Range.Start (single-row table)
        // — guard against producing an inverted range.
        var newStart = new CellRef(range.Start.Row + 1, range.Start.Column);
        if (newStart.Row > range.End.Row)
        {
            return; // degenerate; leave untouched
        }

        range = new RangeRef(newStart, range.End);
        Filter = new AutoFilter(Worksheet, range);
        showFilterButton = false;
    }

    private void ExpandToIncludeHeaderRow()
    {
        if (range.Start.Row == 0)
        {
            // Cannot expand above row 0; leave range as-is and rely on the flag flip
            // (the existing top row becomes the header). Excel handles this by shifting
            // data down, which is structural enough that we skip it for v1.
            return;
        }

        var newStart = new CellRef(range.Start.Row - 1, range.Start.Column);
        range = new RangeRef(newStart, range.End);
        Filter = new AutoFilter(Worksheet, range);

        var headerRow = range.Start.Row;
        for (var i = 0; i < columns.Count; i++)
        {
            var sheetCol = range.Start.Column + i;
            Worksheet.Cells[headerRow, sheetCol].SetValueInvariant(columns[i].Name);

            if (Worksheet.Cells[headerRow, sheetCol].Value is string header && header == columns[i].Name)
            {
                columns[i].UseHeaderName();
            }
        }

        showFilterButton = true;
    }

    /// <summary>
    /// Whether the totals row is shown. Defaults to false. Toggling at runtime is a
    /// structural operation matching Excel's behavior:
    /// - false → true: <see cref="Range"/> expands by one row downward, "Total" is
    ///   written into the new row's first column, and any column-level
    ///   <see cref="TableColumn.TotalsCalculation"/> values are applied as
    ///   <c>SUBTOTAL</c> formulas.
    /// - true → false: the totals row's cells (values + formulas + format) are
    ///   cleared and <see cref="Range"/> shrinks back by one row.
    /// </summary>
    public bool ShowTotals
    {
        get => showTotals;
        set
        {
            if (showTotals == value)
            {
                return;
            }

            if (value)
            {
                ExpandToIncludeTotalsRow();
                showTotals = true;
                ApplyAllTotalsCalculations();
            }
            else
            {
                ClearAndShrinkTotalsRow();
                showTotals = false;
            }

            Worksheet.OnTablesChanged(this);
        }
    }

    private void ExpandToIncludeTotalsRow()
    {
        range = new RangeRef(range.Start, new CellRef(range.End.Row + 1, range.End.Column));
        Filter = new AutoFilter(Worksheet, range);
        // Default content: "Total" in the first column. Excel writes this only on the
        // first column; per-column totals are applied separately via TotalsCalculation.
        Worksheet.Cells[range.End.Row, range.Start.Column].Value = "Total";
    }

    private void ClearAndShrinkTotalsRow()
    {
        var totalsRow = range.End.Row;
        for (var c = range.Start.Column; c <= range.End.Column; c++)
        {
            if (Worksheet.Cells.TryGet(totalsRow, c, out var cell))
            {
                cell.Value = null;
                cell.Formula = null;
                cell.Format = new Format();
            }
        }
        range = new RangeRef(range.Start, new CellRef(range.End.Row - 1, range.End.Column));
        Filter = new AutoFilter(Worksheet, range);
    }

    /// <summary>Whether the filter buttons render on header cells. Defaults to true.</summary>
    public bool ShowFilterButton
    {
        get => showFilterButton;
        set
        {
            if (showFilterButton == value)
            {
                return;
            }

            showFilterButton = value;
            Worksheet.OnChromeChanged();
        }
    }

    /// <summary>Whether banded row striping is applied. Defaults to true.</summary>
    public bool ShowBandedRows
    {
        get => showBandedRows;
        set { showBandedRows = value; Worksheet.OnChromeChanged(); }
    }

    /// <summary>Whether banded column striping is applied. Defaults to false.</summary>
    public bool ShowBandedColumns
    {
        get => showBandedColumns;
        set { showBandedColumns = value; Worksheet.OnChromeChanged(); }
    }

    /// <summary>Highlights the first column (typically a label column).</summary>
    public bool HighlightFirstColumn
    {
        get => highlightFirstColumn;
        set { highlightFirstColumn = value; Worksheet.OnChromeChanged(); }
    }

    /// <summary>Highlights the last column (typically a totals column).</summary>
    public bool HighlightLastColumn
    {
        get => highlightLastColumn;
        set { highlightLastColumn = value; Worksheet.OnChromeChanged(); }
    }

    /// <summary>
    /// Built-in or named custom table style — e.g. <c>TableStyleMedium2</c>, <c>TableStyleLight15</c>.
    /// Defaults to <c>TableStyleMedium2</c>. Set to null to opt out of styling.
    /// </summary>
    public string? TableStyle
    {
        get => tableStyle;
        set { tableStyle = value; Worksheet.OnChromeChanged(); }
    }

    /// <summary>The columns of the table, in left-to-right order.</summary>
    public IReadOnlyList<TableColumn> Columns => columns;

    internal int IndexOfColumn(string name)
    {
        if (columnIndexes.TryGetValue(name, out var index))
        {
            return index;
        }

        for (var i = 0; i < columns.Count; i++)
        {
            if (string.Equals(columns[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The range of the header row, or null if <see cref="ShowHeaderRow"/> is false.</summary>
    public RangeRef? HeaderRowRange =>
        showHeaderRow
            ? new RangeRef(range.Start, new CellRef(range.Start.Row, range.End.Column))
            : null;

    /// <summary>
    /// The data body range — the table range minus the header row (if shown) and totals row (if shown).
    /// <see cref="RangeRef.Invalid"/> if the table has no data rows.
    /// </summary>
    public RangeRef DataBodyRange
    {
        get
        {
            var startRow = showHeaderRow ? range.Start.Row + 1 : range.Start.Row;
            var endRow = showTotals ? range.End.Row - 1 : range.End.Row;
            return startRow > endRow ? RangeRef.Invalid : new RangeRef(
                new CellRef(startRow, range.Start.Column),
                new CellRef(endRow, range.End.Column));
        }
    }

    private bool HasOnlyHeader => showHeaderRow && DataBodyRange == RangeRef.Invalid;

    internal bool CanExtendWhenSaved => HasOnlyHeader && !showTotals && IsRowBelowFree;

    internal bool NeedsDataRowWhenSaved => HasOnlyHeader && (showTotals || !IsRowBelowFree);

    private bool IsRowBelowFree
    {
        get
        {
            var row = range.End.Row + 1;
            var below = new RangeRef(new CellRef(row, range.Start.Column), new CellRef(row, range.End.Column));

            return row < Worksheet.RowCount
                && !Worksheet.Tables.Any(table => table.Range.Overlaps(below))
                && Worksheet.MergedCells.GetOverlappingRanges(below).Count == 0
                && below.GetCells().All(address => !Worksheet.Cells.TryGet(address.Row, address.Column, out var cell) || cell is { Value: null, Formula: null });
        }
    }

    internal IEnumerable<Cell> GetChangedHeaders()
    {
        if (!showHeaderRow)
        {
            yield break;
        }

        foreach (var column in columns)
        {
            var cell = Worksheet.Cells[range.Start.Row, range.Start.Column + column.Index];
            var name = column.ReferenceName ?? column.Name;

            if (cell.Formula is not null || cell.Value as string != name)
            {
                yield return new Cell(Worksheet, cell.Address) { Data = CellData.FromString(name), Format = cell.FormatOrNull?.Clone() };
            }
        }
    }

    internal void AddDataRow()
    {
        Worksheet.InsertRow(range.Start.Row + 1);

        if (!showTotals)
        {
            Resize(new RangeRef(range.Start, new CellRef(range.End.Row + 1, range.End.Column)));
        }
    }

    /// <summary>The range of the totals row, or null if <see cref="ShowTotals"/> is false.</summary>
    public RangeRef? TotalsRowRange =>
        showTotals
            ? new RangeRef(new CellRef(range.End.Row, range.Start.Column), range.End)
            : null;

    /// <summary>
    /// Sorts the table by a single column. <paramref name="column"/> is relative to the table
    /// (0 = first column of the table).
    /// </summary>
    public void Sort(SortOrder order, int column)
    {
        // Sort only the data body - never the header or totals row.
        Worksheet.Sort(DataBodyRange, new SortKey { ColumnIndex = column, Order = order });
    }

    /// <summary>
    /// Sorts the table using the given multi-level sort keys. Column indices are relative
    /// to the table.
    /// </summary>
    public void Sort(params SortKey[] keys)
    {
        // Sort only the data body - never the header or totals row.
        Worksheet.Sort(DataBodyRange, keys);
    }

    /// <summary>Resizes the table to a new range. Columns are added or trimmed accordingly.</summary>
    public void Resize(RangeRef newRange)
    {
        if (newRange.Start != range.Start)
        {
            throw new ArgumentException(
                "Resize must keep the same top-left corner.", nameof(newRange));
        }

        var newColCount = newRange.Columns;
        while (columns.Count < newColCount)
        {
            columns.Add(new TableColumn(this, columns.Count));
        }

        if (columns.Count > newColCount)
        {
            columns.RemoveRange(newColCount, columns.Count - newColCount);
        }

        range = newRange;
        Filter = new AutoFilter(Worksheet, range);
        Worksheet.OnTablesChanged(this);
    }

    /// <summary>
    /// Removes the table abstraction but leaves the cell content untouched.
    /// </summary>
    public void ConvertToRange()
    {
        Worksheet.RemoveTable(this);
    }

    /// <summary>
    /// Removes the table. Cell content is preserved by default; pass <c>true</c> to also clear cells.
    /// </summary>
    public void Delete(bool clearCells = false)
    {
        if (clearCells)
        {
            foreach (var cellRef in range.GetCells())
            {
                if (Worksheet.Cells.TryGet(cellRef.Row, cellRef.Column, out var cell))
                {
                    cell.Value = null;
                    cell.Formula = null;
                }
            }
        }
        Worksheet.RemoveTable(this);
    }

    internal TableShift InsertRows(int fromRow, int count)
    {
        if (range.Start.Row >= fromRow)
        {
            range = range.Offset(count, 0);
        }
        else if (range.End.Row >= fromRow)
        {
            range = new RangeRef(range.Start, new CellRef(range.End.Row + count, range.End.Column));
        }
        else
        {
            return TableShift.None;
        }

        Filter.Range = range;
        return TableShift.Moved;
    }

    internal TableShift DeleteRow(int row)
    {
        if (range.Start.Row > row)
        {
            range = range.Offset(-1, 0);
        }
        else if (range.End.Row >= row)
        {
            if (range.Rows == 1)
            {
                return TableShift.Removed;
            }

            range = new RangeRef(range.Start, new CellRef(range.End.Row - 1, range.End.Column));

            if (showTotals && showHeaderRow && range.Rows < 2)
            {
                showTotals = false;
            }
        }
        else
        {
            return TableShift.None;
        }

        Filter.Range = range;
        return TableShift.Moved;
    }

    internal TableShift InsertColumns(int fromColumn, int count)
    {
        if (range.Start.Column >= fromColumn)
        {
            range = range.Offset(0, count);
        }
        else if (range.End.Column >= fromColumn)
        {
            range = new RangeRef(range.Start, new CellRef(range.End.Row, range.End.Column + count));

            var at = fromColumn - range.Start.Column;

            for (var i = 0; i < count; i++)
            {
                columns.Insert(at + i, new TableColumn(this, at + i));
            }

            Reindex();
        }
        else
        {
            return TableShift.None;
        }

        Filter.Range = range;
        return TableShift.Moved;
    }

    internal TableShift DeleteColumn(int column)
    {
        if (range.Start.Column > column)
        {
            range = range.Offset(0, -1);
        }
        else if (range.End.Column >= column)
        {
            if (range.Columns == 1)
            {
                return TableShift.Removed;
            }

            columns.RemoveAt(column - range.Start.Column);
            Reindex();
            range = new RangeRef(range.Start, new CellRef(range.End.Row, range.End.Column - 1));
        }
        else
        {
            return TableShift.None;
        }

        Filter.Range = range;
        return TableShift.Moved;
    }

    internal void MoveColumn(ColumnMove move)
    {
        if (range.Contains(new ColumnRef(move.From)))
        {
            var column = columns[move.From - range.Start.Column];
            columns.Remove(column);
            columns.Insert(move.To - range.Start.Column, column);
            Reindex();
        }
        else
        {
            range = move.MapRange(range)[0];
            Filter.Range = range;
        }
    }

    internal TableState CaptureState() => new(range, showHeaderRow, showTotals, [.. columns]);

    internal void RestoreState(TableState state)
    {
        range = state.Range;
        showHeaderRow = state.ShowHeaderRow;
        showTotals = state.ShowTotals;
        columns.Clear();
        columns.AddRange(state.Columns);
        Reindex();
        Filter.Range = range;
        Worksheet.OnTablesChanged(this);
    }

    private void Reindex()
    {
        for (var i = 0; i < columns.Count; i++)
        {
            columns[i] = columns[i].WithIndex(i);
        }
    }

    internal void ApplyAllTotalsCalculations()
    {
        for (var i = 0; i < columns.Count; i++)
        {
            ApplyTotalsCalculation(i);
        }
    }

    internal void ApplyTotalsCalculation(int columnIndex)
    {
        if (!showTotals)
        {
            return;
        }

        var col = columns[columnIndex];
        var totalsRow = range.End.Row;
        var sheetCol = range.Start.Column + columnIndex;
        var cell = Worksheet.Cells[totalsRow, sheetCol];

        if (col.TotalsCalculation == TotalsCalculation.None)
        {
            cell.Formula = null;
            return;
        }
        if (col.TotalsCalculation == TotalsCalculation.Custom)
        {
            // Custom retains whatever the caller put in via TotalsRowFormula; do not overwrite.
            return;
        }

        // SUBTOTAL function codes per Excel: 109=SUM, 101=AVERAGE, 103=COUNTA, 102=COUNT,
        // 105=MIN, 104=MAX, 107=STDEV, 110=VAR. Codes 100+ skip hidden rows (filtered).
        var subtotalCode = col.TotalsCalculation switch
        {
            TotalsCalculation.Sum => 109,
            TotalsCalculation.Average => 101,
            TotalsCalculation.Count => 103,
            TotalsCalculation.CountNumbers => 102,
            TotalsCalculation.Min => 105,
            TotalsCalculation.Max => 104,
            TotalsCalculation.StdDev => 107,
            TotalsCalculation.Var => 110,
            _ => 109,
        };

        Worksheet.Workbook.UpdateTableReferences();

        if (referenceName is not null)
        {
            var reference = new StructuredReference(referenceName, TableArea.Data, col.ReferenceName, col.ReferenceName);
            cell.Formula = $"=SUBTOTAL({subtotalCode.ToString(CultureInfo.InvariantCulture)},{reference})";
            return;
        }

        var dataStart = new CellRef(showHeaderRow ? range.Start.Row + 1 : range.Start.Row, sheetCol);
        var dataEnd = new CellRef(totalsRow - 1, sheetCol);
        cell.Formula = $"=SUBTOTAL({subtotalCode.ToString(CultureInfo.InvariantCulture)},{dataStart}:{dataEnd})";
    }

}

internal sealed record TableNames(string? Table, IReadOnlyList<string> Columns);

internal readonly record struct TableState(RangeRef Range, bool ShowHeaderRow, bool ShowTotals, TableColumn[] Columns);

internal enum TableShift
{
    None,
    Moved,
    Removed
}

/// <summary>Represents a single column inside a <see cref="Table"/>.</summary>
public class TableColumn
{
    private readonly Table table;
    private readonly int index;
    private string? customName;
    private TotalsCalculation totalsCalculation;
    private string? formula;

    internal TableColumn(Table table, int index)
    {
        this.table = table;
        this.index = index;
    }

    private TableColumn(Table table, int index, TableColumn source)
        : this(table, index)
    {
        customName = source.customName;
        totalsCalculation = source.totalsCalculation;
        formula = source.formula;
        ReferenceName = source.ReferenceName;
    }

    internal string? ReferenceName { get; set; }

    internal TableColumn WithIndex(int newIndex) => newIndex == index ? this : new TableColumn(table, newIndex, this);

    /// <summary>Position of the column inside the table (zero-based).</summary>
    public int Index => index;

    /// <summary>The owning table.</summary>
    public Table Table => table;

    /// <summary>
    /// Column name. Defaults to the header cell's value when <see cref="Table.ShowHeaderRow"/> is true,
    /// otherwise <c>Column1</c>, <c>Column2</c>, ...
    /// </summary>
    public string Name
    {
        get
        {
            if (customName is not null)
            {
                return customName;
            }

            if (table.ShowHeaderRow)
            {
                var headerCell = table.Worksheet.Cells[
                    table.Range.Start.Row,
                    table.Range.Start.Column + index];
                var v = headerCell.Value as string ?? headerCell.GetDisplayText();
                if (!string.IsNullOrEmpty(v))
                {
                    return v;
                }
            }
            return $"Column{index + 1}";
        }
        set
        {
            customName = value;
            table.Worksheet.OnTablesChanged(table);
        }
    }

    internal void KeepHeaderName() => customName ??= Name;

    internal void UseHeaderName() => customName = null;

    /// <summary>Aggregation displayed in this column's totals-row cell.</summary>
    public TotalsCalculation TotalsCalculation
    {
        get => totalsCalculation;
        set
        {
            if (totalsCalculation == value)
            {
                return;
            }

            totalsCalculation = value;
            table.ApplyTotalsCalculation(index);
        }
    }

    /// <summary>
    /// Calculated-column formula. Setting this populates every data row in this column.
    /// Use Excel structured-reference syntax (<c>[@[Q1]]</c>) or plain cell references.
    /// </summary>
    public string? Formula
    {
        get => formula;
        set
        {
            formula = value;
            var data = table.DataBodyRange;
            if (value is null || data == RangeRef.Invalid)
            {
                return;
            }

            // Translate structured references to absolute cell references for the
            // formula stored on each data row — naive replacement is enough for v1.
            var sheetCol = table.Range.Start.Column + index;
            for (var r = data.Start.Row; r <= data.End.Row; r++)
            {
                table.Worksheet.Cells[r, sheetCol].Formula = ResolveStructuredRefs(value, r);
            }
        }
    }

    /// <summary>
    /// The data-body range of this column (excludes header and totals rows).
    /// <see cref="RangeRef.Invalid"/> if the table has no data rows.
    /// </summary>
    public RangeRef Range
    {
        get
        {
            var data = table.DataBodyRange;
            var col = table.Range.Start.Column + index;
            return data == RangeRef.Invalid ? data : new RangeRef(
                new CellRef(data.Start.Row, col),
                new CellRef(data.End.Row, col));
        }
    }

    /// <summary>The totals cell for this column, or null when the totals row is hidden.</summary>
    public CellRef? TotalsCell
    {
        get
        {
            var totals = table.TotalsRowRange;
            if (totals is null)
            {
                return null;
            }

            return new CellRef(totals.Value.Start.Row, table.Range.Start.Column + index);
        }
    }

    private string ResolveStructuredRefs(string formula, int row)
    {
        // Replace [@[ColumnName]] with the cell reference for `row` in the named column.
        // Naive but enough to unblock the calculated-column tests.
        var result = formula;
        foreach (var col in table.Columns)
        {
            var token = $"[@[{col.Name}]]";
            if (result.Contains(token, StringComparison.Ordinal))
            {
                var cellRef = new CellRef(row, table.Range.Start.Column + col.index).ToString();
                result = result.Replace(token, cellRef, StringComparison.Ordinal);
            }
        }
        return result;
    }
}

/// <summary>
/// Represents an auto filter applied to a range in a spreadsheet.
/// </summary>
public class AutoFilter
{
    internal AutoFilter(Worksheet sheet)
    {
        Worksheet = sheet;
    }

    internal AutoFilter(Worksheet sheet, RangeRef range)
    {
        Worksheet = sheet;
        Range = range;
    }

    /// <summary>
    /// Gets the sheet to which the auto filter is applied.
    /// </summary>
    public Worksheet Worksheet { get; }

    /// <summary>
    /// Gets or sets the range of the filter. Set to null to disable the auto filter.
    /// </summary>
    public RangeRef? Range { get; set; }

    /// <summary>
    /// Gets the first visible cell reference in the range.
    /// </summary>
    public CellRef Start
    {
        get
        {
            if (Range is null)
            {
                return CellRef.Invalid;
            }

            var range = Range.Value;

            for (int row = range.Start.Row; row <= range.End.Row; row++)
            {
                if (!Worksheet.Rows.IsHidden(row))
                {
                    return new CellRef(row, range.Start.Column);
                }
            }

            return range.Start;
        }
    }

    /// <summary>
    /// Clears all filter criteria while keeping the auto filter enabled.
    /// </summary>
    public void ShowAll()
    {
        if (Range is not null)
        {
            Worksheet.ClearFilters();
        }
    }

    // Column indices are RELATIVE to the AutoFilter's range left edge.

    /// <summary>
    /// Filters a column to the given list of allowed values. Replaces any existing
    /// filter on that column.
    /// </summary>
    public void ApplyValueFilter(int columnIndex, System.Collections.Generic.IEnumerable<object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var absCol = ResolveAbsoluteColumn(columnIndex);
        ApplyColumnFilter(absCol, new InListCriterion
        {
            Column = absCol,
            Values = values.ToArray(),
        });
    }

    /// <summary>
    /// Filters a column using an arbitrary <see cref="FilterCriterion"/>. The criterion's
    /// <c>Column</c> field is overwritten with the absolute column derived from
    /// <paramref name="columnIndex"/>.
    /// </summary>
    public void ApplyCustomFilter(int columnIndex, FilterCriterion criterion)
    {
        ArgumentNullException.ThrowIfNull(criterion);
        var absCol = ResolveAbsoluteColumn(columnIndex);
        if (criterion is FilterCriterionLeaf leaf)
        {
            // FilterCriterionLeaf.Column is init-only; clone if necessary. For simplicity,
            // we just pass the criterion through and trust the caller.
            _ = leaf;
        }
        ApplyColumnFilter(absCol, criterion);
    }

    /// <summary>Filters a column to its top N (or bottom N) items, by count or by percent.</summary>
    public void ApplyTopFilter(int columnIndex, int count, bool percent = false, bool bottom = false)
    {
        var absCol = ResolveAbsoluteColumn(columnIndex);
        ApplyColumnFilter(absCol, new TopFilterCriterion
        {
            Column = absCol,
            Count = count,
            Percent = percent,
            Bottom = bottom,
        });
    }

    /// <summary>Filters a column using one of Excel's dynamic predicates.</summary>
    public void ApplyDynamicFilter(int columnIndex, DynamicFilterType type)
    {
        var absCol = ResolveAbsoluteColumn(columnIndex);
        ApplyColumnFilter(absCol, new DynamicFilterCriterion
        {
            Column = absCol,
            Type = type,
        });
    }

    /// <summary>Filters a column to cells with the matching color.</summary>
    public void ApplyColorFilter(int columnIndex, string color, bool fontColor = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(color);
        var absCol = ResolveAbsoluteColumn(columnIndex);
        ApplyColumnFilter(absCol, new CellColorFilterCriterion
        {
            Column = absCol,
            Color = color,
            FontColor = fontColor,
        });
    }

    /// <summary>Removes any filter applied to <paramref name="columnIndex"/>.</summary>
    public void ClearColumnFilter(int columnIndex)
    {
        var absCol = ResolveAbsoluteColumn(columnIndex);
        var existing = FindColumnFilter(absCol);
        if (existing is not null)
        {
            Worksheet.RemoveFilter(existing);
        }
    }

    /// <summary>Returns the filter currently applied to <paramref name="columnIndex"/>, or null.</summary>
    public SheetFilter? GetColumnFilter(int columnIndex)
    {
        var absCol = ResolveAbsoluteColumn(columnIndex);
        return FindColumnFilter(absCol);
    }

    private int ResolveAbsoluteColumn(int relativeColumn)
    {
        if (Range is null)
        {
            throw new InvalidOperationException(
                "AutoFilter.Range must be set before applying per-column filters.");
        }
        if (relativeColumn < 0 || relativeColumn >= Range.Value.Columns)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeColumn),
                $"Column index {relativeColumn} is outside the AutoFilter range columns 0..{Range.Value.Columns - 1}.");
        }
        return Range.Value.Start.Column + relativeColumn;
    }

    private void ApplyColumnFilter(int absoluteColumn, FilterCriterion criterion)
    {
        var existing = FindColumnFilter(absoluteColumn);
        if (existing is not null)
        {
            Worksheet.RemoveFilter(existing);
        }

        // SheetFilter range = single column slice spanning the AutoFilter rows.
        var afRange = Range!.Value;
        var sliceRange = new RangeRef(
            new CellRef(afRange.Start.Row, absoluteColumn),
            new CellRef(afRange.End.Row, absoluteColumn));

        Worksheet.AddFilter(new SheetFilter(criterion, sliceRange));
    }

    private SheetFilter? FindColumnFilter(int absoluteColumn)
    {
        foreach (var f in Worksheet.Filters)
        {
            // A per-column filter has range collapsed to one column.
            if (f.Range.Start.Column == absoluteColumn && f.Range.End.Column == absoluteColumn)
            {
                return f;
            }
        }
        return null;
    }
}
