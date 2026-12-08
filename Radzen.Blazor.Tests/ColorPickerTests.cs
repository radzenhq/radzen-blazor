using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ColorPickerTests
    {
        [Fact]
        public void ColorPicker_ShouldAcceptInvalidValues()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(ComponentParameter.CreateParameter("Value", "invalid"));
        }

        [Fact]
        public void ColorPicker_Renders_WithClassName()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>();

            Assert.Contains("rz-colorpicker", component.Markup);
        }

        [Fact]
        public void ColorPicker_Renders_WithValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Value, "#FF0000");
            });

            Assert.Contains("rz-colorpicker", component.Markup);
        }

        [Fact]
        public void ColorPicker_Renders_Disabled()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Disabled, true);
            });

            Assert.Contains("rz-state-disabled", component.Markup);
        }

        [Fact]
        public void ColorPicker_NotVisible_DoesNotRender()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Visible, false);
            });

            Assert.DoesNotContain("rz-colorpicker", component.Markup);
        }

        [Fact]
        public void ColorPicker_Renders_Icon()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Icon, "palette");
            });

            Assert.Contains("palette", component.Markup);
        }

        [Fact]
        public void ColorPicker_Renders_ToggleAriaLabel()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.ToggleAriaLabel, "Pick color");
            });

            Assert.Contains("Pick color", component.Markup);
        }

        [Fact]
        public void ColorPicker_AcceptsNullValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Value, (string)null!);
            });

            Assert.Contains("rz-colorpicker", component.Markup);
        }

        [Fact]
        public void ColorPicker_AcceptsHexValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Value, "#00FF00");
            });

            Assert.Contains("rz-colorpicker", component.Markup);
        }

        [Fact]
        public void ColorPicker_UpdatesColor_WhileTypingRgbAndHex()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            string color = null;
            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Value, "rgb(0, 0, 0)");
                parameters.Add(p => p.ValueChanged, value => color = value);
            });

            component.Find("input[aria-label='R']").Input("12");

            Assert.Equal("rgb(12, 0, 0)", color);
            Assert.Equal("12", component.Find("input[aria-label='R']").GetAttribute("value"));

            color = null;
            component.Find("input[aria-label='R']").Input("");

            Assert.Null(color);

            component.Find("input[aria-label='Hex']").Input("#ff0000");

            Assert.Equal("rgb(255, 0, 0)", color);
            Assert.Equal("255", component.Find("input[aria-label='R']").GetAttribute("value"));
        }

        [Fact]
        public void ColorPicker_SetsChannelToZero_WhenLeftEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            string color = null;
            var component = ctx.RenderComponent<RadzenColorPicker>(parameters =>
            {
                parameters.Add(p => p.Value, "rgb(12, 34, 56)");
                parameters.Add(p => p.ValueChanged, value => color = value);
            });

            component.Find("input[aria-label='R']").Input("");

            Assert.Null(color);

            component.Find("input[aria-label='R']").Change("");
            component.Find(".rz-colorpicker-rgba").TriggerEvent("onfocusout", new Microsoft.AspNetCore.Components.Web.FocusEventArgs());

            Assert.Equal("rgb(0, 34, 56)", color);
            Assert.Equal("0", component.Find("input[aria-label='R']").GetAttribute("value"));

            color = null;
            component.Find("input[aria-label='G']").Input("7");
            component.Find(".rz-colorpicker-rgba").TriggerEvent("onfocusout", new Microsoft.AspNetCore.Components.Web.FocusEventArgs());

            Assert.Equal("rgb(0, 7, 56)", color);
        }
    }
}
