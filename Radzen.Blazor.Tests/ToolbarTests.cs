using System.Linq;
using Bunit;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ToolbarTests
    {
        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            return ctx;
        }

        static int CreateCount(TestContext ctx)
        {
            return ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.createToolbar");
        }

        [Fact]
        public void Toolbar_Renders_RoleAndClass()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>();
            var element = component.Find("div");

            Assert.Equal("toolbar", element.GetAttribute("role"));
            Assert.Equal("horizontal", element.GetAttribute("aria-orientation"));
            Assert.Contains("rz-toolbar", element.ClassList);
            Assert.Contains("rz-toolbar-root", element.ClassList);
            Assert.DoesNotContain("rz-toolbar-vertical", element.ClassList);
        }

        [Fact]
        public void Toolbar_RootClass_IsNotRenderedByEditors()
        {
            using var ctx = CreateContext();
            ctx.Services.AddRadzenComponents();

            Assert.Empty(ctx.RenderComponent<RadzenHtmlEditor>().FindAll(".rz-toolbar-root"));
            Assert.Empty(ctx.RenderComponent<RadzenMarkdownEditor>().FindAll(".rz-toolbar-root"));
            Assert.Empty(ctx.RenderComponent<RadzenSpreadsheet>().FindAll(".rz-toolbar-root"));
        }

        [Fact]
        public void Toolbar_Renders_ChildContent()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .AddChildContent("<button>Save</button>"));

            Assert.Equal("Save", component.Find(".rz-toolbar > button").TextContent);
        }

        [Fact]
        public void Toolbar_Renders_VerticalOrientation()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Orientation, Orientation.Vertical));
            var element = component.Find("div");

            Assert.Equal("vertical", element.GetAttribute("aria-orientation"));
            Assert.Contains("rz-toolbar-vertical", element.ClassList);
        }

        [Fact]
        public void Toolbar_DefaultVariant_IsFilled()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>();

            Assert.Equal(Variant.Filled, component.Instance.Variant);
            Assert.Contains("rz-variant-filled", component.Find("div").ClassList);
        }

        [Theory]
        [InlineData(Variant.Filled, "rz-variant-filled")]
        [InlineData(Variant.Flat, "rz-variant-flat")]
        [InlineData(Variant.Outlined, "rz-variant-outlined")]
        [InlineData(Variant.Text, "rz-variant-text")]
        public void Toolbar_Renders_Variant(Variant variant, string expected)
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Variant, variant));

            Assert.Equal(expected, Assert.Single(component.Find("div").ClassList, c => c.StartsWith("rz-variant-")));
        }

        [Fact]
        public void Toolbar_Variant_CanChange()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Variant, Variant.Text));

            Assert.Contains("rz-variant-text", component.Find("div").ClassList);
            Assert.DoesNotContain("rz-variant-filled", component.Find("div").ClassList);
        }

        [Fact]
        public void Toolbar_Renders_Variant_WithVerticalOrientation()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Variant, Variant.Outlined)
                .Add(p => p.Orientation, Orientation.Vertical));
            var element = component.Find("div");

            Assert.Contains("rz-variant-outlined", element.ClassList);
            Assert.Contains("rz-toolbar-vertical", element.ClassList);
        }

        [Fact]
        public void Toolbar_Renders_Variant_WithOverflowMenu()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Variant, Variant.Flat)
                .Add(p => p.OverflowMode, ToolbarOverflowMode.Menu));
            var element = component.Find("div");

            Assert.Contains("rz-variant-flat", element.ClassList);
            Assert.Contains("rz-toolbar-overflow-menu", element.ClassList);
        }

        [Fact]
        public void Toolbar_Renders_UnmatchedAttributes()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .AddUnmatched("aria-label", "Formatting")
                .AddUnmatched("class", "custom"));
            var element = component.Find("div");

            Assert.Equal("Formatting", element.GetAttribute("aria-label"));
            Assert.Contains("rz-toolbar", element.ClassList);
            Assert.Contains("custom", element.ClassList);
        }

        [Fact]
        public void Toolbar_DoesNotRender_WhenNotVisible()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Visible, false));

            Assert.Empty(component.FindAll(".rz-toolbar"));
            Assert.Equal(0, CreateCount(ctx));
        }

        [Fact]
        public void Toolbar_CreatesKeyboardNavigation_Once()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Style, "width: 100px"));

            Assert.Equal(1, CreateCount(ctx));
        }

        [Fact]
        public void Toolbar_RecreatesKeyboardNavigation_WhenVisibleToggled()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Visible, false));
            component.SetParametersAndRender(parameters => parameters.Add(p => p.Visible, true));

            Assert.Equal(2, CreateCount(ctx));
        }

        [Fact]
        public void ToolbarSeparator_IsVertical_InHorizontalToolbar()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .AddChildContent<RadzenToolbarSeparator>());
            var separator = component.Find(".rz-toolbar-separator");

            Assert.Equal("separator", separator.GetAttribute("role"));
            Assert.Equal("vertical", separator.GetAttribute("aria-orientation"));
        }

        [Fact]
        public void Toolbar_Renders_NoOverflowButton_ByDefault()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .AddChildContent("<button>Save</button>"));

            Assert.Empty(component.FindAll(".rz-toolbar-more"));
            Assert.Empty(component.FindAll(".rz-toolbar-items"));
        }

        [Fact]
        public void Toolbar_Renders_OverflowButton_InMenuMode()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.OverflowMode, ToolbarOverflowMode.Menu)
                .AddChildContent("<button>Save</button>"));
            var more = component.Find(".rz-toolbar > .rz-toolbar-more");

            Assert.Contains("rz-toolbar-overflow-menu", component.Find("div").ClassList);
            Assert.Equal("Save", component.Find(".rz-toolbar > .rz-toolbar-items > button").TextContent);
            Assert.Equal("More", more.GetAttribute("aria-label"));
            Assert.Equal("true", more.GetAttribute("aria-haspopup"));
            Assert.Equal("false", more.GetAttribute("aria-expanded"));
        }

        [Fact]
        public void Toolbar_Renders_OverflowButtonAriaLabel()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.OverflowMode, ToolbarOverflowMode.Menu)
                .Add(p => p.OverflowButtonAriaLabel, "More actions"));

            Assert.Equal("More actions", component.Find(".rz-toolbar-more").GetAttribute("aria-label"));
        }

        static int CreateOverflowCount(TestContext ctx)
        {
            return ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.createToolbarOverflow");
        }

        [Fact]
        public void Toolbar_DoesNotCreateOverflow_ByDefault()
        {
            using var ctx = CreateContext();

            ctx.RenderComponent<RadzenToolbar>();

            Assert.Equal(0, CreateOverflowCount(ctx));
        }

        [Fact]
        public void Toolbar_CreatesOverflow_InMenuMode()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.OverflowMode, ToolbarOverflowMode.Menu));

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Style, "width: 100px"));

            Assert.Equal(1, CreateCount(ctx));
            Assert.Equal(1, CreateOverflowCount(ctx));
        }

        [Fact]
        public void Toolbar_CreatesOverflow_WhenMenuModeIsTurnedOn()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>();

            component.SetParametersAndRender(parameters => parameters.Add(p => p.OverflowMode, ToolbarOverflowMode.Menu));

            Assert.Equal(1, CreateCount(ctx));
            Assert.Equal(1, CreateOverflowCount(ctx));
        }

        [Fact]
        public void Toolbar_RecreatesOverflow_WhenVisibleToggled()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.OverflowMode, ToolbarOverflowMode.Menu));

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Visible, false));
            component.SetParametersAndRender(parameters => parameters.Add(p => p.Visible, true));

            Assert.Equal(2, CreateOverflowCount(ctx));
        }

        [Fact]
        public void Toolbar_IgnoresOverflowMenu_WhenVertical()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Orientation, Orientation.Vertical)
                .Add(p => p.OverflowMode, ToolbarOverflowMode.Menu));

            Assert.Empty(component.FindAll(".rz-toolbar-more"));
        }

        [Fact]
        public void ToolbarItem_Renders_ChildContent_WithoutOverflowAttributes_ByDefault()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbarItem>(parameters => parameters
                .AddChildContent("<button>Save</button>"));
            var item = component.Find(".rz-toolbar-item");

            Assert.Equal("Save", item.TextContent);
            Assert.False(item.HasAttribute("data-rz-overflow-mode"));
            Assert.False(item.HasAttribute("data-rz-overflow-order"));
        }

        [Theory]
        [InlineData(ToolbarItemOverflow.Always, "always")]
        [InlineData(ToolbarItemOverflow.Never, "never")]
        public void ToolbarItem_Renders_OverflowMode(ToolbarItemOverflow overflow, string expected)
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbarItem>(parameters => parameters
                .Add(p => p.Overflow, overflow));

            Assert.Equal(expected, component.Find(".rz-toolbar-item").GetAttribute("data-rz-overflow-mode"));
        }

        [Fact]
        public void ToolbarItem_Renders_OverflowOrder()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbarItem>(parameters => parameters
                .Add(p => p.OverflowOrder, -2));

            Assert.Equal("-2", component.Find(".rz-toolbar-item").GetAttribute("data-rz-overflow-order"));
        }

        [Fact]
        public void ToolbarSpacer_Renders_HiddenFromAssistiveTechnologies()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbarSpacer>();

            Assert.Equal("true", component.Find(".rz-toolbar-spacer").GetAttribute("aria-hidden"));
        }

        [Fact]
        public void ToolbarSeparator_IsHorizontal_InVerticalToolbar()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenToolbar>(parameters => parameters
                .Add(p => p.Orientation, Orientation.Vertical)
                .AddChildContent<RadzenToolbarSeparator>());

            Assert.Equal("horizontal", component.Find(".rz-toolbar-separator").GetAttribute("aria-orientation"));
        }
    }
}
