using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class AvatarTests
    {
        [Fact]
        public void Avatar_Renders_WithClassNames()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>();

            var root = component.Find(".rz-avatar");

            Assert.Contains("rz-avatar-base", root.ClassList);
            Assert.Contains("rz-variant-filled", root.ClassList);
            Assert.Contains("rz-shade-default", root.ClassList);
        }

        [Fact]
        public void Avatar_Renders_DefaultIcon_WhenEmpty()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>();

            Assert.Equal("person", component.Find(".rz-avatar-icon").TextContent);
        }

        [Fact]
        public void Avatar_Renders_Icon()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Icon, "group"));

            Assert.Equal("group", component.Find(".rz-avatar-icon").TextContent);
        }

        [Fact]
        public void Avatar_Renders_Image()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Image, "photo.jpg")
                .Add(p => p.Name, "Jane Doe"));

            var image = component.Find("img.rz-avatar-image");

            Assert.Equal("photo.jpg", image.GetAttribute("src"));
            Assert.Equal("", image.GetAttribute("alt"));
            Assert.Empty(component.FindAll(".rz-avatar-text"));
        }

        [Theory]
        [InlineData("Jane Doe", "JD")]
        [InlineData("jane", "J")]
        [InlineData("  Jane   Mary  Doe ", "JD")]
        [InlineData("élise martin", "ÉM")]
        public void Avatar_Renders_InitialsFromName(string name, string initials)
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Name, name));

            Assert.Equal(initials, component.Find(".rz-avatar-text").TextContent);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Avatar_GetInitials_ReturnsNull_ForEmptyName(string name)
        {
            Assert.Null(RadzenAvatar.GetInitials(name));
        }

        [Fact]
        public void Avatar_Text_OverridesInitials()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.Text, "QA"));

            Assert.Equal("QA", component.Find(".rz-avatar-text").TextContent);
        }

        [Fact]
        public void Avatar_Text_TakesPrecedenceOverIcon()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Text, "QA")
                .Add(p => p.Icon, "group"));

            Assert.Empty(component.FindAll(".rz-avatar-icon"));
        }

        [Fact]
        public void Avatar_ChildContent_ReplacesImageTextAndIcon()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Image, "photo.jpg")
                .Add(p => p.Name, "Jane Doe")
                .AddChildContent("<b>custom</b>"));

            Assert.Equal("custom", component.Find(".rz-avatar-face b").TextContent);
            Assert.Empty(component.FindAll("img"));
            Assert.Empty(component.FindAll(".rz-avatar-text"));
        }

        [Fact]
        public void Avatar_ImageError_FallsBackToInitials_AndRaisesEvent()
        {
            using var ctx = new TestContext();
            string failed = null;
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Image, "missing.jpg")
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.ImageError, url => failed = url));

            component.Find("img").TriggerEvent("onerror", new ErrorEventArgs());

            Assert.Empty(component.FindAll("img"));
            Assert.Equal("JD", component.Find(".rz-avatar-text").TextContent);
            Assert.Equal("missing.jpg", failed);
        }

        [Fact]
        public void Avatar_ImageError_FallsBackToIcon_WhenNoNameOrText()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Image, "missing.jpg")
                .Add(p => p.Icon, "group"));

            component.Find("img").TriggerEvent("onerror", new ErrorEventArgs());

            Assert.Equal("group", component.Find(".rz-avatar-icon").TextContent);
        }

        [Fact]
        public void Avatar_ShowsImageAgain_WhenImageChangesAfterError()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Image, "missing.jpg")
                .Add(p => p.Name, "Jane Doe"));

            component.Find("img").TriggerEvent("onerror", new ErrorEventArgs());
            component.SetParametersAndRender(parameters => parameters.Add(p => p.Image, "photo.jpg"));

            Assert.Equal("photo.jpg", component.Find("img").GetAttribute("src"));
        }

        [Theory]
        [InlineData(AvatarSize.ExtraSmall, "rz-avatar-xs")]
        [InlineData(AvatarSize.Small, "rz-avatar-sm")]
        [InlineData(AvatarSize.Large, "rz-avatar-lg")]
        [InlineData(AvatarSize.ExtraLarge, "rz-avatar-xl")]
        public void Avatar_Renders_SizeClass(AvatarSize size, string className)
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Size, size));

            Assert.Contains(className, component.Find(".rz-avatar").ClassList);
        }

        [Theory]
        [InlineData(AvatarShape.Rounded, "rz-avatar-rounded")]
        [InlineData(AvatarShape.Square, "rz-avatar-square")]
        public void Avatar_Renders_ShapeClass(AvatarShape shape, string className)
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Shape, shape));

            Assert.Contains(className, component.Find(".rz-avatar").ClassList);
        }

        [Fact]
        public void Avatar_Renders_StyleVariantAndShadeClasses()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.AvatarStyle, BadgeStyle.Success)
                .Add(p => p.Variant, Variant.Outlined)
                .Add(p => p.Shade, Shade.Darker));

            var root = component.Find(".rz-avatar");

            Assert.Contains("rz-avatar-success", root.ClassList);
            Assert.Contains("rz-variant-outlined", root.ClassList);
            Assert.Contains("rz-shade-darker", root.ClassList);
        }

        [Fact]
        public void Avatar_Name_IsAccessibleNameOfFace()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Name, "Jane Doe"));

            var face = component.Find(".rz-avatar-face");

            Assert.Equal("img", face.GetAttribute("role"));
            Assert.Equal("Jane Doe", face.GetAttribute("aria-label"));
            Assert.False(component.Find(".rz-avatar").HasAttribute("role"));
        }

        [Fact]
        public void Avatar_WithoutName_HasNoRole()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Text, "QA"));

            Assert.False(component.Find(".rz-avatar-face").HasAttribute("role"));
            Assert.False(component.Find(".rz-avatar").HasAttribute("role"));
        }

        [Fact]
        public void Avatar_AriaLabelAttribute_NamesRootAndHidesFace()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .AddUnmatched("aria-label", "Jane Doe, online"));

            var root = component.Find(".rz-avatar");
            var face = component.Find(".rz-avatar-face");

            Assert.Equal("img", root.GetAttribute("role"));
            Assert.Equal("Jane Doe, online", root.GetAttribute("aria-label"));
            Assert.Equal("true", face.GetAttribute("aria-hidden"));
            Assert.False(face.HasAttribute("role"));
        }

        [Fact]
        public void Avatar_Renders_Badge()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.Badge, "<i>3</i>"));

            Assert.Equal("3", component.Find(".rz-avatar > .rz-avatar-badge i").TextContent);
        }

        [Fact]
        public void Avatar_WithoutClick_IsNotFocusable()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>();

            var root = component.Find(".rz-avatar");

            Assert.False(root.HasAttribute("tabindex"));
            Assert.DoesNotContain("rz-avatar-clickable", root.ClassList);
        }

        [Fact]
        public void Avatar_WithClick_IsButton_AndRaisesClick()
        {
            using var ctx = new TestContext();
            var clicks = 0;
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.Click, (MouseEventArgs args) => clicks++));

            var root = component.Find(".rz-avatar");

            Assert.Equal("button", root.GetAttribute("role"));
            Assert.Equal("0", root.GetAttribute("tabindex"));
            Assert.Contains("rz-avatar-clickable", root.ClassList);

            root.Click();

            Assert.Equal(1, clicks);
        }

        [Theory]
        [InlineData("Enter", 1)]
        [InlineData("Space", 1)]
        [InlineData("Tab", 0)]
        public void Avatar_WithClick_ActivatesWithKeyboard(string code, int expected)
        {
            using var ctx = new TestContext();
            var clicks = 0;
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Click, (MouseEventArgs args) => clicks++));

            component.Find(".rz-avatar").KeyDown(new KeyboardEventArgs { Code = code });

            Assert.Equal(expected, clicks);
        }

        [Fact]
        public void Avatar_NotVisible_DoesNotRender()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Visible, false));

            Assert.Empty(component.FindAll(".rz-avatar"));
        }

        [Fact]
        public void Avatar_ColorFromName_IsStableForSameName()
        {
            using var ctx = new TestContext();
            var first = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.ColorFromName, true));
            var second = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, " jane doe ")
                .Add(p => p.ColorFromName, true)
                .Add(p => p.AvatarStyle, BadgeStyle.Dark));

            Assert.Equal(first.Find(".rz-avatar").ClassName, second.Find(".rz-avatar").ClassName);
            Assert.DoesNotContain("rz-avatar-base", first.Find(".rz-avatar").ClassList);
            Assert.DoesNotContain("rz-avatar-dark", second.Find(".rz-avatar").ClassList);
        }

        [Fact]
        public void Avatar_ColorFromName_ProducesDifferentColors()
        {
            using var ctx = new TestContext();
            var names = new[] { "Nancy Davolio", "Andrew Fuller", "Janet Leverling", "Margaret Peacock", "Steven Buchanan", "Michael Suyama", "Robert King", "Laura Callahan", "Anne Dodsworth" };
            var classes = new System.Collections.Generic.HashSet<string>();

            foreach (var name in names)
            {
                var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                    .Add(p => p.Name, name)
                    .Add(p => p.ColorFromName, true));

                classes.Add(component.Find(".rz-avatar").ClassName);
            }

            Assert.True(classes.Count >= 5);
        }

        [Fact]
        public void Avatar_ColorFromName_WithoutName_UsesAvatarStyle()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.ColorFromName, true)
                .Add(p => p.AvatarStyle, BadgeStyle.Info));

            Assert.Contains("rz-avatar-info", component.Find(".rz-avatar").ClassList);
        }

        [Fact]
        public void Avatar_Status_RendersIndicator_AndExtendsAccessibleName()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.Status, AvatarStatus.Away));

            var status = component.Find(".rz-avatar-badge > .rz-avatar-status");

            Assert.Contains("rz-avatar-status-away", status.ClassList);
            Assert.Equal("true", status.GetAttribute("aria-hidden"));
            Assert.Equal("Jane Doe, Away", component.Find(".rz-avatar-face").GetAttribute("aria-label"));
        }

        [Fact]
        public void Avatar_Status_WithoutName_LabelsIndicator()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Status, AvatarStatus.Busy)
                .Add(p => p.BusyText, "Do not disturb"));

            var status = component.Find(".rz-avatar-status");

            Assert.Equal("img", status.GetAttribute("role"));
            Assert.Equal("Do not disturb", status.GetAttribute("aria-label"));
        }

        [Fact]
        public void Avatar_Status_None_RendersNoIndicator()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters.Add(p => p.Name, "Jane Doe"));

            Assert.Empty(component.FindAll(".rz-avatar-badge"));
        }

        [Fact]
        public void Avatar_Badge_TakesPrecedenceOverStatus()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatar>(parameters => parameters
                .Add(p => p.Name, "Jane Doe")
                .Add(p => p.Status, AvatarStatus.Online)
                .Add(p => p.Badge, "<i>3</i>"));

            Assert.Empty(component.FindAll(".rz-avatar-status"));
            Assert.Equal("Jane Doe", component.Find(".rz-avatar-face").GetAttribute("aria-label"));
        }

        [Fact]
        public void AvatarGroup_Surplus_IsButton_AndOpensListOfHiddenAvatars()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.Max, 2)
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith", "Maria Anders", "Thomas Hardy")));

            var surplus = component.Find(".rz-avatar-surplus");

            Assert.Equal("button", surplus.GetAttribute("role"));
            Assert.Empty(component.FindAll(".rz-avatar-group-list-item"));

            surplus.Click();

            var items = component.FindAll(".rz-avatar-group-list-item");

            Assert.Equal(2, items.Count);
            Assert.Equal("Maria Anders", items[0].QuerySelector(".rz-avatar-group-list-text").TextContent);
            Assert.Equal("MA", items[0].QuerySelector(".rz-avatar-text").TextContent);
            Assert.Equal("Thomas Hardy", items[1].QuerySelector(".rz-avatar-group-list-text").TextContent);
            Assert.Contains(ctx.JSInterop.Invocations, invocation => invocation.Identifier == "Radzen.openPopup");
        }

        private static RenderFragment Avatars(params string[] names) => builder =>
        {
            foreach (var name in names)
            {
                builder.OpenComponent<RadzenAvatar>(0);
                builder.AddAttribute(1, nameof(RadzenAvatar.Name), name);
                builder.SetKey(name);
                builder.CloseComponent();
            }
        };

        [Fact]
        public void AvatarGroup_Renders_AllAvatars_WithoutMax()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith", "Maria Anders")));

            Assert.Equal("group", component.Find(".rz-avatar-group").GetAttribute("role"));
            Assert.Equal(3, component.FindAll(".rz-avatar").Count);
            Assert.Empty(component.FindAll(".rz-avatar-surplus"));
        }

        [Fact]
        public void AvatarGroup_Max_HidesRest_AndRendersSurplus()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.Max, 2)
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith", "Maria Anders", "Thomas Hardy")));

            var texts = component.FindAll(".rz-avatar-group > .rz-avatar .rz-avatar-text");

            Assert.Equal(3, texts.Count);
            Assert.Equal("JD", texts[0].TextContent);
            Assert.Equal("JS", texts[1].TextContent);
            Assert.Equal("+2", texts[2].TextContent);
            Assert.Equal("Maria Anders, Thomas Hardy", component.Find(".rz-avatar-surplus").GetAttribute("title"));
        }

        [Fact]
        public void AvatarGroup_Max_EqualToCount_RendersNoSurplus()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.Max, 2)
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith")));

            Assert.Equal(2, component.FindAll(".rz-avatar").Count);
            Assert.Empty(component.FindAll(".rz-avatar-surplus"));
        }

        [Fact]
        public void AvatarGroup_UpdatesSurplus_WhenAvatarsChange()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.Max, 2)
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith", "Maria Anders", "Thomas Hardy")));

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.ChildContent, Avatars("John Smith", "Maria Anders", "Thomas Hardy")));

            var texts = component.FindAll(".rz-avatar-text");

            Assert.Equal("JS", texts[0].TextContent);
            Assert.Equal("MA", texts[1].TextContent);
            Assert.Equal("+1", texts[2].TextContent);
        }

        [Fact]
        public void AvatarGroup_SurplusTemplate_ReceivesHiddenCount()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.Max, 1)
                .Add(p => p.SurplusTemplate, count => $"<em>{count} more</em>")
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith", "Maria Anders")));

            Assert.Equal("2 more", component.Find("em").TextContent);
            Assert.Empty(component.FindAll(".rz-avatar-surplus"));
        }

        [Fact]
        public void AvatarGroup_SizeAndShape_ApplyToAvatarsAndSurplus()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenAvatarGroup>(parameters => parameters
                .Add(p => p.Max, 1)
                .Add(p => p.Size, AvatarSize.Small)
                .Add(p => p.Shape, AvatarShape.Rounded)
                .Add(p => p.ChildContent, Avatars("Jane Doe", "John Smith")));

            var avatars = component.FindAll(".rz-avatar");

            Assert.Equal(2, avatars.Count);
            Assert.All(avatars, avatar =>
            {
                Assert.Contains("rz-avatar-sm", avatar.ClassList);
                Assert.Contains("rz-avatar-rounded", avatar.ClassList);
            });
        }
    }
}
