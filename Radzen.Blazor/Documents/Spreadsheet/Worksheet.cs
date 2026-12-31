using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

enum FormulaAdjustment
{
    AdjustRelative,
    Preserve
}

/// <summary>
/// Represents a sheet in a spreadsheet.
/// </summary>
public partial class Worksheet
{

    private int updateDepth;

    internal bool IsUpdating => updateDepth > 0;

    internal const int MaxRows = 1_048_576;

    internal const int MaxColumns = 16_384;

    /// <summary>
    /// Gets the number of rows in the sheet.
    /// </summary>
    public int RowCount
    {
        get => Rows.Count;
        private set => Rows.Count = value;
    }
    /// <summary>
    /// Gets the number of columns in the sheet.
    /// </summary>
    public int ColumnCount
    {
        get => Columns.Count;
        private set => Columns.Count = value;
    }


    /// <summary>
    /// Gets the collection of cells in the sheet.
    /// </summary>
    public CellStore Cells { get; protected set; }
    /// <summary>
    /// Gets the selection object that manages the selected cells in the sheet.
    /// </summary>
    public Selection Selection { get; }
    /// <summary>
    /// Gets the row axis for the sheet, which defines the properties of the rows.
    /// </summary>
    public Axis Rows { get; }
    /// <summary>
    /// Gets the column axis for the sheet, which defines the properties of the columns.
    /// </summary>
    public Axis Columns { get; }

    internal string? BaseColumnWidth { get; set; }
    /// <summary>
    /// Gets the store for merged cells in the sheet, which manages cell merging and unmerging.
    /// </summary>
    public MergedCellStore MergedCells { get; }
    /// <summary>
    /// Gets the validation store for the sheet, which manages data validation rules and errors.
    /// </summary>
    public ValidationStore Validation { get; }
    /// <summary>
    /// Gets the conditional formatting store for the sheet.
    /// </summary>
    public ConditionalFormatStore ConditionalFormats { get; }
    /// <summary>
    /// Gets or sets the sheet protection settings.
    /// </summary>
    public SheetProtection Protection { get; set; } = new();
    /// <summary>
    /// Gets or sets whether the sheet is displayed right to left, with column A on the right. Saved as the <c>rightToLeft</c> attribute of the xlsx sheet view.
    /// </summary>
    public bool RightToLeft { get; set; }
    /// <summary>
    /// Gets the name of the sheet.
    /// </summary>
    public string Name
    {
        get => name;
        set
        {
            if (string.Equals(name, value, StringComparison.Ordinal))
            {
                return;
            }

            var oldName = name;
            name = value;
            workbook?.OnSheetRenamed(this, oldName);
        }
    }

    private string name = "Worksheet1";
    private readonly List<Table> tables = [];

    /// <summary>
    /// Gets the list of tables associated with the sheet.
    /// </summary>
    public IReadOnlyList<Table> Tables => tables;

    private readonly List<SheetImage> images = [];

    /// <summary>
    /// Gets the list of images associated with the sheet.
    /// </summary>
    public IReadOnlyList<SheetImage> Images => images;

    internal RangeRef? AutofillPreview
    {
        get => autofillPreview;
        set
        {
            if (autofillPreview != value)
            {
                autofillPreview = value;
                AutofillPreviewChanged?.Invoke();
            }
        }
    }

    private RangeRef? autofillPreview;

    internal event Action? AutofillPreviewChanged;

    internal int? ColumnDropIndex
    {
        get => columnDropIndex;
        set
        {
            if (columnDropIndex != value)
            {
                columnDropIndex = value;
                ColumnDropIndexChanged?.Invoke();
            }
        }
    }

    private int? columnDropIndex;

    internal event Action? ColumnDropIndexChanged;

    private SheetImage? selectedImage;

    /// <summary>
    /// Gets or sets the currently selected image.
    /// </summary>
    public SheetImage? SelectedImage
    {
        get => selectedImage;
        set
        {
            if (selectedImage != value)
            {
                selectedImage = value;
                SelectedImageChanged?.Invoke();
            }
        }
    }

    internal event Action? SelectedImageChanged;

    internal event Action? ImagesChanged;

    internal event Action<IAnchoredDrawing>? DrawingGeometryChanged;

    internal void OnDrawingGeometryChanged(IAnchoredDrawing drawing) => DrawingGeometryChanged?.Invoke(drawing);

    /// <summary>
    /// Adds an image to the sheet.
    /// </summary>
    public void AddImage(SheetImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        images.Add(image);
        ImagesChanged?.Invoke();
    }

    internal bool RemoveImage(SheetImage image)
    {
        var removed = images.Remove(image);
        if (removed)
        {
            ImagesChanged?.Invoke();
        }
        return removed;
    }

