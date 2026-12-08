using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Primitives;
using Microsoft.JSInterop;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// A numeric input component that allows users to enter numbers with optional increment/decrement buttons and value constraints.
    /// RadzenNumeric supports various numeric types, formatting, min/max validation, step increments, and culture-specific number display.
    /// Provides up/down arrow buttons for incrementing/decrementing the value by a specified step amount.
    /// Supports min/max constraints that are enforced during input and stepping, formatted value display using standard .NET format strings,
    /// and can be configured with or without the up/down buttons. Handles overflow protection and respects the numeric type's natural limits.
    /// </summary>
    /// <typeparam name="TValue">The numeric type of the value. Supports int, long, short, byte, float, double, decimal and their nullable variants.</typeparam>
    /// <example>
    /// Basic integer numeric input with constraints:
    /// <code>
    /// &lt;RadzenNumeric @bind-Value=@quantity TValue="int" Min="1" Max="100" Step="1" /&gt;
    /// </code>
    /// Decimal input with custom formatting:
    /// <code>
    /// &lt;RadzenNumeric @bind-Value=@price TValue="decimal" Min="0" Format="c" Placeholder="Enter price" /&gt;
    /// </code>
    /// Nullable numeric without increment buttons:
    /// <code>
    /// &lt;RadzenNumeric @bind-Value=@optionalValue TValue="int?" ShowUpDown="false" Placeholder="Optional" /&gt;
    /// </code>
    /// Suppressing the default ArrowUp/ArrowDown increment behavior via the <see cref="KeyDown" /> event
    /// (e.g. to allow custom keyboard navigation between inputs):
    /// <code>
    /// &lt;RadzenNumeric @bind-Value=@value TValue="int" KeyDown=@OnKeyDown /&gt;
    /// @code {
    ///     int value;
    ///     void OnKeyDown(NumericKeyboardEventArgs args)
    ///     {
    ///         var key = args.OriginalEvent.Code ?? args.OriginalEvent.Key;
    ///         if (key == "ArrowUp" || key == "ArrowDown")
    ///         {
    ///             args.PreventDefault();
    ///             // custom logic: focus next/previous input, etc.
    ///         }
    ///     }
    /// }
    /// </code>
    /// </example>
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.NumericTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2067, Justification = TrimMessages.NumericTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2070, Justification = TrimMessages.NumericTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2072, Justification = TrimMessages.NumericTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2080, Justification = TrimMessages.NumericTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2087, Justification = TrimMessages.NumericTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2091, Justification = TrimMessages.NumericTypePreserved)]
    public partial class RadzenNumeric<TValue> : FormComponentWithAutoComplete<TValue>
    {
        /// <summary>
        /// Gets or sets whether the component should update the bound value immediately as the user types (oninput event),
        /// rather than waiting for the input to lose focus (onchange event).
        /// This enables real-time value updates but may trigger more frequent change events.
        /// </summary>
        /// <value><c>true</c> for immediate updates; <c>false</c> for deferred updates. Default is <c>false</c>.</value>
        [Parameter]
        public bool Immediate { get; set; }

        /// <summary>
        /// Gets or sets additional HTML attributes to be applied to the underlying input element.
        /// This allows passing custom attributes like data-* attributes, aria-* attributes, or other HTML attributes directly to the input.
        /// </summary>
        /// <value>A dictionary of custom HTML attributes.</value>
        [Parameter]
        public IReadOnlyDictionary<string, object>? InputAttributes { get; set; }

        /// <summary>
        /// Gets input reference.
        /// </summary>
        protected ElementReference input;

        /// <summary>
        /// Gets or sets the size of the component.
        /// </summary>
        [Parameter]
        public InputSize InputSize { get; set; } = InputSize.Medium;

        /// <inheritdoc />
        protected override string GetComponentCssClass()
        {
            return GetClassList("rz-numeric").AddInputSize(InputSize).ToString();
        }

        IJSObjectReference? _jsRef;
        int _jsRefVersion;
        bool _jsParamsChanged;

        /// <inheritdoc />
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if ((firstRender || _jsParamsChanged) && Visible && JSRuntime != null)
            {
                _jsParamsChanged = false;

                var version = ++_jsRefVersion;
                var jsRef = _jsRef;
                _jsRef = null;

                if (jsRef != null)
                {
                    await jsRef.InvokeVoidAsync("dispose");
                    await jsRef.DisposeAsync();
                }

                if (version == _jsRefVersion)
                {
                    var minArg = Min.HasValue ? (object)Min.Value.ToString(CultureInfo.InvariantCulture) : null;
                    var maxArg = Max.HasValue ? (object)Max.Value.ToString(CultureInfo.InvariantCulture) : null;
                    var created = await JSRuntime.InvokeAsync<IJSObjectReference>(
                        "Radzen.createNumeric", Element, IsInteger(),
                        Culture.NumberFormat.NumberDecimalSeparator, minArg, maxArg, IsNullable,
                        Culture.NumberFormat.NumberGroupSeparator);

                    if (version == _jsRefVersion)
                    {
                        _jsRef = created;
                    }
                    else if (created != null)
                    {
                        await created.InvokeVoidAsync("dispose");
                        await created.DisposeAsync();
                    }
                }
            }
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            base.Dispose();
            _jsRefVersion++;
            var jsRef = _jsRef;
            _jsRef = null;
            jsRef?.InvokeVoid("dispose");
            jsRef?.DisposeFireAndForget();
            GC.SuppressFinalize(this);
        }

        string GetInputCssClass()
        {
            var textAlignName = Enum.GetName<TextAlign>(TextAlign)?.ToLowerInvariant() ?? "left";
            return GetClassList("rz-numeric-input")
                        .Add("rz-inputtext")
                        .Add($"rz-text-align-{textAlignName}")
                        .ToString();
        }

        private string GetOnInput()
        {
            var minArg = Min.HasValue ? Min.Value.ToString(CultureInfo.InvariantCulture) : "null";
            var maxArg = Max.HasValue ? Max.Value.ToString(CultureInfo.InvariantCulture) : "null";
            string isNull = IsNullable.ToString().ToLowerInvariant();
            return (Min != null || Max != null) ? $@"Radzen.numericOnInput(event, {minArg}, {maxArg}, {isNull})" : "";
        }

        private string GetOnPaste()
        {
            var minArg = Min.HasValue ? Min.Value.ToString(CultureInfo.InvariantCulture) : "null";
            var maxArg = Max.HasValue ? Max.Value.ToString(CultureInfo.InvariantCulture) : "null";

            return (Min != null || Max != null) ? $@"Radzen.numericOnPaste(event, {minArg}, {maxArg})" : "";
        }

        bool? isNullable;
        bool IsNullable
        {
            get
            {
                if (isNullable == null)
                {
                    isNullable = typeof(TValue).IsGenericType && typeof(TValue).GetGenericTypeDefinition() == typeof(Nullable<>);
                }

                return isNullable.Value;
            }
        }

        private bool IsNumericType(object? value) => value switch
        {
            sbyte => true,
            byte => true,
            short => true,
            ushort => true,
            int => true,
            uint => true,
            long => true,
            ulong => true,
            float => true,
            double => true,
            decimal => true,
            _ => false
        };

        private TNum SumFloating<TNum>(TNum value1, TNum value2)
        {
            ArgumentNullException.ThrowIfNull(value1);
            ArgumentNullException.ThrowIfNull(value2);
            
            var decimalValue1 = (decimal)Convert.ChangeType(value1, TypeCode.Decimal, Culture);
            var decimalValue2 = (decimal)Convert.ChangeType(value2, TypeCode.Decimal, Culture);

            return (TNum)Convert.ChangeType(decimalValue1 + decimalValue2, typeof(TNum), Culture);
        }

        /// <summary>
        /// Use native numeric type to process the step up/down while checking for possible overflow errors
        /// and clamping to Min/Max values
        /// </summary>
        /// <typeparam name="TNum"></typeparam>
        /// <param name="valueToUpdate"></param>
        /// <param name="stepUp"></param>
        /// <param name="decimalStep"></param>
        /// <returns></returns>
        private TNum UpdateValueWithStepNumeric<TNum>(TNum valueToUpdate, bool stepUp, decimal decimalStep) 
            where TNum : struct, System.Numerics.INumber<TNum>, System.Numerics.IMinMaxValue<TNum>
        {
            var step = TNum.CreateSaturating(decimalStep);

            if (stepUp && (TNum.MaxValue - step) < valueToUpdate)
            {
                return valueToUpdate;
            }
            if (!stepUp && (TNum.MinValue + step) > valueToUpdate)
            {
                return valueToUpdate;
            }

            TNum newValue = default(TNum);

            if (typeof(TNum) == typeof(double) || typeof(TNum) == typeof(double?) ||
                typeof(TNum) == typeof(float) || typeof(TNum) == typeof(float?))
            {
                newValue = SumFloating(valueToUpdate, (stepUp ? step : -step));
            }
            else 
            {
                newValue = valueToUpdate + (stepUp ? step : -step);
            }

            if (Max.HasValue && newValue > TNum.CreateSaturating(Max.Value) 
                || Min.HasValue && newValue < TNum.CreateSaturating(Min.Value) 
                || object.Equals(Value, newValue))
            {
                return valueToUpdate;
            }

            return newValue;
        }

        async System.Threading.Tasks.Task UpdateValueWithStep(bool stepUp)
        {
            if (Disabled || ReadOnly)
            {
                return;
            }

            var step = string.IsNullOrEmpty(Step) || Step == "any" ? 1 : decimal.Parse(Step.Replace(",", ".", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture);
            TValue? newValue;

            if (IsNumericType(Value))
            {
                // cannot call UpdateValueWithStepNumeric directly because TValue is not value type constrained
                Func<dynamic?, bool, decimal, dynamic> dynamicWrapper = (dynamic? value, bool stepUp, decimal step) 
                    => UpdateValueWithStepNumeric(value, stepUp, step);

                newValue = dynamicWrapper(Value, stepUp, step);
            }
            else
            {
                var valueToUpdate = ConvertToDecimal(Value);

                var newValueToUpdate = valueToUpdate + (stepUp ? step : -step);

                if (Max.HasValue && newValueToUpdate > Max.Value || Min.HasValue && newValueToUpdate < Min.Value || object.Equals(Value, newValueToUpdate))
                {
                    return;
                }

                if ((typeof(TValue) == typeof(byte) || typeof(TValue) == typeof(byte?)) && (newValueToUpdate < 0 || newValueToUpdate > 255))
                {
                    return;
                }

                newValue = ConvertFromDecimal(newValueToUpdate);
            }

            if(object.Equals(newValue, Value))
            {
                return;
            }

            Value = newValue!;

            await ValueChanged.InvokeAsync(Value);
            if (FieldIdentifier.FieldName != null) { EditContext?.NotifyFieldChanged(FieldIdentifier); }
            await Change.InvokeAsync(Value);

            StateHasChanged();
        }

        async Task SetValueToBound(bool toMin)
        {
            if (Disabled || ReadOnly)
            {
                return;
            }

            var bound = toMin ? Min : Max;

            if (!bound.HasValue)
            {
                return;
            }

            var newValue = ConvertFromDecimal(bound.Value);

            if (object.Equals(newValue, Value))
            {
                return;
            }

            Value = newValue!;

            await ValueChanged.InvokeAsync(Value);
            if (FieldIdentifier.FieldName != null) { EditContext?.NotifyFieldChanged(FieldIdentifier); }
            await Change.InvokeAsync(Value);

            StateHasChanged();
        }

        /// <summary>
        /// Gets or sets the value.
        /// </summary>
        /// <value>The value.</value>
        [Parameter]
        public override TValue? Value
        {
            get
            {
                return _value;
            }
            set
            {
                if (!EqualityComparer<TValue>.Default.Equals(value, _value))
                {
                    _value = value;
                }

                if (!isTyping)
                {
                    stringValue = FormatValue(value);
                }
            }
        }

        /// <summary>
        /// Gets or sets the formatted value.
        /// </summary>
        /// <value>The formatted value.</value>
        protected string? FormattedValue
        {
            get
            {
                if (isTyping)
                {
                    return stringValue;
                }

                if (_value != null)
                {
                    if (Format != null)
                    {
                        if (_value is IFormattable formattable)
                        {
                            return formattable.ToString(Format, Culture);
                        }
                        decimal decimalValue = ConvertToDecimal(_value);
                        return decimalValue.ToString(Format, Culture);
                    }
                    return FormatValue(_value);
                }
                else
                {
                    return stringValue;
                }
            }
            set
            {
                _ = InternalValueChanged(value);
            }
        }

        /// <summary>
        /// Gets the value exposed via the <c>aria-valuenow</c> attribute of the spinbutton input.
        /// Returns the current numeric value formatted with the invariant culture, or <c>null</c> when there is no value.
        /// </summary>
        protected string? AriaValueNow
        {
            get
            {
                if (_value == null)
                {
                    return null;
                }

                return ConvertToDecimal(_value).ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Gets the value exposed via the <c>aria-valuemin</c> attribute of the spinbutton input.
        /// Returns the configured <see cref="Min" /> formatted with the invariant culture, or <c>null</c> when <see cref="Min" /> is not set.
        /// </summary>
        protected string? AriaValueMin => Min?.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Gets the value exposed via the <c>aria-valuemax</c> attribute of the spinbutton input.
        /// Returns the configured <see cref="Max" /> formatted with the invariant culture, or <c>null</c> when <see cref="Max" /> is not set.
        /// </summary>
        protected string? AriaValueMax => Max?.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Gets the value exposed via the <c>aria-valuetext</c> attribute of the spinbutton input.
        /// Returns the formatted display value when a non-trivial <see cref="Format" /> is applied, or <c>null</c> otherwise.
        /// </summary>
        protected string? AriaValueText
        {
            get
            {
                if (_value == null || string.IsNullOrEmpty(Format))
                {
                    return null;
                }

                return FormattedValue;
            }
        }

        /// <summary>
        /// Gets the value exposed via the <c>aria-invalid</c> attribute of the spinbutton input.
        /// Returns <c>"true"</c> when the current value is outside the configured <see cref="Min" />/<see cref="Max" /> range
        /// or the field has validation messages in the <see cref="FormComponent{T}.EditContext" />,
        /// otherwise the <c>aria-invalid</c> value supplied through <see cref="InputAttributes" />, or <c>null</c> when there is none.
        /// </summary>
        protected string? AriaInvalid
        {
            get
            {
                if (_value != null && (Min != null || Max != null))
                {
                    var current = ConvertToDecimal(_value);

                    if (Min != null && current < Min.Value || Max != null && current > Max.Value)
                    {
                        return "true";
                    }
                }

                if (ValidationAriaInvalid != null)
                {
                    return "true";
                }

                if (InputAttributes != null && InputAttributes.TryGetValue("aria-invalid", out var inputAriaInvalid))
                {
                    return inputAriaInvalid?.ToString();
                }

                return null;
            }
        }

        /// <summary>
        /// Gets a value indicating whether this instance has value.
        /// </summary>
        /// <value><c>true</c> if this instance has value; otherwise, <c>false</c>.</value>
        public override bool HasValue
        {
            get
            {
                return Value != null;
            }
        }

        /// <summary>
        /// Gets or sets the format.
        /// </summary>
        /// <value>The format.</value>
        [Parameter]
        public string? Format { get; set; }

        /// <summary>
        /// Gets or sets the step.
        /// </summary>
        /// <value>The step.</value>
        [Parameter]
        public string? Step { get; set; }

        private bool IsInteger()
        {
            var type = typeof(TValue).IsGenericType ? typeof(TValue).GetGenericArguments()[0] : typeof(TValue);

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Byte:
                case TypeCode.SByte:
                case TypeCode.UInt16:
                case TypeCode.UInt32:
                case TypeCode.UInt64:
                case TypeCode.Int16:
                case TypeCode.Int32:
                case TypeCode.Int64:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether is read only.
        /// </summary>
        /// <value><c>true</c> if is read only; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ReadOnly { get; set; }

        /// <summary>
        /// Gets or sets the maximum allowed text length.
        /// </summary>
        /// <value>The maximum length.</value>
        [Parameter]
        public long? MaxLength { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether up down buttons are shown.
        /// </summary>
        /// <value><c>true</c> if up down buttons are shown; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowUpDown { get; set; } = true;

        /// <summary>
        /// Gets or sets the text align.
        /// </summary>
        /// <value>The text align.</value>
        [Parameter]
        public TextAlign TextAlign { get; set; } = TextAlign.Left;

        /// <summary>
        /// Handles the change event.
        /// </summary>
        /// <param name="args">The <see cref="ChangeEventArgs"/> instance containing the event data.</param>
        protected async System.Threading.Tasks.Task OnChange(ChangeEventArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            isTyping = false;
            stringValue = $"{args.Value}";
            await InternalValueChanged(args.Value);
        }

        string? stringValue;
        bool isTyping;

        async Task SetValue(string? value)
        {
            isTyping = false;
            stringValue = value;
            await InternalValueChanged(value);
        }

        async Task OnInput(ChangeEventArgs args)
        {
            if (!Immediate)
            {
                return;
            }

            isTyping = true;
            await InternalValueChanged(args.Value, updateText: false);
        }

        private string FormatValue(TValue? value)
        {
            return value is IFormattable formattable ? formattable.ToString(null, Culture) : $"{value}";
        }

        private string RemoveFormatDecorations(object value)
        {
            string valueStr = value as string ?? $"{value}";

            valueStr = NormalizeDigits(valueStr);

            if (!string.IsNullOrEmpty(Format))
            {
                // Literals first: removing the currency symbol from inside a literal (R in 'EUR') would leave the rest of it behind.
                foreach (var literal in GetFormatLiterals(Format))
                {
                    valueStr = valueStr.Replace(literal, "", StringComparison.Ordinal);
                }

                if (!string.IsNullOrEmpty(Culture.NumberFormat.CurrencySymbol))
                {
                    valueStr = valueStr.Replace(Culture.NumberFormat.CurrencySymbol, "", StringComparison.Ordinal);
                }
            }

            return valueStr;
        }

        private static bool IsStandardFormat(string? format, char specifier)
        {
            return !string.IsNullOrEmpty(format) && format.Length <= 3 &&
                char.ToUpperInvariant(format[0]) == specifier && format.Skip(1).All(char.IsDigit);
        }

        private static bool IsSpace(char ch) => ch == ' ' || ch == '\u00A0' || ch == '\u202F';

        /// <summary>
        /// Determines whether the text uses the group separator of the component culture in a position where it cannot
        /// separate groups and has no decimal separator, e.g. <c>1.5</c> in a culture that groups with a period.
        /// Such text is ambiguous - the lenient .NET parsing ignores the separator and reads it as <c>15</c> - so it is
        /// rejected instead of committed. Text that also has the decimal separator is left to the lenient parsing,
        /// so a formatted value such as <c>1,500.00</c> can still be edited in place.
        /// </summary>
        private bool HasMisplacedGroupSeparator(string text)
        {
            var numberFormat = Culture.NumberFormat;
            var group = numberFormat.NumberGroupSeparator;
            var decimalSeparator = numberFormat.NumberDecimalSeparator;
            var sizes = numberFormat.NumberGroupSizes;

            if (IsStandardFormat(Format, 'C'))
            {
                group = numberFormat.CurrencyGroupSeparator;
                decimalSeparator = numberFormat.CurrencyDecimalSeparator;
                sizes = numberFormat.CurrencyGroupSizes;
            }
            else if (IsStandardFormat(Format, 'P'))
            {
                group = numberFormat.PercentGroupSeparator;
                decimalSeparator = numberFormat.PercentDecimalSeparator;
                sizes = numberFormat.PercentGroupSizes;
            }

            if (string.IsNullOrEmpty(group) || group == decimalSeparator)
            {
                return false;
            }

            foreach (var symbol in new[] { numberFormat.PercentSymbol, numberFormat.PerMilleSymbol, "%" })
            {
                if (!string.IsNullOrEmpty(symbol))
                {
                    text = text.Replace(symbol, "", StringComparison.Ordinal);
                }
            }

            if (group.Length == 1 && IsSpace(group[0]))
            {
                // A space, a no-break space and a narrow no-break space are typed and pasted interchangeably.
                text = new string(text.Select(ch => IsSpace(ch) ? group[0] : ch).ToArray());
            }

            text = text.Trim();

            foreach (var sign in new[] { numberFormat.NegativeSign, numberFormat.PositiveSign, "-", "+", "(" })
            {
                if (!string.IsNullOrEmpty(sign) && text.StartsWith(sign, StringComparison.Ordinal))
                {
                    text = text.Substring(sign.Length).TrimStart();
                    break;
                }
            }

            if (!text.Contains(group, StringComparison.Ordinal))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(decimalSeparator))
            {
                var decimalIndex = text.IndexOf(decimalSeparator, StringComparison.Ordinal);

                if (decimalIndex >= 0)
                {
                    // Only between digits of the fraction; a space group separator also precedes units and symbols.
                    var fraction = text.Substring(decimalIndex + decimalSeparator.Length);
                    var groupIndex = fraction.IndexOf(group, StringComparison.Ordinal);

                    return groupIndex >= 0 && groupIndex + group.Length < fraction.Length && char.IsDigit(fraction[groupIndex + group.Length]);
                }
            }

            var groups = text.Split(group);
            var last = groups.Length - 1;

            int SizeAt(int position) => sizes.Length == 0 ? 0 : sizes[Math.Min(position, sizes.Length - 1)];

            var leadingDigits = groups[0].Count(char.IsDigit);
            var leadingSize = SizeAt(last);

            if (leadingDigits == 0 || leadingSize > 0 && leadingDigits > leadingSize)
            {
                return true;
            }

            for (var i = last; i >= 1; i--)
            {
                var size = SizeAt(last - i);
                var digits = groups[i].TakeWhile(char.IsDigit).Count();

                if (size == 0 || digits != size || groups[i].Count(char.IsDigit) != size || i < last && groups[i].Length != size)
                {
                    return true;
                }
            }

            return false;
        }

        private string RemoveNonNumericCharacters(string valueStr)
        {
            var groupSeparator = Culture.NumberFormat.NumberGroupSeparator;

            if (!string.IsNullOrEmpty(groupSeparator) && groupSeparator != Culture.NumberFormat.NumberDecimalSeparator)
            {
                // Validated by HasMisplacedGroupSeparator. Integer types do not parse group separators.
                valueStr = valueStr.Replace(groupSeparator, "", StringComparison.Ordinal);
            }

            if (!string.IsNullOrEmpty(Format))
            {
                valueStr = valueStr.Replace(Culture.NumberFormat.NumberGroupSeparator, "", StringComparison.Ordinal);

                if (Culture.NumberFormat.CurrencyGroupSeparator != Culture.NumberFormat.NumberGroupSeparator)
                {
                    valueStr = valueStr.Replace(Culture.NumberFormat.CurrencyGroupSeparator, "", StringComparison.Ordinal);
                }
            }

            return new string(valueStr.Where(c => char.IsDigit(c) || char.IsPunctuation(c)).ToArray()).Replace("%", "", StringComparison.Ordinal);
        }

        private static readonly char[] customFormatActiveChars = { '#', '0', '.', ',', '%', '‰', 'E', 'e', '+', '-', ';' };

        private static IEnumerable<string> GetFormatLiterals(string format)
        {
            if (format.Length <= 3 && char.IsLetter(format[0]) && format.Skip(1).All(char.IsDigit))
            {
                yield break;
            }

            var literal = new System.Text.StringBuilder();

            for (var i = 0; i < format.Length; i++)
            {
                var ch = format[i];

                if (ch == '\'' || ch == '"')
                {
                    var close = format.IndexOf(ch, i + 1, StringComparison.Ordinal);
                    if (close < 0)
                    {
                        close = format.Length;
                    }
                    literal.Append(format, i + 1, close - i - 1);
                    i = close;
                }
                else if (ch == '\\' && i + 1 < format.Length)
                {
                    literal.Append(format[++i]);
                }
                else if (Array.IndexOf(customFormatActiveChars, ch) >= 0)
                {
                    if (literal.Length > 0)
                    {
                        yield return literal.ToString();
                        literal.Clear();
                    }
                }
                else
                {
                    literal.Append(ch);
                }
            }

            if (literal.Length > 0)
            {
                yield return literal.ToString();
            }
        }

        private static string NormalizeDigits(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            var sb = new System.Text.StringBuilder(input.Length);
            foreach (var ch in input)
            {
                if (char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.DecimalDigitNumber)
                {
                    var numeric = (int)char.GetNumericValue(ch); // 0..9
                    if (numeric >= 0 && numeric <= 9)
                    {
                        sb.Append((char)('0' + numeric));
                        continue;
                    }
                }
                sb.Append(ch);
            }
            return sb.ToString();
        }


        /// <summary>
        /// Gets or sets the function which returns TValue from string.
        /// </summary>
        [Parameter]
        public Func<string, TValue>? ConvertValue { get; set; }

        private async Task InternalValueChanged(object? value, bool updateText = true)
        {
            TValue? newValue = default(TValue);
            var rejected = false;
            try
            {
                if (value is TValue typedValue)
                {
                    newValue = typedValue;
                }
                else if (ConvertValue != null)
                {
                    newValue = ConvertValue($"{value}");
                }
                else if (value != null)
                {
                    var text = RemoveFormatDecorations(value);

                    if (HasMisplacedGroupSeparator(text))
                    {
                        rejected = true;
                    }
                    else
                    {
                        BindConverter.TryConvertTo<TValue>(RemoveNonNumericCharacters(text), Culture, out TValue? convertedValue);
                        newValue = convertedValue;
                    }
                }
            }
            catch
            {
                newValue = default(TValue)!;
            }

            if (rejected)
            {
                // Keep the current value. The text is restored on change, and left as typed while an Immediate edit is in progress.
                stringValue = updateText ? FormatValue(Value) : $"{value}";

                if (updateText && JSRuntime != null)
                {
                    await JSRuntime.InvokeAsync<string>("Radzen.setInputValue", input, FormattedValue);
                }

                return;
            }

            if (newValue != null)
            {
                newValue = ApplyMinMax(newValue);
            }

            var rawText = $"{value}";
            stringValue = updateText ? FormatValue(newValue) : rawText;

            if (EqualityComparer<TValue>.Default.Equals(Value, newValue))
            {
                if (updateText && JSRuntime != null)
                {
                    await JSRuntime.InvokeAsync<string>("Radzen.setInputValue", input, FormattedValue);
                }
                return;
            }

            Value = newValue;

            if (updateText && !ValueChanged.HasDelegate && JSRuntime != null)
            {
                await JSRuntime.InvokeAsync<string>("Radzen.setInputValue", input, FormattedValue);
            }

            await ValueChanged.InvokeAsync(Value);
            if (FieldIdentifier.FieldName != null) { EditContext?.NotifyFieldChanged(FieldIdentifier); }
            await Change.InvokeAsync(Value);
        }
        
        private TValue? ApplyMinMax(TValue? newValue)
        {
            if (Max == null && Min == null || newValue == null)
            {
                return newValue;
            }

            if (newValue is IComparable<decimal> c)
            {
                if (Max != null && c.CompareTo(Max.Value) > 0)
                {
                    return ConvertFromDecimal(Max.Value);
                }

                if (Min != null && c.CompareTo(Min.Value) < 0)
                {
                    return ConvertFromDecimal(Min.Value);
                }

                return newValue;
            }

            decimal? newValueAsDecimal;
            try
            {
                newValueAsDecimal = ConvertToDecimal(newValue);
            }
            catch
            {
                newValueAsDecimal = default;
            }

            if (newValueAsDecimal > Max)
            {
                newValueAsDecimal = Max.Value;
            }

            if (newValueAsDecimal < Min)
            {
                newValueAsDecimal = Min.Value;
            }
            return ConvertFromDecimal(newValueAsDecimal);
        }

        private decimal ConvertToDecimal(TValue? input)
        {
            if (input == null)
            {
                return default;
            }

            var converter = TypeDescriptor.GetConverter(typeof(TValue));
            if (converter.CanConvertTo(typeof(decimal)))
            {
                var converted = converter.ConvertTo(null, Culture, input, typeof(decimal));
                return converted != null ? (decimal)converted : decimal.Zero;
            }
            try
            {
                var changed = ConvertType.ChangeType(input, typeof(decimal), Culture);
                return changed != null ? (decimal)changed : decimal.Zero;
            }
            catch
            {
                return decimal.Zero;
            }
        }

        private TValue? ConvertFromDecimal(decimal? input)
        {
            if (input == null)
            {
                return default(TValue?);
            }

            var converter = TypeDescriptor.GetConverter(typeof(TValue));
            if (converter.CanConvertFrom(typeof(decimal)))
            {
                var result = converter.ConvertFrom(null, Culture, input);
                return result != null ? (TValue)result : default(TValue)!;
            }
            
            var changeTypeResult = ConvertType.ChangeType(input, typeof(TValue), Culture);
            return changeTypeResult != null ? (TValue)changeTypeResult : default(TValue)!;
        }

        /// <summary>
        /// Determines the minimum value.
        /// </summary>
        /// <value>The minimum value.</value>
        [Parameter]
        public decimal? Min { get; set; }

        /// <summary>
        /// Determines the maximum value.
        /// </summary>
        /// <value>The maximum value.</value>
        [Parameter]
        public decimal? Max { get; set; }

        /// <inheritdoc />
        public override async Task SetParametersAsync(ParameterView parameters)
        {
            bool minChanged = parameters.DidParameterChange(nameof(Min), Min);
            bool maxChanged = parameters.DidParameterChange(nameof(Max), Max);

            if (minChanged || maxChanged || parameters.DidParameterChange(nameof(Visible), Visible))
            {
                _jsParamsChanged = true;
            }

            await base.SetParametersAsync(parameters);

            if (minChanged && IsJSRuntimeAvailable)
            {
                await InternalValueChanged(Value);
            }

            if (maxChanged && IsJSRuntimeAvailable)
            {
                await InternalValueChanged(Value);
            }
        }

        /// <summary>
        /// Gets or sets an event callback raised when a key is pressed while the input is focused.
        /// Call <see cref="NumericKeyboardEventArgs.PreventDefault" /> on the argument to suppress the built-in
        /// ArrowUp/ArrowDown increment/decrement behavior and allow custom key handling (e.g. navigating to
        /// the next/previous input).
        /// </summary>
        [Parameter]
        public EventCallback<NumericKeyboardEventArgs> KeyDown { get; set; }

        bool preventKeyPress;
        bool stopKeydownPropagation;

        async Task OnKeyPress(KeyboardEventArgs args)
        {
            var key = args.Code != null ? args.Code : args.Key;

            NumericKeyboardEventArgs? keyDownArgs = null;
            if (KeyDown.HasDelegate)
            {
                keyDownArgs = new NumericKeyboardEventArgs { OriginalEvent = args };
                await KeyDown.InvokeAsync(keyDownArgs);
            }

            if ((key == "ArrowUp" || key == "ArrowDown") && keyDownArgs?.IsDefaultPrevented != true)
            {
                stopKeydownPropagation = true;
                preventKeyPress = true;

                if (key == "ArrowUp")
                {
                    await UpdateValueWithStep(true);
                }
                else
                {
                    await UpdateValueWithStep(false);
                }

                preventKeyPress = false;
            }
            else if ((key == "Home" && Min.HasValue || key == "End" && Max.HasValue) && keyDownArgs?.IsDefaultPrevented != true)
            {
                stopKeydownPropagation = true;
                preventKeyPress = true;

                await SetValueToBound(key == "Home");

                preventKeyPress = false;
            }
            else
            {
                stopKeydownPropagation = false;
                preventKeyPress = false;
            }
        }

        /// <summary>
        /// Gets or sets the accessible name applied to the spinbutton input via the <c>aria-label</c> attribute.
        /// When not set, the component falls back to <see cref="FormComponent{T}.Name" /> so the spinbutton has an accessible name by default.
        /// </summary>
        [Parameter]
        public string? AriaLabel { get; set; }

        /// <summary>
        /// Gets the accessible name applied to the spinbutton input. Returns <c>null</c> when the consumer has already
        /// supplied an <c>aria-label</c> or <c>aria-labelledby</c> attribute via <see cref="RadzenComponent.Attributes" />, so a
        /// consumer-supplied accessible name is never overridden. When <see cref="InputAttributes" /> carries an <c>aria-label</c>
        /// that value is returned, because the markup sets <c>aria-label</c> after splatting <see cref="InputAttributes" /> and
        /// Blazor keeps the last duplicate attribute; returning <c>null</c> there would remove the consumer's label.
        /// </summary>
        protected string? InputAriaLabel
        {
            get
            {
                if (Attributes != null && (Attributes.ContainsKey("aria-label") || Attributes.ContainsKey("aria-labelledby")))
                {
                    return null;
                }

                if (InputAttributes != null)
                {
                    if (InputAttributes.TryGetValue("aria-label", out var inputAriaLabel))
                    {
                        return inputAriaLabel?.ToString();
                    }

                    if (InputAttributes.ContainsKey("aria-labelledby"))
                    {
                        return null;
                    }
                }

                return !string.IsNullOrEmpty(AriaLabel) ? AriaLabel : FormFieldContext != null ? null : Name;
            }
        }

        /// <summary>
        /// Gets the id of the input element: <see cref="FormComponent{T}.Name"/> when set, otherwise an id derived from the component id.
        /// </summary>
        protected string InputId => Name ?? $"{GetId()}-input";

        /// <inheritdoc />
        protected override string? LabelTargetId => InputId;

        private string? upAriaLabel;

        /// <summary>
        /// Gets or sets the up button aria-label attribute.
        /// </summary>
        [Parameter]
        public string UpAriaLabel { get => upAriaLabel ?? Localize(nameof(RadzenStrings.Numeric_UpAriaLabel)); set => upAriaLabel = value; }

        private string? downAriaLabel;

        /// <summary>
        /// Gets or sets the down button aria-label attribute.
        /// </summary>
        [Parameter]
        public string DownAriaLabel { get => downAriaLabel ?? Localize(nameof(RadzenStrings.Numeric_DownAriaLabel)); set => downAriaLabel = value; }

        /// <summary>
        /// Sets the focus on the input element.
        /// </summary>
        public override async ValueTask FocusAsync()
        {
            await input.FocusAsync();
        }
    }
}
