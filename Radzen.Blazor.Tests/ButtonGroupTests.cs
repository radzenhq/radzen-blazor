using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ButtonGroupTests
    {
        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            return ctx;
        }

        static RenderFragment Buttons(params RenderFragment[] fragments) => builder =>
        {
            foreach (var fragment in fragments)
            {
                fragment(builder);
            }
        };

        static RenderFragment Button(string text, ButtonStyle? style = null, Variant? variant = null, Shade? shade = null, ButtonSize? size = null) => builder =>
        {
            builder.OpenComponent<RadzenButton>(0);
            builder.AddAttribute(1, nameof(RadzenButton.Text), text);
            if (style.HasValue) builder.AddAttribute(2, nameof(RadzenButton.ButtonStyle), style.Value);
            if (variant.HasValue) builder.AddAttribute(3, nameof(RadzenButton.Variant), variant.Value);
            if (shade.HasValue) builder.AddAttribute(4, nameof(RadzenButton.Shade), shade.Value);
            if (size.HasValue) builder.AddAttribute(5, nameof(RadzenButton.Size), size.Value);
            builder.CloseComponent();
        };

        [Fact]
        public void ButtonGroup_Renders_GroupRoleAndClass()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenButtonGroup>(p => p.AddUnmatched("aria-label", "Clipboard")).Find("div");

            Assert.Equal("group", element.GetAttribute("role"));
            Assert.Equal("Clipboard", element.GetAttribute("aria-label"));
            Assert.Contains("rz-button-group", element.ClassList);
            Assert.Contains("rz-button-group-horizontal", element.ClassList);
            Assert.Null(element.GetAttribute("aria-disabled"));
        }

        [Fact]
        public void ButtonGroup_Renders_VerticalAndStretch()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenButtonGroup>(p => p.Add(x => x.Orientation, Orientation.Vertical).Add(x => x.Stretch, true)).Find("div");

            Assert.Contains("rz-button-group-vertical", element.ClassList);
            Assert.Contains("rz-button-group-stretch", element.ClassList);
            Assert.DoesNotContain("rz-button-group-horizontal", element.ClassList);
        }

        [Fact]
        public void ButtonGroup_WithoutSettings_KeepsButtonDefaults()
        {
            using var ctx = CreateContext();

            var button = ctx.RenderComponent<RadzenButtonGroup>(p => p.AddChildContent(Button("A"))).Find("button");

            Assert.Contains("rz-primary", button.ClassList);
            Assert.Contains("rz-variant-filled", button.ClassList);
            Assert.Contains("rz-button-md", button.ClassList);
            Assert.Contains("rz-shade-default", button.ClassList);
        }

        [Fact]
        public void ButtonGroup_Applies_SettingsToButtons()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenButtonGroup>(p => p
                .Add(x => x.ButtonStyle, ButtonStyle.Danger)
                .Add(x => x.Variant, Variant.Outlined)
                .Add(x => x.Shade, Shade.Dark)
                .Add(x => x.Size, ButtonSize.Small)
                .AddChildContent(Buttons(Button("A"), Button("B"))));

            var buttons = component.FindAll("button");

            Assert.Equal(2, buttons.Count);
            Assert.All(buttons, button =>
            {
                Assert.Contains("rz-danger", button.ClassList);
                Assert.Contains("rz-variant-outlined", button.ClassList);
                Assert.Contains("rz-shade-dark", button.ClassList);
                Assert.Contains("rz-button-sm", button.ClassList);
                Assert.DoesNotContain("rz-primary", button.ClassList);
                Assert.DoesNotContain("rz-button-md", button.ClassList);
            });
        }

        [Fact]
        public void ButtonGroup_Button_KeepsValuesItSetsItself()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenButtonGroup>(p => p
                .Add(x => x.ButtonStyle, ButtonStyle.Danger)
                .Add(x => x.Variant, Variant.Outlined)
                .Add(x => x.Size, ButtonSize.Small)
                .AddChildContent(Buttons(Button("A"), Button("B", style: ButtonStyle.Primary, variant: Variant.Filled, size: ButtonSize.Medium))));

            var buttons = component.FindAll("button");

            Assert.Contains("rz-danger", buttons[0].ClassList);
            Assert.Contains("rz-primary", buttons[1].ClassList);
            Assert.Contains("rz-variant-filled", buttons[1].ClassList);
            Assert.Contains("rz-button-md", buttons[1].ClassList);
            Assert.DoesNotContain("rz-danger", buttons[1].ClassList);
            Assert.DoesNotContain("rz-variant-outlined", buttons[1].ClassList);
        }

        [Fact]
        public void ButtonGroup_Updates_ButtonsWhenSettingsChange()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenButtonGroup>(p => p
                .Add(x => x.Size, ButtonSize.Small)
                .AddChildContent(Button("A")));

            Assert.Contains("rz-button-sm", component.Find("button").ClassList);

            component.SetParametersAndRender(p => p.Add(x => x.Size, ButtonSize.Large));

            Assert.Contains("rz-button-lg", component.Find("button").ClassList);

            component.SetParametersAndRender(p => p.Add(x => x.Size, (ButtonSize?)null));

            Assert.Contains("rz-button-md", component.Find("button").ClassList);
        }

        [Fact]
        public void ButtonGroup_Disabled_DisablesAllButtons()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenButtonGroup>(p => p
                .Add(x => x.Disabled, true)
                .AddChildContent(Buttons(Button("A"), Button("B"))));

            Assert.Equal("true", component.Find("div.rz-button-group").GetAttribute("aria-disabled"));
            Assert.All(component.FindAll("button"), button =>
            {
                Assert.True(button.HasAttribute("disabled"));
                Assert.Contains("rz-state-disabled", button.ClassList);
            });

            component.SetParametersAndRender(p => p.Add(x => x.Disabled, false));

            Assert.All(component.FindAll("button"), button => Assert.False(button.HasAttribute("disabled")));
        }

        [Fact]
        public void ButtonGroup_Applies_SettingsToToggleButton()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenButtonGroup>(p => p
                .Add(x => x.ButtonStyle, ButtonStyle.Base)
                .Add(x => x.Variant, Variant.Outlined)
                .Add(x => x.Size, ButtonSize.Small)
                .AddChildContent<RadzenToggleButton>(b => b.Add(x => x.Text, "Bold")));

            var button = component.Find("button");

            Assert.Contains("rz-base", button.ClassList);
            Assert.Contains("rz-variant-outlined", button.ClassList);
            Assert.Contains("rz-button-sm", button.ClassList);

            button.Click();

            button = component.Find("button");

            Assert.Contains("rz-state-active", button.ClassList);
            Assert.Contains("rz-primary", button.ClassList);
            Assert.Contains("rz-button-sm", button.ClassList);
        }

        [Fact]
        public void ButtonGroup_Applies_SettingsToSplitButton()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenButtonGroup>(p => p
                .Add(x => x.ButtonStyle, ButtonStyle.Success)
                .Add(x => x.Variant, Variant.Flat)
                .Add(x => x.Size, ButtonSize.Large)
                .Add(x => x.Disabled, true)
                .AddChildContent<RadzenSplitButton>(b => b.Add(x => x.Text, "Save")));

            var buttons = component.FindAll(".rz-splitbutton > button");

            Assert.Equal(2, buttons.Count);
            Assert.All(buttons, button =>
            {
                Assert.Contains("rz-success", button.ClassList);
                Assert.Contains("rz-variant-flat", button.ClassList);
                Assert.Contains("rz-button-lg", button.ClassList);
                Assert.True(button.HasAttribute("disabled"));
            });
        }

        [Fact]
        public void Button_OutsideGroup_IsNotAffected()
        {
            using var ctx = CreateContext();

            var button = ctx.RenderComponent<RadzenButton>(p => p.Add(x => x.Text, "A").Add(x => x.Size, ButtonSize.Small)).Find("button");

            Assert.Contains("rz-button-sm", button.ClassList);
            Assert.Contains("rz-primary", button.ClassList);
            Assert.False(button.HasAttribute("disabled"));
        }
    }
}
