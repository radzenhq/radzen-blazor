using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class OverlayTests
    {
        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            return ctx;
        }

        [Fact]
        public void Overlay_Inactive_RendersOnlyContent()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.AddChildContent("<button>Save</button>"));
            var container = component.Find(".rz-overlay-container");

            Assert.Null(container.GetAttribute("aria-busy"));
            Assert.DoesNotContain("rz-overlay-active", container.ClassList);
            Assert.False(component.Find(".rz-overlay-content").HasAttribute("inert"));
            Assert.Equal("Save", component.Find(".rz-overlay-content > button").TextContent);
            Assert.Empty(component.FindAll(".rz-overlay"));
        }

        [Fact]
        public void Overlay_IsBusy_BlocksContent()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true).AddChildContent("<button>Save</button>"));
            var container = component.Find(".rz-overlay-container");

            Assert.Equal("true", container.GetAttribute("aria-busy"));
            Assert.Contains("rz-overlay-active", container.ClassList);
            Assert.True(component.Find(".rz-overlay-content").HasAttribute("inert"));

            var overlay = component.Find(".rz-overlay-container > .rz-overlay");

            Assert.Equal("status", overlay.GetAttribute("role"));
            Assert.Equal("polite", overlay.GetAttribute("aria-live"));
        }

        [Fact]
        public void Overlay_Renders_BusyIndicatorWithAccessibleName()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true).AddChildContent("content"));
            var indicator = component.Find(".rz-overlay-body [role=progressbar]");

            Assert.Equal("Loading", indicator.GetAttribute("aria-label"));
            Assert.Empty(component.FindAll(".rz-overlay-text"));
        }

        [Fact]
        public void Overlay_Renders_Text()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true).Add(x => x.Text, "Loading orders...").AddChildContent("content"));

            Assert.Equal("Loading orders...", component.Find(".rz-overlay-text").TextContent);
            Assert.Equal("true", component.Find(".rz-overlay-body [role=progressbar]").GetAttribute("aria-hidden"));
        }

        [Fact]
        public void Overlay_ShowBusyIndicator_False_HidesIndicator()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.ShowBusyIndicator, false)
                .Add(x => x.Text, "Wait")
                .AddChildContent("content"));

            Assert.Empty(component.FindAll("[role=progressbar]"));
            Assert.Equal("Wait", component.Find(".rz-overlay-text").TextContent);
        }

        [Fact]
        public void Overlay_Template_ReplacesIndicatorAndText()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.Text, "Wait")
                .Add(x => x.Template, "<em>Locked</em>")
                .AddChildContent("content"));

            Assert.Equal("Locked", component.Find(".rz-overlay-body > em").TextContent);
            Assert.Empty(component.FindAll("[role=progressbar]"));
            Assert.Empty(component.FindAll(".rz-overlay-text"));
        }

        [Fact]
        public void Overlay_WithoutChildContent_RendersOnlyWhenBusy()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>();

            Assert.Equal("", component.Markup.Trim());

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, true).AddUnmatched("class", "custom"));

            var overlay = component.Find(".rz-overlay");

            Assert.Contains("custom", overlay.ClassList);
            Assert.Equal("status", overlay.GetAttribute("role"));
            Assert.Empty(component.FindAll(".rz-overlay-container"));
        }

        [Fact]
        public void Overlay_Renders_ModifierClasses()
        {
            using var ctx = CreateContext();

            var overlay = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.FullScreen, true)
                .Add(x => x.Blur, true)
                .Add(x => x.ShowBackdrop, false)
                .Add(x => x.CloseOnClick, true)
                .AddChildContent("content")).Find(".rz-overlay");

            Assert.Contains("rz-overlay-fullscreen", overlay.ClassList);
            Assert.Contains("rz-overlay-blur", overlay.ClassList);
            Assert.Contains("rz-overlay-transparent", overlay.ClassList);
            Assert.Contains("rz-overlay-closable", overlay.ClassList);
        }

        [Fact]
        public void Overlay_Renders_DelayAndZIndexInStyle()
        {
            using var ctx = CreateContext();

            var style = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.Delay, 250)
                .Add(x => x.ZIndex, 5)
                .AddChildContent("content")).Find(".rz-overlay").GetAttribute("style");

            Assert.Contains("animation-delay:250ms;", style);
            Assert.Contains("z-index:5;", style);
        }

        [Fact]
        public void Overlay_FullScreen_IgnoresZIndex()
        {
            using var ctx = CreateContext();

            var style = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.FullScreen, true)
                .Add(x => x.Delay, 250)
                .Add(x => x.ZIndex, 5)).Find(".rz-overlay").GetAttribute("style");

            Assert.Contains("animation-delay:250ms;", style);
            Assert.DoesNotContain("z-index", style);
        }

        [Fact]
        public void Overlay_Click_RaisesClick_WithoutClosing()
        {
            using var ctx = CreateContext();

            var clicks = 0;
            var changes = 0;

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.Click, _ => clicks++)
                .Add(x => x.IsBusyChanged, _ => changes++)
                .AddChildContent("content"));

            component.Find(".rz-overlay").Click();

            Assert.Equal(1, clicks);
            Assert.Equal(0, changes);
            Assert.NotEmpty(component.FindAll(".rz-overlay"));
        }

        [Fact]
        public void Overlay_CloseOnClick_Deactivates()
        {
            using var ctx = CreateContext();

            bool? changed = null;

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.CloseOnClick, true)
                .Add(x => x.IsBusyChanged, value => changed = value)
                .AddChildContent("content"));

            component.Find(".rz-overlay").Click();

            Assert.False(changed);
            Assert.Empty(component.FindAll(".rz-overlay"));
            Assert.False(component.Find(".rz-overlay-content").HasAttribute("inert"));
        }

        [Fact]
        public void Overlay_Deactivates_Immediately_WithoutMinimumDuration()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true).AddChildContent("content"));

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, false));

            Assert.Empty(component.FindAll(".rz-overlay"));
        }

        [Fact]
        public void Overlay_MinimumDuration_KeepsOverlayDisplayed()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.MinimumDuration, 300)
                .AddChildContent("content"));

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, false));

            Assert.NotEmpty(component.FindAll(".rz-overlay"));
            Assert.True(component.Find(".rz-overlay-content").HasAttribute("inert"));

            component.WaitForAssertion(() => Assert.Empty(component.FindAll(".rz-overlay")), System.TimeSpan.FromSeconds(5));

            Assert.False(component.Find(".rz-overlay-content").HasAttribute("inert"));
        }

        [Fact]
        public void Overlay_MinimumDuration_Ignored_WhenDeactivatedBeforeDelayElapses()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.Delay, 60000)
                .Add(x => x.MinimumDuration, 60000)
                .AddChildContent("content"));

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, false));

            Assert.Empty(component.FindAll(".rz-overlay"));
        }

        [Fact]
        public async Task Overlay_Reactivated_WhileHeld_StaysBusy()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.MinimumDuration, 150)
                .AddChildContent("content"));

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, false));
            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, true));

            await Task.Delay(400);

            Assert.NotEmpty(component.FindAll(".rz-overlay"));
        }

        [Fact]
        public void Overlay_Creates_FocusTracking_OnlyWithChildContent()
        {
            using var ctx = CreateContext();

            ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true));

            Assert.DoesNotContain(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.createOverlay");

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.AddChildContent("content"));

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, true));
            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, false));

            Assert.Equal(1, ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.createOverlay"));
        }

        [Fact]
        public void Overlay_FullScreen_RendersModalDialog()
        {
            using var ctx = CreateContext();

            var module = ctx.JSInterop.SetupModule("Radzen.createFullScreenOverlay", _ => true);

            module.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenOverlay>(p => p
                .Add(x => x.IsBusy, true)
                .Add(x => x.FullScreen, true)
                .Add(x => x.Text, "Importing")
                .AddChildContent("content"));

            var dialog = component.Find("dialog.rz-overlay.rz-overlay-fullscreen");

            Assert.True(dialog.HasAttribute("open"));
            Assert.Equal("Importing", dialog.GetAttribute("aria-label"));
            Assert.Null(dialog.GetAttribute("role"));
            Assert.Equal("status", component.Find(".rz-overlay-body").GetAttribute("role"));

            var show = Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.createFullScreenOverlay");

            Assert.Equal(dialog.Id, show.Arguments[0]);
            Assert.Equal(false, show.Arguments[1]);
            Assert.DoesNotContain(module.Invocations, i => i.Identifier == "dispose");

            component.SetParametersAndRender(p => p.Add(x => x.CloseOnClick, true));

            Assert.Contains(module.Invocations, i => i.Identifier == "update" && Equals(i.Arguments[0], true));

            component.SetParametersAndRender(p => p.Add(x => x.IsBusy, false));

            Assert.Empty(component.FindAll("dialog"));
            Assert.Single(module.Invocations, i => i.Identifier == "dispose");
            Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.createFullScreenOverlay");
        }

        [Fact]
        public void Overlay_Disposes_FocusTracking_WhenHidden()
        {
            using var ctx = CreateContext();

            var module = ctx.JSInterop.SetupModule("Radzen.createOverlay", _ => true);

            module.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.AddChildContent("content"));

            Assert.DoesNotContain(module.Invocations, i => i.Identifier == "dispose");

            component.SetParametersAndRender(p => p.Add(x => x.Visible, false));

            Assert.Single(module.Invocations, i => i.Identifier == "dispose");
        }

        [Fact]
        public void Overlay_FullScreen_WithoutChildContent_UsesDefaultAccessibleName()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true).Add(x => x.FullScreen, true).Add(x => x.CloseOnClick, true));
            var dialog = component.Find("dialog");

            Assert.Equal("Loading", dialog.GetAttribute("aria-label"));

            var show = Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.createFullScreenOverlay");

            Assert.Equal(dialog.Id, show.Arguments[0]);
            Assert.Equal(true, show.Arguments[1]);
        }

        [Fact]
        public void Overlay_NotFullScreen_DoesNotUseDialog()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.IsBusy, true).AddChildContent("content"));

            Assert.Empty(component.FindAll("dialog"));
            Assert.DoesNotContain(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.createFullScreenOverlay");
        }

        [Fact]
        public void Overlay_NotRendered_WhenNotVisible()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenOverlay>(p => p.Add(x => x.Visible, false).Add(x => x.IsBusy, true).AddChildContent("content"));

            Assert.Equal("", component.Markup.Trim());
        }
    }
}
