using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

/// <summary>
/// Represents a cell in a spreadsheet.
/// </summary>
public class Cell
{
    /// <summary>
    /// Gets the sheet that contains this cell.
    /// </summary>
    public Worksheet Worksheet { get; private set; }

    private Format? format;

    /// <summary>
    /// Gets or sets the format of the cell. Setting null clears the format.
    /// </summary>
    [AllowNull]
    public Format Format
    {
        get
        {
            if (format is null)
            {
                format = new Format();
                format.Changed += OnFormatChanged;
            }
            return format;
        }

        set
        {
            if (ReferenceEquals(format, value))
            {
                return;
            }
            format?.Changed -= OnFormatChanged;

            format = value;

            format?.Changed += OnFormatChanged;

            OnFormatChanged();
        }
    }

    /// <summary>
    /// Clones the cell, creating a new instance with the same properties.
    /// </summary>

    public Cell Clone()
    {
        var clone = new Cell(Worksheet, Address)
        {
            // Share Data: it is immutable, and rebuilding from Value re-infers the type (corrupts "0123").
            Data = Data,
            QuotePrefix = QuotePrefix,
            Hyperlink = Hyperlink?.Clone(),
        };
        // Assign the formula via the backing field, not the property: the setter
        // registers the cell in the worksheet dependency graph and triggers a recalc.
        // A clone is a detached snapshot/transport copy and must stay out of the graph.
        clone.formula = formula;
        clone.FormulaSyntaxTree = FormulaSyntaxTree;
        // Not subscribed to: CopyFrom aliases the format into a live cell, and a stale
        // subscription would root the discarded clone for the format's lifetime.
        clone.format = format?.Clone();
        return clone;
    }

    /// <summary>
    /// Copies the properties from another cell to this cell.
    /// </summary>
    public void CopyFrom(Cell other) => CopyFrom(other, null);

    // The formula override replaces the source formula in the same setter call; adjusting the
    // formula on a detached clone instead would register the clone in the live dependency graph.
    internal void CopyFrom(Cell other, string? formulaOverride)
    {
        ArgumentNullException.ThrowIfNull(other);
        Data = other.Data;
        Worksheet.Workbook.OnCellCopied(this);
        Formula = formulaOverride ?? other.Formula;
        QuotePrefix = other.QuotePrefix;

        format?.Changed -= OnFormatChanged;

        format = other.format;

        format?.Changed += OnFormatChanged;

        Hyperlink = other.Hyperlink?.Clone();

        Changed?.Invoke(this);
    }

    // Excel's full clear: contents, format, quote prefix and hyperlink. Clear Contents
    // (which keeps formats) belongs to ClearContentsCommand instead.
    internal void Clear()
    {
        Formula = null;
        Value = null;
        Format = null;
        Hyperlink = null;
        OnChanged();
    }

    internal Format? FormatOrNull => format;

    internal bool TryGetDateGroup([NotNullWhen(true)] out FilterDateGroup? group)
    {
        group = null;

        var formatCode = format?.NumberFormat;

        if (Value is DateTime date)
        {
            if (NumberFormat.IsGeneral(formatCode) || NumberFormat.DisplaysDate(formatCode, date.ToNumber()))
            {
                group = FilterDateGroup.FromDate(date);
            }
        }
        else if (Value is double number and >= 1 and < NumberFormat.FirstSerialAfterMaxDate && NumberFormat.DisplaysDate(formatCode, number))
        {
            group = FilterDateGroup.FromDate(number.ToDate());
        }

        return group is not null;
    }

    internal object? GetFilterValue()
    {
        if (TryGetDateGroup(out var group))
        {
            return group;
        }

        return Value is DateTime date ? date.ToNumber() : Value;
    }

    /// <summary>
    /// Gets the text displayed in the cell: the number format applied to the value, or the value as a string.
    /// Rendered with the workbook culture.
    /// </summary>
    public string? GetDisplayText() => FormatDisplayText(Culture);

    /// <summary>
    /// Formats the display text with the specified culture. The XLSX writer measures autofit widths
    /// with the invariant culture so saved files are host-independent.
    /// </summary>
    internal string? FormatDisplayText(CultureInfo culture)
    {
        return NumberFormat.Apply(format?.NumberFormat, Value, ValueType, culture) ?? FormatGeneralText(Value, culture);
    }

    internal string? GetFilterText(CultureInfo culture) => GetFilterText(format?.NumberFormat, Value, ValueType, culture);

    internal string? GetSavedFilterText()
    {
        if (Value is not DateTime date)
        {
            return GetFilterText(CultureInfo.InvariantCulture);
        }

        var formatCode = NumberFormat.IsGeneral(format?.NumberFormat) ? "mm/dd/yyyy" : format?.NumberFormat;

        return GetFilterText(formatCode, date.ToNumber(), CellDataType.Number, CultureInfo.InvariantCulture);
    }

    private static string? GetFilterText(string? formatCode, object? value, CellDataType type, CultureInfo culture)
    {
        var text = NumberFormat.Apply(formatCode, value, type, culture);

        return InListCriterion.TrimSpaces(string.IsNullOrEmpty(text) ? FormatGeneralText(value, culture) : text);
    }

    internal static string? FormatGeneralText(object? value, CultureInfo culture) =>
        value is double number ? NumberFormat.FormatGeneral(number, culture) : FormatValue(value, culture);

    internal Format? GetEffectiveFormat()
    {
        var effectiveFormat = format;

        var conditionalFormat = Worksheet.ConditionalFormats.Calculate(this);

        if (conditionalFormat is not null)
        {
            effectiveFormat = format?.Merge(conditionalFormat) ?? conditionalFormat;
        }

        return effectiveFormat;
    }

