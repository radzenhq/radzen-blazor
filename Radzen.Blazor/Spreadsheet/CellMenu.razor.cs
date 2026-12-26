using Microsoft.AspNetCore.Components;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Represents a cell menu in a spreadsheet.
/// </summary>
public partial class CellMenu : ComponentBase
{
    /// <summary>
    /// The parent spreadsheet component.
    /// </summary>
    [CascadingParameter]
    public ISpreadsheet? Spreadsheet { get; set; }

    /// <summary>
    /// Represents the sheet containing the cell menu.
    /// </summary>
    [Parameter]
    public Worksheet Worksheet { get; set; } = default!;

    /// <summary>
    /// Represents the row index of the cell menu.
    /// </summary>
    [Parameter]
    public int Row { get; set; }

    /// <summary>
    /// Represents the column index of the cell menu.
    /// </summary>
    [Parameter]
    public int Column { get; set; }

    /// <summary>
    /// Invoked the user clicks the cancel button in the cell menu.
    /// </summary>
    [Parameter]
    public EventCallback Cancel { get; set; }

    /// <summary>
    /// Invoked the user clicks the apply button in the cell menu.
    /// </summary>
    [Parameter]
    public EventCallback<SheetFilter?> Apply { get; set; }

    /// <summary>
    /// Invoked when the user clicks the sort ascending option in the cell menu.
    /// </summary>
    [Parameter]
    public EventCallback SortAscending { get; set; }

    /// <summary>
    /// Invoked when the user clicks the sort descending option in the cell menu.
    /// </summary>
    [Parameter]
    public EventCallback SortDescending { get; set; }

    /// <summary>
    /// Invoked when the user clicks the clear filter option in the cell menu.
    /// </summary>
    [Parameter]
    public EventCallback Clear { get; set; }

    /// <summary>
    /// Invoked when the user clicks the custom filter option in the cell menu.
    /// </summary>
    [Parameter]
    public EventCallback CustomFilter { get; set; }

    /// <summary>
    /// The values to list instead of the values of the sheet's cells.
    /// </summary>
    [Parameter]
    public IReadOnlyList<object?>? Data { get; set; }

    private readonly HashSet<object?> selectedFilterValues = [];
    private HashSet<object?> initialFilterValues = [];
    private List<(string Text, object? Value)>? cachedAvailableValues;
    private bool? cachedShowBlank;

    /// <inheritdoc />
    public override async Task SetParametersAsync(ParameterView parameters)
    {
        var didRowChange = parameters.TryGetValue<int>(nameof(Row), out var row) && Row != row;
        var didColumnChange = parameters.TryGetValue<int>(nameof(Column), out var column) && Column != column;
        var didSheetChange = parameters.TryGetValue<Worksheet>(nameof(Worksheet), out var sheet) && Worksheet != sheet;
        var didDataChange = parameters.TryGetValue<IReadOnlyList<object?>?>(nameof(Data), out var data) && Data != data;

        await base.SetParametersAsync(parameters);

        if (didRowChange || didColumnChange || didSheetChange || didDataChange)
        {
            InvalidateCache();
            InitializeSelectedFilterValues();
        }
    }

    private void InvalidateCache()
    {
        cachedAvailableValues = null;
        cachedShowBlank = null;
    }

    private void InitializeSelectedFilterValues()
    {
        selectedFilterValues.Clear();

        var columnFilters = Worksheet.Filters.Where(filter => filter.Range.Contains(Row, Column) && filter.Column == Column &&
            (Data is not null || !filter.IsExternal)).ToList();

        if (Data is not null)
        {
            SelectValuesOfData(columnFilters.ConvertAll(filter => filter.Criterion));
        }
        else if (columnFilters.Count != 0)
        {
            var range = GetActiveFilterRange();

            if (range != RangeRef.Invalid)
            {
                for (var row = range.Start.Row + 1; row <= range.End.Row; row++)
                {
                    if (columnFilters.All(filter => filter.Criterion.Matches(Worksheet, row)))
                    {
                        selectedFilterValues.Add(GetFilterValue(Worksheet.Cells[row, Column]));
                    }
                }
            }
        }
        else
        {
            var availableValues = LoadAvailableValues();

            foreach (var (_, Value) in availableValues)
            {
                selectedFilterValues.Add(Value);
            }
            
            if (ShouldShowBlankOption())
            {
                selectedFilterValues.Add(null);
            }
        }

        initialFilterValues = [.. selectedFilterValues];
    }

    private void SelectValuesOfData(List<FilterCriterion> criteria)
    {
        var listed = new InListCriterion { Values = [.. Data!, .. Data!.OfType<DateTime>().Select(date => (object)date.ToNumber())] };
        var listedDates = new InListCriterion { Values = [.. Data!.Where(value => value is DateTime)] };

        var unlisted = criteria.OfType<InListCriterion>()
            .SelectMany(criterion => criterion.Values.Concat(criterion.DateGroups))
            .Where(value => value is FilterDateGroup || !(value is DateTime ? listedDates : listed).Matches(value));

        selectedFilterValues.UnionWith(LoadAvailableValues().Select(item => item.Value)
            .Concat(Data!.Where(InListCriterion.IsBlank))
            .Where(value => criteria.TrueForAll(criterion => Matches(criterion, value)))
            .Concat(unlisted)
            .Select(value => InListCriterion.IsBlank(value) ? null : value));
    }