    private readonly List<SheetChart> charts = [];

    /// <summary>
    /// Gets the list of charts associated with the sheet.
    /// </summary>
    public IReadOnlyList<SheetChart> Charts => charts;

    private SheetChart? selectedChart;

    /// <summary>
    /// Gets or sets the currently selected chart.
    /// </summary>
    public SheetChart? SelectedChart
    {
        get => selectedChart;
        set
        {
            if (selectedChart != value)
            {
                selectedChart = value;
                SelectedChartChanged?.Invoke();
            }
        }
    }

    internal event Action? SelectedChartChanged;

    internal event Action? ChartsChanged;

    /// <summary>
    /// Adds a chart to the sheet.
    /// </summary>
    public void AddChart(SheetChart chart)
    {
        charts.Add(chart);
        ChartsChanged?.Invoke();
    }

    /// <summary>
    /// Removes a chart from the sheet.
    /// </summary>
    public bool RemoveChart(SheetChart chart)
    {
        var removed = charts.Remove(chart);
        if (removed)
        {
            if (selectedChart == chart)
            {
                SelectedChart = null;
            }

            ChartsChanged?.Invoke();
        }

        return removed;
    }

    private readonly HashSet<int> filteredColumns = [];

    internal IReadOnlySet<int> FilteredColumns => filteredColumns;

    /// <summary>
    /// Gets the registry of formula functions available in the sheet.
    /// </summary>
    public FunctionStore FunctionRegistry { get; internal set; } = new();

    /// <summary>
    /// Gets the defined names scoped to this sheet. The key is the name and the value is the reference or
    /// expression it refers to, written as a formula without the leading equals sign. Formulas in this sheet
    /// resolve a name here before <see cref="Spreadsheet.Workbook.DefinedNames"/>; formulas in other sheets do not see it.
    /// </summary>
    public IDictionary<string, string> DefinedNames { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    internal HashSet<string> HiddenDefinedNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    private Workbook? workbook;

    internal Workbook? CreatedWorkbook => workbook;

    /// <summary>
    /// Gets the workbook that contains this sheet.
    /// </summary>
    public Workbook Workbook
    {
        get => workbook ??= new Workbook(this);
        internal set => workbook = value;
    }

    internal CultureInfo Culture => Workbook.Culture;

    /// <summary>
    /// Returns true if the cell at the given address is editable (either protection is off or the cell is unlocked).
    /// </summary>
    public bool IsCellEditable(CellRef address)
    {
        if (!Protection.IsProtected)
        {
            return true;
        }

        return Cells.TryGet(address.Row, address.Column, out var cell) && !cell.Format.IsLocked;
    }

    /// <summary>
    /// Adds a table to the sheet.
    /// </summary>
    /// <param name="name">Unique table name (used in structured references like <c>=SUM(Sales[Amount])</c>).</param>
    /// <param name="range">The cell range covered by the table.</param>
    /// <param name="hasHeaders">When true, the first row of <paramref name="range"/> is treated as the header row.</param>
    /// <param name="totalsRowShown">When true, the last row of <paramref name="range"/> is treated as the totals row. Used by the XLSX reader; new tables typically toggle this via <see cref="Table.ShowTotals"/>.</param>
    /// <returns>The created <see cref="Table"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="range"/> is invalid or the name is already in use.</exception>
    public Table AddTable(string name, RangeRef range, bool hasHeaders = true, bool totalsRowShown = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        if (Workbook.FindTableByName(name, this) is not null)
        {
            throw new ArgumentException($"A table named '{name}' already exists in the workbook.", nameof(name));
        }

        return AddLoadedTable(name, range, hasHeaders, totalsRowShown);
    }

    internal Table AddLoadedTable(string name, RangeRef range, bool hasHeaders, bool totalsRowShown)
    {
        if (range == RangeRef.Invalid || range.Rows == 0 || range.Columns == 0)
        {
            throw new ArgumentException("Invalid range for Table.");
        }

        var table = new Table(this, name, range, hasHeaders, totalsRowShown);
        tables.Add(table);
        OnTablesChanged(table);
        return table;
    }

    /// <summary>
    /// Removes a table abstraction. Cell content is left in place.
    /// </summary>
    public bool RemoveTable(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);

        if (!tables.Contains(table))
        {
            return false;
        }

        Workbook.ReplaceTableReferences(table);
        tables.Remove(table);
        OnTablesChanged(table);
        return true;
    }

