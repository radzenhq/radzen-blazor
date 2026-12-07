using Bunit;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DataGridGoToPageCountTests
    {
        public class Item
        {
            public int Id { get; set; }
        }

        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            return ctx;
        }

        static IRenderedComponent<RadzenDataGrid<Item>> RenderGrid(TestContext ctx, int count, List<int?> skips)
        {
            return ctx.RenderComponent<RadzenDataGrid<Item>>(parameters => parameters
                .Add(p => p.Data, Enumerable.Range(0, 10).Select(i => new Item { Id = i }).ToList())
                .Add(p => p.Count, count)
                .Add(p => p.AllowPaging, true)
                .Add(p => p.PageSize, 10)
                .Add(p => p.LoadData, args => skips.Add(args.Skip))
                .Add(p => p.Columns, builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Item>>(0);
                    builder.AddAttribute(1, "Property", nameof(Item.Id));
                    builder.CloseComponent();
                }));
        }

        [Theory]
        [InlineData(15)]
        [InlineData(50)]
        public async Task GoToPage_LoadsRequestedPage_WhenOldCountEndsBeforeIt(int previousCount)
        {
            using var ctx = CreateContext();
            var skips = new List<int?>();
            var grid = RenderGrid(ctx, previousCount, skips);

            // LoadData returns the Count of a new filter only after the page is requested.
            await grid.InvokeAsync(() => grid.Instance.GoToPage(5));

            Assert.Equal(50, skips.Last());
            Assert.Equal(5, grid.Instance.CurrentPage);

            grid.SetParametersAndRender(parameters => parameters.Add(p => p.Count, 100));

            Assert.Equal("6", grid.Find(".rz-pager-page.rz-state-active").TextContent.Trim());
        }

        [Fact]
        public async Task Pager_StepsBackAPage_WhenCountShrinksToCurrentSkip()
        {
            using var ctx = CreateContext();
            var skips = new List<int?>();
            var grid = RenderGrid(ctx, 41, skips);
            await grid.InvokeAsync(() => grid.Instance.GoToPage(4));

            // The only row of the last page was deleted.
            grid.SetParametersAndRender(parameters => parameters.Add(p => p.Count, 40));

            Assert.Contains("rz-state-active", grid.FindAll(".rz-pager-page").Last().ClassName);
            Assert.Equal("4", grid.FindAll(".rz-pager-page").Last().TextContent.Trim());
        }
    }
}
