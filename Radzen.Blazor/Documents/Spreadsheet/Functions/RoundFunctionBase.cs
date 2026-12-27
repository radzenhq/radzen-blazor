#nullable enable

using System;
using System.Globalization;

namespace Radzen.Documents.Spreadsheet;

abstract class RoundFunctionBase : FormulaFunction
{
    public override FunctionParameter[] Parameters =>
    [
        new("number", ParameterType.Single, isRequired: true),
        new("num_digits", ParameterType.Single, isRequired: true)
    ];

    // Seventeen digits identify every double.
    private const int MaxDigits = 17;

    protected abstract decimal Round(decimal value);

    protected virtual bool TryGetDefaultDigits(out int digits)
    {
        digits = 0;
        return false;
    }

    public override CellData Evaluate(FunctionArguments arguments)
    {
        var numberArg = arguments.GetSingle("number");
        var digitsArg = arguments.GetSingle("num_digits");

        if (numberArg is null)
        {
            return CellData.FromError(CellError.Value);
        }
        
        if (numberArg.IsError)
        {
            return numberArg;
        }

        if (digitsArg is not null && digitsArg.IsError)
        {
            return digitsArg;
        }

        if (!numberArg.TryCoerceToNumber(out var number, allowBooleans: false, nonNumericTextAsZero: false))
        {
            return CellData.FromError(CellError.Value);
        }

        double? digits = null;

        if (digitsArg is null)
        {
            if (TryGetDefaultDigits(out var def))
            {
                digits = def;
            }
            else
            {
                return CellData.FromError(CellError.Value);
            }
        }
        else if (digitsArg.TryCoerceToNumber(out var dn, allowBooleans: false, nonNumericTextAsZero: false))
        {
            digits = dn;
        }

        if (digits is null)
        {
            return CellData.FromError(CellError.Value);
        }

        var d = (int)Math.Clamp(Math.Truncate(digits.Value), -1000, 1000);

        return CellData.FromNumber(RoundToDigits(number, d));
    }

    // Rounds decimal digits, like NumberFormat, because 4.35 * 100 is 434.99999999999994 in binary.
    private double RoundToDigits(double number, int digits)
    {
        if (number == 0 || !double.IsFinite(number))
        {
            return number;
        }

        var value = Math.Abs(number);
        var text = value.ToString(NumberFormat.SignificantDigitsFormat, CultureInfo.InvariantCulture);
        var digitsToKeep = NumberFormat.GetExponent(text) + digits + 1;

        if (digitsToKeep >= MaxDigits)
        {
            return number;
        }

        // With more than 15 digits to keep, the digits after the 15th count too.
        if (digitsToKeep > NumberFormat.SignificantDigits)
        {
            text = value.ToString("R", CultureInfo.InvariantCulture);
        }

        // A number far below the last kept digit can be too small for decimal, and ROUNDUP must not see zero.
        var scaled = digitsToKeep < 0 ? 0.01m : decimal.Parse(ShiftExponent(text, digits), NumberStyles.Float, CultureInfo.InvariantCulture);
        var rounded = Round(scaled).ToString(CultureInfo.InvariantCulture);
        var result = double.Parse(ShiftExponent(rounded, -digits), NumberStyles.Float, CultureInfo.InvariantCulture);

        return number < 0 ? -result : result;
    }

    private static string ShiftExponent(string text, int shift)
    {
        var index = text.IndexOf('E', StringComparison.Ordinal);
        var exponent = index < 0 ? 0 : int.Parse(text.AsSpan(index + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var mantissa = index < 0 ? text : text[..index];

        return mantissa + "E" + (exponent + shift).ToString(CultureInfo.InvariantCulture);
    }
}