    private static bool Matches(FilterCriterion criterion, object? value) => criterion switch
    {
        FilterCriterionLeaf leaf => leaf.Matches(value),
        AndCriterion and => Array.TrueForAll(and.Criteria, item => Matches(item, value)),
        OrCriterion or => Array.Exists(or.Criteria, item => Matches(item, value)),
        _ => true
    };

    private static object? GetFilterValue(Cell cell)
    {
        var value = cell.GetFilterValue();
        return InListCriterion.IsBlank(value) ? null : value;
    }

    internal static bool IsRowHiddenByOtherColumnFilter(Worksheet worksheet, int row, int currentColumn, RangeRef? activeRange = null)
    {
        foreach (var filter in worksheet.Filters)
        {
            if (filter.IsExternal || filter.Column == currentColumn || activeRange?.Overlaps(filter.Range) == false)
            {
                continue;
            }

            if (!filter.Criterion.Matches(worksheet, row))
            {
                return true;
            }
        }

        return false;
    }

    private async Task OnSortAscendingAsync()
    {
        await SortAscending.InvokeAsync();
    }

    private async Task OnSortDescendingAsync()
    {
        await SortDescending.InvokeAsync();
    }

    private async Task OnClearFilterAsync()
    {
        await Clear.InvokeAsync();
    }

    private async Task OnCancelFilterAsync()
    {
        await Cancel.InvokeAsync();
    }

    private void OnValueSelectionChanged(object? value, bool isChecked)
    {
        if (isChecked)
        {
            selectedFilterValues.Add(value);
        }
        else
        {
            selectedFilterValues.Remove(value);
        }
    }

    private bool IsValueSelected(object? value)
    {
        return selectedFilterValues.Contains(value);
    }

    private bool? IsSelectAllChecked()
    {
        var availableValues = LoadAvailableValues();
        var showBlank = ShouldShowBlankOption();

        if (availableValues.Count == 0 && !showBlank)
        {
            return false;
        }

        var totalItems = availableValues.Count + (showBlank ? 1 : 0);
        var selectedCount = availableValues.Count(v => selectedFilterValues.Contains(v.Value));

        if (showBlank && selectedFilterValues.Contains(null))
        {
            selectedCount++;
        }

        return selectedCount switch
        {
            0 => false,
            var count when count == totalItems => true,
            _ => null
        };
    }

    private void OnSelectAllChanged(bool? isChecked)
    {
        var availableValues = LoadAvailableValues();
        var showBlank = ShouldShowBlankOption();
        
        if (isChecked != false)
        {
            foreach (var (_, Value) in availableValues)
            {
                selectedFilterValues.Add(Value);
            }
            
            if (showBlank)
            {
                selectedFilterValues.Add(null);
            }
        }
        else if (Data is not null)
        {
            selectedFilterValues.Clear();
        }
        else
        {

            foreach (var (_, Value) in availableValues)
            {
                selectedFilterValues.Remove(Value);
            }
            
            selectedFilterValues.Remove(null);
        }
    }

    private bool ShouldShowBlankOption()
    {
        if (cachedShowBlank.HasValue)
        {
            return cachedShowBlank.Value;
        }

        var result = ComputeShouldShowBlankOption();
        cachedShowBlank = result;
        return result;
    }

    private bool ComputeShouldShowBlankOption()
    {
        if (Data is not null)
        {
            return Data.Any(InListCriterion.IsBlank);
        }

        var rangeToUse = GetActiveFilterRange();

        if (rangeToUse == RangeRef.Invalid)
        {
            return false;
        }

        // Excel treats the first row as a header and excludes it from blank checking
        for (int row = rangeToUse.Start.Row + 1; row <= rangeToUse.End.Row; row++)
        {
            if (InListCriterion.IsBlank(Worksheet.Cells[row, Column].Value))
            {
                return true;
            }
        }
        
        return false;
    }

    private bool IsBlankSelected()
    {
        return selectedFilterValues.Contains(null);
    }

    private void OnBlankSelectionChanged(bool isChecked)
    {
        if (isChecked)
        {
            selectedFilterValues.Add(null);
        }
        else
        {
            selectedFilterValues.Remove(null);
        }
    }