    private void ShiftStructures(int index, int count, bool isRow)
    {
        ShiftTables(table => count > 0
            ? (isRow ? table.InsertRows(index, count) : table.InsertColumns(index, count))
            : (isRow ? table.DeleteRow(index) : table.DeleteColumn(index)));

        RangeRef? MapRange(RangeRef range) => ShiftRange(range, index, count, isRow);

        AutoFilter.Range = ShiftRange(AutoFilter.Range, index, count, isRow);

        ShiftFilters(index, count, isRow);

        if (ConditionalFormats.Shift(MapRange))
        {
            OnChromeChanged();
        }

        Validation.Shift(MapRange);

        var shift = new AxisShift(index, count, isRow);

        void ShiftAnchor(CellAnchor? anchor)
        {
            if (anchor is null)
            {
                return;
            }

            if (isRow)
            {
                anchor.Row = Math.Max(0, shift.Map(anchor.Row));
            }
            else
            {
                anchor.Column = Math.Max(0, shift.Map(anchor.Column));
            }
        }

        foreach (var image in images)
        {
            ShiftAnchor(image.From);
            ShiftAnchor(image.To);
        }

        if (images.Count > 0)
        {
            ImagesChanged?.Invoke();
        }

        foreach (var chart in charts)
        {
            ShiftAnchor(chart.From);
            ShiftAnchor(chart.To);
        }

        AdjustRulesAndCharts(shift);
    }

    internal void MoveReferences(RangeRef source, CellRef destination)
    {
        var rows = destination.Row - source.Start.Row;
        var columns = destination.Column - source.Start.Column;
        var end = new CellRef(source.Rows == RowCount ? MaxRows - 1 : source.End.Row, source.Columns == ColumnCount ? MaxColumns - 1 : source.End.Column);
        var move = new RangeMove(new RangeRef(source.Start, end), rows, columns);

        AdjustRulesAndCharts(move);

        Workbook.AdjustFormulas(this, move, Workbook.GetFormulasThatUse(this, source, source.Offset(rows, columns)));
    }

    private void AdjustRulesAndCharts(IReferenceShift shift)
    {
        foreach (var (owner, rule) in Workbook.GetValidationRules(this))
        {
            rule.Formula1 = Workbook.AdjustReference(rule.Formula1, owner, this, shift);
            rule.Formula2 = Workbook.AdjustReference(rule.Formula2, owner, this, shift);
        }

        foreach (var sheet in Workbook.Sheets)
        {
            var seriesChanged = false;

            foreach (var series in sheet.Charts.SelectMany(chart => chart.Series))
            {
                var categories = Workbook.AdjustReference(series.Categories, sheet, this, shift);
                var values = Workbook.AdjustReference(series.Values, sheet, this, shift);
                var name = Workbook.AdjustReference(series.Name, sheet, this, shift);

                seriesChanged |= !ReferenceEquals(categories, series.Categories) || !ReferenceEquals(values, series.Values) || !ReferenceEquals(name, series.Name);

                series.Categories = categories;
                series.Values = values;
                series.Name = name;
            }

            if (seriesChanged && sheet != this)
            {
                sheet.ChartsChanged?.Invoke();
            }
        }

        if (charts.Count > 0)
        {
            ChartsChanged?.Invoke();
        }
    }

    internal void OnChartsChanged() => ChartsChanged?.Invoke();

    private void ShiftFilters(int index, int count, bool isRow)
    {
        if (filters.Count == 0)
        {
            return;
        }

        int? MapColumn(int column) =>
            count > 0 ? (column >= index ? column + count : column) :
            column == index ? null :
            column > index ? column + count : column;

        var shifter = isRow ? null : new FilterColumnShifter(MapColumn);

        for (var i = filters.Count - 1; i >= 0; i--)
        {
            var filter = filters[i];
            var moved = ShiftRange(filter.Range, index, count, isRow);

            if (moved is null)
            {
                filters.RemoveAt(i);
                continue;
            }

            if (shifter is not null)
            {
                shifter.Removed = false;
                filter.Criterion.Accept(shifter);

                if (shifter.Removed)
                {
                    filters.RemoveAt(i);
                    continue;
                }
            }

            filter.Range = moved.Value;
        }
    }

    private sealed class FilterColumnShifter(Func<int, int?> map) : FilterCriterionVisitorBase
    {
        public bool Removed { get; set; }

        private int Map(int column)
        {
            var mapped = map(column);
            Removed |= mapped is null;
            return mapped ?? column;
        }

        protected override void DefaultVisit(FilterCriterion criterion)
        {
            if (criterion is FilterCriterionLeaf leaf)
            {
                leaf.Column = Map(leaf.Column);
            }
        }

        public override void Visit(TopFilterCriterion criterion)
        {
            ArgumentNullException.ThrowIfNull(criterion);
            criterion.Column = Map(criterion.Column);
        }

