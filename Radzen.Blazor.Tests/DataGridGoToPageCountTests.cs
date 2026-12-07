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

            grid.SetParametersAndRender(parameters => parameters.Add(p => p.Count, 40));

            Assert.Contains("rz-state-active", grid.FindAll(".rz-pager-page").Last().ClassName);
            Assert.Equal("4", grid.FindAll(".rz-pager-page").Last().TextContent.Trim());
        }

        static IRenderedComponent<RadzenDataGrid<Item>> RenderInMemoryGrid(TestContext ctx, List<Item> data, PagerPosition pagerPosition = PagerPosition.Bottom)
        {
            return ctx.RenderComponent<RadzenDataGrid<Item>>(parameters => parameters
                .Add(p => p.Data, data)
                .Add(p => p.AllowPaging, true)
                .Add(p => p.PageSize, 10)
                .Add(p => p.PagerPosition, pagerPosition)
                .Add(p => p.Columns, builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Item>>(0);
                    builder.AddAttribute(1, "Property", nameof(Item.Id));
                    builder.CloseComponent();
                }));
        }

        [Theory]
        [InlineData(50, 5, PagerPosition.Bottom)]
        [InlineData(50, 7, PagerPosition.Bottom)]
        [InlineData(45, 5, PagerPosition.Bottom)]
        [InlineData(50, 5, PagerPosition.TopAndBottom)]
        public async Task GoToPage_ShowsLastPage_WhenInMemoryDataEndsBeforeIt(int total, int page, PagerPosition pagerPosition)
        {
            using var ctx = CreateContext();
            var grid = RenderInMemoryGrid(ctx, Enumerable.Range(0, total).Select(i => new Item { Id = i }).ToList(), pagerPosition);

            await grid.InvokeAsync(() => grid.Instance.GoToPage(page));
            grid.Render();

            Assert.Equal(4, grid.Instance.CurrentPage);
            Assert.All(grid.FindAll(".rz-pager-page.rz-state-active"), button => Assert.Equal("5", button.TextContent.Trim()));
            Assert.NotEmpty(grid.FindAll(".rz-pager-page.rz-state-active"));
            Assert.Equal("40", grid.Find(".rz-data-row td").TextContent.Trim());
            Assert.Equal(total - 40, grid.FindAll(".rz-data-row").Count);
        }

        [Fact]
        public async Task GoToPage_ShowsNewPage_WhenInMemoryDataGrewToIt()
        {
            using var ctx = CreateContext();
            var data = Enumerable.Range(0, 50).Select(i => new Item { Id = i }).ToList();
            var grid = RenderInMemoryGrid(ctx, data);

            data.Add(new Item { Id = 50 });
            await grid.InvokeAsync(() => grid.Instance.GoToPage(5));
            grid.Render();

            Assert.Equal(5, grid.Instance.CurrentPage);
            Assert.Equal("6", grid.Find(".rz-pager-page.rz-state-active").TextContent.Trim());
            Assert.Equal("50", grid.Find(".rz-data-row td").TextContent.Trim());
        }

        [Fact]
        public async Task DataList_GoToPage_ShowsLastPage_WhenInMemoryDataEndsBeforeIt()
        {
            using var ctx = CreateContext();
            var list = ctx.RenderComponent<RadzenDataList<Item>>(parameters => parameters
                .Add(p => p.Data, Enumerable.Range(0, 50).Select(i => new Item { Id = i }).ToList())
                .Add(p => p.AllowPaging, true)
                .Add(p => p.PageSize, 10)
                .Add<Item>(p => p.Template, item => item.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));

            await list.InvokeAsync(() => list.Instance.GoToPage(5));
            list.Render();

            Assert.Equal("5", list.Find(".rz-pager-page.rz-state-active").TextContent.Trim());
            Assert.Equal(10, list.FindAll(".rz-datalist-data > li").Count);
        }
    }
}
