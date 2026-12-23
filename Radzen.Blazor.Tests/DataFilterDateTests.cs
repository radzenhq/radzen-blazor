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
    }
}
