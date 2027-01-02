using Bunit;
using Microsoft.AspNetCore.Components;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DatePickerTests
    {
        [Fact]
        public void DatePicker_Renders_CssClass()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            Assert.Contains(@$"rz-datepicker", component.Markup);
            Assert.Contains(@$"rz-calendar", component.Markup);
            Assert.Contains(@$"rz-calendar-header", component.Markup);
            Assert.Contains(@$"rz-calendar-view", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_ShowTimeParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters => parameters.Add<bool>(p => p.ShowTime, true));

            Assert.Contains(@$"rz-timepicker", component.Markup);
            Assert.Contains(@$"rz-hour-picker", component.Markup);
            Assert.Contains(@$"rz-minute-picker", component.Markup);
        }

        [Fact]
        public void DatePicker_Updates_MonthNames_When_Culture_Changes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Inline, true)
                .Add(p => p.Value, new DateTime(2025, 1, 15))
                .Add(p => p.Culture, new CultureInfo("de")));

            Assert.Contains("Januar", component.Markup);

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Culture, new CultureInfo("fr")));

            Assert.Contains("janvier", component.Markup);
            Assert.DoesNotContain("Januar", component.Markup);
        }

        [Fact]
        public void DatePicker_Updates_MonthNames_When_DefaultCulture_Cascade_Changes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            void Build(Bunit.ComponentParameterCollectionBuilder<CascadingValue<CultureInfo>> parameters, CultureInfo culture) => parameters
                .Add(p => p.Name, "DefaultCulture")
                .Add(p => p.Value, culture)
                .AddChildContent<RadzenDatePicker<DateTime>>(picker => picker
                    .Add(p => p.Inline, true)
                    .Add(p => p.Value, new DateTime(2025, 1, 15)));

            var component = ctx.RenderComponent<CascadingValue<CultureInfo>>(parameters => Build(parameters, new CultureInfo("de")));

            Assert.Contains("Januar", component.Markup);

            component.SetParametersAndRender(parameters => Build(parameters, new CultureInfo("ja")));

            Assert.Contains("1月", component.Markup);
            Assert.DoesNotContain("Januar", component.Markup);
        }

        [Fact]
        public void DatePicker_Follows_Nested_Culture_Cascades_Like_The_Demo()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            // Mirror the localization demo exactly: nested DefaultUICulture + DefaultCulture
            // cascades wrapping an inline RadzenDatePicker with ShowTime and no explicit Culture.
            void Build(Bunit.ComponentParameterCollectionBuilder<CascadingValue<CultureInfo>> outer, CultureInfo culture) => outer
                .Add(p => p.Name, "DefaultUICulture")
                .Add(p => p.Value, culture)
                .AddChildContent<CascadingValue<CultureInfo>>(inner => inner
                    .Add(p => p.Name, "DefaultCulture")
                    .Add(p => p.Value, culture)
                    .AddChildContent<RadzenDatePicker<DateTime>>(picker => picker
                        .Add(p => p.Inline, true)
                        .Add(p => p.ShowTime, true)
                        .Add(p => p.Value, new DateTime(2025, 6, 4))));

            var component = ctx.RenderComponent<CascadingValue<CultureInfo>>(o => Build(o, new CultureInfo("de")));
            Assert.Contains("Juni", component.Markup);

            component.SetParametersAndRender(o => Build(o, new CultureInfo("ja")));
            Assert.Contains("6月", component.Markup);
            Assert.DoesNotContain("Juni", component.Markup);
        }

        [Theory]
        [InlineData("fa-IR")]
        [InlineData("ar-SA")]
        [InlineData("th-TH")]
        [InlineData("en-US")]
        public void DatePicker_YearRange_Includes_All_Of_The_Last_Year(string cultureName)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            // The year in the Persian and Hijri calendars changes during the Gregorian year 2027.
            var culture = new CultureInfo(cultureName);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Culture, culture)
                .Add(p => p.YearRange, "2027:2027")
                .Add(p => p.Value, new DateTime(2027, 1, 15)));

            Assert.Equal(culture.Calendar.GetYear(new DateTime(2027, 1, 1)), component.Instance.YearsInView.First().Value);
            Assert.Equal(culture.Calendar.GetYear(new DateTime(2027, 12, 31)), component.Instance.YearsInView.Last().Value);
        }

        [Fact]
        public void DatePicker_YearRange_Can_Exceed_The_Supported_Range_Of_The_Calendar()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            // The default calendar for ar-SA can vary depending on OS globalization data.
            var culture = new CultureInfo("ar-SA");
            var calendar = culture.Calendar;

            var firstDay = new DateTime(1900, 1, 1);
            var lastDay = new DateTime(2100, 12, 31);

            var expectedFirstYear = calendar.GetYear(
                firstDay < calendar.MinSupportedDateTime
                    ? calendar.MinSupportedDateTime
                    : firstDay);

            var expectedLastYear = calendar.GetYear(
                lastDay > calendar.MaxSupportedDateTime
                    ? calendar.MaxSupportedDateTime
                    : lastDay);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Culture, culture)
                .Add(p => p.YearRange, "1900:2100")
                .Add(p => p.Value, new DateTime(1901, 1, 15)));

            Assert.Equal(expectedFirstYear, component.Instance.YearsInView.First().Value);

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Value, new DateTime(expectedLastYear, 1, 15, calendar)));

            Assert.Equal(expectedLastYear, component.Instance.YearsInView.Last().Value);
        }

        // UmAlQuraCalendar supports 1900-04-30 to 2077-11-16. The default calendar of ar-SA depends on the OS, so set it here.
        class UmAlQuraCulture : CultureInfo
        {
            public UmAlQuraCulture() : base("ar-SA")
            {
            }

            public override Calendar Calendar { get; } = new UmAlQuraCalendar();
        }

        [Theory]
        [InlineData("1800:1850")]
        [InlineData("2100:2200")]
        [InlineData("0:10000")]
        public void DatePicker_YearRange_Can_Be_Outside_The_Supported_Range_Of_The_Calendar(string yearRange)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            foreach (var c in new[] { new UmAlQuraCulture(), new CultureInfo("fa-IR"), new CultureInfo("en-US") })
            {
                var exception = Record.Exception(() => ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                    .Add(p => p.Culture, c)
                    .Add(p => p.YearRange, yearRange)
                    .Add(p => p.Value, new DateTime(2027, 1, 15))));

                Assert.Null(exception);
            }
        }

        [Fact]
        public void DatePicker_Renders_Japanese_Month_When_Culture_Is_Ja()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Inline, true)
                .Add(p => p.Value, new DateTime(2025, 6, 4))
                .Add(p => p.Culture, new CultureInfo("ja")));

            // Japanese month/day names must appear; English ones must not.
            Assert.Contains("6月", component.Markup);
            Assert.DoesNotContain("June", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_ShowSecondsParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.ShowTime, true);
                parameters.Add<bool>(p => p.ShowSeconds, true);
            });

            Assert.Contains(@$"rz-timepicker", component.Markup);
            Assert.Contains(@$"rz-hour-picker", component.Markup);
            Assert.Contains(@$"rz-minute-picker", component.Markup);
            Assert.Contains(@$"rz-second-picker", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_ShowTimeOkButtonParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.ShowTime, true);
                parameters.Add<bool>(p => p.ShowTimeOkButton, true);
            });

            Assert.Contains(@$"rz-timepicker", component.Markup);
            Assert.Contains(@$"rz-hour-picker", component.Markup);
            Assert.Contains(@$"rz-minute-picker", component.Markup);
            Assert.Contains(@$"<span class=""rz-button-text"">Ok</span>", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_DateFormatParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var format = "d";

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.DateFormat, format);
                parameters.Add<object>(p => p.Value, DateTime.Now);
            });

            Assert.Contains(@$"value=""{string.Format("{0:" + format + "}", DateTime.Now)}""", component.Markup);
        }

        [Theory]
        [InlineData(9)]
        [InlineData(15)]
        public void DatePicker_Renders_AmPm_In_The_Culture_Of_The_Component(int hour)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var culture = new CultureInfo("fa-IR");
            var value = new DateTime(2027, 1, 5, hour, 0, 0);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Culture, culture)
                .Add(p => p.ShowTime, true)
                .Add(p => p.HourFormat, "12")
                .Add(p => p.Value, value));

            var text = component.Find(".rz-ampm-picker > span").TextContent;

            Assert.Equal(value.ToString("tt", culture), text);
            Assert.NotEqual(value.ToString("tt", CultureInfo.InvariantCulture), text);
        }

        [Fact]
        public void DatePicker_Renders_HourFormatParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.ShowTime, true);
                parameters.Add(p => p.HourFormat, "12");
            });

            Assert.Contains(@$"rz-ampm-picker", component.Markup);
            Assert.Contains(@$"rzi-chevron-up", component.Markup);
            Assert.Contains(@$"rzi-chevron-down", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_TimeOnlyParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.ShowTime, true);
                parameters.Add<bool>(p => p.TimeOnly, true);
            });

            Assert.DoesNotContain(@$"rz-calendar-header", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_AllowClearParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<object>(p => p.Value, DateTime.Now);
                parameters.Add<bool>(p => p.AllowClear, true);
            });

            Assert.Contains(@$"<button type=""button"" class=""notranslate rz-dropdown-clear-icon rzi rzi-times""", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_TabIndexParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var value = 1;

            component.SetParametersAndRender(parameters => parameters.Add<int>(p => p.TabIndex, value));

            Assert.Contains(@$"tabindex=""{value}""", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_EmptyCssClass_WhenValueIsEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Value, null));

            Assert.Contains(@$"rz-state-empty", component.Markup);
        }

        [Fact]
        public void DatePicker_DoesNotRender_EmptyCssClass_WhenValueIsNotEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Value, DateTime.Now));

            Assert.DoesNotContain(@$"rz-state-empty", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_DisabledParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters => parameters.Add<bool>(p => p.Disabled, true));

            Assert.Contains(@$"disabled", component.Markup);
            Assert.Contains(@$"rz-state-disabled", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_ReadOnlyParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var value = true;

            component.SetParametersAndRender(parameters => parameters.Add<bool>(p => p.ReadOnly, value));

            Assert.Contains(@$"readonly", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_StyleParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var value = "width:20px";

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Style, value));

            Assert.Contains(@$"style=""{value}""", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_UnmatchedParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            component.SetParametersAndRender(parameters => parameters.AddUnmatched("autofocus", ""));

            Assert.Contains(@$"autofocus", component.Markup);
        }

        [Fact]
        public void DatePicker_NotRaises_ChangeEventOnNextMonth()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-calendar-next-icon").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DatePicker_NotRaises_ValueChangedEventOnNextMonth()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-calendar-next-icon").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DatePicker_NotRaises_ChangeEventOnPrevMonth()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-calendar-prev-icon").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DatePicker_NotRaises_ValueChangedEventOnPrevMonth()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-calendar-prev-icon").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DatePicker_Raises_ValueChangedEvent_Returns_PreviousDateOnInputOnDisabledDates()
        {
            IEnumerable<DateTime> dates = new DateTime[] { DateTime.Today };
            DateTime previousDay = DateTime.Today.AddDays(-1);

            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; })
                          .Add(p => p.DateRender, args => { args.Disabled = dates.Contains(args.Date); });
            });

            var inputElement = component.Find(".rz-inputtext");

            // initialize DateTimeValue
            inputElement.Change(previousDay.ToShortDateString());

            // try to enter disabled date
            inputElement.Change(DateTime.Today.ToShortDateString());

            Assert.True(raised);
            Assert.Equal(previousDay, (DateTime)newValue);
        }

        [Fact]
        public void DatePicker_Clears_InputOnDisabledDates()
        {
            IEnumerable<DateTime> dates = new DateTime[] { DateTime.Today };
            DateTime previousDay = DateTime.Today.AddDays(-1);

            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; })
                          .Add(p => p.DateRender, args => { args.Disabled = dates.Contains(args.Date); });
            });

            var inputElement = component.Find(".rz-inputtext");

            // initialize DateTimeValue
            inputElement.Change(previousDay.ToShortDateString());

            // try to enter disabled date
            inputElement.Change(DateTime.Today.ToShortDateString());

            Assert.True(raised);
            Assert.Null(newValue);
        }

        [Fact]
        public void DatePicker_Parses_Input_Using_DateFormat()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>();

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.DateFormat, "ddMM");
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; });
            });

            var inputElement = component.Find(".rz-inputtext");

            string input = "3012";
            inputElement.Change(input);

            Assert.True(raised);
            Assert.Equal(new DateTime(DateTime.Now.Year, 12, 30), newValue);
            Assert.DoesNotContain(ctx.JSInterop.Invocations, invocation => invocation.Identifier == "Radzen.getInputValue");
        }


        [Fact]
        public void DatePicker_Parses_Input_Using_ParseInput()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>();

            Func<string, DateTime?> customParseInput = (input) =>
            {
                if (DateTime.TryParseExact(input, "ddMM", null, DateTimeStyles.None, out var result))
                {
                    return result;
                }

                return null;
            };

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.ParseInput, customParseInput);
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; });
            });

            var inputElement = component.Find(".rz-inputtext");

            string input = "3012";
            inputElement.Change(input);

            Assert.True(raised);
            Assert.Equal(new DateTime(DateTime.Now.Year, 12, 30), newValue);
        }

        [Fact]
        public void DatePicker_Updates_ValueBefore_Clearing_InvalidInput()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var initialDate = new DateTime(2025, 6, 15);
            var raised = false;
            DateTime? newValue = initialDate;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.Value, initialDate);
                parameters.Add(p => p.ValueChanged, args =>
                {
                    raised = true;
                    newValue = args;
                    Assert.DoesNotContain(ctx.JSInterop.Invocations, invocation => invocation.Identifier == "Radzen.setInputValue");
                });
            });

            component.Find(".rz-inputtext").Change("invalid");

            Assert.True(raised);
            Assert.Null(newValue);
            Assert.Contains(ctx.JSInterop.Invocations, invocation => invocation.Identifier == "Radzen.setInputValue");
        }


        [Fact]
        public void DatePicker_Renders_Blank_WhenValueIsMaxValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, DateTime.MaxValue);
            });

            Assert.Contains(@$"rz-state-empty", component.Markup);
            Assert.Contains(@$"value=""""", component.Markup);
        }

        [Fact]
        public void DatePicker_Renders_Blank_WhenValueIsMinValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, DateTime.MinValue);
            });

            Assert.Contains(@$"rz-state-empty", component.Markup);
            Assert.Contains(@$"value=""""", component.Markup);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        [InlineData(DateTimeKind.Utc)]
        public void DatePicker_Respects_DateTimeKind(DateTimeKind kind)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(x => x.Kind, kind);
                parameters.Add(x => x.ShowTime, true);
            });

            var raised = false;
            object newValue = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
            });

            component.Find(".rz-calendar-next-icon").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.True(raised);
            Assert.Equal(kind, ((DateTime)newValue).Kind);
        }

        [Fact]
        public void DatePicker_Renders_FooterTemplate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            string actionsTemplate = "<input type=\"button\" value=\"Test\" />";

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, DateTime.MinValue);
                parameters.Add(p => p.FooterTemplate, actionsTemplate);
            });

            Assert.Contains(actionsTemplate, component.Markup);
        }

        [Fact]
        public void DatePicker_Converts_DateTimeOffSet_FromUtc_ToLocal()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var valueUtc = DateTimeOffset.UtcNow;
            var kind = DateTimeKind.Local;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTimeOffset>>(parameters =>
            {
                parameters.Add(p => p.Kind, kind);
                parameters.Add(p => p.Value, valueUtc);
            });

            Assert.Equal(kind, (component.Instance.Value as DateTime?)?.Kind);
            Assert.Equal(valueUtc.LocalDateTime.ToString(CultureInfo.InvariantCulture), (component.Instance.Value as DateTime?)?.ToString(CultureInfo.InvariantCulture));
        }

        [Fact]
        public void DatePicker_Converts_DateTimeOffSet_Local_ToUtc()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var valueUtc = DateTimeOffset.Now;
            var kind = DateTimeKind.Utc;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTimeOffset>>(parameters =>
            {
                parameters.Add(p => p.Kind, kind);
                parameters.Add(p => p.Value, valueUtc);
            });

            Assert.Equal(kind, (component.Instance.Value as DateTime?)?.Kind);
            Assert.Equal(valueUtc.UtcDateTime.ToString(CultureInfo.InvariantCulture), (component.Instance.Value as DateTime?)?.ToString(CultureInfo.InvariantCulture));
        }

        [Fact]
        public void DatePicker_Displays_Calender_Icon()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            Assert.Contains(@$"rzi-calendar", component.Markup);
        }

        [Fact]
        public void DatePicker_Displays_Schedule_Icon()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.TimeOnly, true);
            });

            Assert.Contains(@$"rzi-time", component.Markup);
        }

        [Fact]
        public void DatePicker_Supports_DateOnly()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateOnly? dateOnly = new DateOnly(2024, 1, 31);
            DateOnly? valueChangedValue = null!;
            var component = ctx.RenderComponent<RadzenDatePicker<DateOnly?>>(parameters =>
            {
                parameters.Add(p => p.Value, dateOnly);
                parameters.Add(p => p.ValueChanged, args => { valueChangedValue = args; });
            });

            Assert.False(component.Instance.ShowTime);
            var input = component.Find("input");
            input.GetAttribute("value").MarkupMatches(dateOnly.ToString());

            // update to new value
            var inputElement = component.Find(".rz-inputtext");
            DateOnly? enteredValue = new DateOnly(2024, 2, 28);
            inputElement.Change(enteredValue);

            input.GetAttribute("value").MarkupMatches(enteredValue.ToString());
            Assert.Equal(enteredValue, component.Instance.Value);
            Assert.Equal(enteredValue, valueChangedValue);
        }

        [Fact]
        public void DatePicker_Supports_TimeOnly()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            TimeOnly? timeOnly = new TimeOnly(23, 59, 59);
            TimeOnly? valueChangedValue = null!;
            var component = ctx.RenderComponent<RadzenDatePicker<TimeOnly>>(parameters =>
            {
                parameters.Add(p => p.Value, timeOnly);
                parameters.Add(p => p.ValueChanged, args => { valueChangedValue = args; });
            });

            Assert.True(component.Instance.TimeOnly);
            Assert.True(component.Instance.ShowTime);
            var input = component.Find("input");
            input.GetAttribute("value").MarkupMatches(timeOnly.ToString());

            // update to new value
            var inputElement = component.Find(".rz-inputtext");
            TimeOnly? enteredValue = new TimeOnly(1, 4, 5);
            inputElement.Change(enteredValue.Value.ToLongTimeString());

            input.GetAttribute("value").MarkupMatches(enteredValue.ToString());
            Assert.Equal(enteredValue, component.Instance.Value);
            Assert.Equal(enteredValue, valueChangedValue);
        }

        [Fact]
        public void DatePicker_ShowCalendarWeek_WeekNumberAddedInAdditionalColumn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameter =>
            {
                parameter.Add(p => p.ShowCalendarWeek, true);
            });

            Assert.Contains(@$"rz-calendar-week-number", component.Markup);
            Assert.Equal(8, component.FindAll(".rz-calendar-view th").Count());
            // check header and week number column
            Assert.Single(component.FindAll("th.rz-datepicker-week-number"));
            Assert.Equal(6, component.FindAll("td.rz-calendar-week-number").Count());
        }

        [Fact]
        public void DatePicker_ShowCalendarWeekFalse_NoAdditionalColumn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameter =>
            {
                parameter.Add(p => p.ShowCalendarWeek, false);
            });

            Assert.DoesNotContain(@$"rz-calendar-week-number", component.Markup);
            Assert.Equal(7, component.FindAll(".rz-calendar-view th").Count());
        }

        [Fact]
        public void DatePicker_WeekdayHeaders_HaveFullDayNameAriaLabel()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var culture = new CultureInfo("en-US");
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameter =>
            {
                parameter.Add(p => p.Culture, culture);
            });

            var headers = component.FindAll(".rz-calendar-view thead th[scope='col']");
            Assert.Equal(7, headers.Count);

            var firstDay = (int)culture.DateTimeFormat.FirstDayOfWeek;
            for (int i = 0; i < 7; i++)
            {
                var dayIndex = (firstDay + i) % 7;
                var expectedFull = culture.DateTimeFormat.DayNames[dayIndex];
                var expectedAbbr = culture.DateTimeFormat.AbbreviatedDayNames[dayIndex];

                Assert.Equal(expectedFull, headers[i].GetAttribute("aria-label"));
                Assert.Equal(expectedFull, headers[i].GetAttribute("abbr"));

                var visibleSpan = headers[i].QuerySelector("span[aria-hidden='true']");
                Assert.NotNull(visibleSpan);
                Assert.Equal(expectedAbbr, visibleSpan.TextContent);
            }
        }

        [Fact]
        public void DatePicker_ShowCalendarWeekWithCustomTitle_TitleCorrectlyRendered()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameter =>
            {
                parameter.Add(p => p.ShowCalendarWeek, true);
                parameter.Add(p => p.CalendarWeekTitle, "Wk");
            });

            var weekNumberHeader = component.Find(".rz-calendar-view th.rz-datepicker-week-number");
            Assert.Contains("Wk", weekNumberHeader.InnerHtml);
        }

        [Fact]
        public void DatePicker_Renders_Single_Month_With_Other_Month_Days()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DropDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 1, 1));
            });

            Assert.Single(component.FindAll("table[role=grid]"));
            Assert.Empty(component.FindAll(".rz-calendar-month-title"));
            Assert.Single(component.FindAll(".rz-calendar-month-dropdown"));
            Assert.Single(component.FindAll(".rz-calendar-year-dropdown"));
            Assert.Equal(42, component.FindAll("td[id] span").Count);
        }

        [Fact]
        public void DatePicker_DrillDown_Renders_Title_Button_Instead_Of_DropDowns()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DrillDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 1, 1));
            });

            Assert.Single(component.FindAll(".rz-calendar-title-button"));
            Assert.Empty(component.FindAll(".rz-calendar-month-dropdown"));
            Assert.Empty(component.FindAll(".rz-calendar-year-dropdown"));
        }

        [Fact]
        public void DatePicker_DrillDown_Navigates_Between_Views()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DrillDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
            });

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());
            var monthCells = component.FindAll(".rz-calendar-month-cell");
            Assert.Equal(12, monthCells.Count);
            Assert.Empty(component.FindAll("table[role=grid]"));
            Assert.Contains("rz-state-active", monthCells[4].ClassName);

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());
            var yearCells = component.FindAll(".rz-calendar-year-cell");
            Assert.Equal(12, yearCells.Count);
            Assert.Contains(yearCells, c => c.ClassName.Contains("rz-state-active") && c.TextContent == "2024");

            component.InvokeAsync(() => component.FindAll(".rz-calendar-year-cell").First(c => c.TextContent == "2025").Click());
            Assert.Equal(12, component.FindAll(".rz-calendar-month-cell").Count);

            component.InvokeAsync(() => component.FindAll(".rz-calendar-month-cell")[2].Click());
            Assert.Single(component.FindAll("table[role=grid]"));
            Assert.Contains("2025", component.Find(".rz-calendar-title-button").TextContent);
        }

        [Fact]
        public void DatePicker_DrillDown_MonthGrid_Supports_Keyboard_Navigation()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DrillDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
            });

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());

            var cells = component.FindAll(".rz-calendar-month-cell");
            Assert.Equal("0", cells[4].GetAttribute("tabindex"));

            component.InvokeAsync(() => component.FindAll(".rz-calendar-month-cell")[4].KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" }));
            cells = component.FindAll(".rz-calendar-month-cell");
            Assert.Equal("0", cells[5].GetAttribute("tabindex"));
            Assert.Equal("-1", cells[4].GetAttribute("tabindex"));

            component.InvokeAsync(() => component.FindAll(".rz-calendar-month-cell")[5].KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowDown" }));
            Assert.Equal("0", component.FindAll(".rz-calendar-month-cell")[8].GetAttribute("tabindex"));

            component.InvokeAsync(() => component.FindAll(".rz-calendar-month-cell")[8].KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "PageDown" }));
            Assert.Contains("2025", component.Find(".rz-calendar-title-button").TextContent);
            Assert.Equal("0", component.FindAll(".rz-calendar-month-cell")[8].GetAttribute("tabindex"));
        }

        [Fact]
        public void DatePicker_DrillDown_YearGrid_Supports_Keyboard_Navigation()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DrillDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
            });

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());
            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());

            var focused = component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0");
            Assert.Equal("2024", focused.TextContent);

            component.InvokeAsync(() => component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" }));
            Assert.Equal("2025", component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0").TextContent);

            component.InvokeAsync(() => component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "PageDown" }));
            Assert.Equal("2037", component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0").TextContent);
            Assert.Contains(component.FindAll(".rz-calendar-year-cell"), c => c.TextContent == "2034");
        }

        [Fact]
        public void DatePicker_DrillDown_Cells_DoNotRenderPreventDefault()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DrillDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
            });

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());

            var monthCell = component.FindAll(".rz-calendar-month-cell")[4];
            Assert.DoesNotContain(monthCell.Attributes, attr => attr.Name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));

            component.InvokeAsync(() => component.FindAll(".rz-calendar-month-cell")[4].KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" }));
            monthCell = component.FindAll(".rz-calendar-month-cell")[5];
            Assert.Equal("0", monthCell.GetAttribute("tabindex"));
            Assert.DoesNotContain(monthCell.Attributes, attr => attr.Name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());

            var yearCell = component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0");
            Assert.DoesNotContain(yearCell.Attributes, attr => attr.Name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));

            component.InvokeAsync(() => component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" }));
            yearCell = component.FindAll(".rz-calendar-year-cell").Single(c => c.GetAttribute("tabindex") == "0");
            Assert.Equal("2025", yearCell.TextContent);
            Assert.DoesNotContain(yearCell.Attributes, attr => attr.Name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void DatePicker_DrillDown_Disables_Months_Outside_MinMax()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DrillDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
                parameters.Add(p => p.Min, new DateTime(2024, 3, 1));
                parameters.Add(p => p.Max, new DateTime(2024, 10, 31));
            });

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());

            var monthCells = component.FindAll(".rz-calendar-month-cell");
            Assert.True(monthCells[0].HasAttribute("disabled"));
            Assert.True(monthCells[1].HasAttribute("disabled"));
            Assert.False(monthCells[2].HasAttribute("disabled"));
            Assert.False(monthCells[9].HasAttribute("disabled"));
            Assert.True(monthCells[10].HasAttribute("disabled"));
            Assert.True(monthCells[11].HasAttribute("disabled"));
        }

        [Fact]
        public void DatePicker_ShowDaysFalse_DrillDown_Opens_In_Month_Grid()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowDays, false);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
            });

            var monthCells = component.FindAll(".rz-calendar-month-cell");
            Assert.Equal(12, monthCells.Count);
            Assert.Contains("rz-state-active", monthCells[4].ClassName);
            Assert.Empty(component.FindAll("table[role=grid]"));
            Assert.Empty(component.FindAll(".rz-calendar-year-cell"));
            Assert.Contains("2024", component.Find(".rz-calendar-title-button").TextContent);
        }

        [Fact]
        public void DatePicker_ShowDaysFalse_DrillDown_Returns_From_Year_Grid_And_Picks_Month()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? currentDate = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowDays, false);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
                parameters.Add(p => p.CurrentDateChanged, args => currentDate = args);
            });

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());
            var yearCells = component.FindAll(".rz-calendar-year-cell");
            Assert.Equal(12, yearCells.Count);
            Assert.Empty(component.FindAll(".rz-calendar-month-cell"));

            component.InvokeAsync(() => component.Find(".rz-calendar-title-button").Click());
            Assert.Equal(12, component.FindAll(".rz-calendar-year-cell").Count);

            component.InvokeAsync(() => component.FindAll(".rz-calendar-year-cell").First(c => c.TextContent == "2025").Click());
            Assert.Equal(12, component.FindAll(".rz-calendar-month-cell").Count);
            Assert.Empty(component.FindAll(".rz-calendar-year-cell"));
            Assert.Contains("2025", component.Find(".rz-calendar-title-button").TextContent);

            component.InvokeAsync(() => component.FindAll(".rz-calendar-month-cell")[2].Click());
            var monthCells = component.FindAll(".rz-calendar-month-cell");
            Assert.Equal(12, monthCells.Count);
            Assert.Contains("rz-state-active", monthCells[2].ClassName);
            Assert.Empty(component.FindAll("table[role=grid]"));
            Assert.Equal(new DateTime(2025, 3, 1), currentDate);
        }

        [Fact]
        public void DatePicker_ShowDaysFalse_DropDown_Renders_Header_DropDowns_Only()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowDays, false);
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DropDown);
                parameters.Add(p => p.InitialViewDate, new DateTime(2024, 5, 1));
            });

            Assert.Single(component.FindAll(".rz-calendar-month-dropdown"));
            Assert.Single(component.FindAll(".rz-calendar-year-dropdown"));
            Assert.Empty(component.FindAll(".rz-calendar-month-cell"));
            Assert.Empty(component.FindAll("table[role=grid]"));
        }

        [Fact]
        public void DatePicker_Multiple_Selects_IEnumerableDateTime()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            IEnumerable<DateTime> emitted = null;
            var initial = new DateTime(2024, 1, 1);

            var component = ctx.RenderComponent<RadzenDatePicker<IEnumerable<DateTime>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.InitialViewDate, initial);
                parameters.Add(p => p.ValueChanged, args => { emitted = args; });
            });

            component.InvokeAsync(() => component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "10").ParentElement.Click());
            component.InvokeAsync(() => component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "12").ParentElement.Click());

            Assert.NotNull(emitted);
            var list = emitted.ToList();
            Assert.Equal(2, list.Count);
            Assert.Contains(new DateTime(2024, 1, 10), list.Select(d => d.Date));
            Assert.Contains(new DateTime(2024, 1, 12), list.Select(d => d.Date));
        }

        [Fact]
        public void DatePicker_Multiple_SelectedState_ReflectsToggleAndReassignment()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initial = new DateTime(2024, 1, 1);

            var component = ctx.RenderComponent<RadzenDatePicker<IEnumerable<DateTime>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.InitialViewDate, initial);
            });

            AngleSharp.Dom.IElement cell(string day) =>
                component.FindAll("td:not(.rz-calendar-other-month)")
                         .First(td => td.QuerySelector("span")?.TextContent == day);

            bool isActive(string day) => cell(day).QuerySelector("span")!.ClassList.Contains("rz-state-active");

            // In-place edits: select two days (Add), then deselect the first (RemoveAt). aria-selected and
            // the rz-state-active highlight must both track the current selection each render.
            cell("10").Click();
            cell("12").Click();

            Assert.Equal("true", cell("10").GetAttribute("aria-selected"));
            Assert.Equal("true", cell("12").GetAttribute("aria-selected"));
            Assert.True(isActive("10"));
            Assert.True(isActive("12"));

            cell("10").Click();

            Assert.Equal("false", cell("10").GetAttribute("aria-selected"));
            Assert.Equal("true", cell("12").GetAttribute("aria-selected"));
            Assert.False(isActive("10"));

            // Reference invalidation: reassign Value to a different selection and confirm the memo rebuilds.
            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.Value, new List<DateTime> { new DateTime(2024, 1, 20) });
            });

            Assert.Equal("true", cell("20").GetAttribute("aria-selected"));
            Assert.Equal("false", cell("12").GetAttribute("aria-selected"));
            Assert.True(isActive("20"));
        }

        [Fact]
        public void DatePicker_Multiple_Selects_IEnumerableNullableDateTime()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            IEnumerable<DateTime?> emitted = null;
            var initial = new DateTime(2024, 2, 1);

            var component = ctx.RenderComponent<RadzenDatePicker<IEnumerable<DateTime?>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.InitialViewDate, initial);
                parameters.Add(p => p.ValueChanged, args => { emitted = args; });
            });

            component.InvokeAsync(() => component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "3").ParentElement.Click());
            component.InvokeAsync(() => component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "14").ParentElement.Click());

            Assert.NotNull(emitted);
            var list = emitted.ToList();
            Assert.Equal(2, list.Count);
            Assert.Contains(new DateTime(2024, 2, 3), list.Select(d => d.Value.Date));
            Assert.Contains(new DateTime(2024, 2, 14), list.Select(d => d.Value.Date));
        }

        [Fact]
        public void DatePicker_Multiple_Emits_IEnumerableDateTimeOffsetNullable_WithUtcKind()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            IEnumerable<DateTimeOffset?> emitted = null;
            var initial = new DateTime(2024, 3, 1);

            var component = ctx.RenderComponent<RadzenDatePicker<IEnumerable<DateTimeOffset?>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.InitialViewDate, initial);
                parameters.Add(p => p.Kind, DateTimeKind.Utc);
                parameters.Add(p => p.ValueChanged, args => { emitted = args; });
            });

            component.InvokeAsync(() => component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "5").ParentElement.Click());
            component.InvokeAsync(() => component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "20").ParentElement.Click());

            Assert.NotNull(emitted);
            var list = emitted.ToList();
            Assert.Equal(2, list.Count);
            Assert.All(list, dto => Assert.Equal(TimeSpan.Zero, dto.Value.Offset));
        }

        [Fact]
        public void DatePicker_Multiple_Emits_IEnumerableDateOnlyAndTimeOnlyNullable()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            IEnumerable<DateOnly?> emittedDates = null;
            IEnumerable<TimeOnly?> emittedTimes = null;
            var initial = new DateTime(2024, 4, 1);

            var compDates = ctx.RenderComponent<RadzenDatePicker<IEnumerable<DateOnly?>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.InitialViewDate, initial);
                parameters.Add(p => p.ValueChanged, args => { emittedDates = args; });
            });

            compDates.InvokeAsync(() => compDates.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "7").ParentElement.Click());
            compDates.InvokeAsync(() => compDates.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "9").ParentElement.Click());

            Assert.NotNull(emittedDates);
            var dateList = emittedDates.ToList();
            Assert.Equal(2, dateList.Count);
            Assert.Contains(new DateOnly(2024, 4, 7), dateList.Select(d => d.Value));
            Assert.Contains(new DateOnly(2024, 4, 9), dateList.Select(d => d.Value));

            // TimeOnly? emission should produce midnight times for selected dates
            var compTimes = ctx.RenderComponent<RadzenDatePicker<IEnumerable<TimeOnly?>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.InitialViewDate, initial);
                parameters.Add(p => p.ValueChanged, args => { emittedTimes = args; });
            });

            compTimes.InvokeAsync(() => compTimes.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "1").ParentElement.Click());
            compTimes.InvokeAsync(() => compTimes.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "2").ParentElement.Click());

            Assert.NotNull(emittedTimes);
            var timeList = emittedTimes.ToList();
            Assert.Equal(2, timeList.Count);
            Assert.All(timeList, t => Assert.Equal(new TimeOnly(0, 0, 0), t.Value));
        }

        [Fact]
        public void DatePicker_WithoutOkButton_TimeChange_ImmediatelyCommits()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var changeCount = 0;
            DateTime? lastChangeValue = null;
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, false);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
                parameters.Add(p => p.Change, args => { changeCount++; lastChangeValue = args; });
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-up").Click();

            Assert.Equal(1, changeCount);
            Assert.NotNull(lastChangeValue);
            Assert.Equal(11, lastChangeValue.Value.Hour);
            Assert.NotNull(lastValueChanged);
            Assert.Equal(11, lastValueChanged.Value.Hour);
        }

        [Fact]
        public void DatePicker_Immediate_TimeChange_ImmediatelyCommits()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var changeCount = 0;
            DateTime? lastChangeValue = null;
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
                parameters.Add(p => p.Change, args => { changeCount++; lastChangeValue = args; });
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-up").Click();

            Assert.Equal(1, changeCount);
            Assert.NotNull(lastChangeValue);
            Assert.Equal(11, lastChangeValue.Value.Hour);
            Assert.NotNull(lastValueChanged);
            Assert.Equal(11, lastValueChanged.Value.Hour);

            component.Find(".rz-minute-picker .rz-numeric-up").Click();

            Assert.Equal(2, changeCount);
            Assert.Equal(31, lastChangeValue.Value.Minute);
            Assert.Equal(31, lastValueChanged.Value.Minute);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task DatePicker_DaySelection_DoesNotChangeValue_WhenReadOnlyAfterOpening(bool useKeyboard)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initialDate = new DateTime(2024, 6, 15);
            var value = initialDate;
            var changeCount = 0;
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Value, initialDate)
                .Add(p => p.ValueChanged, next => { value = next; })
                .Add(p => p.Change, _ => { changeCount++; }));

            await component.InvokeAsync(() => component.Find(".rz-datepicker-trigger").MouseDown());
            component.SetParametersAndRender(parameters => parameters.Add(p => p.ReadOnly, true));

            var day = component.FindAll("td:not(.rz-calendar-other-month) span")
                .First(element => element.TextContent == "20").ParentElement;

            if (useKeyboard)
            {
                await component.InvokeAsync(() => day.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "Enter" }));
            }
            else
            {
                await component.InvokeAsync(() => day.Click());
            }

            Assert.Equal(initialDate, value);
            Assert.Equal(0, changeCount);
        }

        [Theory]
        [InlineData(".rz-hour-picker .rz-numeric-up")]
        [InlineData(".rz-minute-picker .rz-numeric-up")]
        [InlineData(".rz-ampm-picker button")]
        public async Task DatePicker_TimeChange_DoesNotChangeValue_WhenReadOnlyAfterOpening(string selector)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initialDate = new DateTime(2024, 6, 15, 9, 30, 0);
            var value = initialDate;
            var changeCount = 0;
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Value, initialDate)
                .Add(p => p.ShowTime, true)
                .Add(p => p.ShowTimeOkButton, false)
                .Add(p => p.HourFormat, "12")
                .Add(p => p.ValueChanged, next => { value = next; })
                .Add(p => p.Change, _ => { changeCount++; }));

            await component.InvokeAsync(() => component.Find(".rz-datepicker-trigger").MouseDown());
            component.SetParametersAndRender(parameters => parameters.Add(p => p.ReadOnly, true));

            var target = component.Find(selector);

            if (target.HasAttribute("disabled"))
            {
                Assert.Equal("true", target.GetAttribute("aria-disabled"));
            }
            else
            {
                await component.InvokeAsync(() => target.Click());
            }

            Assert.Equal(initialDate, value);
            Assert.Equal(0, changeCount);
            Assert.Equal(initialDate, component.Instance.Value);
        }

        [Fact]
        public async Task DatePicker_OkButton_DoesNotCommitPendingTime_WhenReadOnlyAfterOpening()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initialDate = new DateTime(2024, 6, 15, 9, 30, 0);
            var value = initialDate;
            var changeCount = 0;
            var okCount = 0;
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Value, initialDate)
                .Add(p => p.ShowTime, true)
                .Add(p => p.ShowTimeOkButton, true)
                .Add(p => p.ValueChanged, next => { value = next; })
                .Add(p => p.OkClick, _ => { okCount++; })
                .Add(p => p.Change, _ => { changeCount++; }));

            await component.InvokeAsync(() => component.Find(".rz-datepicker-trigger").MouseDown());
            await component.InvokeAsync(() => component.Find(".rz-hour-picker .rz-numeric-up").Click());
            component.SetParametersAndRender(parameters => parameters.Add(p => p.ReadOnly, true));

            await component.InvokeAsync(() => component.Find(".rz-timepicker button.rz-secondary").Click());

            Assert.Equal(initialDate, value);
            Assert.Equal(0, changeCount);
            Assert.Equal(0, okCount);
            Assert.Equal(initialDate, component.Instance.Value);
        }

        [Fact]
        public void DatePicker_WithoutOkButton_DayClick_ImmediatelyCommits()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var changeRaised = false;
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, false);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
                parameters.Add(p => p.Change, args => { changeRaised = true; });
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "20").ParentElement.Click();

            Assert.True(changeRaised);
            Assert.NotNull(lastValueChanged);
            Assert.Equal(20, lastValueChanged.Value.Day);
            Assert.Equal(10, lastValueChanged.Value.Hour);
        }

        [Fact]
        public void DatePicker_WithOkButton_TimeChange_RevertsOnClose()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initialDate = new DateTime(2024, 6, 15, 10, 30, 0);
            var valueChangedCount = 0;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Value, initialDate);
                parameters.Add(p => p.ValueChanged, args => { valueChangedCount++; });
            });

            var hourInput = component.Find(".rz-hour-picker input");
            Assert.Equal("10", hourInput.GetAttribute("value"));

            component.Find(".rz-hour-picker .rz-numeric-up").Click();

            hourInput = component.Find(".rz-hour-picker input");
            Assert.Equal("11", hourInput.GetAttribute("value"));
            Assert.Equal(0, valueChangedCount);

            component.InvokeAsync(() => component.Instance.Close());

            hourInput = component.Find(".rz-hour-picker input");
            Assert.Equal("10", hourInput.GetAttribute("value"));

            var input = component.Find(".rz-inputtext");
            Assert.Contains("10", input.GetAttribute("value"));
        }

        [Fact]
        public void DatePicker_WithOkButton_TimeChange_CommitsOnOk()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? lastValueChanged = null;
            DateTime? lastChangeValue = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
                parameters.Add(p => p.Change, args => { lastChangeValue = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-up").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(11, lastValueChanged.Value.Hour);
            Assert.NotNull(lastChangeValue);
            Assert.Equal(11, lastChangeValue.Value.Hour);
        }

        [Fact]
        public void DatePicker_WithOkButton_HourIncrementAtMax_DoesNotCommitValueAboveMax()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var max = new DateTime(2026, 12, 19, 9, 0, 0, DateTimeKind.Utc);
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Min, new DateTime(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc));
                parameters.Add(p => p.Max, max);
                parameters.Add(p => p.MinutesStep, "10");
                parameters.Add(p => p.DateFormat, "dd/MM/yyyy HH:mm");
                parameters.Add(p => p.Value, max);
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-up").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.True(lastValueChanged.Value <= max);
            Assert.Equal(9, lastValueChanged.Value.Hour);
            Assert.Contains("09:00", component.Find(".rz-inputtext").GetAttribute("value"));
        }

        [Fact]
        public void DatePicker_WithOkButton_MinuteIncrementAtMax_DoesNotCommitValueAboveMax()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var max = new DateTime(2026, 12, 19, 9, 0, 0);
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Max, max);
                parameters.Add(p => p.Value, max);
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-minute-picker .rz-numeric-up").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(max, lastValueChanged.Value);
        }

        [Fact]
        public void DatePicker_WithOkButton_TypedHourAboveMax_IsClampedOnOk()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var max = new DateTime(2026, 12, 19, 9, 0, 0);
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Max, max);
                parameters.Add(p => p.Value, max);
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker input").Input("15");
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(max, lastValueChanged.Value);
        }

        [Fact]
        public void DatePicker_WithOkButton_TypedHourClampedOnOk_DoesNotLeakIntoNextDaySelection()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var max = new DateTime(2026, 12, 19, 9, 0, 0);
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Max, max);
                parameters.Add(p => p.Value, max);
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker input").Input("15");
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "18").ParentElement!.Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(new DateTime(2026, 12, 18, 9, 0, 0), lastValueChanged.Value);
        }

        [Fact]
        public void DatePicker_WithOkButton_ClampedMinuteSpin_DoesNotLeakIntoNextDaySelection()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var min = new DateTime(2026, 12, 14, 14, 15, 0);
            var max = new DateTime(2026, 12, 19, 9, 30, 0);
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Min, min);
                parameters.Add(p => p.Max, max);
                parameters.Add(p => p.Value, max);
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-minute-picker .rz-numeric-up").Click();

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "14").ParentElement!.Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(min, lastValueChanged.Value);
        }

        [Fact]
        public void DatePicker_WithOkButton_HourDecrementAtMin_DoesNotCommitValueBelowMin()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var min = new DateTime(2026, 12, 14, 9, 0, 0);
            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Min, min);
                parameters.Add(p => p.Value, min);
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-down").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(min, lastValueChanged.Value);
        }

        [Fact]
        public void DatePicker_WithOkButton_DayCommits_ThenTimeRevertsOnClose()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "20").ParentElement.Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(20, lastValueChanged.Value.Day);
            Assert.Equal(10, lastValueChanged.Value.Hour);

            component.Find(".rz-hour-picker .rz-numeric-up").Click();

            component.InvokeAsync(() => component.Instance.Close());

            var input = component.Find(".rz-inputtext");
            Assert.Contains("10", input.GetAttribute("value"));
            Assert.Contains("20", input.GetAttribute("value"));
        }

        [Fact]
        public void DatePicker_WithOkButton_OnPopupClose_RevertsTimeChange()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initialDate = new DateTime(2024, 6, 15, 10, 30, 0);
            DateTime? lastValueChanged = null;
            var valueChangedCount = 0;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Value, initialDate);
                parameters.Add(p => p.ValueChanged, args => { valueChangedCount++; lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-up").Click();

            var countBeforeClose = valueChangedCount;

            component.InvokeAsync(() => component.Instance.OnPopupClose());

            Assert.Equal(countBeforeClose, valueChangedCount);

            var input = component.Find("input");
            Assert.Contains("10", input.GetAttribute("value"));
        }

        [Fact]
        public void DatePicker_OkClick_Fires_OnOkButtonClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var okClickRaised = false;
            DateTime? okClickValue = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.OkClick, args => { okClickRaised = true; okClickValue = args; });
            });

            component.Find(".rz-calendar-next-icon").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.True(okClickRaised);
            Assert.NotNull(okClickValue);
        }

        [Fact]
        public void DatePicker_OkClick_DoesNotFire_OnDaySelection()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var okClickRaised = false;
            var changeRaised = false;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Change, args => { changeRaised = true; });
                parameters.Add(p => p.OkClick, args => { okClickRaised = true; });
            });

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "15").ParentElement.Click();

            Assert.True(changeRaised);
            Assert.False(okClickRaised);
        }

        [Fact]
        public void DatePicker_InputKeydown_DoesNotRenderPreventDefault()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
            });

            var input = component.Find(".rz-inputtext");
            Assert.DoesNotContain(input.Attributes, attr => attr.Name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));

            component.Find(".rz-inputtext").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "Enter" });

            input = component.Find(".rz-inputtext");
            Assert.DoesNotContain(input.Attributes, attr => attr.Name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void DatePicker_OkClick_AppliesPendingHourAndMinutesTogether()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 0, 0, 0));
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker input").Input("5");
            component.Find(".rz-minute-picker input").Input("45");
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(5, lastValueChanged.Value.Hour);
            Assert.Equal(45, lastValueChanged.Value.Minute);
        }

        [Fact]
        public void DatePicker_DaySelection_AfterClear_DoesNotRestoreStaleTime()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? lastValueChanged = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.ShowTimeOkButton, true);
                parameters.Add(p => p.Value, new DateTime(2024, 6, 15, 10, 30, 0));
                parameters.Add(p => p.ValueChanged, args => { lastValueChanged = args; });
            });

            component.Find(".rz-hour-picker .rz-numeric-up").Click();
            component.FindAll(".rz-button-text").First(x => x.TextContent == "Ok").Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(11, lastValueChanged.Value.Hour);

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Value, null));

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "20").ParentElement.Click();

            Assert.NotNull(lastValueChanged);
            Assert.Equal(20, lastValueChanged.Value.Day);
            Assert.Equal(0, lastValueChanged.Value.Hour);
            Assert.Equal(0, lastValueChanged.Value.Minute);
            Assert.Equal(0, lastValueChanged.Value.Second);
        }

        [Fact]
        public void DatePicker_Renders_ImmediateParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
                parameters.Add(p => p.Immediate, true));

            var inputElement = component.Find(".rz-inputtext");

            Assert.Contains("oninput", inputElement.ToMarkup());
        }

        [Fact]
        public void DatePicker_DoesNotRender_OninputWhenNotImmediate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var inputElement = component.Find(".rz-inputtext");

            Assert.DoesNotContain("oninput", inputElement.ToMarkup());
        }

        [Fact]
        public void DatePicker_Immediate_Raises_ChangeOnValidInput()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var raised = false;
            object newValue = null;
            var testDate = new DateTime(2025, 6, 15);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.Change, args => { raised = true; newValue = args; });
            });

            var inputElement = component.Find(".rz-inputtext");

            inputElement.Input(testDate.ToShortDateString());

            Assert.True(raised);
            Assert.Equal(testDate, ((DateTime?)newValue)?.Date);
        }

        [Fact]
        public void DatePicker_Immediate_DoesNotUpdateOnInvalidInput()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var initialDate = new DateTime(2025, 6, 15);
            var changeCount = 0;

            // Use non-nullable DateTime so ParseDate does not clear the value on invalid input
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.Value, initialDate);
                parameters.Add(p => p.Change, args => { changeCount++; });
            });

            var inputElement = component.Find(".rz-inputtext");

            // Simulate partial/invalid input
            inputElement.Input("abc");

            // ParseDateImmediate ignores invalid input; ParseDate also reverts to FormattedValue for non-nullable.
            // Value should remain unchanged.
            Assert.Equal(initialDate, component.Instance.Value);
        }

        [Fact]
        public void DatePicker_Immediate_Raises_ValueChangedOnValidInput()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var raised = false;
            DateTime? newValue = null;
            var testDate = new DateTime(2025, 3, 20);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.ValueChanged, args => { raised = true; newValue = args; });
            });

            var inputElement = component.Find(".rz-inputtext");

            inputElement.Input(testDate.ToShortDateString());

            Assert.True(raised);
            Assert.Equal(testDate, newValue?.Date);
        }
        [Fact]
        public void DatePicker_Immediate_KeepsTypedTextWhileTyping()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? value = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.Value, value);
                parameters.Add(p => p.ValueChanged, args => value = args);
            });

            var inputElement = component.Find(".rz-inputtext");

            inputElement.Input("2026-03");
            component.SetParametersAndRender(ps => ps.Add(p => p.Value, value));

            Assert.Equal(new DateTime(2026, 3, 1), value);
            Assert.Equal("2026-03", component.Find(".rz-inputtext").GetAttribute("value"));

            inputElement.Input("2026-03-04");
            component.SetParametersAndRender(ps => ps.Add(p => p.Value, value));

            Assert.Equal(new DateTime(2026, 3, 4), value);
            Assert.Equal("2026-03-04", component.Find(".rz-inputtext").GetAttribute("value"));

            inputElement.Change("2026-03-04");

            Assert.Equal(new DateTime(2026, 3, 4), value);
            Assert.Equal(component.Instance.FormattedValue, component.Find(".rz-inputtext").GetAttribute("value"));
        }

        [Fact]
        public void DatePicker_Immediate_ShowsFormattedValue_AfterCalendarSelection()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            DateTime? value = null;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.Value, value);
                parameters.Add(p => p.ValueChanged, args => value = args);
            });

            component.Find(".rz-inputtext").Input("2026-03");
            component.SetParametersAndRender(ps => ps.Add(p => p.Value, value));

            Assert.Equal("2026-03", component.Find(".rz-inputtext").GetAttribute("value"));

            component.FindAll("td:not(.rz-calendar-other-month) span").First(e => e.TextContent == "20").ParentElement.Click();
            component.SetParametersAndRender(ps => ps.Add(p => p.Value, value));

            Assert.Equal(new DateTime(2026, 3, 20), value);
            Assert.Equal(component.Instance.FormattedValue, component.Find(".rz-inputtext").GetAttribute("value"));
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_Renders_CorrectDayNumbers()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            // Thai Buddhist calendar: same months/days as Gregorian, year offset by +543
            var thaiCulture = new CultureInfo("th-TH");
            var testDate = new DateTime(2024, 4, 3);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
                parameters.Add(p => p.Inline, true);
            });

            var dayCells = component.FindAll("td span.rz-state-default");
            var dayNumbers = dayCells.Select(c => c.TextContent.Trim()).Where(t => !string.IsNullOrEmpty(t)).ToList();

            // April has 30 days — day numbers 1-30 should appear
            Assert.Contains("1", dayNumbers);
            Assert.Contains("3", dayNumbers);
            Assert.Contains("30", dayNumbers);
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_ActiveDay_IsCorrect()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var thaiCulture = new CultureInfo("th-TH");
            // April 3, 2024 Gregorian = day 3 in Thai Buddhist calendar (same day)
            var testDate = new DateTime(2024, 4, 3);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
                parameters.Add(p => p.Inline, true);
            });

            var activeDay = component.Find("span.rz-state-active");
            Assert.Equal("3", activeDay.TextContent.Trim());
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_MonthDropdown_ShowsCorrectMonth()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var thaiCulture = new CultureInfo("th-TH");
            var testDate = new DateTime(2024, 4, 3);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DropDown);
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
                parameters.Add(p => p.Inline, true);
            });

            // Month dropdown should show the Thai name for April (month 4)
            var monthDropdown = component.Find(".rz-calendar-month-dropdown");
            var monthName = thaiCulture.DateTimeFormat.GetMonthName(4);
            Assert.Contains(monthName, monthDropdown.InnerHtml);
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_YearDropdown_ShowsCalendarYear()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var thaiCulture = new CultureInfo("th-TH");
            // 2024 Gregorian = 2567 Thai Buddhist
            var testDate = new DateTime(2024, 4, 3);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.NavigationMode, DatePickerNavigationMode.DropDown);
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
                parameters.Add(p => p.Inline, true);
            });

            var yearDropdown = component.Find(".rz-calendar-year-dropdown");
            Assert.Contains("2567", yearDropdown.InnerHtml);
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_OtherMonthDays_MarkedCorrectly()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var thaiCulture = new CultureInfo("th-TH");
            var testDate = new DateTime(2024, 4, 3);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
                parameters.Add(p => p.Inline, true);
            });

            var currentMonthCells = component.FindAll("td:not(.rz-calendar-other-month):not(.rz-calendar-week-number)");
            Assert.True(currentMonthCells.Count > 0);
        }

        [Fact]
        public void DatePicker_OtherMonthDays_MarkOnlyTheCell()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, new DateTime(2025, 1, 15));
                parameters.Add(p => p.Inline, true);
            });

            var otherMonthCells = component.FindAll("td.rz-calendar-other-month:not(.rz-calendar-week-number)");
            Assert.NotEmpty(otherMonthCells);
            Assert.All(otherMonthCells, cell =>
            {
                var day = cell.QuerySelector("span.rz-state-default");
                Assert.NotNull(day);
                Assert.DoesNotContain("rz-calendar-other-month", day.ClassList);
            });
            Assert.Empty(component.FindAll(".rz-calendar-other-month .rz-calendar-other-month"));

            var currentMonthCells = component.FindAll("td[role='gridcell']:not(.rz-calendar-other-month)");
            Assert.Equal(31, currentMonthCells.Count);
            Assert.All(currentMonthCells, cell => Assert.DoesNotContain("rz-calendar-other-month", cell.QuerySelector("span")!.ClassList));
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_DayClick_SetsCorrectValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var thaiCulture = new CultureInfo("th-TH");
            var testDate = new DateTime(2024, 4, 1);

            DateTime? changedValue = null;
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
                parameters.Add(p => p.Inline, true);
                parameters.Add(p => p.ValueChanged, (DateTime v) => { changedValue = v; });
            });

            // Click on day "10"
            var dayCells = component.FindAll("td[role='button'] span.rz-state-default");
            var day10 = dayCells.FirstOrDefault(c => c.TextContent.Trim() == "10" && !c.ParentElement!.ClassList.Contains("rz-calendar-other-month"));

            if (day10 != null)
            {
                day10.ParentElement!.Click();

                Assert.NotNull(changedValue);
                Assert.Equal(new DateTime(2024, 4, 10).Date, changedValue!.Value.Date);
            }
        }

        [Fact]
        public void DatePicker_NonGregorianCalendar_FormattedValue_UsesCalendarYear()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var thaiCulture = new CultureInfo("th-TH");
            var testDate = new DateTime(2024, 4, 3);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, testDate);
                parameters.Add(p => p.Culture, thaiCulture);
            });

            // The formatted value should use Thai Buddhist year 2567
            var formattedValue = component.Instance.FormattedValue;
            Assert.False(string.IsNullOrEmpty(formattedValue));
            Assert.Contains("2567", formattedValue);
        }

        [Fact]
        public void DatePicker_ShowTime_MinToday_DoesNotDisableToday()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var today = DateTime.Now;
            var min = new DateTime(today.Year, today.Month, today.Day, 14, 0, 0);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, today);
                parameters.Add(p => p.ShowTime, true);
                parameters.Add(p => p.Min, min);
            });

            // Find today's cell - it should not have rz-state-disabled
            var todayCell = component.FindAll("td span.rz-calendar-today");
            Assert.NotEmpty(todayCell);
            Assert.DoesNotContain("rz-state-disabled", todayCell.First().ClassName);
        }

        [Fact]
        public void DatePicker_NoShowTime_MinToday_DisablesToday()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var today = DateTime.Now;
            var min = new DateTime(today.Year, today.Month, today.Day, 14, 0, 0);

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, today);
                parameters.Add(p => p.Min, min);
            });

            // Without ShowTime, today should be disabled since midnight < 14:00
            var todayCell = component.FindAll("td span.rz-calendar-today");
            Assert.NotEmpty(todayCell);
            Assert.Contains("rz-state-disabled", todayCell.First().ClassName);
        }

        [Fact]
        public void DatePicker_Calendar_HasGridRoles_AndAriaLabel()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, new DateTime(2024, 6, 12));
            });

            var grid = component.Find("table.rz-calendar-view");
            Assert.Equal("grid", grid.GetAttribute("role"));
            Assert.False(string.IsNullOrEmpty(grid.GetAttribute("aria-label")));

            Assert.NotEmpty(component.FindAll("table.rz-calendar-view tr[role='row']"));
            Assert.NotEmpty(component.FindAll("table.rz-calendar-view td[role='gridcell']"));
            Assert.Empty(component.FindAll("table.rz-calendar-view td[role='button']"));
        }

        [Fact]
        public void DatePicker_DayCell_HasAriaLabel_WithFullDate_AndSelectedState()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var selected = new DateTime(2024, 6, 12);
            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, selected);
            });

            var selectedCells = component.FindAll("td[role='gridcell'][aria-selected='true']");
            Assert.Single(selectedCells);

            var cell = selectedCells.First();
            var ariaLabel = cell.GetAttribute("aria-label");
            Assert.False(string.IsNullOrEmpty(ariaLabel));
            // long date pattern — weekday name should appear
            Assert.Contains(selected.ToString("dddd", CultureInfo.CurrentCulture), ariaLabel);
            Assert.Contains("selected", ariaLabel);
        }

        [Fact]
        public void DatePicker_FocusedDay_HasRovingTabindexZero()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters =>
            {
                parameters.Add(p => p.Value, new DateTime(2024, 6, 12));
            });

            var tabbableCells = component.FindAll("td[role='gridcell'][tabindex='0']");
            Assert.Single(tabbableCells);

            var notTabbable = component.FindAll("td[role='gridcell'][tabindex='-1']");
            Assert.NotEmpty(notTabbable);
        }

        [Fact]
        public void DatePicker_CalendarViewContainer_IsNot_FocusTarget()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>();

            var wrapper = component.Find("div.rz-calendar-view-container");
            Assert.Null(wrapper.GetAttribute("tabindex"));
        }

        [Fact]
        public void DatePicker_DoesNotRegister_RangeHoverHandlers_When_NotRange()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime>>(parameters => parameters
                .Add(p => p.Value, new DateTime(2024, 6, 12))
                .Add(p => p.ShowTime, true));

            Assert.DoesNotContain("blazor:onmouseover", component.Markup);
            Assert.DoesNotContain("blazor:onmouseleave", component.Markup);
        }

        [Fact]
        public void DatePicker_Immediate_KeepsTypedText_WhileTextIsNotADate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDatePicker<DateTime?>>(parameters =>
            {
                parameters.Add(p => p.Immediate, true);
                parameters.Add(p => p.AllowInput, true);
            });

            component.Find("input").Input("1/");

            Assert.Null(component.Instance.Value);
            Assert.Equal("1/", component.Find("input").GetAttribute("value"));
        }
    }
}
