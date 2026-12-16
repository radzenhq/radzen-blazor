using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System.Collections.Generic;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DataGridKeyboardExpandTests
    {
        class Item
        {
            public int Id { get; set; }
        }

        static readonly KeyboardEventArgs ArrowDown = new() { Key = "ArrowDown", Code = "ArrowDown" };
        static readonly KeyboardEventArgs ArrowRight = new() { Key = "ArrowRight", Code = "ArrowRight" };

        static IRenderedComponent<RadzenDataGrid<Item>> Render(TestContext ctx, List<Item> expanded, int focusedRow)
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            ctx.JSInterop.Setup<int[]>("Radzen.focusTableRow", _ => true).SetResult(new[] { focusedRow, 0 });

            return ctx.RenderComponent<RadzenDataGrid<Item>>(pb =>
            {
                pb.Add(p => p.Data, new List<Item> { new() { Id = 1 }, new() { Id = 2 } });
                pb.Add(p => p.Columns, b =>
                {
                    b.OpenComponent<RadzenDataGridColumn<Item>>(0);
                    b.AddAttribute(1, nameof(RadzenDataGridColumn<Item>.Property), "Id");
                    b.CloseComponent();
                });
                pb.Add(p => p.Template, (RenderFragment<Item>)(item => b => b.AddContent(0, $"detail {item.Id}")));
                pb.Add(p => p.RowRender, args => args.Expandable = args.Data.Id == 2);
                pb.Add(p => p.RowExpand, item => expanded.Add(item));
            });
        }

        [Fact]
        public void ArrowRight_DoesNotExpand_RowThatRowRenderMadeNotExpandable()
        {
            using var ctx = new TestContext();
            var expanded = new List<Item>();
            var cut = Render(ctx, expanded, 1);
            var grid = cut.Find(".rz-data-grid-data");

            grid.KeyDown(ArrowDown);
            grid.KeyDown(ArrowRight);

            Assert.Empty(expanded);
            Assert.DoesNotContain("detail 1", cut.Markup);
        }

        [Fact]
        public void ArrowRight_ExpandsExpandableRow()
        {
            using var ctx = new TestContext();
            var expanded = new List<Item>();
            var cut = Render(ctx, expanded, 2);
            var grid = cut.Find(".rz-data-grid-data");

            grid.KeyDown(ArrowDown);
            grid.KeyDown(ArrowRight);

            var item = Assert.Single(expanded);
            Assert.Equal(2, item.Id);
            Assert.Contains("detail 2", cut.Markup);
        }
    }
}
