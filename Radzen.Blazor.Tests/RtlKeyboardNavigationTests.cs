using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System.Collections.Generic;
using Xunit;

namespace Radzen.Blazor.Tests
{
    // In right-to-left layouts the items are mirrored, so ArrowLeft moves to the next item
    // and ArrowRight to the previous one (same as RadzenToolbar).
    public class RtlKeyboardNavigationTests
    {
        static TestContext CreateContext(bool rtl)
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            ctx.JSInterop.Setup<bool>("Radzen.isRTL", _ => true).SetResult(rtl);
            return ctx;
        }

        [Theory]
        [InlineData(false, "ArrowRight", 4)]
        [InlineData(false, "ArrowLeft", 2)]
        [InlineData(true, "ArrowRight", 2)]
        [InlineData(true, "ArrowLeft", 4)]
        public void Rating_HorizontalArrows_FollowDirection(bool rtl, string key, int expected)
        {
            using var ctx = CreateContext(rtl);
            var component = ctx.RenderComponent<RadzenRating>(parameters => parameters.Add(p => p.Value, 3));

            component.Find("[role=radio][aria-posinset='3']").KeyDown(new KeyboardEventArgs { Code = key });

            Assert.Equal(expected, component.Instance.Value);
        }

        [Fact]
        public void Rating_VerticalArrows_AreNotSwapped_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenRating>(parameters => parameters.Add(p => p.Value, 3));

            component.Find("[role=radio][aria-posinset='3']").KeyDown(new KeyboardEventArgs { Code = "ArrowUp" });

            Assert.Equal(4, component.Instance.Value);
        }

        [Fact]
        public void SelectBar_ArrowLeft_SelectsNextItem_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
                parameters.Add(p => p.Value, 1);
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenSelectBarItem>(0);
                    builder.AddAttribute(1, "Text", "First");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();

                    builder.OpenComponent<RadzenSelectBarItem>(3);
                    builder.AddAttribute(4, "Text", "Second");
                    builder.AddAttribute(5, "Value", 2);
                    builder.CloseComponent();

                    builder.OpenComponent<RadzenSelectBarItem>(6);
                    builder.AddAttribute(7, "Text", "Third");
                    builder.AddAttribute(8, "Value", 3);
                    builder.CloseComponent();
                });
            });

            component.Find("div[role=\"radiogroup\"]").KeyDown(new KeyboardEventArgs { Code = "ArrowLeft" });

            Assert.Equal(2, component.Instance.Value);
        }

        [Fact]
        public void RadioButtonList_ArrowLeft_ChecksNextItem_InRtl()
        {
            using var ctx = CreateContext(true);
            var value = 1;
            var component = ctx.RenderComponent<RadzenRadioButtonList<int>>(parameters =>
            {
                parameters.Add(p => p.Value, value);
                parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<int>(this, v => value = v));
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenRadioButtonListItem<int>>(0);
                    builder.AddAttribute(1, "Text", "Option A");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();

                    builder.OpenComponent<RadzenRadioButtonListItem<int>>(3);
                    builder.AddAttribute(4, "Text", "Option B");
                    builder.AddAttribute(5, "Value", 2);
                    builder.CloseComponent();

                    builder.OpenComponent<RadzenRadioButtonListItem<int>>(6);
                    builder.AddAttribute(7, "Text", "Option C");
                    builder.AddAttribute(8, "Value", 3);
                    builder.CloseComponent();
                });
            });

            component.Find("[role=radiogroup]").Focus();
            component.Find("[role=radiogroup]").KeyDown(new KeyboardEventArgs { Code = "ArrowLeft" });

            Assert.Equal(2, value);
        }

        [Fact]
        public void CheckBoxList_ArrowLeft_MovesToNextItem_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenCheckBoxList<string>>(parameters =>
            {
                parameters.Add(p => p.Orientation, Orientation.Horizontal);
                parameters.Add(p => p.Data, new List<string> { "Option 1", "Option 2", "Option 3" });
            });

            component.Find("div.rz-checkbox-list").Focus();
            component.Find("div.rz-checkbox-list").KeyDown(new KeyboardEventArgs { Code = "ArrowLeft" });

            var boxes = component.FindAll(".rz-chkbox-box");
            Assert.DoesNotContain("rz-state-focused", boxes[0].ClassList);
            Assert.Contains("rz-state-focused", boxes[1].ClassList);
        }

        [Fact]
        public void ChipList_ArrowLeft_MovesToNextItem_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenChipList<string>>(parameters =>
            {
                parameters.Add(p => p.Orientation, Orientation.Horizontal);
                parameters.Add(p => p.Data, new List<string> { "Option 1", "Option 2", "Option 3" });
            });

            component.Find("[role=listbox]").Focus();
            component.Find("[role=listbox]").KeyDown(new KeyboardEventArgs { Code = "ArrowLeft" });

            var secondId = component.FindAll("[role=option]")[1].GetAttribute("id");
            Assert.Equal(secondId, component.Find("[role=listbox]").GetAttribute("aria-activedescendant"));
        }

        [Fact]
        public void Tabs_ArrowLeft_MovesToNextTab_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenTabs>(parameters => parameters
                .Add(p => p.TabPosition, TabPosition.Top)
                .Add(p => p.SelectedIndex, 0)
                .Add(p => p.Tabs, builder =>
                {
                    builder.OpenComponent<RadzenTabsItem>(0);
                    builder.AddAttribute(1, "Text", "One");
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenTabsItem>(2);
                    builder.AddAttribute(3, "Text", "Two");
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenTabsItem>(4);
                    builder.AddAttribute(5, "Text", "Three");
                    builder.CloseComponent();
                })
            );

            component.Find("ul.rz-tabview-nav").KeyDown(new KeyboardEventArgs { Key = "ArrowLeft", Code = "ArrowLeft" });

            var active = component.Find("ul.rz-tabview-nav").GetAttribute("aria-activedescendant");
            Assert.Equal("Two", component.Find($"[id='{active}']").TextContent);
        }

        [Fact]
        public void Steps_ArrowLeft_FocusesNextStep_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenSteps>(parameters =>
            {
                parameters.Add(p => p.SelectedIndex, 0);
                parameters.Add<RenderFragment>(p => p.Steps, builder =>
                {
                    builder.OpenComponent<RadzenStepsItem>(0);
                    builder.AddAttribute(1, "Text", "Step 1");
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenStepsItem>(2);
                    builder.AddAttribute(3, "Text", "Step 2");
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenStepsItem>(4);
                    builder.AddAttribute(5, "Text", "Step 3");
                    builder.CloseComponent();
                });
            });

            component.FindAll("[role=tab]")[0].KeyDown(new KeyboardEventArgs { Code = "ArrowLeft" });

            Assert.Equal("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));
        }

        [Fact]
        public void Pager_ArrowLeft_FocusesNextPage_InRtl()
        {
            using var ctx = CreateContext(true);
            var component = ctx.RenderComponent<RadzenPager>(parameters =>
            {
                parameters.Add<int>(p => p.PageSize, 10);
                parameters.Add<int>(p => p.Count, 100);
            });

            component.Find(".rz-pager").KeyDown(new KeyboardEventArgs { Code = "ArrowLeft" });

            Assert.Contains("rz-state-focused", component.FindAll(".rz-pager-page")[1].ClassList);
        }
    }
}
