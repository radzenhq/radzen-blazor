using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DataGridFilterMenuPagingTests
    {
        public class Fruit
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public decimal? Weight { get; set; }
        }

        public class Host : ComponentBase
        {
            static readonly List<Fruit> Store = Enumerable.Range(1, 60)
                .Select(i => new Fruit { Id = i, Name = $"Apple {i}", Weight = i % 2 == 0 ? i * 0.25m : null })
                .ToList();

            public RadzenDataGrid<Fruit> Grid = default!;
            public List<LoadDataArgs> Loads = new();
            public List<int?> SavedPages = new();
            public List<int> PagesSeenByFilterEvents = new();
            IEnumerable<Fruit>? rows;
            int count;

            async Task Load(LoadDataArgs args)
            {
                Loads.Add(args);
                await Task.Yield();
                var query = Store.AsQueryable();
                if (!string.IsNullOrEmpty(args.Filter))
                {
                    query = query.Where(args.Filter);
                }
                count = query.Count();
                rows = query.Skip(args.Skip ?? 0).Take(args.Top ?? 25).ToList();
            }

            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                builder.OpenComponent<RadzenDataGrid<Fruit>>(0);
                builder.AddAttribute(1, "Data", rows);
                builder.AddAttribute(2, "Count", count);
                builder.AddAttribute(3, "AllowFiltering", true);
                builder.AddAttribute(4, "AllowPaging", true);
                builder.AddAttribute(5, "PageSize", 25);
                builder.AddAttribute(6, "FilterMode", FilterMode.SimpleWithMenu);
                builder.AddAttribute(7, "LoadData", EventCallback.Factory.Create<LoadDataArgs>(this, Load));
                builder.AddAttribute(8, "Columns", (RenderFragment)(columns =>
                {
                    columns.OpenComponent<RadzenDataGridColumn<Fruit>>(0);
                    columns.AddAttribute(1, "Property", nameof(Fruit.Name));
                    columns.CloseComponent();
                    columns.OpenComponent<RadzenDataGridColumn<Fruit>>(2);
                    columns.AddAttribute(3, "Property", nameof(Fruit.Weight));
                    columns.CloseComponent();
                }));
                builder.AddAttribute(10, "SettingsChanged", EventCallback.Factory.Create<DataGridSettings>(this, settings => SavedPages.Add(settings.CurrentPage)));
                builder.AddAttribute(11, "Filter", EventCallback.Factory.Create<DataGridColumnFilterEventArgs<Fruit>>(this, _ => PagesSeenByFilterEvents.Add(Grid.CurrentPage)));
                builder.AddAttribute(12, "FilterCleared", EventCallback.Factory.Create<DataGridColumnFilterEventArgs<Fruit>>(this, _ => PagesSeenByFilterEvents.Add(Grid.CurrentPage)));
                builder.AddComponentReferenceCapture(9, r => Grid = (RadzenDataGrid<Fruit>)r);
                builder.CloseComponent();
            }
        }

        static async Task<IRenderedComponent<Host>> RenderOnThirdPage(TestContext ctx)
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            var cut = ctx.RenderComponent<Host>();
            await cut.InvokeAsync(() => cut.Instance.Grid.GoToPage(2));
            cut.WaitForAssertion(() => Assert.Equal(50, cut.Instance.Loads.Last().Skip));
            cut.Instance.Loads.Clear();
            cut.Instance.SavedPages.Clear();
            cut.Instance.PagesSeenByFilterEvents.Clear();
            return cut;
        }

        static AngleSharp.Dom.IElement WeightMenuItem(IRenderedComponent<Host> cut, string text) =>
            cut.FindAll(".rz-filter-menu-item")
                .Where(item => item.TextContent.Contains(text))
                .Last();

        [Fact]
        public async Task FilterMenu_OperatorChangeOnLaterPage_LoadsFirstPageOnce()
        {
            using var ctx = new TestContext();
            var cut = await RenderOnThirdPage(ctx);

            await cut.InvokeAsync(() => WeightMenuItem(cut, "Is null").Click());

            cut.WaitForAssertion(() => Assert.NotEmpty(cut.Instance.Loads));
            var load = Assert.Single(cut.Instance.Loads);
            Assert.Equal(0, load.Skip);
            Assert.Equal(0, cut.Instance.Grid.CurrentPage);
            Assert.Equal(0, cut.Instance.SavedPages.First());
            Assert.Equal(0, Assert.Single(cut.Instance.PagesSeenByFilterEvents));
        }

        [Fact]
        public async Task FilterMenu_OperatorChangeWithoutFilterValue_KeepsPage()
        {
            using var ctx = new TestContext();
            var cut = await RenderOnThirdPage(ctx);

            await cut.InvokeAsync(() => WeightMenuItem(cut, "Less than").Click());

            cut.WaitForAssertion(() => Assert.NotEmpty(cut.Instance.Loads));
            Assert.All(cut.Instance.Loads, load => Assert.Equal(50, load.Skip));
            Assert.Equal(2, cut.Instance.Grid.CurrentPage);
        }

        [Fact]
        public async Task FilterMenu_ClearWithoutActiveFilter_KeepsPage()
        {
            using var ctx = new TestContext();
            var cut = await RenderOnThirdPage(ctx);

            await cut.InvokeAsync(() => cut.FindAll(".rz-filter-menu-item").Last(item => item.TextContent.Contains("Clear")).Click());

            cut.WaitForAssertion(() => Assert.NotEmpty(cut.Instance.Loads));
            Assert.All(cut.Instance.Loads, load => Assert.Equal(50, load.Skip));
            Assert.Equal(2, cut.Instance.Grid.CurrentPage);
        }

        [Fact]
        public async Task FilterMenu_ClearOnLaterPage_LoadsFirstPage()
        {
            using var ctx = new TestContext();
            var cut = await RenderOnThirdPage(ctx);
            var weight = cut.Instance.Grid.ColumnsCollection.Single(c => c.Property == nameof(Fruit.Weight));
            weight.SetFilterOperator(FilterOperator.IsNotNull);

            await cut.InvokeAsync(() => cut.FindAll(".rz-filter-menu-item").Last(item => item.TextContent.Contains("Clear")).Click());

            cut.WaitForAssertion(() => Assert.NotEmpty(cut.Instance.Loads));
            var load = Assert.Single(cut.Instance.Loads);
            Assert.Equal(0, load.Skip);
            Assert.Equal(0, cut.Instance.Grid.CurrentPage);
            Assert.Equal(0, cut.Instance.SavedPages.First());
            Assert.Equal(0, Assert.Single(cut.Instance.PagesSeenByFilterEvents));
        }
    }
}
