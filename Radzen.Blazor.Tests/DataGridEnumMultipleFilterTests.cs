using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Text.Json;
using System.Threading.Tasks;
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

        enum LabelKind
        {
            [Display(Name = "From name")]
            Named,

            [Display(Description = "From description")]
            Described,

            [Description("From attribute")]
            Attributed,

            Bare
        }

        class Row
        {
            public string Name { get; set; }
            public WorkState Status { get; set; }
        }

        class NullableRow
        {
            public string Name { get; set; }
            public WorkState? Status { get; set; }
        }

        class LabelRow
        {
            public LabelKind Kind { get; set; }
        }

        class TaggedRow
        {
            public string Name { get; set; }
            public List<string> Tags { get; set; }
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

        static IRenderedComponent<RadzenDataGrid<Row>> Render(TestContext ctx, bool multiple, FilterMode mode = FilterMode.Simple)
        {
            return ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, mode)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, StatusColumn(multiple)));
        }

        static string[] RowTexts(IRenderedComponent<RadzenDataGrid<Row>> cut) =>
            cut.FindAll("tbody tr.rz-data-row").Select(row => row.TextContent).ToArray();

        static string[] OpenItemTexts(IRenderedFragment cut)
        {
            cut.Find(".rz-dropdown-trigger").Click();
            return cut.FindAll(".rz-multiselect-item, .rz-dropdown-item").Select(item => item.TextContent.Trim()).ToArray();
        }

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

            var options = OpenItemTexts(cut);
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

            var matched = Rows.AsQueryable().Where(filter).Select(row => row.Name).ToArray();
            Assert.Equal(new[] { "B", "C" }, matched);

            cut.Find(".rz-dropdown-clear-icon, .rzi-times").Click();
            Assert.Equal(3, RowTexts(cut).Length);
        }

        [Fact]
        public void SimpleWithMenuUsesTheSameMultiSelect()
        {
            using var ctx = CreateContext();
            var cut = Render(ctx, true, FilterMode.SimpleWithMenu);

            Assert.NotEmpty(cut.FindAll(".rz-dropdown"));
            var options = OpenItemTexts(cut);
            Assert.Contains("Waiting", options);
            cut.FindAll(".rz-multiselect-item").Single(item => item.TextContent.Contains("Waiting")).Click();

            var rows = RowTexts(cut);
            Assert.Single(rows);
            Assert.Contains("Waiting", rows[0]);
            Assert.Equal(FilterOperator.In, cut.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());
        }

        [Fact]
        public void NullableEnumMultipleFilterOmitsTheEmptyValueAndExcludesNullRows()
        {
            using var ctx = CreateContext();
            var rows = new[]
            {
                new NullableRow { Name = "A", Status = WorkState.Pending },
                new NullableRow { Name = "B", Status = WorkState.Done },
                new NullableRow { Name = "Empty", Status = null }
            };
            var cut = ctx.RenderComponent<RadzenDataGrid<NullableRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<NullableRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<NullableRow>.Property), nameof(NullableRow.Name));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<NullableRow>.Filterable), false);
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenDataGridColumn<NullableRow>>(3);
                    builder.AddAttribute(4, nameof(RadzenDataGridColumn<NullableRow>.Property), nameof(NullableRow.Status));
                    builder.AddAttribute(5, nameof(RadzenDataGridColumn<NullableRow>.FilterMultiple), true);
                    builder.CloseComponent();
                })));

            var options = OpenItemTexts(cut);
            Assert.DoesNotContain("No value", options);
            Assert.Contains("Finished", options);

            cut.FindAll(".rz-multiselect-item").Single(item => item.TextContent.Contains("Finished")).Click();

            var visible = cut.FindAll("tbody tr.rz-data-row").Select(row => row.TextContent).ToArray();
            Assert.Single(visible);
            Assert.Contains("Finished", visible[0]);
            Assert.DoesNotContain(visible, row => row.Contains("Empty"));
        }

        [Fact]
        public void NullableEnumSingleFilterKeepsTheEmptyValue()
        {
            using var ctx = CreateContext();
            var rows = new[]
            {
                new NullableRow { Name = "B", Status = WorkState.Done },
                new NullableRow { Name = "Empty", Status = null }
            };
            var cut = ctx.RenderComponent<RadzenDataGrid<NullableRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<NullableRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<NullableRow>.Property), nameof(NullableRow.Name));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<NullableRow>.Filterable), false);
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenDataGridColumn<NullableRow>>(3);
                    builder.AddAttribute(4, nameof(RadzenDataGridColumn<NullableRow>.Property), nameof(NullableRow.Status));
                    builder.AddAttribute(5, nameof(RadzenDataGridColumn<NullableRow>.FilterMultiple), false);
                    builder.CloseComponent();
                })));

            var options = OpenItemTexts(cut);
            Assert.Contains("No value", options);

            cut.FindAll(".rz-dropdown-item").Single(item => item.TextContent.Contains("No value")).Click();

            var visible = cut.FindAll("tbody tr.rz-data-row").Select(row => row.TextContent).ToArray();
            Assert.Single(visible);
            Assert.Contains("Empty", visible[0]);
        }

        [Fact]
        public void EnumFilterTextFallsBackThroughDisplayDescriptionNameAndMember()
        {
            using var ctx = CreateContext();
            var cut = ctx.RenderComponent<RadzenDataGrid<LabelRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, new[] { new LabelRow { Kind = LabelKind.Bare } })
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<LabelRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<LabelRow>.Property), nameof(LabelRow.Kind));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<LabelRow>.FilterMultiple), true);
                    builder.CloseComponent();
                })));

            var options = OpenItemTexts(cut);
            Assert.Contains("From description", options);
            Assert.Contains("From name", options);
            Assert.Contains("From attribute", options);
            Assert.Contains("Bare", options);
        }

        [Fact]
        public void EnumFilterTranslationHooksReplaceTheDisplayText()
        {
            using var ctx = CreateContext();
            var cut = ctx.RenderComponent<RadzenDataGrid<LabelRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.EnumTranslationFunc, value => "value:" + value)
                .Add(grid => grid.EnumFilterTranslationFunc, text => "text:" + text)
                .Add(grid => grid.Data, new[] { new LabelRow { Kind = LabelKind.Named } })
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<LabelRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<LabelRow>.Property), nameof(LabelRow.Kind));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<LabelRow>.FilterMultiple), true);
                    builder.CloseComponent();
                })));

            var typed = OpenItemTexts(cut);
            Assert.Contains("value:Named", typed);
            Assert.DoesNotContain(typed, option => option.StartsWith("text:"));

            var textOnly = ctx.RenderComponent<RadzenDataGrid<LabelRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.EnumFilterTranslationFunc, text => "text:" + text)
                .Add(grid => grid.Data, new[] { new LabelRow { Kind = LabelKind.Named } })
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<LabelRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<LabelRow>.Property), nameof(LabelRow.Kind));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<LabelRow>.FilterMultiple), true);
                    builder.CloseComponent();
                })));

            var textOptions = OpenItemTexts(textOnly);
            Assert.Contains("text:From name", textOptions);
            Assert.Contains("text:From description", textOptions);
            Assert.Contains("text:From attribute", textOptions);
            Assert.Contains("text:Bare", textOptions);
        }

        [Fact]
        public void ProgrammaticEnumValuesStaySelected()
        {
            using var ctx = CreateContext();
            var selectedValues = new[] { WorkState.Done };
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.FilterMultiple), true);
                    builder.AddAttribute(3, nameof(RadzenDataGridColumn<Row>.FilterValue), selectedValues);
                    builder.CloseComponent();
                })));

            var column = cut.FindComponent<RadzenDataGridColumn<Row>>().Instance;
            Assert.Equal(new object[] { (int)WorkState.Done }, column.GetEnumMultipleFilterValues().ToArray());
            Assert.Single(RowTexts(cut));

            cut.Render();
            OpenItemTexts(cut);
            var selected = cut.FindAll(".rz-multiselect-item")
                .Where(item => item.GetAttribute("aria-selected") == "true")
                .Select(item => item.TextContent.Trim())
                .ToArray();
            Assert.Equal(new[] { "Finished" }, selected);
        }

        [Fact]
        public async Task LoadDataReceivesTheEnumInFilter()
        {
            using var ctx = CreateContext();
            LoadDataArgs captured = null;
            var selectedValues = new[] { WorkState.Done };
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Count, Rows.Length)
                .Add(grid => grid.LoadData, args => captured = args)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.FilterMultiple), true);
                    builder.AddAttribute(3, nameof(RadzenDataGridColumn<Row>.FilterValue), selectedValues);
                    builder.CloseComponent();
                })));

            await cut.InvokeAsync(() => cut.Instance.Reload());

            Assert.NotNull(captured);
            Assert.Contains(".Contains(x.Status)", captured.Filter);
            Assert.Contains("2", captured.Filter);
            var descriptor = Assert.Single(captured.Filters);
            Assert.Equal(FilterOperator.In, descriptor.FilterOperator);
            Assert.Equal(new[] { "B" }, Rows.AsQueryable().Where(captured.Filter).Select(row => row.Name).ToArray());
        }

        [Fact]
        public void CheckBoxListIgnoresFilterMultiple()
        {
            using var ctx = CreateContext();
            var cut = Render(ctx, true, FilterMode.CheckBoxList);

            Assert.Empty(cut.FindAll(".rz-multiselect"));
            Assert.Contains("rz-grid-filter-icon", cut.Markup);
            Assert.Equal(FilterOperator.Contains, cut.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());
        }

        [Fact]
        public async Task AdvancedModeKeepsTheSingleValueOperator()
        {
            using var ctx = CreateContext();
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, StatusColumn(true)));

            var column = cut.FindComponent<RadzenDataGridColumn<Row>>().Instance;
            Assert.Equal(FilterMode.Advanced, cut.Instance.FilterMode);
            Assert.Equal(FilterOperator.Equals, column.GetFilterOperator());
            Assert.Empty(cut.FindAll(".rz-multiselect"));

            await cut.InvokeAsync(() =>
            {
                column.SetFilterValue((int)WorkState.Done);
                return cut.Instance.ApplyFilter(column, false);
            });

            Assert.Single(RowTexts(cut));
            Assert.Contains("Finished", RowTexts(cut)[0]);
        }

        [Fact]
        public void FilterOperatorsCanRefuseTheInOperator()
        {
            using var ctx = CreateContext();
            var operators = new[] { FilterOperator.Equals, FilterOperator.NotEquals };
            var refused = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.FilterMultiple), true);
                    builder.AddAttribute(3, nameof(RadzenDataGridColumn<Row>.FilterOperators), operators);
                    builder.CloseComponent();
                })));

            Assert.Equal(FilterOperator.Equals, refused.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());
            var options = OpenItemTexts(refused);
            Assert.Contains("Finished", options);
            Assert.Empty(refused.FindAll(".rz-multiselect-item"));
            refused.FindAll(".rz-dropdown-item").Single(item => item.TextContent.Contains("Finished")).Click();
            Assert.Single(RowTexts(refused));
            Assert.Contains("Finished", RowTexts(refused)[0]);
            Assert.Equal(FilterOperator.Equals, refused.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());

            var allowed = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.FilterMultiple), true);
                    builder.AddAttribute(3, nameof(RadzenDataGridColumn<Row>.FilterOperator), FilterOperator.NotEquals);
                    builder.CloseComponent();
                })));

            Assert.Equal(FilterOperator.NotEquals, allowed.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());
        }

        [Fact]
        public void TogglingFilterMultipleUpdatesTheOperator()
        {
            using var ctx = CreateContext();
            var multiple = false;
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.FilterMultiple), multiple);
                    builder.CloseComponent();
                })));

            Assert.Equal(FilterOperator.Equals, cut.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());

            multiple = true;
            cut.Render();
            Assert.Equal(FilterOperator.In, cut.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());

            multiple = false;
            cut.Render();
            Assert.Equal(FilterOperator.Equals, cut.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetFilterOperator());
        }

        [Fact]
        public async Task EnumMultipleFilterKeepsValuesWhenTheOperatorWasIsNull()
        {
            using var ctx = CreateContext();
            var rows = new[]
            {
                new NullableRow { Name = "A", Status = WorkState.Pending },
                new NullableRow { Name = "B", Status = WorkState.Done },
                new NullableRow { Name = "Empty", Status = null }
            };
            var cut = ctx.RenderComponent<RadzenDataGrid<NullableRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<NullableRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<NullableRow>.Property), nameof(NullableRow.Name));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<NullableRow>.Filterable), false);
                    builder.CloseComponent();
                    builder.OpenComponent<RadzenDataGridColumn<NullableRow>>(3);
                    builder.AddAttribute(4, nameof(RadzenDataGridColumn<NullableRow>.Property), nameof(NullableRow.Status));
                    builder.AddAttribute(5, nameof(RadzenDataGridColumn<NullableRow>.FilterMultiple), true);
                    builder.AddAttribute(6, nameof(RadzenDataGridColumn<NullableRow>.FilterOperator), FilterOperator.IsNull);
                    builder.CloseComponent();
                })));

            var column = cut.FindComponents<RadzenDataGridColumn<NullableRow>>()
                .Single(component => component.Instance.Property == nameof(NullableRow.Status)).Instance;
            await cut.InvokeAsync(() => column.ApplyEnumMultipleFilterAsync(new object[] { WorkState.Done, WorkState.Failed }));

            Assert.Equal(FilterOperator.In, column.GetFilterOperator());
            Assert.Equal(new object[] { (int)WorkState.Done, (int)WorkState.Failed }, column.GetEnumMultipleFilterValues().ToArray());
            var visible = cut.FindAll("tbody tr.rz-data-row").Select(row => row.TextContent).ToArray();
            Assert.Single(visible);
            Assert.Contains("B", visible[0]);
            Assert.Contains("Finished", visible[0]);
            Assert.DoesNotContain(visible, row => row.Contains("Empty"));
        }

        [Fact]
        public async Task SettingsReloadRestoresTheEnumList()
        {
            using var ctx = CreateContext();
            DataGridSettings captured = null;
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.SettingsChanged, EventCallback.Factory.Create<DataGridSettings>(ctx.Renderer, settings => captured = settings))
                .Add(grid => grid.Columns, StatusColumn(true)));

            await cut.InvokeAsync(() => cut.FindComponent<RadzenDataGridColumn<Row>>().Instance
                .ApplyEnumMultipleFilterAsync(new object[] { (int)WorkState.Done, (int)WorkState.Failed }));

            Assert.NotNull(captured);
            var restored = JsonSerializer.Deserialize<DataGridSettings>(JsonSerializer.Serialize(captured));
            var reloaded = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Settings, restored)
                .Add(grid => grid.SettingsChanged, EventCallback.Factory.Create<DataGridSettings>(ctx.Renderer, _ => { }))
                .Add(grid => grid.Columns, StatusColumn(true)));

            var rows = RowTexts(reloaded);
            Assert.Equal(2, rows.Length);
            Assert.Contains(rows, row => row.Contains("Finished"));
            Assert.Contains(rows, row => row.Contains("Broken"));
            Assert.Equal(
                new object[] { (int)WorkState.Done, (int)WorkState.Failed },
                reloaded.FindComponent<RadzenDataGridColumn<Row>>().Instance.GetEnumMultipleFilterValues().ToArray());
        }

        [Fact]
        public async Task SettingsReloadRestoresASingleEnumValue()
        {
            using var ctx = CreateContext();
            var restored = JsonSerializer.Deserialize<DataGridSettings>("""
                {"Columns":[{"Property":"Status","UniqueID":"Status","Visible":true,"FilterOperator":0,"FilterValue":2}],"Groups":[]}
                """);
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Settings, restored)
                .Add(grid => grid.SettingsChanged, EventCallback.Factory.Create<DataGridSettings>(ctx.Renderer, _ => { }))
                .Add(grid => grid.Columns, StatusColumn(false)));

            await cut.InvokeAsync(() => cut.Instance.ReloadSettings(true));

            Assert.Single(RowTexts(cut));
            Assert.Contains("Finished", RowTexts(cut)[0]);
        }

        [Fact]
        public async Task ODataFilterUsesTheInOperator()
        {
            using var ctx = CreateContext();
            var cut = Render(ctx, true);
            var column = cut.FindComponent<RadzenDataGridColumn<Row>>().Instance;

            await cut.InvokeAsync(() => column.ApplyEnumMultipleFilterAsync(new object[] { (int)WorkState.Done, (int)WorkState.Failed }));

            Assert.Equal("Status in ('2','3')", column.GetColumnODataFilter());

            column.SetFilterOperator(FilterOperator.NotIn);
            Assert.Equal("not(Status in ('2','3'))", column.GetColumnODataFilter());

            var single = Render(ctx, false);
            var singleColumn = single.FindComponent<RadzenDataGridColumn<Row>>().Instance;
            await single.InvokeAsync(() =>
            {
                singleColumn.SetFilterValue((int)WorkState.Done);
                return single.Instance.ApplyFilter(singleColumn, false);
            });

            Assert.Equal("Status eq '2'", singleColumn.GetColumnODataFilter());
        }

        [Fact]
        public void FilterMultipleOnATextColumnLeavesTheOperatorAlone()
        {
            using var ctx = CreateContext();
            var cut = ctx.RenderComponent<RadzenDataGrid<TaggedRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, new[] { new TaggedRow { Name = "A", Tags = new List<string> { "x" } } })
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<TaggedRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<TaggedRow>.Property), nameof(TaggedRow.Name));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<TaggedRow>.FilterMultiple), true);
                    builder.CloseComponent();
                })));

            var column = cut.FindComponent<RadzenDataGridColumn<TaggedRow>>().Instance;
            Assert.Equal(FilterOperator.Contains, column.GetFilterOperator());
            Assert.Empty(cut.FindAll(".rz-multiselect-item"));

            column.SetFilterOperator(FilterOperator.In);
            cut.Render();
            Assert.Equal(FilterOperator.In, column.GetFilterOperator());
        }

        [Fact]
        public void EnumerableFilterKeepsTheInOperatorAcrossClearAndRender()
        {
            using var ctx = CreateContext();
            var cut = ctx.RenderComponent<RadzenDataGrid<TaggedRow>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, new[] { new TaggedRow { Name = "A", Tags = new List<string> { "x" } } })
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<TaggedRow>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<TaggedRow>.Property), nameof(TaggedRow.Name));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<TaggedRow>.FilterProperty), nameof(TaggedRow.Tags));
                    builder.CloseComponent();
                })));

            var column = cut.FindComponent<RadzenDataGridColumn<TaggedRow>>().Instance;
            column.ClearFilters();
            Assert.Equal(FilterOperator.In, column.GetFilterOperator());

            cut.Render();
            Assert.Equal(FilterOperator.In, column.GetFilterOperator());
        }

        [Fact]
        public void RuntimeInOperatorStaysOnAnAdvancedEnumColumn()
        {
            using var ctx = CreateContext();
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, StatusColumn(true)));

            var column = cut.FindComponent<RadzenDataGridColumn<Row>>().Instance;
            Assert.Equal(FilterOperator.Equals, column.GetFilterOperator());

            column.SetFilterOperator(FilterOperator.In);
            cut.Render();
            Assert.Equal(FilterOperator.In, column.GetFilterOperator());
        }

        [Fact]
        public async Task TogglingFilterMultipleClearsAnIncompatibleValue()
        {
            using var ctx = CreateContext();
            var multiple = true;
            var cut = ctx.RenderComponent<RadzenDataGrid<Row>>(parameters => parameters
                .Add(grid => grid.AllowFiltering, true)
                .Add(grid => grid.FilterMode, FilterMode.Simple)
                .Add(grid => grid.Data, Rows)
                .Add(grid => grid.Columns, (RenderFragment)(builder =>
                {
                    builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                    builder.AddAttribute(1, nameof(RadzenDataGridColumn<Row>.Property), nameof(Row.Status));
                    builder.AddAttribute(2, nameof(RadzenDataGridColumn<Row>.FilterMultiple), multiple);
                    builder.CloseComponent();
                })));

            var column = cut.FindComponent<RadzenDataGridColumn<Row>>().Instance;
            await cut.InvokeAsync(() => column.ApplyEnumMultipleFilterAsync(new object[] { (int)WorkState.Done, (int)WorkState.Failed }));
            Assert.Equal(2, RowTexts(cut).Length);

            multiple = false;
            cut.Render();
            await cut.InvokeAsync(() => cut.Instance.Reload());
            Assert.Equal(FilterOperator.Equals, column.GetFilterOperator());
            Assert.Null(column.GetFilterValue());
            Assert.Equal(3, RowTexts(cut).Length);

            await cut.InvokeAsync(() =>
            {
                column.SetFilterValue((int)WorkState.Done);
                return cut.Instance.ApplyFilter(column, false);
            });
            Assert.Single(RowTexts(cut));

            multiple = true;
            cut.Render();
            await cut.InvokeAsync(() => cut.Instance.Reload());
            Assert.Equal(FilterOperator.In, column.GetFilterOperator());
            Assert.Null(column.GetFilterValue());
            Assert.Equal(3, RowTexts(cut).Length);
        }
    }
}
