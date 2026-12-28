using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

/// <summary>
/// Provides Excel-compatible number format code rendering.
/// </summary>
public static class NumberFormat
{
    internal const string InvalidDateText = "#######";
    internal const double FirstSerialAfterMaxDate = 2958466;
    private const double MinDateSerial = -693595;

    /// <summary>
    /// Applies a format code to a value and returns the formatted string.
    /// Returns null when the format is General/null (caller should fall back to default rendering).
    /// </summary>
    public static string? Apply(string? formatCode, object? value, CellDataType type)
        => ApplyWithColor(formatCode, value, type, CultureInfo.InvariantCulture).Text;

    /// <summary>
    /// Applies a format code to a value and returns the formatted string, rendering separators,
    /// month/day names and AM/PM designators with the specified culture. Format codes themselves
    /// are canonical invariant tokens.
    /// </summary>
    public static string? Apply(string? formatCode, object? value, CellDataType type, CultureInfo culture)
        => ApplyWithColor(formatCode, value, type, culture).Text;

    /// <summary>
    /// Applies a format code to a value and returns the formatted string and optional color.
    /// The color is determined by color codes in the format string (e.g., [Red], [Green]).
    /// </summary>
    public static (string? Text, string? Color) ApplyWithColor(string? formatCode, object? value, CellDataType type)
        => ApplyWithColor(formatCode, value, type, CultureInfo.InvariantCulture);

    /// <summary>
    /// Applies a format code to a value and returns the formatted string and optional color,
    /// rendering separators, month/day names and AM/PM designators with the specified culture.
    /// </summary>
    public static (string? Text, string? Color) ApplyWithColor(string? formatCode, object? value, CellDataType type, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        if (value is null || IsGeneral(formatCode))
        {
            return (null, null);
        }

        if (formatCode == "@")
        {
            return (Cell.FormatGeneralText(value, culture), null);
        }

        if (type == CellDataType.String && value is string s)
        {
            return (s, null);
        }

        var parsed = NumberFormatParser.Parse(formatCode);

        if (!TryGetNumber(value, type, out var number))
        {
            return (value.ToString(), null);
        }

        if (!double.IsFinite(number))
        {
            return (number.ToString(culture), null);
        }

        var (section, showNegativeSign) = SelectSection(parsed, number);

        if (section is null)
        {
            return (null, null);
        }

        string? text;

        if (section.IsDate)
        {
            text = value is DateTime || number is >= MinDateSerial and < FirstSerialAfterMaxDate
                ? FormatDate(section, value, type, number, culture)
                : InvalidDateText;
        }
        else
        {
            text = FormatNumber(section, number, showNegativeSign, culture);
        }

        return (text, section.Color);
    }

    /// <summary>
    /// Adjusts the number of decimal places in a format code.
    /// </summary>
    public static string AdjustDecimals(string? formatCode, int delta)
    {
        if (IsGeneral(formatCode))
        {
            formatCode = "0";
        }

        var hasPercent = formatCode.Contains('%', StringComparison.Ordinal);
        var core = hasPercent ? formatCode.Replace("%", "", StringComparison.Ordinal) : formatCode;

        // Split off scientific exponent suffix (E+00, E-00, etc.)
        var exponentSuffix = "";
        for (var idx = 0; idx < core.Length; idx++)
        {
            if ((core[idx] is 'E' or 'e') && idx + 1 < core.Length && core[idx + 1] is '+' or '-')
            {
                exponentSuffix = core[idx..];
                core = core[..idx];
                break;
            }
        }

        var dotIndex = core.IndexOf('.', StringComparison.Ordinal);
        int currentDecimals;
        string integerPart;

        if (dotIndex >= 0)
        {
            integerPart = core[..dotIndex];
            var decimalPart = core[(dotIndex + 1)..];
            currentDecimals = decimalPart.Length;
        }
        else
        {
            integerPart = core;
            currentDecimals = 0;
        }

        var newDecimals = Math.Max(0, currentDecimals + delta);

        string result;
        if (newDecimals == 0)
        {
            result = integerPart;
        }
        else
        {
            result = integerPart + "." + new string('0', newDecimals);
        }

        result += exponentSuffix;

        if (hasPercent)
        {
            result += "%";
        }

        return result;
    }

