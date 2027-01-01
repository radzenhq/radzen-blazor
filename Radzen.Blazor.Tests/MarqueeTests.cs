using System;
using System.Collections.Generic;
using System.Globalization;
using Bunit;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class MarqueeTests
    {
        [Fact]
        public void Marquee_RendersTextAsPlainText()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters =>
                parameters.Add(p => p.Text, "<strong>Hello & goodbye</strong>"));

            Assert.Equal("<strong>Hello & goodbye</strong>", component.Find(".rz-marquee-content span").TextContent);
            Assert.Empty(component.FindAll("strong"));
        }

        [Fact]
        public void Marquee_DefaultsToLeft()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>();

            Assert.Equal(MarqueeDirection.Left, component.Instance.Direction);
            Assert.True(component.Find(".rz-marquee").ClassList.Contains("rz-marquee-left"));
        }

        [Theory]
        [InlineData(MarqueeDirection.Left, "rz-marquee-left")]
        [InlineData(MarqueeDirection.Right, "rz-marquee-right")]
        public void Marquee_UsesDirectionClass(MarqueeDirection direction, string cssClass)
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters.Add(p => p.Direction, direction));

            Assert.True(component.Find(".rz-marquee").ClassList.Contains(cssClass));
        }

        [Fact]
        public void Marquee_UpdatesTextAndDirection()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters.Add(p => p.Text, "Before"));

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Text, "After")
                .Add(p => p.Direction, MarqueeDirection.Right));

            Assert.Equal("After", component.Find(".rz-marquee-content span").TextContent);
            Assert.True(component.Find(".rz-marquee").ClassList.Contains("rz-marquee-right"));
            Assert.False(component.Find(".rz-marquee").ClassList.Contains("rz-marquee-left"));
        }

        [Fact]
        public void Marquee_AppliesStyleAndAttributesToRoot()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters
                .Add(p => p.Style, "width: 20rem; color: red")
                .Add(p => p.Attributes, new Dictionary<string, object> { ["class"] = "custom", ["id"] = "news", ["title"] = "News" }));

            var root = component.Find(".rz-marquee");
            Assert.Equal("--rz-marquee-duration: 15000ms;width: 20rem; color: red", root.GetAttribute("style"));
            Assert.True(root.ClassList.Contains("custom"));
            Assert.Equal("news", root.Id);
            Assert.Equal("News", root.GetAttribute("title"));
        }

        [Fact]
        public void Marquee_DefaultDuration_IsFifteenSeconds()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>();

            Assert.Equal(15000, component.Instance.Duration);
            Assert.Equal("--rz-marquee-duration: 15000ms;", component.Find(".rz-marquee").GetAttribute("style"));
        }

        [Fact]
        public void Marquee_DurationUpdates_UsingInvariantFormatting()
        {
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                using var ctx = new TestContext();
                var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters.Add(p => p.Duration, 10000.5));
                Assert.Equal("--rz-marquee-duration: 10000.5ms;", component.Find(".rz-marquee").GetAttribute("style"));

                component.SetParametersAndRender(parameters => parameters.Add(p => p.Duration, 2500.25));
                Assert.Equal("--rz-marquee-duration: 2500.25ms;", component.Find(".rz-marquee").GetAttribute("style"));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Fact]
        public void Marquee_StyleCanOverrideDuration()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters
                .Add(p => p.Duration, 10000)
                .Add(p => p.Style, "--rz-marquee-duration: 3s; color: red"));

            Assert.Equal("--rz-marquee-duration: 10000ms;--rz-marquee-duration: 3s; color: red", component.Find(".rz-marquee").GetAttribute("style"));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Marquee_InvalidDurationUsesDefaultAndCanBeUpdated(double duration)
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters.Add(p => p.Duration, duration));
            Assert.Equal("--rz-marquee-duration: 15000ms;", component.Find(".rz-marquee").GetAttribute("style"));

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Duration, 5000));
            Assert.Equal("--rz-marquee-duration: 5000ms;", component.Find(".rz-marquee").GetAttribute("style"));
        }

        [Fact]
        public void Marquee_IsFocusableAndContainsViewport()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters.Add(p => p.Text, "News"));
            var root = component.Find(".rz-marquee");

            Assert.Equal("0", root.GetAttribute("tabindex"));
            Assert.Equal("News", component.Find(".rz-marquee > .rz-marquee-viewport > .rz-marquee-content > span").TextContent);
        }

        [Fact]
        public void Marquee_DoesNotRenderWhenInvisible()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenMarquee>(parameters => parameters.Add(p => p.Visible, false));

            Assert.Empty(component.Markup);
        }
    }
}
