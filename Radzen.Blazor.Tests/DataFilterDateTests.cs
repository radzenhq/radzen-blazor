using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DataFilterDateTests
    {
        public class Item
        {
            public DateTime DateTime { get; set; }
            public DateOnly DateOnly { get; set; }
            public DateOnly? NullableDateOnly { get; set; }
            public DateTimeOffset DateTimeOffset { get; set; }
        }

        [Theory]
        [InlineData(nameof(Item.DateTime))]
        [InlineData(nameof(Item.DateOnly))]
        [InlineData(nameof(Item.NullableDateOnly))]
        [InlineData(nameof(Item.DateTimeOffset))]
        public async Task DataFilter_FiltersByPickedDate(string property)
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDataFilter<Item>>(parameters => parameters.Add<RenderFragment>(p => p.Properties, builder =>
            {
                builder.OpenComponent<RadzenDataFilterProperty<Item>>(0);
                builder.AddAttribute(1, "Property", property);
                builder.CloseComponent();
            }));

            await component.InvokeAsync(() => component.Instance.AddFilter(new CompositeFilterDescriptor { Property = property, FilterOperator = FilterOperator.Equals }));
            component.Render();

            var picked = new DateTime(2024, 3, 1);
            var picker = component.FindComponent<RadzenDatePicker<object>>();
            await component.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(picked));

            var items = new[] { picked, picked.AddDays(1) }.Select(date => new Item
            {
                DateTime = date,
                DateOnly = DateOnly.FromDateTime(date),
                NullableDateOnly = DateOnly.FromDateTime(date),
                DateTimeOffset = new DateTimeOffset(date)
            }).AsQueryable();

            Assert.Equal(picked, Assert.Single(items.Where(component.Instance).ToList()).DateTime);
        }

        static IRenderedComponent<RadzenDataFilter<Item>> RenderFilter(TestContext ctx, string property)
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            return ctx.RenderComponent<RadzenDataFilter<Item>>(parameters => parameters.Add<RenderFragment>(p => p.Properties, builder =>
            {
                builder.OpenComponent<RadzenDataFilterProperty<Item>>(0);
                builder.AddAttribute(1, "Property", property);
                builder.CloseComponent();
            }));
        }

        [Theory]
        [InlineData(nameof(Item.DateTime))]
        [InlineData(nameof(Item.DateOnly))]
        [InlineData(nameof(Item.NullableDateOnly))]
        [InlineData(nameof(Item.DateTimeOffset))]
        public async Task DataFilter_FiltersByDateTimeSetInCode(string property)
        {
            using var ctx = new TestContext();
            var component = RenderFilter(ctx, property);

            var date = new DateTime(2024, 3, 1);
            await component.InvokeAsync(() => component.Instance.AddFilter(new CompositeFilterDescriptor { Property = property, FilterOperator = FilterOperator.Equals, FilterValue = date }));
            component.Render();

            var items = new[] { date, date.AddDays(1) }.Select(d => new Item
            {
                DateTime = d,
                DateOnly = DateOnly.FromDateTime(d),
                NullableDateOnly = DateOnly.FromDateTime(d),
                DateTimeOffset = new DateTimeOffset(d)
            }).AsQueryable();

            Assert.Equal(date, Assert.Single(items.Where(component.Instance).ToList()).DateTime);
        }

        [Theory]
        [InlineData(nameof(Item.DateOnly), "DateOnly eq 2024-03-01")]
        [InlineData(nameof(Item.NullableDateOnly), "NullableDateOnly eq 2024-03-01")]
        public async Task DataFilter_ODataFilterString_FormatsDateOnly(string property, string expected)
        {
            using var ctx = new TestContext();
            var component = RenderFilter(ctx, property);

            await component.InvokeAsync(() => component.Instance.AddFilter(new CompositeFilterDescriptor { Property = property, FilterOperator = FilterOperator.Equals, FilterValue = new DateOnly(2024, 3, 1) }));
            component.Render();

            Assert.Equal(expected, component.Instance.ToODataFilterString());
        }

        [Fact]
        public async Task DataFilter_ODataFilterString_FormatsDateTimeOffsetAsUtc()
        {
            using var ctx = new TestContext();
            var component = RenderFilter(ctx, nameof(Item.DateTimeOffset));

            var value = new DateTimeOffset(2024, 3, 1, 10, 30, 0, TimeSpan.FromHours(2));
            await component.InvokeAsync(() => component.Instance.AddFilter(new CompositeFilterDescriptor { Property = nameof(Item.DateTimeOffset), FilterOperator = FilterOperator.Equals, FilterValue = value }));
            component.Render();

            Assert.Equal("DateTimeOffset eq 2024-03-01T08:30:00.000Z", component.Instance.ToODataFilterString());
        }

        [Theory]
        [InlineData(nameof(Item.DateTime), true)]
        [InlineData(nameof(Item.DateTimeOffset), true)]
        [InlineData(nameof(Item.DateOnly), false)]
        [InlineData(nameof(Item.NullableDateOnly), false)]
        public async Task DataFilter_ShowsTimeOnlyForTypesWithTime(string property, bool showTime)
        {
            using var ctx = new TestContext();
            var component = RenderFilter(ctx, property);

            await component.InvokeAsync(() => component.Instance.AddFilter(new CompositeFilterDescriptor { Property = property, FilterOperator = FilterOperator.Equals }));
            component.Render();

            Assert.Equal(showTime, component.FindComponent<RadzenDatePicker<object>>().Instance.ShowTime);
        }
    }
}