        public override void Visit(DynamicFilterCriterion criterion)
        {
            ArgumentNullException.ThrowIfNull(criterion);
            criterion.Column = Map(criterion.Column);
        }

        public override void Visit(CellColorFilterCriterion criterion)
        {
            ArgumentNullException.ThrowIfNull(criterion);
            criterion.Column = Map(criterion.Column);
        }
    }

    internal void RestoreTable(Table table)
    {
        if (tables.Contains(table))
        {
            return;
        }

        tables.Add(table);
        OnTablesChanged(table);
    }

    private void ShiftTables(Func<Table, TableShift> shift)
    {
        var changed = false;

        for (var i = tables.Count - 1; i >= 0; i--)
        {
            var result = shift(tables[i]);

            if (result == TableShift.None)
            {
                continue;
            }

            Workbook.OnTableChanged(tables[i]);
            changed = true;

            if (result == TableShift.Removed)
            {
                tables.RemoveAt(i);
            }
        }

        if (changed)
        {
            OnTablesChanged();
        }
    }

    private static RangeRef? ShiftRange(RangeRef? value, int index, int count, bool isRow)
    {
        if (value is null)
        {
            return null;
        }

        var range = value.Value;
        var start = isRow ? range.Start.Row : range.Start.Column;
        var end = isRow ? range.End.Row : range.End.Column;

        if (count < 0 && start <= index && end >= index)
        {
            if (start == end)
            {
                return null;
            }

            return isRow
                ? new RangeRef(range.Start, new CellRef(range.End.Row + count, range.End.Column))
                : new RangeRef(range.Start, new CellRef(range.End.Row, range.End.Column + count));
        }

        if (start >= index && (count > 0 || start > index))
        {
            return isRow ? range.Offset(count, 0) : range.Offset(0, count);
        }

        if (count > 0 && end >= index)
        {
            return isRow
                ? new RangeRef(range.Start, new CellRef(range.End.Row + count, range.End.Column))
                : new RangeRef(range.Start, new CellRef(range.End.Row, range.End.Column + count));
        }

        return range;
    }

    /// <summary>
    /// Raised when sheet chrome (table styling, custom cell types, validation, auto filter)
    /// changes and dependent cell views must refresh.
    /// </summary>
    public event Action? ChromeChanged;

    internal void OnTablesChanged(Table table)
    {
        Workbook.OnTableChanged(table);
        OnTablesChanged();
    }

    internal void OnTablesChanged()
    {
        Workbook.OnTablesChanged();
        OnChromeChanged();
    }

    internal void OnChromeChanged()
    {
        ChromeChanged?.Invoke();
    }

