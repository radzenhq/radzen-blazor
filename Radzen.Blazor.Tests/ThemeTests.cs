using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class ThemeTests
    {
        [Fact]
        public void Theme_Renders_Embedded_Default_CssPath()
        {
            const string path = "_content/Radzen.Blazor/css";

            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.Theme, "material");
            });

            Assert.Contains(path, component.Markup);
        }

        [Fact]
        public void Theme_Renders_Non_Embedded_Default_CssPath()
        {
            const string path = "\"css";

            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.Theme, "awesome");
            });

            Assert.Contains($"{path}/awesome-base.css", component.Markup);
        }

        [Fact]
        public void Theme_Renders_Non_Embedded_Custom_CssPath()
        {
            const string path = "_content/custom-assembly/css";

            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.CssPath, path);
                parameters.Add(p => p.Theme, "my-light");
            });

            Assert.Contains(path, component.Markup);
        }

        [Fact]
        public void Theme_Renders_Embedded_CssPath_For_Embedded_Themes()
        {
            const string path = "_content/Radzen.Blazor/css";
            const string customPath = "_content/custom-assembly/css";

            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.CssPath, customPath);
                parameters.Add(p => p.Theme, "material");
            });

            Assert.Contains(path, component.Markup);
            Assert.DoesNotContain(customPath, component.Markup);
        }

        [Fact]
        public void Theme_WcagHref_Uses_Custom_CssPath()
        {
            const string path = "_content/custom-assembly/css";

            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.CssPath, path);
                parameters.Add(p => p.Theme, "my-light");
                parameters.Add(p => p.Wcag, true);
            });

            Assert.Contains($"{path}/my-light-wcag.css", component.Markup);
        }

        [Fact]
        public void Theme_Renders_Fingerprinted_Href_When_The_App_Maps_The_Asset()
        {
            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();
            ctx.AddAsset("_content/Radzen.Blazor/css/material-base.abc123.css", label: "_content/Radzen.Blazor/css/material-base.css");

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.Theme, "material");
            });

            Assert.Contains("href=\"_content/Radzen.Blazor/css/material-base.abc123.css\"", component.Markup);
        }

        [Fact]
        public void Theme_Renders_Fingerprinted_WcagHref_When_The_App_Maps_The_Asset()
        {
            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();
            ctx.AddAsset("_content/Radzen.Blazor/css/material-wcag.def456.css", label: "_content/Radzen.Blazor/css/material-wcag.css");

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.Theme, "material");
                parameters.Add(p => p.Wcag, true);
            });

            Assert.Contains("href=\"_content/Radzen.Blazor/css/material-wcag.def456.css\"", component.Markup);
        }

        [Fact]
        public void Theme_Renders_Versioned_Href_When_The_App_Does_Not_Map_The_Asset()
        {
            using var ctx = new TestContext();
            ctx.Services.AddScoped<ThemeService>();
            ctx.AddAsset("_content/Radzen.Blazor/css/standard-base.abc123.css", label: "_content/Radzen.Blazor/css/standard-base.css");

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.Theme, "material");
            });

            Assert.Matches("href=\"_content/Radzen.Blazor/css/material-base\\.css\\?v=[0-9.]+\"", component.Markup);
        }

        [Fact]
        public void Theme_Switches_To_The_Fingerprinted_Href_Of_The_New_Theme()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.Services.AddScoped<ThemeService>();
            ctx.AddAsset("_content/Radzen.Blazor/css/material-base.abc123.css", label: "_content/Radzen.Blazor/css/material-base.css");
            ctx.AddAsset("_content/Radzen.Blazor/css/dark-base.ghi789.css", label: "_content/Radzen.Blazor/css/dark-base.css");

            var component = ctx.RenderComponent<RadzenTheme>(parameters =>
            {
                parameters.Add(p => p.Theme, "material");
            });

            var themeService = ctx.Services.GetRequiredService<ThemeService>();
            component.InvokeAsync(() => themeService.SetTheme("dark"));

            Assert.Contains("href=\"_content/Radzen.Blazor/css/dark-base.ghi789.css\"", component.Markup);
            Assert.Equal("_content/Radzen.Blazor/css/dark-base.ghi789.css", ctx.JSInterop.Invocations["Radzen.setTheme"][^1].Arguments[0]);
        }
    }
}
