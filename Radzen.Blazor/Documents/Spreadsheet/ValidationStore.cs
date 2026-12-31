using System;
using System.Collections.Generic;
using System.Linq;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

/// <summary>
/// Represents a validator for cell values in a spreadsheet.
/// </summary>
public interface ICellValidator
{
    /// <summary>
    /// Validates the specified cell against the validation rules defined by the validator.
    /// </summary>
    /// <param name="cell"></param>
    /// <returns>True if the cell value is valid according to the validator's rules; otherwise, false.</returns>
    bool Validate(Cell cell);

    /// <summary>
    /// Gets the error message to be displayed when the cell value is invalid according to the validator's rules.
    /// </summary>
    string Error { get; }
}

/// <summary>
/// Represents a validator that checks if the cell value is a number.
/// </summary>
public class NumberValidator : ICellValidator
{
    /// <inheritdoc/>
    public string Error { get; } = "Value must be a number";

    /// <inheritdoc/>
    public bool Validate(Cell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        return cell.ValueType == CellDataType.Number || cell.ValueType == CellDataType.Empty;
    }
}

/// <summary>
/// Class that manages validation rules for cells in a spreadsheet.
/// </summary>
public class ValidationStore
{
    private readonly Dictionary<RangeRef, List<ICellValidator>> validators = [];
    private readonly Worksheet? worksheet;

    /// <summary>
    /// Initializes a new instance of the <see cref="ValidationStore"/> class.
    /// </summary>
    /// <param name="worksheet">The owning worksheet, notified via <c>ChromeChanged</c> when validation changes. May be null for a standalone store.</param>
    public ValidationStore(Worksheet? worksheet = null)
    {
        this.worksheet = worksheet;
    }

    /// <summary>
    /// Gets all ranges that have validation rules.
    /// </summary>
    public IEnumerable<RangeRef> Ranges => validators.Keys;

    internal IEnumerable<DataValidationRule> Rules => validators.Values.SelectMany(list => list).OfType<DataValidationRule>();

    internal void MoveColumn(ColumnMove move) =>
        DictionaryShift.MoveColumn(validators, move, (validator, offset) => validator is DataValidationRule rule ? rule.CopyTo(offset) : validator);

    internal Action Capture()
    {
        var saved = DictionaryShift.Copy(validators);

        return () => DictionaryShift.Restore(validators, saved);
    }

    internal void Shift(Func<RangeRef, RangeRef?> map)
    {
        var changed = false;

        foreach (var (range, list) in validators.ToArray())
        {
            var moved = map(range);

            if (moved == range)
            {
                continue;
            }

            validators.Remove(range);
            changed = true;

            if (moved is null)
            {
                continue;
            }

            if (validators.TryGetValue(moved.Value, out var existing))
            {
                existing.AddRange(list);
            }
            else
            {
                validators[moved.Value] = list;
            }
        }

        if (changed)
        {
            worksheet?.OnChromeChanged();
        }
    }

    /// <summary>
    /// Adds a validation rule for a specific range of cells in the spreadsheet.
    /// </summary>
    public void Add(RangeRef range, params ICellValidator[] validators)
    {
        ArgumentNullException.ThrowIfNull(validators);
        foreach (var validator in validators)
        {
            Add(range, validator);
        }
    }

    /// <summary>
    /// Adds a single validation rule for a specific range of cells in the spreadsheet.
    /// </summary>
    public void Add(RangeRef range, ICellValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        if (!validators.TryGetValue(range, out var list))
        {
            list = [];
            validators[range] = list;
        }

        list.Add(validator);
        worksheet?.OnChromeChanged();
    }

    /// <summary>
    /// Removes a validation rule from a specific range.
    /// </summary>
    public bool Remove(RangeRef range, ICellValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        if (validators.TryGetValue(range, out var list))
        {
            var removed = list.Remove(validator);
            if (list.Count == 0)
            {
                validators.Remove(range);
            }
            worksheet?.OnChromeChanged();
            return removed;
        }
        return false;
    }

    /// <summary>
    /// Gets all validators for a specific range.
    /// </summary>
    public IReadOnlyList<ICellValidator> GetValidators(RangeRef range)
    {
        return validators.TryGetValue(range, out var list) ? list : [];
    }

    /// <summary>
    /// Gets all validators that apply to a specific cell.
    /// </summary>
    public IReadOnlyList<ICellValidator> GetValidatorsForCell(CellRef cellRef)
    {
        List<ICellValidator>? result = null;
        foreach (var (_, list) in GetMatchingRanges(cellRef))
        {
            result ??= [];
            result.AddRange(list);
        }
        return result ?? (IReadOnlyList<ICellValidator>)Array.Empty<ICellValidator>();
    }

    /// <summary>
    /// Removes all validators for a specific range and returns them.
    /// </summary>
    public List<ICellValidator> RemoveAll(RangeRef range)
    {
        if (validators.Remove(range, out var list))
        {
            worksheet?.OnChromeChanged();
            return list;
        }
        return [];
    }

    /// <summary>
    /// Gets the strictest <see cref="DataValidationErrorStyle"/> among failing validators for a cell.
    /// Plain <see cref="ICellValidator"/> instances default to <see cref="DataValidationErrorStyle.Stop"/>.
    /// </summary>
    public DataValidationErrorStyle GetErrorStyleForCell(CellRef cellRef)
    {
        var style = DataValidationErrorStyle.Information;

        foreach (var (_, list) in GetMatchingRanges(cellRef))
        {
            foreach (var validator in list)
            {
                var validatorStyle = validator is DataValidationRule rule
                    ? rule.ErrorStyle
                    : DataValidationErrorStyle.Stop;

                if (validatorStyle == DataValidationErrorStyle.Stop)
                {
                    return DataValidationErrorStyle.Stop;
                }

                if (validatorStyle == DataValidationErrorStyle.Warning && style == DataValidationErrorStyle.Information)
                {
                    style = DataValidationErrorStyle.Warning;
                }
            }
        }

        return style;
    }

    /// <summary>
    /// Validates the specified cell against all validation rules defined for its range in the spreadsheet.
    /// </summary>
    public IReadOnlyList<string> Validate(Cell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var errors = new List<string>();

        foreach (var (range, list) in GetMatchingRanges(cell.Address))
        {
            foreach (var validator in list)
            {
                var valid = validator is DataValidationRule rule
                    ? rule.Validate(cell, range.Start)
                    : validator.Validate(cell);

                if (!valid)
                {
                    errors.Add(validator.Error);
                }
            }
        }

        return errors;
    }

    private IEnumerable<KeyValuePair<RangeRef, List<ICellValidator>>> GetMatchingRanges(CellRef cellRef)
    {
        foreach (var kvp in validators)
        {
            if (kvp.Key.Contains(cellRef))
            {
                yield return kvp;
            }
        }
    }
}