    private void OnFormatChanged()
    {
        Changed?.Invoke(this);
    }

    /// <summary>
    /// Gets or sets the hyperlink associated with this cell.
    /// </summary>
    public Hyperlink? Hyperlink { get; set; }

    /// <summary>
    /// Gets the current value and its type as a CellData object.
    /// </summary>
    public CellData Data { get; internal set; } = CellData.Empty;


    /// <summary>
    /// Gets or sets the value of the cell.
    /// </summary>
    public object? Value
    {
        get => Data.Value;
        set
        {
            if (Equals(Data.Value, value) && !QuotePrefix)
            {
                return;
            }
            Data = new CellData(value, Culture);
            QuotePrefix = false;

            Worksheet.OnCellValueChanged(this);
        }
    }

    private CultureInfo Culture => Worksheet.Culture;

    /// <summary>
    /// Sets the cell value with invariant type inference - file content is canonical and must parse
    /// the same on every host.
    /// </summary>
    internal void SetValueInvariant(string? value)
    {
        Data = new CellData(value);
        QuotePrefix = false;

        Worksheet.OnCellValueChanged(this);
    }

    /// <summary>
    /// Stores the value as literal text and sets <see cref="QuotePrefix"/> - the apostrophe protocol
    /// of <see cref="SetValue"/> without the apostrophe.
    /// </summary>
    internal void SetText(string value, bool quotePrefix = true)
    {
        Formula = null;
        Data = CellData.FromString(value);
        QuotePrefix = quotePrefix;

        Worksheet.OnCellValueChanged(this);
    }

    /// <summary>
    /// Gets the value of the cell as a string, or the formula if it exists.
    /// </summary>
    public string? GetValue()
    {
        if (!string.IsNullOrEmpty(Formula))
        {
            return FormulaLocalizer.ToLocalized(Formula, Culture);
        }

        var text = GetValueAsString();
        return QuotePrefix && text is not null ? "'" + text : text;
    }

    /// <summary>
    /// Gets the value of the cell as a string, formatted with the workbook culture so that the
    /// text round-trips through <see cref="SetValue"/> under the same culture.
    /// </summary>
    public string? GetValueAsString() => FormatValue(Value, Culture);

    private static string? FormatValue(object? value, CultureInfo culture)
    {
        return value switch
        {
            null => null,
            CellError error => error.ToString(),
            string str => str,
            IFormattable formattable => formattable.ToString(null, culture),
            _ => value.ToString()
        };
    }

    /// <summary>
    /// Sets the value of the cell based on a string input.
    /// A leading apostrophe escapes the value - the apostrophe is stripped,
    /// the remainder is stored as text, and <see cref="QuotePrefix"/> is set.
    /// Otherwise, a cell with a text number format - one with a <c>@</c> placeholder and no digit
    /// or date placeholders, such as <c>@</c> - stores the input as text, including input starting with '='.
    /// In any other cell a string starting with '=' is treated as a formula.
    /// </summary>
    public void SetValue(string? value)
    {
        if (value is not null && value.StartsWith('\'', StringComparison.Ordinal))
        {
            SetText(value[1..]);
        }
        else if (!string.IsNullOrEmpty(value) && NumberFormat.IsTextFormat(format?.NumberFormat))
        {
            SetText(value, quotePrefix: false);
        }
        else if (value?.StartsWith('=', StringComparison.Ordinal) == true && value != "=")
        {
            Formula = FormulaLocalizer.ToInvariant(value, Culture);
        }
        else
        {
            Formula = null;
            Value = string.IsNullOrEmpty(value) ? null : value;
        }
    }

    internal void OnChanged()
    {
        Changed?.Invoke(this);
    }

    internal event Action<Cell>? Changed;

    /// <summary>
    /// Gets the type of value contained in the cell.
    /// </summary>
    public CellDataType ValueType => Data.Type;

    internal FormulaSyntaxTree? FormulaSyntaxTree { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the cell value was entered with
    /// a leading apostrophe and should be treated as literal text even if it
    /// looks like a formula. Mirrors Excel's <c>quotePrefix</c> cell flag.
    /// </summary>
    public bool QuotePrefix { get; set; }

    private string? formula;

    /// <summary>
    /// Gets or sets the formula of the cell.
    /// </summary>
    public string? Formula
    {
        get => formula;
        set
        {
            if (formula == value)
            {
                return;
            }
            formula = value;
            FormulaSyntaxTree = value is not null ? FormulaParser.Parse(value) : null;
            if (value is not null)
            {
                QuotePrefix = false;
            }
            Worksheet.OnCellFormulaChanged(this);
        }
    }

    /// <summary>
    /// Gets a value indicating whether this cell has no meaningful content (no value, formula, format, or hyperlink).
    /// </summary>
    public bool IsEmpty => Value is null && Formula is null && format is null && Hyperlink is null && !QuotePrefix;

    /// <summary>
    /// Gets the address of the cell.
    /// </summary>

    public CellRef Address { get; internal set; }

    /// <summary>
    /// Validates the cell's value against the sheet's validation rules.
    /// </summary>
    public void Validate()
    {
        ValidationErrors = Worksheet.Validation.Validate(this);
    }

    /// <summary>
    /// Gets a value indicating whether the cell has validation errors.
    /// </summary>
    public bool HasValidationErrors => ValidationErrors.Count > 0;

    /// <summary>
    /// Gets the validation errors for the cell.
    /// </summary>
    public IReadOnlyList<string> ValidationErrors { get; private set; } = [];

    internal void ClearValidationErrors()
    {
        ValidationErrors = [];
    }

    internal Cell(Worksheet sheet, CellRef address)
    {
        Address = address;
        Worksheet = sheet;
    }
}