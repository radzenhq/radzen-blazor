using Bunit;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DividerTests
    {
        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            return ctx;
        }

        [Fact]
        public void Divider_Renders_SeparatorRoleAndClass()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>().Find("div");

            Assert.Equal("separator", element.GetAttribute("role"));
            Assert.Equal("horizontal", element.GetAttribute("aria-orientation"));
            Assert.Contains("rz-divider", element.ClassList);
            Assert.Contains("rz-divider-horizontal", element.ClassList);
            Assert.DoesNotContain("rz-divider-with-content", element.ClassList);
            Assert.Empty(element.Children);
        }

        [Fact]
        public void Divider_Renders_VerticalOrientation()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Orientation, Orientation.Vertical)).Find("div");

            Assert.Equal("vertical", element.GetAttribute("aria-orientation"));
            Assert.Contains("rz-divider-vertical", element.ClassList);
            Assert.DoesNotContain("rz-divider-horizontal", element.ClassList);
        }

        [Fact]
        public void Divider_Renders_TextAndIcon()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Text, "OR").Add(x => x.Icon, "star"));
            var element = component.Find("div");

            Assert.Contains("rz-divider-with-content", element.ClassList);
            Assert.Equal("OR", element.GetAttribute("aria-label"));
            Assert.Equal("OR", component.Find(".rz-divider-content .rz-divider-text").TextContent);
            Assert.Equal("star", component.Find(".rz-divider-content .rz-divider-icon").TextContent);
        }

        [Fact]
        public void Divider_ChildContent_ReplacesText()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Text, "OR").AddChildContent("<b>Custom</b>"));

            Assert.Equal("Custom", component.Find(".rz-divider-content b").TextContent);
            Assert.Empty(component.FindAll(".rz-divider-text"));
            Assert.Null(component.Find("div").GetAttribute("aria-label"));
        }

        [Theory]
        [InlineData(DividerAlignment.Start, "rz-divider-align-start")]
        [InlineData(DividerAlignment.End, "rz-divider-align-end")]
        public void Divider_Renders_AlignmentClass(DividerAlignment alignment, string expected)
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Text, "A").Add(x => x.Alignment, alignment)).Find("div");

            Assert.Contains(expected, element.ClassList);
        }

        [Fact]
        public void Divider_Alignment_IgnoredWithoutContent()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Alignment, DividerAlignment.Start)).Find("div");

            Assert.DoesNotContain("rz-divider-align-start", element.ClassList);
        }

        [Fact]
        public void Divider_NoLineType_RendersNoLineTypeClass()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>().Find("div");

            Assert.DoesNotContain(element.ClassList, c => c is "rz-divider-solid" or "rz-divider-dashed" or "rz-divider-dotted");
        }

        [Theory]
        [InlineData(LineType.Solid, "rz-divider-solid")]
        [InlineData(LineType.Dashed, "rz-divider-dashed")]
        [InlineData(LineType.Dotted, "rz-divider-dotted")]
        public void Divider_Renders_LineTypeClass(LineType lineType, string expected)
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.LineType, lineType)).Find("div");

            Assert.Contains(expected, element.ClassList);
        }

        [Fact]
        public void Divider_Renders_LineSettingsAsCssVariables()
        {
            using var ctx = CreateContext();

            var style = ctx.RenderComponent<RadzenDivider>(p => p
                .Add(x => x.Thickness, "2px")
                .Add(x => x.Color, "red")
                .Add(x => x.Inset, "1rem")
                .Add(x => x.Gap, "0.5rem")
                .Add(x => x.Style, "opacity: 0.5")).Find("div").GetAttribute("style");

            Assert.Contains("--rz-divider-thickness:2px;", style);
            Assert.Contains("--rz-divider-color:red;", style);
            Assert.Contains("--rz-divider-inset:1rem;", style);
            Assert.Contains("--rz-divider-gap:0.5rem;", style);
            Assert.EndsWith("opacity: 0.5", style);
        }

        [Fact]
        public void Divider_Decorative_RendersPresentationRole()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Decorative, true).Add(x => x.Text, "OR")).Find("div");

            Assert.Equal("presentation", element.GetAttribute("role"));
            Assert.Null(element.GetAttribute("aria-orientation"));
            Assert.Null(element.GetAttribute("aria-label"));
        }

        [Fact]
        public void Divider_NotRendered_WhenNotVisible()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenDivider>(p => p.Add(x => x.Visible, false));

            Assert.Empty(component.FindAll("div"));
        }

        [Fact]
        public void Divider_Keeps_CustomClassAndAriaLabel()
        {
            using var ctx = CreateContext();

            var element = ctx.RenderComponent<RadzenDivider>(p => p
                .Add(x => x.Text, "OR")
                .AddUnmatched("class", "my-divider")
                .AddUnmatched("aria-label", "Alternative")).Find("div");

            Assert.Contains("my-divider", element.ClassList);
            Assert.Equal("Alternative", element.GetAttribute("aria-label"));
        }
    }
}