    /// <summary>
    /// Gets the table containing the cell at the given row/column, or null if none.
    /// </summary>
    public Table? GetTableContaining(int row, int column)
    {
        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i].Range.Contains(row, column))
            {
                return tables[i];
            }
        }
        return null;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Worksheet"/> class with the specified number of rows and columns.
    /// </summary>
    /// <param name="rows"></param>
    /// <param name="columns"></param>
    public Worksheet(int rows, int columns)
    {
        Rows = new(22, rows);
        Columns = new(100, columns);
        Selection = new(this);
        MergedCells = new();
        Cells = new CellStore(this);
        Validation = new ValidationStore(this);
        ConditionalFormats = new();
        AutoFilter = new(this);
    }

    internal CellRef Clamp(CellRef address)
    {
        var row = Math.Max(0, Math.Min(RowCount - 1, address.Row));
        var column = Math.Max(0, Math.Min(ColumnCount - 1, address.Column));
        return new CellRef(row, column);
    }

    internal CellRef FirstVisibleCell()
    {
        return new CellRef(Rows.NextVisible(0, 1, 0), Columns.NextVisible(0, 1, 0));
    }

    internal IReadOnlyList<Cell> EvaluateFormula(Cell cell, Recalculation recalculation)
    {
        var tree = cell.FormulaSyntaxTree;

        if (tree is null)
        {
            return [];
        }

        if (tree.Errors.Count > 0)
        {
            cell.Data = CellData.FromError(CellError.Name);
        }
        else
        {
            Workbook.IsEvaluating = true;
            try
            {
                var visitor = new FormulaEvaluator(this, cell, recalculation);
                var eval = visitor.Evaluate(tree.Root);

                if (visitor.Missing.Count > 0)
                {
                    return visitor.Missing;
                }

                if (eval.IsEmpty)
                {
                    eval = CellData.FromNumber(0d);
                }

                cell.Data = eval;
            }
            finally
            {
                Workbook.IsEvaluating = false;
            }
        }

        cell.OnChanged();

        return [];
    }

    internal CellData EvaluateExpression(string expression)
    {
        var tree = FormulaParser.Parse(expression);

        if (tree.Errors.Count > 0)
        {
            return CellData.FromError(CellError.Name);
        }

        var context = new Cell(this, new CellRef(0, 0));
        var visitor = new FormulaEvaluator(this, context);
        return visitor.Evaluate(tree.Root);
    }

    internal void OnCellValueChanged(Cell cell)
    {
        if (Workbook.IsEvaluating)
        {
            return;
        }

        Workbook.OnCellValueChanged(cell);

        cell.OnChanged();
    }

    internal void OnCellFormulaChanged(Cell cell)
    {
        Workbook.OnCellFormulaChanged(cell);
    }

    internal void RefreshCells(RangeRef range, bool validate = false)
    {
        foreach (var cellRef in range.GetCells())
        {
            if (Cells.TryGet(cellRef.Row, cellRef.Column, out var cell))
            {
                if (validate)
                {
                    cell.Validate();
                }

                cell.OnChanged();
            }
        }
    }

    /// <summary>
    /// Begins an update operation on the sheet, suspending formula evaluation until the
    /// matching <see cref="EndUpdate"/>. Calls nest: evaluation resumes only when the
    /// outermost <see cref="EndUpdate"/> runs.
    /// </summary>
    public void BeginUpdate()
    {
        updateDepth++;
    }

    /// <summary>
    /// Ends an update operation. When this balances the outermost <see cref="BeginUpdate"/>,
    /// all formulas are re-evaluated once and pending changes are flushed. An unmatched call
    /// (no open update) is a no-op.
    /// </summary>
    public void EndUpdate()
    {
        if (updateDepth == 0)
        {
            return;
        }

        updateDepth--;

        if (updateDepth > 0)
        {
            return;
        }

        Workbook.OnUpdateEnded(this);

        Selection.TriggerPendingChange();
    }

    /// <summary>
    /// Runs <paramref name="action"/> inside a single update batch: formula evaluation is
    /// suspended for the duration and runs once afterwards, even if <paramref name="action"/>
    /// throws. Nests safely with other batches and direct Begin/EndUpdate calls.
    /// </summary>
    public void Batch(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        BeginUpdate();
        try
        {
            action();
        }
        finally
        {
            EndUpdate();
        }
    }

    /// <summary>
    /// Runs <paramref name="func"/> inside a single update batch and returns its result.
    /// Formula evaluation is suspended for the duration and runs once afterwards, even if
    /// <paramref name="func"/> throws. Nests safely with other batches.
    /// </summary>
    public T Batch<T>(Func<T> func)
    {
        ArgumentNullException.ThrowIfNull(func);

        BeginUpdate();
        try
        {
            return func();
        }
        finally
        {
            EndUpdate();
        }
    }

    internal string GetDelimitedString(RangeRef range, string rowDelimiter = "\n", string cellDelimiter = "\t")
    {
        ArgumentNullException.ThrowIfNull(rowDelimiter);
        ArgumentNullException.ThrowIfNull(cellDelimiter);
        if (range == RangeRef.Invalid || range.Rows == 0 || range.Columns == 0)
        {
            return string.Empty;
        }

        var result = StringBuilderCache.Acquire();

        for (var row = range.Start.Row; row <= range.End.Row; row++)
        {
            for (var column = range.Start.Column; column <= range.End.Column; column++)
            {
                if (column > range.Start.Column)
                {
                    result.Append(cellDelimiter);
                }

                if (Cells.TryGet(row, column, out var cell))
                {
                    var value = cell.GetValue() ?? string.Empty;

                    result.Append(value.Replace(rowDelimiter, " ", StringComparison.Ordinal)
                        .Replace(cellDelimiter, " ", StringComparison.Ordinal));
                }
            }

            result.Append(rowDelimiter);
        }

        if (result.Length >= rowDelimiter.Length)
        {
            result.Length -= rowDelimiter.Length;
        }
        return result.ToString();
    }

    internal void InsertDelimitedString(CellRef address, string value, string cellDelimiter = "\t")
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(cellDelimiter);
        var rows = SplitRows(value);

        var rowCount = Math.Min(rows.Length, RowCount - address.Row);

        for (var rowIndex = 0; rowIndex < rowCount; rowIndex++)
        {
            var cells = rows[rowIndex].Split([cellDelimiter], StringSplitOptions.None);
            var columnCount = Math.Min(cells.Length, ColumnCount - address.Column);

            for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
            {
                var cell = Cells[address.Row + rowIndex, address.Column + columnIndex];
                cell.SetValue(cells[columnIndex]);
            }
        }
    }

    internal static string[] SplitRows(string value)
    {
        if (value.EndsWith("\r\n", StringComparison.Ordinal))
        {
            value = value[..^2];
        }

        return value.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
    }

    /// <summary>
    /// Deletes the specified column and shifts cells left. Updates formulas and decreases column count.
    /// </summary>
    /// <param name="columnIndex"></param>
    public void DeleteColumn(int columnIndex)
    {
        if (columnIndex < 0 || columnIndex >= ColumnCount)
        {
            throw new ArgumentOutOfRangeException(nameof(columnIndex));
        }

        DeleteColumns(columnIndex, columnIndex);
    }

    internal void DeleteColumns(int startIndex, int endIndex) => Batch(() => DeleteColumnsCore(startIndex, endIndex));

    private void DeleteColumnsCore(int startIndex, int endIndex)
    {
        var count = endIndex - startIndex + 1;

        Workbook.RemoveTableColumnReferences(this, startIndex, endIndex);

        RemoveFormulaCells(cell => cell.Address.Column >= startIndex && cell.Address.Column <= endIndex);

        Cells.ShiftColumnsLeft(startIndex, count);

        Columns.ShiftUp(startIndex, count);

        for (var column = endIndex; column >= startIndex; column--)
        {
            MergedCells.ShiftColumnsLeft(column);

            ShiftStructures(column, -1, isRow: false);
        }

        Workbook.AdjustFormulas(this, new AxisShift(startIndex, -count, IsRow: false));

        ColumnCount -= count;

        if (Selection.Cell != CellRef.Invalid && Selection.Cell.Column >= startIndex && Selection.Cell.Column < ColumnCount)
        {
            Selection.NotifyContentChanged();
        }
    }

    /// <summary>
    /// Deletes the specified row and shifts cells up. Updates formulas and decreases row count.
    /// </summary>
    /// <param name="rowIndex"></param>
    public void DeleteRow(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= RowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(rowIndex));
        }

        DeleteRows(rowIndex, rowIndex);
    }

    internal void DeleteRows(int startIndex, int endIndex) => Batch(() => DeleteRowsCore(startIndex, endIndex));

    private void DeleteRowsCore(int startIndex, int endIndex)
    {
        var count = endIndex - startIndex + 1;

        RemoveFormulaCells(cell => cell.Address.Row >= startIndex && cell.Address.Row <= endIndex);

        Cells.ShiftRowsUp(startIndex, count);

        Rows.ShiftUp(startIndex, count);

        for (var row = endIndex; row >= startIndex; row--)
        {
            MergedCells.ShiftRowsUp(row);

            ShiftStructures(row, -1, isRow: true);
        }

        Workbook.AdjustFormulas(this, new AxisShift(startIndex, -count, IsRow: true));

        RowCount -= count;

        if (Selection.Cell != CellRef.Invalid && Selection.Cell.Row >= startIndex && Selection.Cell.Row < RowCount)
        {
            Selection.NotifyContentChanged();
        }
    }

    /// <summary>
    /// Moves a column to another position. The columns between the two positions shift by one and formulas follow their cells.
    /// </summary>
    /// <param name="fromIndex">The zero-based index of the column to move.</param>
    /// <param name="toIndex">The zero-based index of the column after the move.</param>
    /// <exception cref="InvalidOperationException">Thrown when the move would split a table, an auto filter or merged cells.</exception>
    public void MoveColumn(int fromIndex, int toIndex)
    {
        ValidateColumnIndex(fromIndex, nameof(fromIndex));
        ValidateColumnIndex(toIndex, nameof(toIndex));

        if (!CanMoveColumn(fromIndex, toIndex))
        {
            throw new InvalidOperationException("The column cannot be moved because this would split a table, an auto filter or merged cells.");
        }

        if (fromIndex != toIndex)
        {
            Batch(() => MoveColumnCore(new ColumnMove(fromIndex, toIndex)));
        }
    }

    private IEnumerable<IAnchoredDrawing> Drawings => images.Concat<IAnchoredDrawing>(charts);

    internal bool AllowsMovingColumns =>
        !Protection.IsActionBlocked(SheetAction.InsertColumns) && !Protection.IsActionBlocked(SheetAction.DeleteColumns);

    internal void ValidateColumnIndex(int index, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ColumnCount, name);
    }

    internal bool CanMoveColumn(int fromIndex, int toIndex)
    {
        var move = new ColumnMove(fromIndex, toIndex);

        return fromIndex == toIndex ||
            !MergedCells.Ranges.Any(range => range.Columns > 1 && (range.Contains(new ColumnRef(fromIndex)) || move.Splits(range))) &&
            !tables.Any(table => move.Splits(table.Range)) &&
            (AutoFilter.Range is not { } autoFilterRange || !move.Splits(autoFilterRange));
    }

    internal void MoveColumnCore(ColumnMove move)
    {
        Cells.MoveColumn(move);
        Columns.Move(move);
        MergedCells.MoveColumn(move);

        foreach (var table in tables)
        {
            table.MoveColumn(move);
            Workbook.OnTableChanged(table);
        }

        if (AutoFilter.Range is { } autoFilterRange)
        {
            AutoFilter.Range = move.MapRange(autoFilterRange)[0];
        }

        var shifter = new FilterColumnShifter(column => move.Map(column));

        foreach (var filter in filters)
        {
            filter.Range = move.MapRange(filter.Range)[0];
            filter.Criterion.Accept(shifter);
        }

        ConditionalFormats.MoveColumn(move);
        Validation.MoveColumn(move);

        foreach (var drawing in Drawings)
        {
            var columns = new RangeRef(new CellRef(0, drawing.From.Column), new CellRef(0, Math.Max(drawing.From.Column, drawing.To?.Column ?? 0)));
            var offset = move.MapRange(columns)[0].Start.Column - drawing.From.Column;

            drawing.From.Column += offset;
            drawing.To?.Column += offset;
        }

        if (images.Count > 0)
        {
            ImagesChanged?.Invoke();
        }

        AdjustRulesAndCharts(move);

        Workbook.AdjustFormulas(this, move);

        OnTablesChanged();

        Selection.NotifyContentChanged();
    }

    internal Action CaptureRanges()
    {
        var restoreRows = Rows.Capture();
        var restoreColumns = Columns.Capture();
        var mergedRanges = MergedCells.Ranges.ToList();
        var tableStates = tables.Select(table => (table, state: table.CaptureState())).ToList();
        var autoFilterRange = AutoFilter.Range;
        var filterRanges = filters.Select(filter => (filter, filter.Range)).ToList();
        var restoreFormats = ConditionalFormats.Capture();
        var restoreValidation = Validation.Capture();
        var customTypes = Cells.GetCustomTypes();
        var anchors = Drawings.Select(drawing => (drawing, from: drawing.From.Clone(), to: drawing.To?.Clone())).ToList();

        return () =>
        {
            restoreRows();
            restoreColumns();
            MergedCells.Restore(mergedRanges);

            foreach (var (table, state) in tableStates)
            {
                RestoreTable(table);
                table.RestoreState(state);
            }

            AutoFilter.Range = autoFilterRange;

            filters.Clear();

            foreach (var (filter, range) in filterRanges)
            {
                filters.Add(filter);
                filter.Range = range;
            }

            restoreFormats();
            restoreValidation();
            Cells.RestoreCustomTypes(customTypes);

            foreach (var (drawing, from, to) in anchors)
            {
                drawing.From = from.Clone();
                drawing.To = to?.Clone();
            }

            ImagesChanged?.Invoke();
            ChartsChanged?.Invoke();
            OnChromeChanged();
        };
    }

    private void RemoveFormulaCells(Predicate<Cell> isRemoved)
    {
        foreach (var cell in Cells.GetPopulatedCells())
        {
            if (cell.Formula is not null && isRemoved(cell))
            {
                Workbook.OnFormulaCellRemoved(cell);
            }
        }
    }


    internal static string AdjustFormulaForCopy(string formula, int rowDelta, int colDelta)
    {
        return AdjustParsedFormulaForCopy(formula, FormulaParser.Parse(formula), rowDelta, colDelta);
    }

    internal static string AdjustParsedFormulaForCopy(string formula, FormulaSyntaxTree tree, int rowDelta, int colDelta)
    {
        if (tree.Errors.Count > 0)
        {
            return formula;
        }

        return FormulaRewriter.Rewrite(formula, tree, token =>
        {
            var addr = token.Address;
            var newRow = addr.IsRowAbsolute ? addr.Row : addr.Row + rowDelta;
            var newCol = addr.IsColumnAbsolute ? addr.Column : addr.Column + colDelta;
            return new CellRef(newRow, newCol) { Worksheet = addr.Worksheet };
        });
    }

    internal void PasteRange(Worksheet sourceSheet, RangeRef source, CellRef destinationStart, FormulaAdjustment adjustment)
    {
        if (source == RangeRef.Invalid)
        {
            return;
        }

        var rowDelta = destinationStart.Row - source.Start.Row;
        var colDelta = destinationStart.Column - source.Start.Column;

        List<Cell> cells;

        BeginUpdate();
        try
        {
            cells = PasteRangeCore(sourceSheet, source, rowDelta, colDelta, adjustment);
        }
        finally
        {
            EndUpdate();
        }

        foreach (var cell in cells)
        {
            cell.OnChanged();
        }
    }

    private List<Cell> PasteRangeCore(Worksheet sourceSheet, RangeRef source, int rowDelta, int colDelta, FormulaAdjustment adjustment)
    {
        var cells = new List<Cell>();

        for (var row = 0; row < source.Rows; row++)
        {
            for (var column = 0; column < source.Columns; column++)
            {
                var sr = rowDelta > 0 ? source.End.Row - row : source.Start.Row + row;
                var sc = colDelta > 0 ? source.End.Column - column : source.Start.Column + column;
                var dr = sr + rowDelta;
                var dc = sc + colDelta;

                if (dr < 0 || dr >= RowCount || dc < 0 || dc >= ColumnCount)
                {
                    continue;
                }

                if (!sourceSheet.Cells.TryGet(sr, sc, out var srcCell))
                {
                    // Empty source cells blank the destination, like Excel.
                    if (Cells.TryGet(dr, dc, out var existing))
                    {
                        existing.Clear();
                        cells.Add(existing);
                    }
                    continue;
                }

                var adjusted = !string.IsNullOrEmpty(srcCell.Formula) && adjustment != FormulaAdjustment.Preserve
                    ? AdjustFormulaForCopy(srcCell.Formula!, rowDelta, colDelta)
                    : null;

                var dstCell = Cells[dr, dc];
                dstCell.CopyFrom(srcCell.Clone(), adjusted);
                cells.Add(dstCell);
            }
        }

        return cells;
    }

    /// <summary>
    /// Inserts one or more rows at the specified index and shifts existing cells down. Updates formulas and increases row count.
    /// </summary>
    public void InsertRow(int rowIndex, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rowIndex, RowCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        Batch(() => InsertRowCore(rowIndex, count));
    }

    private void InsertRowCore(int rowIndex, int count)
    {
        // Sparse shift - O(populated cells) instead of O(rows x columns)
        Cells.ShiftRowsDown(rowIndex, count);

        Rows.ShiftDown(rowIndex, count);

        MergedCells.ShiftRowsDown(rowIndex, count);

        ShiftStructures(rowIndex, count, isRow: true);

        Workbook.AdjustFormulas(this, new AxisShift(rowIndex, count, IsRow: true));

        // Increase the row count last so the axis change event fires after every shift
        // is in place. Doing it first would re-render the grid (and the selection overlay)
        // against intermediate geometry with nothing re-rendering afterwards.
        RowCount += count;

        // The selection stays at the same address, but if it sits at or below the insert
        // point a different cell now occupies it - notify so the formula bar re-reads.
        if (Selection.Cell != CellRef.Invalid && Selection.Cell.Row >= rowIndex)
        {
            Selection.NotifyContentChanged();
        }
    }

    /// <summary>
    /// Inserts one or more columns at the specified index and shifts existing cells right. Updates formulas and increases column count.
    /// </summary>
    public void InsertColumn(int columnIndex, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(columnIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columnIndex, ColumnCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        Batch(() => InsertColumnCore(columnIndex, count));
    }

    private void InsertColumnCore(int columnIndex, int count)
    {
        // Sparse shift - O(populated cells) instead of O(rows x columns)
        Cells.ShiftColumnsRight(columnIndex, count);

        Columns.ShiftDown(columnIndex, count);

        MergedCells.ShiftColumnsRight(columnIndex, count);

        ShiftStructures(columnIndex, count, isRow: false);

        Workbook.AdjustFormulas(this, new AxisShift(columnIndex, count, IsRow: false));

        // Increase the column count last so the axis change event fires after every shift
        // is in place. Doing it first would re-render the grid (and the selection overlay)
        // against intermediate geometry with nothing re-rendering afterwards.
        ColumnCount += count;

        // The selection stays at the same address, but if it sits at or after the insert
        // point a different cell now occupies it - notify so the formula bar re-reads.
        if (Selection.Cell != CellRef.Invalid && Selection.Cell.Column >= columnIndex)
        {
            Selection.NotifyContentChanged();
        }
    }
    /// <summary>
    /// Checks if all cells in the specified range are editable.
    /// </summary>
    /// <param name="range">The range of cells to validate.</param>
    /// <returns><c>true</c> if the entire range can be modified; otherwise, <c>false</c>.</returns>
    public bool IsRangeEditable(RangeRef range)
    {
        if (!Protection.IsProtected)
        {
            return true;
        }

        for (int r = range.Start.Row; r <= range.End.Row; r++)
        {
            for (int c = range.Start.Column; c <= range.End.Column; c++)
            {
                if (!IsCellEditable(new CellRef(r, c)))
                {
                    return false;
                }
            }
        }

        return true;
    }
}