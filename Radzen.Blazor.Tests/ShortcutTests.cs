using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ShortcutTests
    {
        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.Services.AddRadzenComponents();
            return ctx;
        }

        static IReadOnlyList<JSRuntimeInvocation> Invocations(TestContext ctx, string identifier)
        {
            return ctx.JSInterop.Invocations.Where(i => i.Identifier == identifier).ToList();
        }

        [Theory]
        [InlineData("ctrl+s", "Ctrl+S")]
        [InlineData("Shift+Control+Alt+k", "Ctrl+Alt+Shift+K")]
        [InlineData("cmd+K", "Meta+K")]
        [InlineData("Mod+Shift+P", "Mod+Shift+P")]
        [InlineData("CmdOrCtrl+s", "Mod+S")]
        [InlineData("Option+Up", "Alt+ArrowUp")]
        [InlineData("esc", "Escape")]
        [InlineData("del", "Delete")]
        [InlineData("f2", "F2")]
        [InlineData("?", "?")]
        [InlineData("Ctrl++", "Ctrl++")]
        [InlineData("Ctrl+Plus", "Ctrl++")]
        [InlineData("+", "+")]
        [InlineData("Ctrl+,", "Ctrl+,")]
        [InlineData("Ctrl+Comma", "Ctrl+,")]
        [InlineData("g   i", "G I")]
        [InlineData("Ctrl+K Ctrl+S", "Ctrl+K Ctrl+S")]
        [InlineData("Space", "Space")]
        [InlineData("MediaPlayPause", "MediaPlayPause")]
        public void ShortcutKeys_Parse_Normalizes(string value, string expected)
        {
            Assert.Equal(new[] { expected }, ShortcutKeys.Parse(value));
        }

        [Fact]
        public void ShortcutKeys_Parse_SplitsAlternatives()
        {
            Assert.Equal(new[] { "Ctrl+Y", "Ctrl+Shift+Z" }, ShortcutKeys.Parse("Ctrl+Y, ctrl+shift+z"));
            Assert.Equal(new[] { "Ctrl+,", "Ctrl+K" }, ShortcutKeys.Parse("Ctrl+,, Ctrl+K"));
            Assert.Equal(new[] { "Ctrl+S" }, ShortcutKeys.Parse("Ctrl+S, ctrl+s"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("Ctrl+")]
        [InlineData("Ctrl")]
        [InlineData("Ctrl+Ctrl+S")]
        [InlineData("Foo+S")]
        [InlineData("Ctrl+S+K")]
        public void ShortcutKeys_Parse_RejectsInvalidValues(string value)
        {
            Assert.False(ShortcutKeys.TryParse(value, out var result));
            Assert.Empty(result);
            Assert.Throws<FormatException>(() => ShortcutKeys.Parse(value));
        }

        [Fact]
        public void ShortcutKeys_Format_UsesPlatformLabels()
        {
            Assert.Equal(new[] { "Ctrl", "Shift", "K" }, ShortcutKeys.Format("Mod+Shift+K").Single());
            Assert.Equal(new[] { "⌘", "⇧", "K" }, ShortcutKeys.Format("Mod+Shift+K", true).Single());
            Assert.Equal(new[] { "Win", "Esc" }, ShortcutKeys.Format("Meta+Escape").Single());
            Assert.Equal(new[] { "⌃", "⌥", "↑" }, ShortcutKeys.Format("Ctrl+Alt+Up", true).Single());
            Assert.Equal(new[] { "Ctrl", "+" }, ShortcutKeys.Format("Ctrl++").Single());

            var sequence = ShortcutKeys.Format("G I");

            Assert.Equal(2, sequence.Count);
            Assert.Equal(new[] { "G" }, sequence[0]);
            Assert.Equal(new[] { "I" }, sequence[1]);
            Assert.Empty(ShortcutKeys.Format("Ctrl+"));
        }

        [Fact]
        public void Shortcut_Registers_GlobalShortcut()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "ctrl+s, Mod+Enter"));
            var marker = component.Find("span.rz-shortcut");

            Assert.True(marker.HasAttribute("hidden"));

            var invocation = Assert.Single(Invocations(ctx, "Radzen.createShortcut"));

            Assert.IsType<ElementReference>(invocation.Arguments[0]);
            Assert.Equal(new[] { "Ctrl+S", "Mod+Enter" }, invocation.Arguments[2]);
            Assert.Equal(true, invocation.Arguments[3]);
            Assert.Equal(false, invocation.Arguments[4]);
            Assert.Equal(false, invocation.Arguments[5]);
            Assert.Equal(-1, invocation.Arguments[6]);
            Assert.Equal(false, invocation.Arguments[7]);
            Assert.Equal(new[] { "Ctrl+S", "Mod+Enter" }, component.Instance.Bindings);
        }

        [Fact]
        public void Shortcut_WithChildContent_IsScoped()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenShortcut>(p => p
                .Add(x => x.Keys, "Delete")
                .Add(x => x.AllowInInputs, true)
                .Add(x => x.AllowRepeat, true)
                .Add(x => x.StopPropagation, true)
                .Add(x => x.PreventDefault, false)
                .AddChildContent("<input />"));

            var scope = component.Find("div.rz-shortcut-scope");

            Assert.NotNull(scope.QuerySelector("input"));

            var invocation = Assert.Single(Invocations(ctx, "Radzen.createShortcut"));

            Assert.IsType<ElementReference>(invocation.Arguments[0]);
            Assert.Equal(false, invocation.Arguments[3]);
            Assert.Equal(true, invocation.Arguments[4]);
            Assert.Equal(true, invocation.Arguments[5]);
            Assert.Equal(1, invocation.Arguments[6]);
            Assert.Equal(true, invocation.Arguments[7]);
        }

        [Fact]
        public void Shortcut_DoesNotRegisterAgain_WhenNothingChanges()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S").Add(x => x.Description, "Save"));

            component.SetParametersAndRender(p => p.Add(x => x.Description, "Save all"));

            Assert.Single(Invocations(ctx, "Radzen.createShortcut"));

            component.SetParametersAndRender(p => p.Add(x => x.Keys, "Ctrl+Shift+S"));

            Assert.Equal(2, Invocations(ctx, "Radzen.createShortcut").Count);
        }

        [Fact]
        public void Shortcut_Disabled_IsRemoved()
        {
            using var ctx = CreateContext();

            var module = ctx.JSInterop.SetupModule("Radzen.createShortcut", _ => true);

            module.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S"));

            Assert.DoesNotContain(module.Invocations, i => i.Identifier == "dispose");

            component.SetParametersAndRender(p => p.Add(x => x.Disabled, true));

            Assert.Single(module.Invocations, i => i.Identifier == "dispose");

            component.SetParametersAndRender(p => p.Add(x => x.Disabled, false));

            Assert.Equal(2, Invocations(ctx, "Radzen.createShortcut").Count);
        }

        [Fact]
        public void Shortcut_Disabled_IsNotRegistered()
        {
            using var ctx = CreateContext();

            ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S").Add(x => x.Disabled, true));

            Assert.Empty(Invocations(ctx, "Radzen.createShortcut"));
        }

        [Fact]
        public void Shortcut_Dispose_RemovesShortcut()
        {
            using var ctx = CreateContext();

            var module = ctx.JSInterop.SetupModule("Radzen.createShortcut", _ => true);

            module.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S"));

            component.Instance.Dispose();

            Assert.Single(module.Invocations, i => i.Identifier == "dispose");
        }

        [Fact]
        public async Task Shortcut_Invoke_RaisesAction()
        {
            using var ctx = CreateContext();

            ShortcutEventArgs args = null;

            var component = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S").Add(x => x.Action, e => args = e));

            await component.InvokeAsync(() => component.Instance.InvokeShortcut("Ctrl+S"));

            Assert.Equal("Ctrl+S", args.Keys);
        }

        [Fact]
        public async Task Shortcut_Invoke_Ignored_WhenDisabled()
        {
            using var ctx = CreateContext();

            var count = 0;

            var component = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S").Add(x => x.Disabled, true).Add(x => x.Action, _ => count++));

            await component.InvokeAsync(() => component.Instance.InvokeShortcut("Ctrl+S"));

            Assert.Equal(0, count);
        }

        [Fact]
        public void Shortcut_InvalidKeys_Throws()
        {
            using var ctx = CreateContext();

            Assert.Throws<FormatException>(() => ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+")));
        }

        [Fact]
        public void ShortcutService_Tracks_RenderedShortcuts()
        {
            using var ctx = CreateContext();

            var service = ctx.Services.GetRequiredService<ShortcutService>();
            var changes = 0;

            service.Changed += () => changes++;

            var first = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S").Add(x => x.Description, "Save"));
            var second = ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "G I").Add(x => x.Description, "Go to inbox"));

            Assert.Equal(new[] { "Save", "Go to inbox" }, service.Shortcuts.Select(s => s.Description));
            Assert.True(changes >= 2);

            first.Instance.Dispose();

            Assert.Equal(new[] { second.Instance }, service.Shortcuts);
        }

        [Fact]
        public void Shortcut_Works_WithoutService()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            ctx.RenderComponent<RadzenShortcut>(p => p.Add(x => x.Keys, "Ctrl+S"));
            ctx.RenderComponent<RadzenShortcutLabel>(p => p.Add(x => x.Keys, "Ctrl+S"));

            Assert.Single(Invocations(ctx, "Radzen.createShortcut"));
        }

        [Fact]
        public void ShortcutLabel_Renders_KeyCaps()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenShortcutLabel>(p => p.Add(x => x.Keys, "Mod+Shift+K"));

            Assert.Equal(new[] { "Ctrl", "Shift", "K" }, component.FindAll("kbd.rz-kbd").Select(k => k.TextContent.Trim()));
            Assert.Equal(2, component.FindAll(".rz-shortcut-label-plus").Count);
        }

        [Fact]
        public void ShortcutLabel_Renders_AppleSymbols()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenShortcutLabel>(p => p.Add(x => x.Keys, "Mod+Shift+K").Add(x => x.ApplePlatform, true));

            Assert.Equal(new[] { "⌘", "⇧", "K" }, component.FindAll("kbd.rz-kbd").Select(k => k.TextContent.Trim()));
            Assert.Empty(component.FindAll(".rz-shortcut-label-plus"));
            Assert.Equal("Command", component.Find("kbd abbr").GetAttribute("title"));
            Assert.Empty(Invocations(ctx, "Radzen.isApplePlatform"));
        }

        [Fact]
        public void ShortcutLabel_Detects_ApplePlatform_Once()
        {
            using var ctx = CreateContext();

            ctx.JSInterop.Setup<bool>("Radzen.isApplePlatform").SetResult(true);

            var first = ctx.RenderComponent<RadzenShortcutLabel>(p => p.Add(x => x.Keys, "Mod+S"));
            var second = ctx.RenderComponent<RadzenShortcutLabel>(p => p.Add(x => x.Keys, "Mod+P"));

            Assert.Equal("⌘", first.Find("kbd").TextContent.Trim());
            Assert.Equal("⌘", second.Find("kbd").TextContent.Trim());
            Assert.Single(Invocations(ctx, "Radzen.isApplePlatform"));
            Assert.True(ctx.Services.GetRequiredService<ShortcutService>().IsApplePlatform);
        }

        [Fact]
        public void ShortcutLabel_Renders_Sequence()
        {
            using var ctx = CreateContext();

            var component = ctx.RenderComponent<RadzenShortcutLabel>(p => p.Add(x => x.Keys, "G I").Add(x => x.Then, "then"));

            Assert.Equal(new[] { "G", "I" }, component.FindAll("kbd").Select(k => k.TextContent.Trim()));
            Assert.Equal("then", component.Find(".rz-shortcut-label-then").TextContent);
        }
    }
}
