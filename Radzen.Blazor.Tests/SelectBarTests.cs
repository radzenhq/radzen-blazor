using Bunit;
using System.Linq;
using Xunit;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Radzen.Blazor.Tests
{
    public class SelectBarTests
    {
        [Fact]
        public void SelectBar_Renders_WithClassName()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>();

            Assert.Contains(@"rz-selectbar", component.Markup);
        }

        [Fact]
        public void SelectBar_Renders_Orientation()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenSelectBarItem>(0);
                    builder.AddAttribute(1, "Text", "Option 1");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();
                });
            });

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Orientation, Orientation.Horizontal));
            Assert.Contains("rz-selectbar-horizontal", component.Markup);

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Orientation, Orientation.Vertical));
            Assert.Contains("rz-selectbar-vertical", component.Markup);
        }

        [Fact]
        public void SelectBar_Renders_Multiple()
        {
            using var ctx = new TestContext();
            // When Multiple is true, TValue should be IEnumerable<T>
            var component = ctx.RenderComponent<RadzenSelectBar<System.Collections.Generic.IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenSelectBarItem>(0);
                    builder.AddAttribute(1, "Text", "Option 1");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();
                });
            });

            Assert.NotNull(component.Instance);
            Assert.True(component.Instance.Multiple);
        }

        class SelfRenderingSelectBar<TValue> : RadzenSelectBar<TValue>
        {
            public Task Rerender() => InvokeAsync(StateHasChanged);
        }

        [Fact]
        public async Task SelectBar_SameCountValueMutation_ReflectedOnInternalRender()
        {
            using var ctx = new TestContext();
            var value = new List<int> { 1, 2 };

            var component = ctx.RenderComponent<SelfRenderingSelectBar<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Value, value);
                parameters.Add(p => p.Items, builder =>
                {
                    for (var i = 1; i <= 3; i++)
                    {
                        builder.OpenComponent<RadzenSelectBarItem>(i * 3);
                        builder.AddAttribute(i * 3 + 1, "Text", $"Option {i}");
                        builder.AddAttribute(i * 3 + 2, "Value", i);
                        builder.CloseComponent();
                    }
                });
            });

            string Pressed(int i) => component.FindAll("button")[i].GetAttribute("aria-pressed");

            Assert.Equal("true", Pressed(0));
            Assert.Equal("false", Pressed(2));

            value[0] = 3;
            await component.Instance.Rerender();

            Assert.Equal("false", Pressed(0));
            Assert.Equal("true", Pressed(1));
            Assert.Equal("true", Pressed(2));
        }

        [Fact]
        public void SelectBar_Renders_Size()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenSelectBarItem>(0);
                    builder.AddAttribute(1, "Text", "Option 1");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();
                });
            });

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Size, ButtonSize.Small));
            Assert.Contains("rz-button-sm", component.Markup);

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Size, ButtonSize.Large));
            Assert.Contains("rz-button-lg", component.Markup);
        }

        [Fact]
        public void SelectBar_Renders_Disabled()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
                parameters.Add(p => p.Disabled, true);
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenSelectBarItem>(0);
                    builder.AddAttribute(1, "Text", "Option 1");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();
                });
            });

            Assert.Contains("rz-state-disabled", component.Markup);
        }

        [Fact]
        public void SelectBar_NotVisible_DoesNotRender()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
                parameters.Add(p => p.Visible, false);
            });

            Assert.DoesNotContain("rz-selectbar", component.Markup);
        }

        [Fact]
        public void SelectBar_Renders_MultipleItems()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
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
                });
            });

            Assert.Contains("First", component.Markup);
            Assert.Contains("Second", component.Markup);
        }

        [Fact]
        public void SelectBar_SingleSelect_Renders_RadiogroupRole()
        {
            using var ctx = new TestContext();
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
                });
            });

            Assert.Contains("role=\"radiogroup\"", component.Markup);
            Assert.Contains("role=\"radio\"", component.Markup);
            Assert.Contains("aria-checked=\"true\"", component.Markup);
            Assert.Contains("aria-checked=\"false\"", component.Markup);
            Assert.DoesNotContain("aria-pressed", component.Markup);
            Assert.DoesNotContain("role=\"toolbar\"", component.Markup);
        }

        [Fact]
        public void SelectBar_Multiple_Renders_ToolbarRole_WithAriaPressed()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<System.Collections.Generic.IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Value, new System.Collections.Generic.List<int> { 1 });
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
                });
            });

            Assert.Contains("role=\"toolbar\"", component.Markup);
            Assert.Contains("aria-pressed=\"true\"", component.Markup);
            Assert.Contains("aria-pressed=\"false\"", component.Markup);
            Assert.DoesNotContain("aria-checked", component.Markup);
            Assert.DoesNotContain("role=\"radio\"", component.Markup);
            Assert.DoesNotContain("role=\"radiogroup\"", component.Markup);
        }

        [Fact]
        public void SelectBar_SingleSelect_ArrowKeys_SelectFocusedItem_AndWrap()
        {
            using var ctx = new TestContext();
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
                });
            });

            var radiogroup = component.Find("div[role=\"radiogroup\"]");

            radiogroup.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" });

            Assert.Equal(2, component.Instance.Value);

            radiogroup = component.Find("div[role=\"radiogroup\"]");
            radiogroup.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" });

            Assert.Equal(1, component.Instance.Value);
        }

        [Fact]
        public void SelectBar_Multiple_ArrowKeys_DoNotToggleSelection()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<System.Collections.Generic.IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Value, new System.Collections.Generic.List<int> { 1 });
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
                });
            });

            var toolbar = component.Find("div[role=\"toolbar\"]");

            toolbar.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" });

            Assert.Equal(new[] { 1 }, System.Linq.Enumerable.ToArray(component.Instance.Value));
        }

        [Fact]
        public void SelectBar_Renders_AriaLabelledBy()
        {
            using var ctx = new TestContext();
            var component = ctx.RenderComponent<RadzenSelectBar<int>>(parameters =>
            {
                parameters.Add(p => p.AriaLabelledBy, "label-id");
                parameters.Add(p => p.Items, builder =>
                {
                    builder.OpenComponent<RadzenSelectBarItem>(0);
                    builder.AddAttribute(1, "Text", "Option 1");
                    builder.AddAttribute(2, "Value", 1);
                    builder.CloseComponent();
                });
            });

            Assert.Contains("aria-labelledby=\"label-id\"", component.Markup);
        }

        [Fact]
        public void SelectBar_DataItems_HaveIds_ForActiveDescendant()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenSelectBar<string>>(parameters =>
            {
                parameters.Add(p => p.Data, new List<string> { "Option 1", "Option 2", "Option 3" });
            });

            component.Find("div[role=\"radiogroup\"]").Focus();
            component.Find("div[role=\"radiogroup\"]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Code = "ArrowRight" });

            var ids = component.FindAll("div[role=\"radiogroup\"] button").Select(b => b.GetAttribute("id")).ToList();

            Assert.All(ids, id => Assert.False(string.IsNullOrEmpty(id)));
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.Equal(ids[1], component.Find("div[role=\"radiogroup\"]").GetAttribute("aria-activedescendant"));
        }
    }
}
