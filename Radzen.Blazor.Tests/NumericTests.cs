using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class NumericTests
    {
        [Fact]
        public void Numeric_Renders_CssClasses()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            component.Render();

            Assert.Contains(@$"rz-numeric", component.Markup);
            Assert.Contains(@$"rz-numeric-up", component.Markup);
            Assert.Contains(@$"rz-numeric-down", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_ValueParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var value = 3.5;

            component.SetParametersAndRender(parameters => parameters.Add<double>(p => p.Value, value));

            Assert.Contains(@$"value=""{value}""", component.Markup);
        }

        [Fact]
        public void Numeric_Respect_MinParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var minValue = 2;
            var raised = false;

            component.SetParametersAndRender(parameters =>
            {
                component.SetParametersAndRender(parameters => parameters.Add(p => p.Change, args => { raised = true; }));
                parameters.Add<double>(p => p.Value, minValue);
                parameters.Add<decimal?>(p => p.Min, minValue);
            });

            component.Find(".rz-numeric-down").Click();

            Assert.False(raised, $"Numeric value should Change event if value is less than min value.");
        }

        [Fact]
        public void Numeric_Respect_Nullable_With_MinParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double?>>();

            var raised = false;
            var value = 3.5;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
                parameters.Add<decimal?>(p => p.Min, 1);
            });

            component.Find("input").Change(value);

            Assert.True(raised);
            Assert.True(object.Equals(value, newValue));

            component.Find("input").Change("");

            Assert.True(raised);
            Assert.True(object.Equals(null, newValue));
        }

        [Fact]
        public void Numeric_Respect_MaxParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var maxValue = 10;
            var raised = false;

            component.SetParametersAndRender(parameters =>
            {
                component.SetParametersAndRender(parameters => parameters.Add(p => p.Change, args => { raised = true; }));
                parameters.Add<double>(p => p.Value, maxValue);
                parameters.Add<decimal?>(p => p.Max, maxValue);
            });

            component.Find(".rz-numeric-up").Click();

            Assert.False(raised, $"Numeric value should Change event if value is less than min value.");
        }

        [Fact]
        public void Numeric_Renders_StyleParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var value = "width:20px";

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Style, value));

            Assert.Contains(@$"style=""{value}""", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_UnmatchedParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("autofocus", ""));

            Assert.Contains(@$"autofocus", component.Markup);
        }


        [Fact]
        public void Numeric_Renders_NameParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var value = "Test";

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Name, value));

            Assert.Contains(@$"name=""{value}""", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_TabIndexParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var value = 1;

            component.SetParametersAndRender(parameters => parameters.Add<int>(p => p.TabIndex, value));

            Assert.Contains(@$"tabindex=""{value}""", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_PlaceholderParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var value = "Test";

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Placeholder, value));

            Assert.Contains(@$"placeholder=""{value}""", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_DisabledParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            component.SetParametersAndRender(parameters => parameters.Add<bool>(p => p.Disabled, true));

            Assert.Contains(@$"disabled", component.Markup);
            Assert.Contains(@$"rz-state-disabled", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_ReadOnlyParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var value = true;

            component.SetParametersAndRender(parameters => parameters.Add<bool>(p => p.ReadOnly, value));

            Assert.Contains(@$"readonly", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_AutoCompleteParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", false));

            Assert.Contains(@$"autocomplete=""off""", component.Markup);
            Assert.Contains(@$"aria-autocomplete=""none""", component.Markup);

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", true));

            Assert.Contains(@$"autocomplete=""on""", component.Markup);
            Assert.DoesNotContain(@$"aria-autocomplete", component.Markup);

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("autocomplete", "custom"));

            Assert.Contains(@$"autocomplete=""custom""", component.Markup);
            Assert.DoesNotContain(@$"aria-autocomplete", component.Markup);

            component.Instance.DefaultAutoCompleteAttribute = "autocomplete-custom";
            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", false));

            Assert.Contains(@$"autocomplete=""autocomplete-custom""", component.Markup);
            Assert.Contains(@$"aria-autocomplete=""none""", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_TypedAutoCompleteParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", false));
            component.SetParametersAndRender(parameters => parameters.Add<AutoCompleteType>(p => p.AutoCompleteType, AutoCompleteType.On));

            Assert.Contains(@$"autocomplete=""off""", component.Markup);

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", true));
            component.SetParametersAndRender(parameters => parameters.Add<AutoCompleteType>(p => p.AutoCompleteType, AutoCompleteType.Off));

            Assert.Contains(@$"autocomplete=""off""", component.Markup);

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", true));
            component.SetParametersAndRender(parameters => parameters.Add<AutoCompleteType>(p => p.AutoCompleteType, AutoCompleteType.BdayMonth));

            Assert.Contains(@$"autocomplete=""{AutoCompleteType.BdayMonth.GetAutoCompleteValue()}""", component.Markup);

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("AutoComplete", true));
            component.SetParametersAndRender(parameters => parameters.Add<AutoCompleteType>(p => p.AutoCompleteType, AutoCompleteType.BdayYear));

            Assert.Contains(@$"autocomplete=""{AutoCompleteType.BdayYear.GetAutoCompleteValue()}""", component.Markup);
        }

        [Fact]
        public void Numeric_Raises_ChangedEvent()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var raised = false;
            var value = 3.5;
            object newValue = null;

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Change, args => { raised = true; newValue = args; }));

            component.Find("input").Change(value);

            Assert.True(raised);
            Assert.True(object.Equals(value, newValue));
        }

        [Fact]
        public void Numeric_Raises_ChangeEvent_OnBackspace_When_Immediate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double?>>(parameters =>
                parameters.Add(p => p.Immediate, true).Add(p => p.Value, 5));

            var raised = false;
            object newValue = 1;

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Change, args => { raised = true; newValue = args; }));

            component.Find("input").Input("");

            Assert.True(raised);
            Assert.Null(newValue);
        }

        [Fact]
        public void Numeric_Raises_ChangeEvent_OnEveryKeystroke_When_Immediate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double?>>(parameters =>
                parameters.Add(p => p.Immediate, true));

            var values = new List<double?>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Change, values.Add));

            component.Find("input").Input("5");
            component.Find("input").Input("57");

            Assert.Equal(new double?[] { 5, 57 }, values);
        }

        [Fact]
        public void Numeric_Does_Not_Raise_ChangeEvent_OnInput_When_Not_Immediate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double?>>();

            Assert.Throws<MissingEventHandlerException>(() => component.Find("input").Input("5"));
        }

        [Fact]
        public void Numeric_Immediate_Keeps_Typed_Text_Until_Change()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            double value = 527;

            var component = ctx.RenderComponent<RadzenNumeric<double>>(parameters =>
                parameters.Add(p => p.Immediate, true).Add(p => p.Format, "###.## m2").Add(p => p.Value, value)
                    .Add(p => p.ValueChanged, v => value = v));

            Assert.Equal("527 m2", component.Find("input").GetAttribute("value"));

            component.Find("input").Input("527 m27");

            Assert.Equal(5277, value);
            Assert.Equal("527 m27", component.Find("input").GetAttribute("value"));

            component.Find("input").Change("527 m27");

            Assert.Equal(5277, value);
            Assert.Equal("5277 m2", component.Find("input").GetAttribute("value"));
        }

        [Fact]
        public void Numeric_Immediate_Does_Not_Register_Format_Literal_Digits()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            double value = 0;

            var component = ctx.RenderComponent<RadzenNumeric<double>>(parameters =>
                parameters.Add(p => p.Immediate, true).Add(p => p.Format, "###.## m2").Add(p => p.Value, value)
                    .Add(p => p.ValueChanged, v => value = v));

            component.Find("input").Input(" m25");

            Assert.Equal(5, value);
        }

        [Fact]
        public void Numeric_Change_Does_Not_Leak_Format_Literal_Digits_Into_Value()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            double value = 0;

            var component = ctx.RenderComponent<RadzenNumeric<double>>(parameters =>
                parameters.Add(p => p.Format, "###.## m2").Add(p => p.Value, value)
                    .Add(p => p.ValueChanged, v => value = v));

            component.Find("input").Change("527 m2");

            Assert.Equal(527, value);
        }

        [Fact]
        public void Numeric_Raises_ValueChangedEvent()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var raised = false;
            var value = 3.5;
            object newValue = null;

            component.SetParametersAndRender(parameters => parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; }));

            component.Find("input").Change(value);

            Assert.True(raised);
            Assert.True(object.Equals(value, newValue));
        }

        [Fact]
        public void Numeric_Raises_ChangedAndValueChangedEventOnStepUp()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var raised = false;
            var value = 3.5;
            var expectedValue = 5.5;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<double>(p => p.Value, value);
                parameters.Add(p => p.Step, "2");
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-numeric-up").Click();

            Assert.True(raised, "Numeric Change should be raised on step up");
            Assert.True(object.Equals(expectedValue, newValue), $"Numeric value should be incremented on step up. Expected value: {expectedValue}, value: {newValue}");

            raised = false;

            component.SetParametersAndRender(parameters => parameters.Add(p => p.ValueChanged, args => { raised = true; }));

            component.Find(".rz-numeric-up").Click();

            Assert.True(raised, "Numeric ValueChanged should be raised on step up");
        }

        [Fact]
        public void Numeric_Raises_ChangedAndValueChangedEventOnStepDown()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            var raised = false;
            var value = 3.5;
            var expectedValue = 1.5;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<double>(p => p.Value, value);
                parameters.Add(p => p.Step, "2");
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-numeric-down").Click();

            Assert.True(raised, "Numeric Change should be raised on step up");
            Assert.True(object.Equals(expectedValue, newValue), $"Numeric value should be incremented on step up. Expected value: {expectedValue}, value: {newValue}");

            raised = false;

            component.SetParametersAndRender(parameters => parameters.Add(p => p.ValueChanged, args => { raised = true; }));

            component.Find(".rz-numeric-down").Click();

            Assert.True(raised, "Numeric ValueChanged should be raised on step up");
        }

        [Fact]
        public void Numeric_UpDown_Rendered()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            component.Render();

            Assert.Contains(@$"rz-numeric-button-icon", component.Markup);
            Assert.Contains(@$"rz-numeric-up", component.Markup);
            Assert.Contains(@$"rz-numeric-down", component.Markup);
        }

        [Fact]
        public void Numeric_UpDown_NotRenderedIfHidden()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>(ComponentParameter.CreateParameter(nameof(RadzenNumeric<double>.ShowUpDown), false));

            component.Render();

            Assert.DoesNotContain(@$"rz-numeric-button-icon", component.Markup);
            Assert.DoesNotContain(@$"rz-numeric-up", component.Markup);
            Assert.DoesNotContain(@$"rz-numeric-down", component.Markup);
        }

        [Fact]
        public void Numeric_Formatted()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            double valueToTest = 100.234;
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<double>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<double>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<double>.Value), valueToTest)
            );

            component.Render();

            Assert.Contains($" value=\"{valueToTest.ToString(format)}\"", component.Markup);
        }
        
        public static TheoryData<decimal, decimal> NumericFormatterPreservesLeadingZerosData =>
            new()
            {
                { 10.000m, 100.000m },
                { 100.000m, 10.000m }
            };
        
        [Theory]
        [MemberData(nameof(NumericFormatterPreservesLeadingZerosData))]
        public void Numeric_Formatter_PreservesLeadingZeros(decimal oldValue, decimal newValue)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            string format = "0.000";

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<decimal>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<decimal>.Value), oldValue)
            );

            component.Render();
            
            Assert.Contains($" value=\"{oldValue.ToString(format)}\"", component.Markup);

            component.Find("input").Change(newValue);
            
            Assert.Contains($" value=\"{newValue.ToString(format)}\"", component.Markup);
        }

        [Fact]
        public void Numeric_Uses_ConvertValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var value = new Dollars(11m);
            Dollars? ConvertFunc(string s) => decimal.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var val) ? new Dollars(val) : null;
            var component = ctx.RenderComponent<RadzenNumeric<Dollars?>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars?>.ConvertValue), (Func<string, Dollars?>)ConvertFunc),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars?>.Value), value),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Culture), System.Globalization.CultureInfo.InvariantCulture)
            );

            component.Render();
            
            Assert.Contains($" value=\"{value.ToString()}\"", component.Markup);

            var newValue = new Dollars(13.53m);
            component.Find("input").Change("13.53");

            Assert.Contains($" value=\"{newValue.ToString()}\"", component.Markup);
        }

        [Fact]
        public void Numeric_Supports_TypeConverter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = new Dollars(100.234m);
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<Dollars>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Value), valueToTest)
            );

            component.Render();

            Assert.Contains($" value=\"{valueToTest.ToString(format, System.Globalization.CultureInfo.CurrentCulture)}\"", component.Markup);
        }
        [Fact]
        public void Numeric_Supports_TypeConverterWithCulture()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = new Dollars(100.234m);
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<Dollars>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Value), valueToTest),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Culture), System.Globalization.CultureInfo.InvariantCulture)
            );

            component.Render();

            Assert.Contains($" value=\"{valueToTest.ToString(format, System.Globalization.CultureInfo.InvariantCulture)}\"", component.Markup);
        }

        [Fact]
        public void Numeric_Supports_EmptyString()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = "";
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<string>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Value), valueToTest),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Culture), System.Globalization.CultureInfo.InvariantCulture)
            );

            component.Render();

            Assert.Contains($" value=\"0.00\"", component.Markup);
        }

        [Fact]
        public void Numeric_Supports_ValueString()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = "12.50";
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<string>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Value), valueToTest),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Culture), System.Globalization.CultureInfo.InvariantCulture)
            );

            component.Render();

            Assert.Contains($" value=\"{valueToTest}\"", component.Markup);
        }

        [Fact]
        public void Numeric_Supports_ValueStringEsCLCulture()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = "12,50";
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<string>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Value), valueToTest),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Culture), System.Globalization.CultureInfo.GetCultureInfo("es-CL"))
            );

            component.Render();

            Assert.Contains($" value=\"{valueToTest}\"", component.Markup);
        }

        [Fact]
        public void Numeric_Supports_ValueStringEnUSCulture()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = "12.50";
            string format = "0.00";

            var component = ctx.RenderComponent<RadzenNumeric<string>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<string>.Value), valueToTest),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Dollars>.Culture), System.Globalization.CultureInfo.GetCultureInfo("en-US"))
            );

            component.Render();

            Assert.Contains($" value=\"{valueToTest}\"", component.Markup);
        }

        [Fact]
        public void Numeric_Supports_IComparable()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<Dollars>>();

            var maxValue = 2;

            component.SetParametersAndRender(parameters =>
            {
                component.SetParametersAndRender(parameters =>
                {
                    parameters.Add(p => p.Value, new Dollars(1m));
                    parameters.Add(p => p.Max, maxValue);
                });
            });
            
            component.Find("input").Change(13.53);

            var maxDollars = new Dollars(maxValue);
            Assert.Contains($" value=\"{maxDollars}\"", component.Markup);
            Assert.Equal(component.Instance.Value, maxDollars);
        }

        [Fact]
        public void Numeric_Format_WithOptionalDecimals_PreservesValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<float>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<float>.Format), "0.##"),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<float>.Culture), System.Globalization.CultureInfo.InvariantCulture)
            );

            object newValue = null;
            component.SetParametersAndRender(parameters =>
                parameters.Add(p => p.Change, args => { newValue = args; }));

            component.Find("input").Change("10.55");

            Assert.NotNull(newValue);
            Assert.Equal(10.55f, (float)newValue, precision: 2);
        }

        [Fact]
        public void Numeric_Format_WithOptionalDecimals_PreservesValue_CommaCulture()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

            var component = ctx.RenderComponent<RadzenNumeric<float>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<float>.Format), "0.##"),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<float>.Culture), culture)
            );

            object newValue = null;
            component.SetParametersAndRender(parameters =>
                parameters.Add(p => p.Change, args => { newValue = args; }));

            component.Find("input").Change("10,55");

            Assert.NotNull(newValue);
            Assert.Equal(10.55f, (float)newValue, precision: 2);
        }

        [Fact]
        public void Numeric_Supports_IFormattable()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var valueToTest = new Temperature(60.23m);
            const string format = "F";

            var component = ctx.RenderComponent<RadzenNumeric<Temperature>>(
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Temperature>.Format), format),
                ComponentParameter.CreateParameter(nameof(RadzenNumeric<Temperature>.Value), valueToTest)
            );

            component.Render();

            var input = component.Find("input").GetAttribute("value");
            input.MarkupMatches(valueToTest.ToString(format));
        }

        [Fact]
        public void Numeric_Raises_KeyDownEvent()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 5));

            NumericKeyboardEventArgs raised = null;

            component.SetParametersAndRender(parameters => parameters.Add(p => p.KeyDown, args => { raised = args; }));

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", Code = "ArrowUp" });

            Assert.NotNull(raised);
            Assert.Equal("ArrowUp", raised.OriginalEvent.Code);
            Assert.False(raised.IsDefaultPrevented);
        }

        [Fact]
        public void Numeric_KeyDown_PreventDefault_Suppresses_ArrowUp_Increment()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 5));

            var changeRaised = false;

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.KeyDown, args => args.PreventDefault())
                .Add(p => p.Change, _ => changeRaised = true));

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", Code = "ArrowUp" });

            Assert.False(changeRaised);
            Assert.Equal(5, component.Instance.Value);
        }

        [Fact]
        public void Numeric_KeyDown_PreventDefault_Suppresses_ArrowDown_Decrement()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 5));

            var changeRaised = false;

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.KeyDown, args => args.PreventDefault())
                .Add(p => p.Change, _ => changeRaised = true));

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "ArrowDown", Code = "ArrowDown" });

            Assert.False(changeRaised);
            Assert.Equal(5, component.Instance.Value);
        }

        [Fact]
        public void Numeric_KeyDown_Without_PreventDefault_Still_Increments_On_ArrowUp()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 5));

            var changeRaised = false;

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.KeyDown, _ => { })
                .Add(p => p.Change, _ => changeRaised = true));

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", Code = "ArrowUp" });

            Assert.True(changeRaised);
            Assert.Equal(6, component.Instance.Value);
        }

        [Fact]
        public void Numeric_Renders_SpinbuttonRole()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<double>>();

            Assert.Contains(@$"role=""spinbutton""", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_AriaValueNow()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 42));

            Assert.Contains(@$"aria-valuenow=""42""", component.Markup);
        }

        [Fact]
        public void Numeric_Omits_AriaValueNow_WhenNoValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int?>>();

            Assert.DoesNotContain(@$"aria-valuenow", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_AriaValueMin_WhenMinSet()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Min, 5));

            Assert.Contains(@$"aria-valuemin=""5""", component.Markup);
        }

        [Fact]
        public void Numeric_Omits_AriaValueMin_WhenMinNotSet()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>();

            Assert.DoesNotContain(@$"aria-valuemin", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_AriaValueMax_WhenMaxSet()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Max, 100));

            Assert.Contains(@$"aria-valuemax=""100""", component.Markup);
        }

        [Fact]
        public void Numeric_Omits_AriaValueMax_WhenMaxNotSet()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>();

            Assert.DoesNotContain(@$"aria-valuemax", component.Markup);
        }

        [Fact]
        public void Numeric_Renders_AriaValueText_WhenFormatSet()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters =>
            {
                parameters.Add(p => p.Value, 1234.5m);
                parameters.Add(p => p.Format, "c");
            });

            Assert.Contains(@$"aria-valuetext=", component.Markup);
        }

        [Fact]
        public void Numeric_Omits_AriaValueText_WhenNoFormat()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 42));

            Assert.DoesNotContain(@$"aria-valuetext", component.Markup);
        }

        [Fact]
        public void Numeric_HomeKey_SetsValueToMin()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters =>
            {
                parameters.Add(p => p.Value, 50);
                parameters.Add(p => p.Min, 5);
                parameters.Add(p => p.Max, 100);
            });

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "Home", Code = "Home" });

            Assert.Equal(5, component.Instance.Value);
        }

        [Fact]
        public void Numeric_EndKey_SetsValueToMax()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters =>
            {
                parameters.Add(p => p.Value, 50);
                parameters.Add(p => p.Min, 5);
                parameters.Add(p => p.Max, 100);
            });

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "End", Code = "End" });

            Assert.Equal(100, component.Instance.Value);
        }

        [Fact]
        public void Numeric_HomeKey_NoMin_DoesNotChangeValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters.Add(p => p.Value, 50));

            component.Find("input").KeyDown(new KeyboardEventArgs { Key = "Home", Code = "Home" });

            Assert.Equal(50, component.Instance.Value);
        }
    

        [Fact]
        public void Numeric_Keeps_AriaLabel_From_InputAttributes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters
                .Add(p => p.InputAttributes, new Dictionary<string, object> { ["aria-label"] = "Hops" }));

            var input = component.Find("input[role=spinbutton]");

            Assert.Equal("Hops", input.GetAttribute("aria-label"));
        }

        [Fact]
        public void Numeric_Keeps_AriaInvalid_From_InputAttributes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .Add(p => p.InputAttributes, new Dictionary<string, object> { ["aria-invalid"] = "true" }));

            var input = component.Find("input[role=spinbutton]");

            Assert.Equal("true", input.GetAttribute("aria-invalid"));
        }

        [Fact]
        public void Numeric_Out_Of_Range_AriaInvalid_Wins_Over_InputAttributes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .Add(p => p.Value, 200m)
                .Add(p => p.Max, 100m)
                .Add(p => p.InputAttributes, new Dictionary<string, object> { ["aria-invalid"] = "false" }));

            var input = component.Find("input[role=spinbutton]");

            Assert.Equal("true", input.GetAttribute("aria-invalid"));
        }

        class AriaInvalidModel
        {
            public decimal Amount { get; set; }
        }

        [Fact]
        public void Numeric_AriaInvalid_Follows_EditContext_Validation_State()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var model = new AriaInvalidModel();
            var editContext = new EditContext(model);
            var messages = new ValidationMessageStore(editContext);

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .AddCascadingValue(editContext)
                .Add(p => p.Value, model.Amount)
                .Add(p => p.ValueExpression, () => model.Amount));

            Assert.False(component.Find("input[role=spinbutton]").HasAttribute("aria-invalid"));

            component.InvokeAsync(() =>
            {
                messages.Add(editContext.Field(nameof(AriaInvalidModel.Amount)), "Amount is invalid");
                editContext.NotifyValidationStateChanged();
            });

            Assert.Equal("true", component.Find("input[role=spinbutton]").GetAttribute("aria-invalid"));

            component.InvokeAsync(() =>
            {
                messages.Clear();
                editContext.NotifyValidationStateChanged();
            });

            Assert.False(component.Find("input[role=spinbutton]").HasAttribute("aria-invalid"));
        }

        [Fact]
        public void Numeric_InputAttributes_AriaLabel_Wins_Over_AriaLabel_Parameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters
                .Add(p => p.AriaLabel, "Ignored")
                .Add(p => p.InputAttributes, new Dictionary<string, object> { ["aria-label"] = "Hops" }));

            var input = component.Find("input[role=spinbutton]");

            Assert.Equal("Hops", input.GetAttribute("aria-label"));
        }

        [Fact]
        public void Numeric_Keeps_AriaLabelledBy_From_InputAttributes_Without_AriaLabel()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenNumeric<int>>(parameters => parameters
                .Add(p => p.Name, "hops")
                .Add(p => p.InputAttributes, new Dictionary<string, object> { ["aria-labelledby"] = "hops-label" }));

            var input = component.Find("input[role=spinbutton]");

            Assert.Equal("hops-label", input.GetAttribute("aria-labelledby"));
            Assert.False(input.HasAttribute("aria-label"));
        }

        [Fact]
        public void Numeric_Passes_Culture_Separators_To_Js()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

            ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .Add(p => p.Min, 0)
                .Add(p => p.Max, 100)
                .Add(p => p.Culture, culture));

            var invocation = Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.createNumeric");

            Assert.Equal(culture.NumberFormat.NumberDecimalSeparator, invocation.Arguments[2]);
            Assert.Equal(culture.NumberFormat.NumberGroupSeparator, invocation.Arguments[6]);
        }

        [Fact]
        public void Numeric_Displays_Value_In_Component_Culture_Without_Format()
        {
            var current = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");

            try
            {
                using var ctx = new TestContext();
                ctx.JSInterop.Mode = JSRuntimeMode.Loose;

                decimal? value = 1.5m;

                var component = ctx.RenderComponent<RadzenNumeric<decimal?>>(parameters => parameters
                    .Add(p => p.Value, value)
                    .Add(p => p.ValueChanged, v => value = v)
                    .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo("vi-VN")));

                Assert.Equal("1,5", component.Find("input").GetAttribute("value"));

                component.Find("input").Change("2,5");

                Assert.Equal(2.5m, value);
                Assert.Equal("2,5", component.Find("input").GetAttribute("value"));

                component.Find("input").Change(component.Find("input").GetAttribute("value") + "2");

                Assert.Equal(2.52m, value);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = current;
            }
        }

        [Theory]
        [InlineData("vi-VN", "1.5")]
        [InlineData("vi-VN", "1.50")]
        [InlineData("vi-VN", "12.5")]
        [InlineData("vi-VN", "1.5000")]
        [InlineData("vi-VN", "1.")]
        [InlineData("vi-VN", ".5")]
        [InlineData("vi-VN", "1.234.5")]
        [InlineData("vi-VN", "-1.5")]
        [InlineData("de-DE", "1.5")]
        [InlineData("en-US", "1,5")]
        public void Numeric_Rejects_Text_With_Misplaced_Group_Separator(string cultureName, string text)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal? value = null;
            var changes = 0;

            var component = ctx.RenderComponent<RadzenNumeric<decimal?>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => { value = v; changes++; })
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo(cultureName)));

            component.Find("input").Change(text);

            Assert.Null(value);
            Assert.Equal(0, changes);
            Assert.Equal(string.Empty, component.Find("input").GetAttribute("value") ?? string.Empty);
        }

        [Fact]
        public void Numeric_Keeps_Previous_Value_When_Text_Has_Misplaced_Group_Separator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal? value = 7.25m;
            var changes = 0;

            var component = ctx.RenderComponent<RadzenNumeric<decimal?>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => { value = v; changes++; })
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo("vi-VN")));

            component.Find("input").Change("1.5");

            Assert.Equal(7.25m, value);
            Assert.Equal(0, changes);
            Assert.Equal("7,25", component.Find("input").GetAttribute("value"));

            var setInputValue = ctx.JSInterop.Invocations.Last(i => i.Identifier == "Radzen.setInputValue");
            Assert.Equal("7,25", setInputValue.Arguments[1]);
        }

        [Theory]
        [InlineData("vi-VN", "1.500", 1500)]
        [InlineData("vi-VN", "1.234.567", 1234567)]
        [InlineData("vi-VN", "-1.500", -1500)]
        [InlineData("vi-VN", "1.500,25", 1500.25)]
        [InlineData("vi-VN", "1500", 1500)]
        [InlineData("vi-VN", "1,5", 1.5)]
        [InlineData("en-US", "1,500.5", 1500.5)]
        [InlineData("en-US", "1.5", 1.5)]
        [InlineData("hi-IN", "12,34,567", 1234567)]
        public void Numeric_Accepts_Text_With_Well_Placed_Group_Separator(string cultureName, string text, double expected)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal? value = null;

            var component = ctx.RenderComponent<RadzenNumeric<decimal?>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => value = v)
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo(cultureName)));

            component.Find("input").Change(text);

            Assert.Equal((decimal)expected, value);
        }

        [Fact]
        public void Numeric_Rejects_Misplaced_Group_Separator_With_Format()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal? value = 1500m;

            var component = ctx.RenderComponent<RadzenNumeric<decimal?>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => value = v)
                .Add(p => p.Format, "n2")
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo("vi-VN")));

            Assert.Equal("1.500,00", component.Find("input").GetAttribute("value"));

            component.Find("input").Change("1.5");

            Assert.Equal(1500m, value);

            component.Find("input").Change("2.500,00");

            Assert.Equal(2500m, value);
        }

        [Theory]
        [InlineData("vi-VN", null, "1234.567")]
        [InlineData("vi-VN", null, "1.5a00")]
        [InlineData("vi-VN", null, "1,2.345")]
        [InlineData("hi-IN", null, "123,456")]
        [InlineData("fr-FR", null, "1 5")]
        [InlineData("fr-FR", null, "1 5")]
        [InlineData("cs-CZ", null, "1 5")]
        [InlineData("de-CH", null, "1{group}5")]
        [InlineData("de-AT", "c", "1.5")]
        [InlineData("en-US", "c", "$1,5")]
        [InlineData("en-US", "p0", "1,5 %")]
        public void Numeric_Rejects_Misplaced_Group_Separator_Of_The_Format(string cultureName, string format, string text)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal value = 7m;
            var changes = 0;

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => { value = v; changes++; })
                .Add(p => p.Format, format)
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo(cultureName)));

            // The group separator of a culture depends on the ICU version (de-CH uses ' or ’), so {group} takes it from the culture.
            text = text.Replace("{group}", System.Globalization.CultureInfo.GetCultureInfo(cultureName).NumberFormat.NumberGroupSeparator);

            component.Find("input").Change(text);

            Assert.Equal(7m, value);
            Assert.Equal(0, changes);
        }

        [Theory]
        [InlineData("vi-VN", "1.5", 7)]
        [InlineData("vi-VN", "1.500", 1500)]
        [InlineData("vi-VN", "1.234.567", 1234567)]
        [InlineData("en-US", "1,500", 1500)]
        [InlineData("en-US", "1,5", 7)]
        public void Numeric_Integer_Reads_Group_Separator_Only_Where_It_Separates_Groups(string cultureName, string text, int expected)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            int? value = 7;

            var component = ctx.RenderComponent<RadzenNumeric<int?>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => value = v)
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo(cultureName)));

            component.Find("input").Change(text);

            Assert.Equal(expected, value);
        }

        [Theory]
        [InlineData("en-US", "n2", "1,50.00", 150)]
        [InlineData("en-US", "n2", "1,2500.00", 12500)]
        [InlineData("en-US", "c", "$1,50.00", 150)]
        [InlineData("vi-VN", "n2", "1.50,00", 150)]
        [InlineData("fr-FR", null, "1 500", 1500)]
        [InlineData("fr-FR", null, "1 500,5", 1500.5)]
        [InlineData("cs-CZ", null, "1 500", 1500)]
        [InlineData("de-CH", null, "1{group}500", 1500)]
        [InlineData("en-US", null, " 1,500 ", 1500)]
        public void Numeric_Reads_Edited_Formatted_Text(string cultureName, string format, string text, double expected)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal value = 7m;

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => value = v)
                .Add(p => p.Format, format)
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo(cultureName)));

            // The group separator of a culture depends on the ICU version (de-CH uses ' or ’), so {group} takes it from the culture.
            text = text.Replace("{group}", System.Globalization.CultureInfo.GetCultureInfo(cultureName).NumberFormat.NumberGroupSeparator);

            component.Find("input").Change(text);

            Assert.Equal((decimal)expected, value);
        }

        [Theory]
        [InlineData("en-US", null)]
        [InlineData("en-US", "n0")]
        [InlineData("en-US", "n2")]
        [InlineData("en-US", "c")]
        [InlineData("en-US", "c0")]
        [InlineData("en-US", "#,##0.00 'kg.'")]
        [InlineData("en-US", "0 '$ per item, net'")]
        [InlineData("en-ZA", "#,##0.00 'EUR'")]
        [InlineData("en-ZA", "#,##0.00 'ZAR'")]
        [InlineData("fr-FR", "#,##0 '€ per month'")]
        [InlineData("cs-CZ", "#,##0 'Kč bez DPH'")]
        [InlineData("vi-VN", "0 '₫ inc. VAT'")]
        [InlineData("vi-VN", null)]
        [InlineData("vi-VN", "n0")]
        [InlineData("vi-VN", "n2")]
        [InlineData("vi-VN", "c0")]
        [InlineData("de-DE", "n2")]
        [InlineData("de-DE", "c")]
        [InlineData("de-DE", "c0")]
        [InlineData("de-CH", "n2")]
        [InlineData("fr-FR", "n0")]
        [InlineData("fr-FR", "n2")]
        [InlineData("fr-FR", "c")]
        [InlineData("fr-FR", "c0")]
        [InlineData("cs-CZ", "n0")]
        [InlineData("cs-CZ", "c")]
        [InlineData("cs-CZ", "c0")]
        [InlineData("hi-IN", "n0")]
        [InlineData("hi-IN", "n2")]
        [InlineData("hi-IN", "c")]
        [InlineData("ml-IN", "c")]
        public void Numeric_Reads_Back_Its_Own_Formatted_Text(string cultureName, string format)
        {
            foreach (var number in new[] { 0m, 5m, 1500m, 123456789m, -1234567m })
            {
                using var ctx = new TestContext();
                ctx.JSInterop.Mode = JSRuntimeMode.Loose;

                decimal value = number;
                var changes = 0;

                var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                    .Add(p => p.Value, value)
                    .Add(p => p.ValueChanged, v => { value = v; changes++; })
                    .Add(p => p.Format, format)
                    .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo(cultureName)));

                var text = component.Find("input").GetAttribute("value");

                // A different value first, so reading the formatted text back has to change the value again.
                component.Find("input").Change("1");
                component.Find("input").Change(text);

                Assert.True(number == value, $"{cultureName} {format}: '{text}' was read as {value}");
                Assert.Equal(number == 1m ? 0 : 2, changes);
            }
        }

        [Theory]
        [InlineData("cs-CZ")]
        [InlineData("fr-FR")]
        [InlineData("en-US")]
        [InlineData("vi-VN")]
        public void Numeric_Reads_Back_Its_Own_Percent_Text(string cultureName)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal value = 50m;
            var culture = System.Globalization.CultureInfo.GetCultureInfo(cultureName);

            var component = ctx.RenderComponent<RadzenNumeric<decimal>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => value = v)
                .Add(p => p.Format, "p0")
                .Add(p => p.Culture, culture));

            // The percent format multiplies by 100 and the parsing does not divide, so compare the digits read.
            component.Find("input").Change(12.34m.ToString("p0", culture));

            Assert.Equal(1234m, value);
        }

        [Fact]
        public void Numeric_Immediate_Does_Not_Commit_Misplaced_Group_Separator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            decimal? value = null;

            var component = ctx.RenderComponent<RadzenNumeric<decimal?>>(parameters => parameters
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, v => value = v)
                .Add(p => p.Immediate, true)
                .Add(p => p.Culture, System.Globalization.CultureInfo.GetCultureInfo("vi-VN")));

            component.Find("input").Input("1");
            Assert.Equal(1m, value);

            component.Find("input").Input("1.");
            component.Find("input").Input("1.5");
            Assert.Equal(1m, value);

            component.Find("input").Input("1.50");
            component.Find("input").Input("1.500");
            Assert.Equal(1500m, value);
        }
    }
}
