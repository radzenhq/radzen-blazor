#nullable enable

using System;
using System.Globalization;

namespace Radzen.Documents.Spreadsheet;

class TextFunction : FormulaFunction
{
    public override string Name => "TEXT";

    public override FunctionParameter[] Parameters =>
    [
        new("value", ParameterType.Single, isRequired: true),
        new("format_text", ParameterType.Single, isRequired: true)
    ];

    public override CellData Evaluate(FunctionArguments arguments)
    {
        var valueArg = arguments.GetSingle("value");
        var formatArg = arguments.GetSingle("format_text");

        if (valueArg is null || formatArg is null)
        {
            return CellData.FromError(CellError.Value);
        }

        if (valueArg.IsError) 
        {
            return valueArg;
        }

        if (formatArg.IsError) 
        {
            return formatArg;
        }

        var format = formatArg.GetValueOrDefault<string?>();
        if (string.IsNullOrEmpty(format))
        {
            return CellData.FromError(CellError.Value);
        }

        if (NumberFormat.IsDateFormat(format))
        {
            return FormatDate(format, valueArg);
        }

        if (!TryCoerceToDouble(valueArg, out var number))
        {
            return CellData.FromError(CellError.Value);
        }

        // Scientific/percent/currency/zeros via .NET custom numeric format
        return CellData.FromString(number.ToString(format, CultureInfo.InvariantCulture));
    }

    private static CellData FormatDate(string format, CellData valueArg)
    {
        if (NumberFormat.HasInvalidDateSection(format))
        {
            return CellData.FromError(CellError.Value);
        }

        string text;

        // Apply returns null when no condition of the format matches. Excel shows the plain number then.
        // Keep numbers as they are, because their sign selects the section of the format
        if (valueArg.Type != CellDataType.Date && TryCoerceToDouble(valueArg, out var number))
        {
            text = NumberFormat.Apply(format, number, CellDataType.Number, CultureInfo.InvariantCulture)
                ?? number.ToString(CultureInfo.InvariantCulture);
        }
        else if (valueArg.TryCoerceToDate(out var date))
        {
            text = NumberFormat.Apply(format, date, CellDataType.Date, CultureInfo.InvariantCulture)
                ?? date.ToNumber().ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            return CellData.FromError(CellError.Value);
        }

        return text == NumberFormat.InvalidDateText ? CellData.FromError(CellError.Value) : CellData.FromString(text);
    }

    private static bool TryCoerceToDouble(CellData valueArg, out double number)
    {
        if (valueArg.Type == CellDataType.Number)
        {
            number = valueArg.GetValueOrDefault<double>();
            return true;
        }
        if (valueArg.Type == CellDataType.Date)
        {
            // Excel stores dates as serials; use serial number for numeric formats
            number = valueArg.GetValueOrDefault<DateTime>().ToNumber();
            return true;
        }
        if (valueArg.TryCoerceToNumber(out var n, allowBooleans: false, nonNumericTextAsZero: false))
        {
            number = n;
            return true;
        }
        number = 0;
        return false;
    }
}