    internal static string FormatGeneral(double value, CultureInfo culture)
    {
        var number = Math.Abs(value);

        if (number is 0 or (>= 1e-10 and < 1e11))
        {
            var exact = decimal.Parse(number.ToString(SignificantDigitsFormat, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
            var integerDigits = number < 10 ? 1 : (int)Math.Log10(number) + 1;
            var rounded = Math.Round(exact, Math.Max(0, 10 - integerDigits), MidpointRounding.AwayFromZero);

            if (rounded < 100_000_000_000 && (number >= 0.0001 || rounded == exact))
            {
                return (value < 0 ? -rounded : rounded).ToString("0.#########", culture);
            }
        }

        return value.ToString(number is >= 1e100 or < 1e-99 ? "0.####E+00" : "0.#####E+00", culture);
    }

    internal static bool IsGeneral([NotNullWhen(false)] string? formatCode) =>
        string.IsNullOrEmpty(formatCode) || string.Equals(formatCode, "General", StringComparison.OrdinalIgnoreCase);

    internal static bool IsDateFormat(string formatCode)
    {
        if (string.IsNullOrEmpty(formatCode))
        {
            return false;
        }

        var inLiteral = false;
        var escaped = false;
        var inBracket = false;

        for (var i = 0; i < formatCode.Length; i++)
        {
            var c = formatCode[i];

            if (escaped)
            {
                escaped = false;
                continue;
            }

            // The character after these is never a date token
            if (!inLiteral && !inBracket && c is ('\\' or '_' or '*'))
            {
                escaped = true;
                continue;
            }

            if (c == '"')
            {
                inLiteral = !inLiteral;
                continue;
            }

            if (inLiteral)
            {
                continue;
            }

            if (c == '[')
            {
                inBracket = true;
                continue;
            }

            if (c == ']')
            {
                inBracket = false;
                continue;
            }

            if (inBracket)
            {
                continue;
            }

            switch (c)
            {
                case 'y' or 'Y':
                case 'd' or 'D':
                    return true;
                case 'h' or 'H':
                    return true;
                case 's' or 'S':
                    return true;
                case 'm' or 'M':
                    // m is date if not preceded by h (which would make it minutes)
                    // but even minutes make the format a "date/time" format
                    return true;
            }
        }

        return false;
    }

    private static readonly SearchValues<char> elapsedTimeTokens = SearchValues.Create("hHmMsS");

    internal static bool IsTextFormat(string? formatCode)
    {
        if (string.IsNullOrEmpty(formatCode))
        {
            return false;
        }

        var hasTextPlaceholder = false;
        var inLiteral = false;

        for (var i = 0; i < formatCode.Length; i++)
        {
            var c = formatCode[i];

            if (c == '"')
            {
                inLiteral = !inLiteral;
                continue;
            }

            if (inLiteral)
            {
                continue;
            }

            if (c is '\\' or '_' or '*')
            {
                i++;
                continue;
            }

            if (c == '[')
            {
                var close = formatCode.IndexOf(']', i + 1, StringComparison.Ordinal);

                if (close < 0)
                {
                    break;
                }

                var content = formatCode.AsSpan(i + 1, close - i - 1);

                if (!content.IsEmpty && !content.ContainsAnyExcept(elapsedTimeTokens))
                {
                    return false;
                }

                i = close;
                continue;
            }

            if (string.Compare(formatCode, i, "General", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            {
                i += 6;
                continue;
            }

            switch (c)
            {
                case '@':
                    hasTextPlaceholder = true;
                    break;
                case '0' or '#' or '?':
                case 'y' or 'Y' or 'm' or 'M' or 'd' or 'D' or 'h' or 'H' or 's' or 'S':
                    return false;
            }
        }

        return hasTextPlaceholder;
    }

    private static bool TryGetNumber(object? value, CellDataType type, out double number)
    {
        if (value is string)
        {
            number = 0;
            if (type != CellDataType.Number && type != CellDataType.Date)
            {
                return false;
            }
        }
        else if (NumericCoercion.TryCoerceToDouble(value, out number))
        {
            return true;
        }

        return double.TryParse(value?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out number);
    }

    internal static bool DisplaysDate(string? formatCode, double number) =>
        !IsGeneral(formatCode) && SelectSection(NumberFormatParser.Parse(formatCode), number).Section is { IsDate: true };

    private static (FormatSection? Section, bool ShowNegativeSign) SelectSection(ParsedFormat parsed, double value)
    {
        var sections = parsed.Sections;
        var first = sections[0];

        if (sections.Count == 1 && first.Condition is null)
        {
            return (first, true);
        }

        var second = sections.Count > 1 ? sections[1] : null;
        var hasConditions = first.Condition is not null || second?.Condition is not null;

        var firstCondition = first.Condition
            ?? new FormatCondition(sections.Count == 2 && !hasConditions ? ">=" : ">", 0);

        if (firstCondition.Matches(value))
        {
            return (first, firstCondition.CanMatchNonNegative);
        }

        if (second is null)
        {
            return (null, false);
        }

        if (second.Condition is null && sections.Count == 2)
        {
            return (second, firstCondition.ElseShowsNegativeSign);
        }

        var secondCondition = second.Condition ?? new FormatCondition("<", 0);

        if (secondCondition.Matches(value))
        {
            return (second, secondCondition.CanMatchNonNegative);
        }

        return (sections.Count > 2 ? sections[2] : null, true);
    }

    private static string FormatDate(FormatSection section, object? value, CellDataType type, double number, CultureInfo culture)
    {
        DateTime dt;
        if (value is DateTime dateTime)
        {
            dt = dateTime;
        }
        else
        {
            dt = number.ToDate();
            // Preserve fractional day as time
            var fractional = number - Math.Truncate(number);
            if (fractional > 0)
            {
                dt = dt.Date.AddDays(fractional);
            }
        }

        var sb = StringBuilderCache.Acquire();
        var tokens = section.Tokens;

        var fractionDigits = 0;

        for (var i = 0; i < tokens.Count; i++)
        {
            if (IsSecondFraction(tokens, i))
            {
                fractionDigits = Math.Max(fractionDigits, tokens[i].Text.Length);
            }
        }

        // Excel rounds to the last shown fraction, or to whole seconds, even when the format has no seconds
        dt = RoundSecondFraction(dt, fractionDigits);

        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            switch (token.Type)
            {
                case TokenType.Decimal when i + 1 < tokens.Count && IsSecondFraction(tokens, i + 1):
                    sb.Append(culture.NumberFormat.NumberDecimalSeparator);
                    break;
                case TokenType.Literal or TokenType.Other or TokenType.Decimal or TokenType.Comma or TokenType.OpenParen or TokenType.CloseParen:
                    sb.Append(token.Text);
                    break;
                case TokenType.Zero when IsSecondFraction(tokens, i):
                    sb.Append(dt.ToString("fffffff", CultureInfo.InvariantCulture).AsSpan(0, Math.Min(token.Text.Length, 7)));
                    break;
                case TokenType.Underscore:
                    sb.Append(' ');
                    break;
                case TokenType.Year:
                    sb.Append(token.Text.Length switch
                    {
                        1 or 2 => dt.ToString("yy", CultureInfo.InvariantCulture),
                        _ => dt.ToString("yyyy", CultureInfo.InvariantCulture)
                    });
                    break;
                case TokenType.Month:
                    sb.Append(token.Text.Length switch
                    {
                        1 => dt.Month.ToString(CultureInfo.InvariantCulture),
                        2 => dt.ToString("MM", CultureInfo.InvariantCulture),
                        3 => dt.ToString("MMM", culture),
                        4 => dt.ToString("MMMM", culture),
                        _ => dt.ToString("MMMM", culture)
                    });
                    break;
                case TokenType.Day:
                    sb.Append(token.Text.Length switch
                    {
                        1 => dt.Day.ToString(CultureInfo.InvariantCulture),
                        2 => dt.ToString("dd", CultureInfo.InvariantCulture),
                        3 => dt.ToString("ddd", culture),
                        _ => dt.ToString("dddd", culture)
                    });
                    break;
                case TokenType.Hour:
                    if (section.Is12Hour)
                    {
                        var h = dt.Hour % 12;
                        if (h == 0)
                        {
                            h = 12;
                        }
                        sb.Append(h.ToString(token.Text.Length >= 2 ? "00" : "0", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(token.Text.Length >= 2
                            ? dt.ToString("HH", CultureInfo.InvariantCulture)
                            : dt.Hour.ToString(CultureInfo.InvariantCulture));
                    }
                    break;
                case TokenType.Minute:
                    sb.Append(token.Text.Length >= 2
                        ? dt.ToString("mm", CultureInfo.InvariantCulture)
                        : dt.Minute.ToString(CultureInfo.InvariantCulture));
                    break;
                case TokenType.Second:
                    sb.Append(token.Text.Length >= 2
                        ? dt.ToString("ss", CultureInfo.InvariantCulture)
                        : dt.Second.ToString(CultureInfo.InvariantCulture));
                    break;
                case TokenType.AmPm:
                    var designator = dt.Hour >= 12 ? culture.DateTimeFormat.PMDesignator : culture.DateTimeFormat.AMDesignator;
                    if (string.IsNullOrEmpty(designator))
                    {
                        designator = dt.Hour >= 12 ? "PM" : "AM";
                    }
                    sb.Append(designator);
                    break;
            }
        }

        return StringBuilderCache.GetStringAndRelease(sb);
    }

    // Excel rejects a format when any of its date sections, used or not, also has number format tokens
    internal static bool HasInvalidDateSection(string formatCode)
    {
        foreach (var section in NumberFormatParser.Parse(formatCode).Sections)
        {
            if (!section.IsDate)
            {
                continue;
            }

            for (var i = 0; i < section.Tokens.Count; i++)
            {
                var token = section.Tokens[i];

                if (token.Type is TokenType.Percent or TokenType.Exponent)
                {
                    return true;
                }

                // Excel allows up to three digits in the fraction of a second
                if (NumberFormatParser.IsDigitPlaceholder(token) && (token.Text.Length > 3 || !IsSecondFraction(section.Tokens, i)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Zeros after a decimal point in a date format are fractions of a second, unless they come before the date
    private static bool IsSecondFraction(List<FormatToken> tokens, int index)
    {
        if (index == 0 || tokens[index].Type != TokenType.Zero || tokens[index - 1].Type != TokenType.Decimal)
        {
            return false;
        }

        for (var i = 0; i < index; i++)
        {
            if (NumberFormatParser.IsDateToken(tokens[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static DateTime RoundSecondFraction(DateTime date, int digits)
    {
        var unit = (long)Math.Pow(10, Math.Max(0, 7 - digits));
        var ticks = (date.Ticks + unit / 2) / unit * unit;

        return ticks > DateTime.MaxValue.Ticks ? date : new DateTime(ticks);
    }

    private static string FormatNumber(FormatSection section, double value, bool showNegativeSign, CultureInfo culture)
    {
        // Section with no digit placeholders (e.g. literal "-") returns just prefix+suffix
        if (!section.HasDigitPlaceholders)
        {
            return section.Prefix + section.Suffix;
        }

        if (section.IsScientific)
        {
            return FormatScientific(section, value, showNegativeSign, culture);
        }

        var isNegative = value < 0;
        var intZeros = section.IntegerZeros;
        var intHashes = section.IntegerHashes;
        var decimalPlaces = section.DecimalPlaces;
        var hasThousands = section.HasThousandsSeparator;

        var digits = RoundDigits(Math.Abs(value), (section.IsPercentage ? 2 : 0) - (3 * section.ThousandsScale), decimalPlaces);

        var sb = StringBuilderCache.Acquire();

        if (isNegative && showNegativeSign && digits.AsSpan().ContainsAnyExcept('0', '.'))
        {
            sb.Append('-');
        }

        sb.Append(section.Prefix);

        var intStr = decimalPlaces > 0 ? digits[..^(decimalPlaces + 1)] : digits;

        var minIntDigits = Math.Max(intZeros, 1);
        if (intZeros == 0 && intHashes > 0 && intStr == "0")
        {
            // Hash hides leading zeros - don't show zero integer part
            intStr = "";
            minIntDigits = 0;
        }
        else if (intStr.Length < intZeros)
        {
            intStr = intStr.PadLeft(intZeros, '0');
        }

        var groupSeparator = culture.NumberFormat.NumberGroupSeparator;
        var decimalSeparator = culture.NumberFormat.NumberDecimalSeparator;

        if (hasThousands && intStr.Length > 0)
        {
            var formatted = new StringBuilder(intStr.Length + (intStr.Length - 1) / 3 * groupSeparator.Length);
            for (var i = 0; i < intStr.Length; i++)
            {
                var remaining = intStr.Length - i;
                if (i > 0 && remaining % 3 == 0)
                {
                    formatted.Append(groupSeparator);
                }
                formatted.Append(intStr[i]);
            }
            intStr = formatted.ToString();
        }

        sb.Append(intStr);

        if (decimalPlaces > 0)
        {
            sb.Append(decimalSeparator);
            var fracStr = digits[^decimalPlaces..];

            // Strip trailing zeros for hash (#) decimal placeholders
            // Keep at least DecimalZeros + DecimalSpacePlaceholders digits
            var decimalZeros = section.DecimalZeros;
            var spacePlaceholders = section.DecimalSpacePlaceholders;
            var keepLen = decimalZeros + spacePlaceholders;

            if (keepLen < decimalPlaces)
            {
                while (fracStr.Length > keepLen && fracStr[^1] == '0')
                {
                    fracStr = fracStr[..^1];
                }
            }

            // Replace trailing zeros with spaces for question mark (?) placeholders
            if (spacePlaceholders > 0)
            {
                var chars = fracStr.ToCharArray();
                for (var j = chars.Length - 1; j >= decimalZeros; j--)
                {
                    if (chars[j] == '0')
                    {
                        chars[j] = ' ';
                    }
                    else
                    {
                        break;
                    }
                }
                fracStr = new string(chars);
            }

            // If all decimal digits stripped, remove the decimal separator too
            if (fracStr.Length == 0)
            {
                sb.Length -= decimalSeparator.Length;
            }
            else
            {
                sb.Append(fracStr);
            }
        }

        sb.Append(section.Suffix);

        return StringBuilderCache.GetStringAndRelease(sb);
    }

    internal const int SignificantDigits = 15;
    internal const string SignificantDigitsFormat = "E14";
    private const int ExponentIndex = 16;
    private const int MaxDecimalDigits = 28;

    private static string RoundDigits(double value, int scale, int decimalPlaces)
    {
        var text = value.ToString(SignificantDigitsFormat, CultureInfo.InvariantCulture);
        var exponent = GetExponent(text) + scale;

        if (scale != 0)
        {
            text = text[..(ExponentIndex + 1)] + exponent.ToString(CultureInfo.InvariantCulture);
        }

        var format = "F" + decimalPlaces;

        if (exponent >= MaxDecimalDigits)
        {
            return BigInteger.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture).ToString(format, CultureInfo.InvariantCulture);
        }

        var number = decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        return Math.Round(number, Math.Min(decimalPlaces, MaxDecimalDigits), MidpointRounding.AwayFromZero)
            .ToString(format, CultureInfo.InvariantCulture);
    }

    internal static int GetExponent(string text) =>
        int.Parse(text.AsSpan(ExponentIndex + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    private static string FormatScientific(FormatSection section, double value, bool showNegativeSign, CultureInfo culture)
    {
        var sb = StringBuilderCache.Acquire();

        var isNegative = value < 0;
        var absValue = Math.Abs(value);

        if (isNegative && showNegativeSign)
        {
            sb.Append('-');
        }

        sb.Append(section.Prefix);

        var text = absValue.ToString(SignificantDigitsFormat, CultureInfo.InvariantCulture);
        var intDigits = Math.Clamp(section.IntegerZeros, 1, MaxDecimalDigits);
        var mantissa = decimal.Parse(text[..(ExponentIndex + 1)] + (intDigits - 1).ToString(CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        var exponent = absValue == 0 ? 0 : GetExponent(text) - (intDigits - 1);

        mantissa = Math.Round(mantissa, Math.Min(section.DecimalPlaces, MaxDecimalDigits), MidpointRounding.AwayFromZero);

        // Check if rounding carried over (e.g., 9.995 → 10.00)
        if (mantissa >= (decimal)Math.Pow(10, intDigits))
        {
            mantissa /= 10;
            exponent++;
        }

        sb.Append(mantissa.ToString("F" + section.DecimalPlaces, culture));

        var expFormat = section.ExponentFormat;
        var expChar = expFormat[0];
        var expSign = expFormat[1];
        var expDigits = expFormat.Length - 2;

        sb.Append(expChar);

        if (exponent >= 0)
        {
            if (expSign == '+')
            {
                sb.Append('+');
            }
        }
        else
        {
            sb.Append('-');
        }

        sb.Append(Math.Abs(exponent).ToString(CultureInfo.InvariantCulture).PadLeft(expDigits, '0'));
        sb.Append(section.Suffix);

        return StringBuilderCache.GetStringAndRelease(sb);
    }
}
