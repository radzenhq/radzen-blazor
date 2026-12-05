using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DataGridEnumMultipleFilterTests
    {
        enum WorkState
        {
            [Display(Description = "Waiting")]
            Pending = 1,
            [Display(Description = "Finished")]
            Done = 2,
            [Display(Description = "Broken")]
            Failed = 3
        }

        class Row
        {
            public string Name { get; set; }
            public WorkState Status { get; set; }
        }

        static readonly Row[] Rows =
        {
            new Row { Name = "A", Status = WorkState.Pending },
            new Row { Name = "B", Status = WorkState.Done },
            new Row { Name = "C", Status = WorkState.Failed }
        };

        static TestContext CreateContext()
        {
            var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            return ctx;
        }

        static RenderFragment StatusColumn(bool multiple) => builder =>
        {
            builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
            builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
            builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.Title), "Status");
            builder.AddAttribute(3, nameof(RadzenDataGridColumn<Row>.FilterMultiple), multiple);
            builder.CloseComponent();
        };

        static IRenderedComponent<RadzenDataGrid<Row>> Render(TestContext ctx, bool multiple)
        {
            return ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, StatusColumn(multiple)));
        }

        static string[] RowTexts(IRenderedComponent<RadzenDataGrid<Row>> cut) =>
            cut.FindAll("tbody tr.rz-data-row").Select(row => row.TextContent).ToArray();

        [Fact]
        public void SingleEnumFilterStaysASingleSelectDropdown()
        {
            using var ctx = CreateContext();
            var cut = Render(ctx, false);

            Assert.Empty(cut.FindAll(".rz-multiselect"));
            Assert.NotEmpty(cut.FindAll(".rz-dropdown"));
        }

        [Fact]
        public void MultipleEnumFilterListsEveryValueAndKeepsTheSelectedRows()
        {
            using var ctx = CreateContext();
            var cut = Render(ctx, true);

            cut.Find(".rz-dropdown-trigger").Click();
            var options = cut.FindAll(".rz-multiselect-item").Select(item => item.TextContent.Trim()).ToArray();
            Assert.Contains("Waiting", options);
            Assert.Contains("Finished", options);
            Assert.Contains("Broken", options);

            cut.FindAll(".rz-multiselect-item").Single(item => item.TextContent.Contains("Finished")).Click();
            cut.FindAll(".rz-multiselect-item").Single(item => item.TextContent.Contains("Broken")).Click();

            var rows = RowTexts(cut);
            Assert.Equal(2, rows.Length);
            Assert.Contains(rows, row => row.Contains("Finished"));
            Assert.Contains(rows, row => row.Contains("Broken"));
            Assert.DoesNotContain(rows, row => row.Contains("Waiting"));

            var filter = new[] { cut.FindComponent<RadzenDataGridColumn<Row>>().Instance }.ToFilterString();
            Assert.Contains(".Contains(x.Status)", filter);
            Assert.Contains("2", filter);
            Assert.Contains("3", filter);
            Assert.DoesNotContain("1", filter);

            cut.Find(".rz-dropdown-clear-icon, .rzi-times").Click();
            Assert.Equal(3, RowTexts(cut).Length);
        }
    }
}