    private async Task OnApplyFilterAsync()
    {
        if (selectedFilterValues.SetEquals(initialFilterValues))
        {
            await Cancel.InvokeAsync();
            return;
        }

        var availableValues = LoadAvailableValues();
        var showBlank = ShouldShowBlankOption();
        var totalItems = availableValues.Count + (showBlank ? 1 : 0);
        var selectedCount = availableValues.Count(v => selectedFilterValues.Contains(v.Value));

        if (showBlank && selectedFilterValues.Contains(null))
        {
            selectedCount++;
        }

        // If all items are selected, clear the filter instead
        if (selectedCount == totalItems && totalItems > 0)
        {
            await Clear.InvokeAsync();
            return;
        }

        SheetFilter? filter = null;
        
        if (selectedFilterValues.Count != 0)
        {
            var rangeToUse = GetActiveFilterRange();

            if (rangeToUse != RangeRef.Invalid)
            {
                var columnRange = new RangeRef(
                    new CellRef(rangeToUse.Start.Row, Column),
                    new CellRef(rangeToUse.End.Row, Column)
                );

                filter = new SheetFilter(
                    new InListCriterion
                    {
                        Column = Column,
                        Values = [.. selectedFilterValues.Where(value => value is not FilterDateGroup)],
                        DateGroups = [.. selectedFilterValues.OfType<FilterDateGroup>().Where(group =>
                            !availableValues.Exists(item => item.Value is DateTime date && group.Contains(date) && !selectedFilterValues.Contains(date)))]
                    },
                    columnRange
                );
            }
        }

        await Apply.InvokeAsync(filter);
    }

    private bool CanApplyFilter()
    {
        return Data is null ? selectedFilterValues.Count != 0 : IsSelectAllChecked() != false;
    }

    private bool HasFilterApplied()
        => Worksheet.Filters.Any(f => f.TargetsCell(Row, Column));

    private List<(string Text, object? Value)> LoadAvailableValues()
    {
        if (cachedAvailableValues is not null)
        {
            return cachedAvailableValues;
        }

        cachedAvailableValues = ComputeAvailableValues();
        return cachedAvailableValues;
    }

    private static object GetKey(object value) => value switch
    {
        DateTime date => FilterDateGroup.FromDate(date),
        _ when NumericCoercion.TryCoerceToDouble(value, out var number) => number,
        _ => value
    };

    private List<(string Text, object? Value)> ComputeAvailableValues()
    {
        if (Data is not null)
        {
            return [.. Data.Where(value => !InListCriterion.IsBlank(value))
                .DistinctBy(value => GetKey(value!))
                .Select(value => (Cell.FormatValue(value, Worksheet.Culture) ?? "", value))];
        }

        var availableValues = new List<(string Text, object? Value)>();
        var rangeToUse = GetActiveFilterRange();

        if (rangeToUse != RangeRef.Invalid)
        {
            var uniqueValues = new List<(string Text, object? Value)>();

            // Excel treats the first row as a header and excludes it from the available values
            // Start from the second row (header row + 1)
            for (int row = rangeToUse.Start.Row + 1; row <= rangeToUse.End.Row; row++)
            {
                if (IsRowHiddenByOtherColumnFilter(Worksheet, row, Column, rangeToUse))
                {
                    continue;
                }

                var cell = Worksheet.Cells[row, Column];
                var value = GetFilterValue(cell);
                if (value is null)
                {
                    continue;
                }

                var text = value switch
                {
                    FilterDateGroup date => date.ToDate().ToString(Worksheet.Culture),
                    double number => number.ToString(Worksheet.Culture),
                    _ => cell.GetValueAsString()
                };

                if (!string.IsNullOrEmpty(text))
                {
                    uniqueValues.Add((text, value));
                }
            }

            availableValues = [.. uniqueValues
                .DistinctBy(x => x.Value)
                .OrderBy(x => x.Value is FilterDateGroup date ? date.ToDate().ToString("s", CultureInfo.InvariantCulture) : x.Text)];
        }

        return availableValues;
    }

    private RangeRef GetActiveFilterRange()
    {
        foreach (var table in Worksheet.Tables)
        {
            if (table.Range.Contains(Row, Column))
            {
                return table.Range;
            }
        }

        if (Worksheet.AutoFilter.Range is not null && Worksheet.AutoFilter.Range.Value.Contains(Row, Column))
        {
            return Worksheet.AutoFilter.Range.Value;
        }

        return RangeRef.Invalid;
    }

    private async Task OnCustomFilterAsync()
    {
        await CustomFilter.InvokeAsync();
    }

    /// <summary>
    /// Invoked when the user clicks "Top 10..." in the filter dropdown.
    /// </summary>
    [Parameter]
    public EventCallback Top10Filter { get; set; }

    /// <summary>
    /// Invoked when the user clicks one of the dynamic filter shortcut items.
    /// </summary>
    [Parameter]
    public EventCallback<DynamicFilterType> DynamicFilter { get; set; }

    private async Task OnTop10FilterAsync()
    {
        await Top10Filter.InvokeAsync();
    }

    private async Task OnDynamicFilterAsync(DynamicFilterType type)
    {
        await DynamicFilter.InvokeAsync(type);
    }
}