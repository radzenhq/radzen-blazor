using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DropDownSelectAllEfCoreTests
    {
        public class Fruit
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        class TestDbContext : DbContext
        {
            public TestDbContext(DbContextOptions<TestDbContext> options) : base(options)
            {
            }

            public DbSet<Fruit> Fruits { get; set; }
        }

        static TestDbContext CreateContext()
        {
            var connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
            connection.Open();

            var options = new DbContextOptionsBuilder<TestDbContext>()
                .UseSqlite(connection)
                .Options;

            var context = new TestDbContext(options);
            context.Database.EnsureCreated();
            context.Fruits.AddRange(
                new Fruit { Id = 1, Name = "Apple" },
                new Fruit { Id = 2, Name = "Banana" },
                new Fruit { Id = 3, Name = "Blueberry" });
            context.SaveChanges();
            context.ChangeTracker.Clear();

            return context;
        }

        static IRenderedComponent<RadzenDropDown<IEnumerable<int>>> DropDown(TestContext ctx, TestDbContext context, IEnumerable<int> value, System.Action<IEnumerable<int>> valueChanged)
        {
            return ctx.RenderComponent<RadzenDropDown<IEnumerable<int>>>(parameters => parameters
                .Add(p => p.Data, context.Fruits.OrderBy(f => f.Id))
                .Add(p => p.TextProperty, nameof(Fruit.Name))
                .Add(p => p.ValueProperty, nameof(Fruit.Id))
                .Add(p => p.Multiple, true)
                .Add(p => p.AllowFiltering, true)
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, (IEnumerable<int> values) => valueChanged(values)));
        }

        static void ClickSelectAll(IRenderedComponent<RadzenDropDown<IEnumerable<int>>> component, System.Func<IEnumerable<int>> value)
        {
            component.Find(".rz-multiselect-header [role=checkbox]").Click();
            component.SetParametersAndRender(parameters => parameters.Add(p => p.Value, value()));
        }

        static string SelectAllChecked(IRenderedComponent<RadzenDropDown<IEnumerable<int>>> component)
        {
            return component.Find(".rz-multiselect-header [role=checkbox]").GetAttribute("aria-checked");
        }

        [Fact]
        public void DropDown_Multiple_EfCore_SelectAll_Unfiltered_SelectsAllAndClears()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            using var context = CreateContext();

            IEnumerable<int> value = new List<int> { 3 };
            var component = DropDown(ctx, context, value, values => value = values.ToList());

            ClickSelectAll(component, () => value);
            Assert.Equal(new[] { 1, 2, 3 }, value);
            Assert.Equal("true", SelectAllChecked(component));

            ClickSelectAll(component, () => value);
            Assert.Empty(value);
            Assert.Equal("false", SelectAllChecked(component));
        }

        [Fact]
        public void DropDown_Multiple_EfCore_SelectAll_Filtered_NothingHiddenSelected_SelectsFilteredItemsAndClears()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            using var context = CreateContext();

            IEnumerable<int> value = new List<int>();
            var component = DropDown(ctx, context, value, values => value = values.ToList());

            component.SetParametersAndRender(parameters => parameters.Add(p => p.SearchText, "B"));
            Assert.Equal(2, component.FindAll("li.rz-multiselect-item").Count);

            ClickSelectAll(component, () => value);
            Assert.Equal(new[] { 2, 3 }, value);
            Assert.Equal("true", SelectAllChecked(component));

            ClickSelectAll(component, () => value);
            Assert.Empty(value);
            Assert.Equal("false", SelectAllChecked(component));
        }

        [Fact]
        public void DropDown_Multiple_EfCore_SelectAll_Filtered_KeepsSelectedItemsHiddenByFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            using var context = CreateContext();

            IEnumerable<int> value = new List<int> { 1 };
            var component = DropDown(ctx, context, value, values => value = values.ToList());

            component.SetParametersAndRender(parameters => parameters.Add(p => p.SearchText, "B"));

            ClickSelectAll(component, () => value);
            Assert.Equal(new[] { 1, 2, 3 }, value);
            Assert.Equal("true", SelectAllChecked(component));

            ClickSelectAll(component, () => value);
            Assert.Equal(new[] { 1 }, value);
            Assert.Equal("false", SelectAllChecked(component));
        }
    }
}
