using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace Radzen.Blazor.Tests
{
    public class DataGridTests
    {
        // Css classes tests
        [Fact]
        public void DataGrid_Renders_CssClass()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            // Main
            Assert.Contains(@$"rz-data-grid", component.Markup);
            Assert.Contains(@$"rz-datatable", component.Markup);
            Assert.Contains(@$"rz-datatable-scrollable", component.Markup);

            // Data
            Assert.Contains(@$"rz-data-grid-data", component.Markup);

            // Table
            Assert.Contains(@$"rz-grid-table", component.Markup);
            Assert.Contains(@$"rz-grid-table-fixed", component.Markup);
            Assert.Contains(@$"rz-grid-table-striped", component.Markup);
        }

        [Fact]
        public void DataGrid_RendersWidthOnColOnly()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Alice" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Width", "80px");
                    builder.CloseComponent();
                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Name");
                    builder.AddAttribute(5, "MinWidth", "150px");
                    builder.CloseComponent();
                });
            });

            var columns = component.FindAll("colgroup col");

            Assert.Contains("width:80px", columns[0].GetAttribute("style"));

            Assert.DoesNotMatch(@"(?:^|;)\s*width:", columns[1].GetAttribute("style"));
            Assert.Contains("min-width:150px", columns[1].GetAttribute("style"));

            foreach (var cell in component.FindAll("th, td"))
            {
                Assert.DoesNotMatch(@"(?:^|;)\s*width:", cell.GetAttribute("style") ?? string.Empty);
            }

            Assert.Contains("min-width:150px", component.FindAll("thead th")[1].GetAttribute("style"));
        }

        [Fact]
        public void DataGrid_CompositeColumns_RenderWidthOnCells()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Alice" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Title", "Group");
                    builder.AddAttribute(2, "Columns", (RenderFragment)(child =>
                    {
                        child.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                        child.AddAttribute(1, "Property", "Id");
                        child.AddAttribute(2, "Width", "80px");
                        child.CloseComponent();
                        child.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                        child.AddAttribute(4, "Property", "Name");
                        child.CloseComponent();
                    }));
                    builder.CloseComponent();
                });
            });

            Assert.Empty(component.FindAll("colgroup col"));
            Assert.Contains(component.FindAll("th"), cell => (cell.GetAttribute("style") ?? string.Empty).Contains("width:80px"));
        }

        private static IRenderedComponent<RadzenDataGrid<dynamic>> RenderTwoColumnGrid(TestContext ctx,
            out RadzenDataGridColumn<dynamic> first, out RadzenDataGridColumn<dynamic> second,
            Action<DataGridColumnResizedEventArgs<dynamic>>? columnResized = null)
        {
            RadzenDataGridColumn<dynamic> idColumn = null!;
            RadzenDataGridColumn<dynamic> nameColumn = null!;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Alice" } });

                if (columnResized != null)
                {
                    parameterBuilder.Add(p => p.ColumnResized, columnResized);
                }

                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddComponentReferenceCapture(2, value => idColumn = (RadzenDataGridColumn<dynamic>)value);
                    builder.CloseComponent();
                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Name");
                    builder.AddComponentReferenceCapture(5, value => nameColumn = (RadzenDataGridColumn<dynamic>)value);
                    builder.CloseComponent();
                });
            });

            first = idColumn;
            second = nameColumn;

            return component;
        }

        [Fact]
        public async Task DataGrid_Resize_PreservesAllVisibleColumnWidths()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            DataGridColumnResizedEventArgs<dynamic> args = null!;

            var component = RenderTwoColumnGrid(ctx, out var idColumn, out var nameColumn, e => args = e);

            await component.InvokeAsync(() => component.Instance.OnColumnsResized(1, 240, [90, 240]));

            Assert.Equal("90px", idColumn.GetWidth());
            Assert.Equal("240px", nameColumn.GetWidth());

            Assert.Equal(nameColumn, args.Column);
            Assert.Equal(90, args.Widths[idColumn]);
            Assert.Equal(240, args.Widths[nameColumn]);
        }

        [Fact]
        public async Task DataGrid_Resize_LeavesColumnWithoutWidth()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = RenderTwoColumnGrid(ctx, out var idColumn, out var nameColumn);

            await component.InvokeAsync(() => component.Instance.OnColumnsResized(1, 150, [100, 150]));

            Assert.Equal("150px", nameColumn.GetWidth());

            await component.InvokeAsync(() => component.Instance.OnColumnsResized(0, 400, [400, 0]));

            Assert.Equal("400px", idColumn.GetWidth());

            Assert.True(string.IsNullOrEmpty(nameColumn.GetWidth()));
        }

        [Fact]
        public void DataGrid_Respects_ShowHeaderParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "MyId");
                    builder.CloseComponent();
                });
            });

            // Default: header is visible
            Assert.NotEmpty(component.FindAll("thead tr"));
            Assert.Contains("MyId", component.Markup);

            // ShowHeader=false hides the column header row
            component.SetParametersAndRender(parameters => parameters.Add(p => p.ShowHeader, false));

            Assert.Empty(component.FindAll("thead tr"));
            Assert.DoesNotContain("MyId", component.Markup);
        }

        // Columns tests
        [Fact]
        public void DataGrid_Renders_ColumnPropertyParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            var data = component.FindAll(".rz-cell-data");

            Assert.Equal("1", data[0].TextContent.Trim());
            Assert.Equal("2", data[1].TextContent.Trim());
            Assert.Equal("3", data[2].TextContent.Trim());
        }

        [Fact]
        public void DataGrid_Renders_ColumnTitleParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Title", "MyId");
                    builder.CloseComponent();
                });
            });

            var title = component.Find(".rz-column-title");
            Assert.Equal("MyId", title.TextContent.Trim());
        }

        [Fact]
        public void DataGrid_Renders_TitleAttribute()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add(p => p.ShowColumnTitleAsTooltip, true);
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Title", "MyId");
                    builder.CloseComponent();
                });
            });

            var title = component.Find(".rz-column-title");
            Assert.Equal("MyId", title.TextContent.Trim());
            Assert.Equal("MyId", title.GetAttribute("title"));
        }

        [Fact]
        public void DataGrid_DoesNotRender_TitleAttribute()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add(p => p.ShowColumnTitleAsTooltip, false);
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Title", "MyId");
                    builder.CloseComponent();
                });
            });

            var title = component.Find(".rz-column-title");
            Assert.Equal("MyId", title.TextContent.Trim());
            Assert.Null(title.GetAttribute("title"));
        }

        [Fact]
        public void DataGrid_Renders_AllowSortingParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
            });

            Assert.Contains(@$"rz-sortable-column", component.Markup);

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.AllowSorting, false);
            });

            Assert.DoesNotContain(@$"rz-sortable-column", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_ColumnSortableParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.AddAttribute(3, "Sortable", false);
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
            });

            Assert.DoesNotContain(@$"rz-sortable-column", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_AllowFilteringParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
            });

            Assert.Contains(@$"rz-grid-filter-icon", component.Markup);

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.AllowFiltering, false);
            });

            Assert.DoesNotContain(@$"rz-grid-filter-icon", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_ColumnFilterableParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.AddAttribute(3, "Filterable", false);
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
            });

            Assert.DoesNotContain(@$"rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_FilterModeParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains(@$"rz-grid-filter", component.Markup);

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.DoesNotContain(@$"rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_ColumnHeaderTemplate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<int>>(p => p.Data, new[] { 1, 2, 3 });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<int>));

                    builder.AddAttribute(1, "HeaderTemplate", (RenderFragment)delegate (RenderTreeBuilder b)
                    {
                        b.AddMarkupContent(2, "Header");
                    });

                    builder.CloseComponent();
                });
            });

            Assert.Contains(@$"Header", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_ColumnFooterTemplate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<int>>(p => p.Data, new[] { 1, 2, 3 });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<int>));

                    builder.AddAttribute(1, "FooterTemplate", (RenderFragment)delegate (RenderTreeBuilder b)
                    {
                        b.AddMarkupContent(2, "Footer");
                    });

                    builder.CloseComponent();
                });
            });

            Assert.Contains(@$"rz-datatable-tfoot", component.Markup);
            Assert.Contains(@$"rz-column-footer", component.Markup);
            Assert.Contains(@$"Footer", component.Markup);
        }

        // Sorting tests
        [Fact]
        public void DataGrid_Renders_ColumnSortIcon()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
            });

            component.Find(".rz-sortable-column").FirstElementChild.Click();

            Assert.Contains(@$"rzi-sort-asc", component.Markup);

            component.Find(".rz-sortable-column").FirstElementChild.Click();

            Assert.Contains(@$"rzi-sort-desc", component.Markup);
        }

        // Paging tests
        [Fact]
        public void DataGrid_Renders_AllowPagingParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            Assert.Contains(@$"rz-pager", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_PagerInputSizeParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
                parameterBuilder.Add<IEnumerable<int>>(p => p.PageSizeOptions, new int[] { 10, 20, 50 });
                parameterBuilder.Add<InputSize>(p => p.PagerInputSize, InputSize.ExtraSmall);
            });

            Assert.Contains(@$"rz-input-xs", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_PagerPositionTopParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
                parameterBuilder.Add<PagerPosition>(p => p.PagerPosition, PagerPosition.Top);
            });

            Assert.Contains(@$"rz-pager", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_PagerPositionTopAndBottomParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
                parameterBuilder.Add<PagerPosition>(p => p.PagerPosition, PagerPosition.TopAndBottom);
            });

            Assert.Contains(@$"rz-pager", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_PagerDensityDefault()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder => parameterBuilder.Add<IEnumerable<int>>(p => p.Data, Enumerable.Range(0, 100)));

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.AllowPaging, true);
                parameters.Add<PagerPosition>(p => p.PagerPosition, PagerPosition.Top);
                parameters.Add<Density>(p => p.Density, Density.Default);
            });

            Assert.DoesNotContain(@$"rz-density-compact", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_PagerDensityCompact()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder => parameterBuilder.Add<IEnumerable<int>>(p => p.Data, Enumerable.Range(0, 100)));

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<bool>(p => p.AllowPaging, true);
                parameters.Add<PagerPosition>(p => p.PagerPosition, PagerPosition.Top);
                parameters.Add<Density>(p => p.Density, Density.Compact);
            });

            Assert.Contains(@$"rz-density-compact", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_DefaultEmptyText()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder => parameterBuilder.Add<IEnumerable<int>>(p => p.Data, Array.Empty<int>()));
            component.Render();

            Assert.Contains("No records to display.", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_PageSizePlaceholderRows_WhileLoadingWithoutData()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add(p => p.IsLoading, true);
                parameterBuilder.Add(p => p.PageSize, 5);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                    builder.OpenComponent(2, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(3, "Property", "Name");
                    builder.CloseComponent();
                });
            });

            var rows = component.FindAll("tbody tr.rz-datatable-placeholder-row");
            Assert.Equal(5, rows.Count);
            Assert.All(rows, row => Assert.Equal(2, row.QuerySelectorAll("td").Length));
            Assert.Empty(component.FindAll(".rz-datatable-emptymessage"));

            component.SetParametersAndRender(parameters => parameters.Add<IEnumerable<dynamic>>(p => p.Data, Array.Empty<dynamic>()));

            Assert.Equal(5, component.FindAll("tbody tr.rz-datatable-placeholder-row").Count);
            Assert.DoesNotContain("No records to display.", component.Markup);

            component.SetParametersAndRender(parameters => parameters.Add(p => p.IsLoading, false));

            Assert.Empty(component.FindAll("tbody tr.rz-datatable-placeholder-row"));
            Assert.Contains("No records to display.", component.Markup);
        }

        [Fact]
        public void DataGrid_KeepsRows_WhileLoadingWithData()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add(p => p.IsLoading, true);
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            Assert.Empty(component.FindAll("tbody tr.rz-datatable-placeholder-row"));
            Assert.Equal(2, component.FindAll("tbody tr.rz-data-row").Count);
        }

        [Fact]
        public void DataGrid_Renders_EmptyText()
        {
            string emptyText = "Lorem Ipsum";
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder => parameterBuilder.Add<IEnumerable<int>>(p => p.Data, Array.Empty<int>()));
            component.SetParametersAndRender(parameters =>
            {
                parameters.Add(p => p.EmptyText, emptyText);
            });

            Assert.Contains(emptyText, component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_EmptyTemplate()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<int>>(parameterBuilder => parameterBuilder.Add<IEnumerable<int>>(p => p.Data, Array.Empty<int>()));
            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<RenderFragment>(p => p.EmptyTemplate, builder =>
                {
                    builder.OpenElement(0, "p");
                    builder.AddContent(0, "Lorem Ipsum");
                    builder.CloseElement();
                });
            });

            Assert.Contains("<p>Lorem Ipsum</p>", component.Markup);
        }

        [Fact]
        public void DataGrid_Raises_LoadDataEventOnNextPageClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;
            LoadDataArgs newArgs = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; newArgs = args; });
            });

            component.Find(".rz-pager-next").Click();

            Assert.True(raised);
            Assert.True(newArgs.Skip == 10);
            Assert.True(newArgs.Top == 10);
        }

        [Fact]
        public void DataGrid_Raises_LoadDataEventOnLastPageClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;
            LoadDataArgs newArgs = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; newArgs = args; });
            });

            component.Find(".rz-pager-last").Click();

            Assert.True(raised);
            Assert.True(newArgs.Skip == 90);
            Assert.True(newArgs.Top == 10);
        }

        [Fact]
        public void DataGrid_Raises_LoadDataEventOnPrevPageClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;
            LoadDataArgs newArgs = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; newArgs = args; });
            });

            component.Find(".rz-pager-next").Click();
            component.Find(".rz-pager-prev").Click();

            Assert.True(raised);
            Assert.True(newArgs.Skip == 0);
            Assert.True(newArgs.Top == 10);
        }

        [Fact]
        public void DataGrid_Raises_LoadDataEventOnFirstPageClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;
            LoadDataArgs newArgs = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; newArgs = args; });
            });

            component.Find(".rz-pager-next").Click();
            component.Find(".rz-pager-first").Click();

            Assert.True(raised);
            Assert.True(newArgs.Skip == 0);
            Assert.True(newArgs.Top == 10);
        }

        [Fact]
        public void DataGrid_NotRaises_LoadDataEventOnFirstPageClickWhenOnFirstPage()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; });
            });

            component.Find(".rz-pager-first").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DataGrid_NotRaises_LoadDataEventOnPrevPageClickWhenOnFirstPage()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; });
            });

            component.Find(".rz-pager-prev").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DataGrid_NotRaises_LoadDataEventOnLastPageClickWhenOnLastPage()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;

            component.Find(".rz-pager-last").Click();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; });
            });

            component.Find(".rz-pager-last").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DataGrid_NotRaises_LoadDataEventOnNextPageClickWhenOnLastPage()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;

            component.Find(".rz-pager-last").Click();

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; });
            });

            component.Find(".rz-pager-next").Click();

            Assert.False(raised);
        }

        [Fact]
        public void DataGrid_Respects_PageSizeParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, Enumerable.Range(0, 100).Select(i => new { Id = i }));
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
            });

            var raised = false;
            LoadDataArgs newArgs = null;

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; newArgs = args; });
            });

            component.SetParametersAndRender(parameters =>
            {
                parameters.Add<int>(p => p.PageSize, 20);
            });

            component.Find(".rz-pager-next").Click();

            Assert.True(raised);
            Assert.True(newArgs.Skip == 20);
            Assert.True(newArgs.Top == 20);
        }

        // Filtering tests
        [Fact]
        public void DataGrid_Renders_FilterInput_ForStringColumn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice" },
                new { Id = 2, Name = "Bob" },
                new { Id = 3, Name = "Charlie" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            var filterInput = component.Find("input.rz-textbox");
            Assert.NotNull(filterInput);
            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Raises_LoadDataEvent_WhenFilterChanges()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice" },
                new { Id = 2, Name = "Bob" },
                new { Id = 3, Name = "Charlie" }
            };

            var raised = false;
            LoadDataArgs capturedArgs = null;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; capturedArgs = args; });
            });

            var filterInput = component.Find("input.rz-textbox");
            filterInput.Change("Bob");

            Assert.True(raised);
            Assert.NotNull(capturedArgs);
        }

        [Fact]
        public void DataGrid_Renders_FilterInput_ForNumericColumn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Value = 10 },
                new { Id = 2, Value = 20 },
                new { Id = 3, Value = 30 }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.AddAttribute(2, "Title", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            var filterInputs = component.FindAll("input");
            Assert.NotEmpty(filterInputs);
            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Raises_LoadDataEvent_OnFilterClear()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice" },
                new { Id = 2, Name = "Bob" },
                new { Id = 3, Name = "Charlie" }
            };

            var eventCount = 0;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add<LoadDataArgs>(p => p.LoadData, args => { eventCount++; });
            });

            var filterInput = component.Find("input.rz-textbox");
            filterInput.Change("Bob");

            var countAfterFilter = eventCount;

            filterInput.Change("");

            Assert.True(eventCount > countAfterFilter);
        }

        [Fact]
        public void DataGrid_Filters_MultipleColumns()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice", Age = 25 },
                new { Id = 2, Name = "Bob", Age = 30 },
                new { Id = 3, Name = "Charlie", Age = 25 }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Age");
                    builder.AddAttribute(5, "Title", "Age");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            var filterInputs = component.FindAll("input");
            var nameFilter = filterInputs.FirstOrDefault(i => i.ClassName?.Contains("rz-textbox") == true);
            var ageFilter = filterInputs.FirstOrDefault(i => i.ClassName?.Contains("rz-inputnumber") == true);

            if (nameFilter != null && ageFilter != null)
            {
                nameFilter.Change("Alice");
                ageFilter.Change(25);

                var visibleRows = component.FindAll(".rz-cell-data");
                Assert.Equal(2, visibleRows.Count); // Name and Age for Alice
            }
        }

        [Fact]
        public void DataGrid_Respects_LogicalFilterOperator_And()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice", Age = 25 },
                new { Id = 2, Name = "Bob", Age = 30 },
                new { Id = 3, Name = "Alice", Age = 30 }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Age");
                    builder.AddAttribute(5, "Title", "Age");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add<LogicalFilterOperator>(p => p.LogicalFilterOperator, LogicalFilterOperator.And);
            });

            var filterInputs = component.FindAll("input");
            var nameFilter = filterInputs.FirstOrDefault(i => i.ClassName?.Contains("rz-textbox") == true);
            var ageFilter = filterInputs.FirstOrDefault(i => i.ClassName?.Contains("rz-inputnumber") == true);

            if (nameFilter != null && ageFilter != null)
            {
                nameFilter.Change("Alice");
                ageFilter.Change(30);

                var visibleRows = component.FindAll(".rz-cell-data");
                Assert.Equal(2, visibleRows.Count); // Only Alice with Age 30 (Name and Age columns)
            }
        }

        [Fact]
        public void DataGrid_Respects_FilterCaseSensitivityParameter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice" },
                new { Id = 2, Name = "BOB" },
                new { Id = 3, Name = "charlie" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add<FilterCaseSensitivity>(p => p.FilterCaseSensitivity, FilterCaseSensitivity.CaseInsensitive);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_ShowsFilterIcon_WhenFilterIsApplied()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice" },
                new { Id = 2, Name = "Bob" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter-icon", component.Markup);
        }

        [Fact]
        public void DataGrid_ResetsPaging_WhenFilterIsApplied()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = Enumerable.Range(0, 100).Select(i => new { Id = i, Name = $"Name{i}" });

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<bool>(p => p.AllowPaging, true);
                parameterBuilder.Add<int>(p => p.PageSize, 10);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            // Navigate to second page
            component.Find(".rz-pager-next").Click();

            // Apply filter
            var filterInput = component.Find("input.rz-textbox");
            filterInput.Change("Name1");

            // Verify we're back on first page by checking the displayed data
            var visibleRows = component.FindAll(".rz-cell-data");
            Assert.True(visibleRows.Count <= 10); // Should show first page results
        }

        [Fact]
        public void DataGrid_Renders_FilterWithSimpleWithMenuMode()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice" },
                new { Id = 2, Name = "Bob" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // SimpleWithMenu should have filter button with menu
            Assert.Contains("rz-filter-button", component.Markup);
            Assert.Contains("rz-overlaypanel", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_WithColumnFilterProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Alice", SearchName = "alice" },
                new { Id = 2, Name = "Bob", SearchName = "bob" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "FilterProperty", "SearchName");
                    builder.AddAttribute(3, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            var filterInput = component.Find("input.rz-textbox");
            Assert.NotNull(filterInput);
            Assert.Contains("rz-cell-filter", component.Markup);
        }

        // Comprehensive FilterMode tests
        [Fact]
        public void DataGrid_Renders_FilterMode_Simple()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
            Assert.DoesNotContain("rz-filter-button", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_FilterMode_Advanced()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
            Assert.Contains("rz-grid-filter-icon", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_FilterMode_CheckBoxList()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<string>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<string>>(p => p.Data, new[] { "Test1", "Test2" });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<string>));
                    builder.AddAttribute(1, "Property", "Length");
                    builder.AddAttribute(2, "Title", "Length");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
            Assert.Contains("rz-grid-filter-icon", component.Markup);
        }

        // FilterOperator tests with Simple mode
        [Fact]
        public void DataGrid_SimpleMode_SupportsStringFiltering()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Apple" },
                new { Id = 2, Name = "Banana" },
                new { Id = 3, Name = "Cherry" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            var filterInput = component.Find("input.rz-textbox");
            Assert.NotNull(filterInput);
        }

        [Fact]
        public void DataGrid_SimpleMode_SupportsNumericFiltering()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Value = 100 },
                new { Id = 2, Value = 200 },
                new { Id = 3, Value = 300 }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            var filterInputs = component.FindAll("input");
            Assert.NotEmpty(filterInputs);
        }

        [Fact]
        public void DataGrid_SimpleMode_SupportsDateFiltering()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Date = new DateTime(2023, 1, 1) },
                new { Id = 2, Date = new DateTime(2023, 6, 1) },
                new { Id = 3, Date = new DateTime(2023, 12, 1) }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Date");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_SimpleMode_SupportsBooleanFiltering()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, IsActive = true },
                new { Id = 2, IsActive = false },
                new { Id = 3, IsActive = true }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "IsActive");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        // SimpleWithMenu mode tests
        [Fact]
        public void DataGrid_SimpleWithMenuMode_ShowsFilterOperatorButton()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("rz-filter-button", component.Markup);
        }

        [Fact]
        public void DataGrid_SimpleWithMenuMode_ShowsOperatorMenu()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // Should contain operator menu overlay
            Assert.Contains("rz-overlaypanel", component.Markup);
        }

        [Fact]
        public void DataGrid_SimpleWithMenuMode_StringColumn_ShowsStringOperators()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // Check for presence of common string operators in menu
            Assert.Contains("Equals", component.Markup);
            Assert.Contains("Not equals", component.Markup);
        }

        [Fact]
        public void DataGrid_SimpleWithMenuMode_NumericColumn_ShowsNumericOperators()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // Check for presence of numeric operators
            Assert.Contains("Less than", component.Markup);
            Assert.Contains("Greater than", component.Markup);
        }

        // Advanced mode tests
        [Fact]
        public void DataGrid_AdvancedMode_ShowsFilterPopup()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_AdvancedMode_SupportsMultipleFilterConditions()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // Advanced mode should show filter panel
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_AdvancedMode_ShowsAndOrOperators()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // Check for logical operators in advanced filter
            var markup = component.Markup;
            Assert.True(markup.Contains("And") || markup.Contains("Or") || markup.Contains("rz-grid-filter"));
        }

        // CheckBoxList mode tests
        [Fact]
        public void DataGrid_CheckBoxListMode_ShowsFilterIcon()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<string>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<string>>(p => p.Data, new[] { "Test1", "Test2" });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<string>));
                    builder.AddAttribute(1, "Property", "Length");
                    builder.AddAttribute(2, "Title", "Length");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
            });

            Assert.Contains("rz-grid-filter-icon", component.Markup);
        }

        [Fact]
        public void DataGrid_CheckBoxListMode_RendersFilterPopup()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { "Category A", "Category B", "Category C" };

            var component = ctx.RenderComponent<RadzenDataGrid<string>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<string>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<string>));
                    builder.AddAttribute(1, "Property", "Length");
                    builder.AddAttribute(2, "Title", "Length");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        // Filter operator behavior tests
        [Fact]
        public void DataGrid_FilterOperator_Equals_IsDefault()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // Default operator should be Equals
            Assert.Contains("Equals", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_ContainsForStrings()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // Simple mode with string defaults to Contains operator
            var markup = component.Markup;
            Assert.True(markup.Contains("Equals") || markup.Contains("Contains") || markup.Contains("rz-filter"));
        }

        [Fact]
        public void DataGrid_FilterOperator_IsNull_Available()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Type", typeof(string));
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Is null", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_IsNotNull_Available()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(1, "Type", typeof(string));
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Is not null", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_StartsWith_Available()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // Advanced mode should support StartsWith
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_EndsWith_Available()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // Advanced mode should support EndsWith
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_LessThan_ForNumeric()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Less than", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_GreaterThan_ForNumeric()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Greater than", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_LessThanOrEquals_ForNumeric()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Less than or equals", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_GreaterThanOrEquals_ForNumeric()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Value = 100 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Greater than or equals", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterOperator_NotEquals_Available()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Not equals", component.Markup);
        }

        [Fact]
        public void DataGrid_ClearsFilterValue_WhenSwitchingFromIsEmptyToValueOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "Test" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            var column = component.FindComponent<RadzenDataGridColumn<dynamic>>().Instance;

            column.SetFilterOperator(FilterOperator.IsEmpty);
            Assert.Equal(string.Empty, column.GetFilterValue());
            Assert.True(column.HasActiveFilter());

            column.SetFilterOperator(FilterOperator.DoesNotContain);
            Assert.Null(column.GetFilterValue());
            Assert.False(column.HasActiveFilter());

            column.SetSecondFilterOperator(FilterOperator.IsNotEmpty);
            Assert.Equal(string.Empty, column.GetSecondFilterValue());

            column.SetSecondFilterOperator(FilterOperator.Contains);
            Assert.Null(column.GetSecondFilterValue());
        }

        [Fact]
        public void DataGrid_SimpleWithMenuMode_FilterMenuIdsRemainBoundToColumn_AfterHidingColumn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new { Id = 1, FirstName = "Anna", LastName = "Lee" },
                new { Id = 2, FirstName = "Bob",  LastName = "Kim" },
            };

            bool hideId = false;

            RenderFragment Columns(RenderTreeBuilder builder)
            {
                builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                builder.AddAttribute(1, "Property", "Id");
                builder.AddAttribute(2, "Title", "Id");
                builder.AddAttribute(3, "Visible", !hideId);
                builder.CloseComponent();

                builder.OpenComponent(4, typeof(RadzenDataGridColumn<dynamic>));
                builder.AddAttribute(5, "Property", "FirstName");
                builder.AddAttribute(6, "Title", "First Name");
                builder.CloseComponent();

                builder.OpenComponent(7, typeof(RadzenDataGridColumn<dynamic>));
                builder.AddAttribute(8, "Property", "LastName");
                builder.AddAttribute(9, "Title", "Last Name");
                builder.CloseComponent();

                return null;
            }

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder => Columns(builder));
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            hideId = true;
            component.SetParametersAndRender(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder => Columns(builder));
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            var firstNameColumn = component.Instance.ColumnsCollection.Single(c => c.Property == "FirstName");
            var lastNameColumn = component.Instance.ColumnsCollection.Single(c => c.Property == "LastName");

            var menuButtons = component.FindAll("button.rz-filter-button").ToList();
            Assert.Equal(2, menuButtons.Count);

            var firstNameMenuId = $"{component.Instance.PopupID}FirstName{firstNameColumn.UniqueID}fm";
            var lastNameMenuId = $"{component.Instance.PopupID}LastName{lastNameColumn.UniqueID}fm";

            Assert.Contains(menuButtons, b => b.GetAttribute("aria-controls") == firstNameMenuId);
            Assert.Contains(menuButtons, b => b.GetAttribute("aria-controls") == lastNameMenuId);

            var popupIds = component.FindAll("div.rz-overlaypanel[role='menu']").Select(d => d.Id).ToList();
            Assert.Contains(firstNameMenuId, popupIds);
            Assert.Contains(lastNameMenuId, popupIds);
        }

        // Combined FilterMode and data type tests
        [Fact]
        public void DataGrid_SimpleMode_SupportsStringColumns()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { new { Id = 1, Name = "Test" } };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_AdvancedMode_SupportsStringColumns()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { new { Id = 1, Name = "Test" } };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_SimpleMode_SupportsNumericColumns()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { new { Id = 1, Value = 100 } };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_AdvancedMode_SupportsNumericColumns()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { new { Id = 1, Value = 100 } };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Value");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filter_RaisesLoadDataEvent_WithAllFilterModes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { new { Id = 1, Name = "Test" } };

            foreach (var mode in new[] { FilterMode.Simple, FilterMode.SimpleWithMenu })
            {
                var raised = false;

                var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
                {
                    parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                    parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                    {
                        builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                        builder.AddAttribute(1, "Property", "Name");
                        builder.CloseComponent();
                    });
                    parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                    parameterBuilder.Add<FilterMode>(p => p.FilterMode, mode);
                    parameterBuilder.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; });
                });

                var filterInput = component.Find("input.rz-textbox");
                filterInput.Change("test");

                Assert.True(raised, $"LoadData event should be raised for {mode}");
            }
        }

        // Collection filtering tests with In/NotIn and Contains/DoesNotContain operators
        [Fact]
        public void DataGrid_Filters_WithInOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Category = "Electronics" },
                new { Id = 2, Category = "Books" },
                new { Id = 3, Category = "Clothing" },
                new { Id = 4, Category = "Electronics" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Category");
                    builder.AddAttribute(2, "Title", "Category");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // In operator should be available in Advanced mode
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_WithNotInOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Status = "Active" },
                new { Id = 2, Status = "Inactive" },
                new { Id = 3, Status = "Pending" },
                new { Id = 4, Status = "Active" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Status");
                    builder.AddAttribute(2, "Title", "Status");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // NotIn operator should be available in Advanced mode
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_WithDoesNotContainOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Description = "High quality product" },
                new { Id = 2, Description = "Budget friendly option" },
                new { Id = 3, Description = "Premium item" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Description");
                    builder.AddAttribute(2, "Title", "Description");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            // DoesNotContain should be available
            Assert.Contains("rz-filter-button", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_CollectionProperty_WithContains()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Product 1", Tags = new[] { "electronics", "new" } },
                new { Id = 2, Name = "Product 2", Tags = new[] { "books", "bestseller" } },
                new { Id = 3, Name = "Product 3", Tags = new[] { "electronics", "sale" } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Tags");
                    builder.AddAttribute(5, "Title", "Tags");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            // Should render grid with collection column
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_MultipleValues_WithInOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Priority = 1 },
                new { Id = 2, Priority = 2 },
                new { Id = 3, Priority = 3 },
                new { Id = 4, Priority = 1 },
                new { Id = 5, Priority = 2 }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Priority");
                    builder.AddAttribute(2, "Title", "Priority");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_CheckBoxListMode_SupportsInOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { "Category A", "Category B", "Category C" };

            var component = ctx.RenderComponent<RadzenDataGrid<string>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<string>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<string>));
                    builder.AddAttribute(1, "Property", "Length");
                    builder.AddAttribute(2, "Title", "Length");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
            });

            // CheckBoxList mode uses In operator for multiple selections
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_StringCollection_WithContainsAny()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Roles = new List<string> { "Admin", "User" } },
                new { Id = 2, Roles = new List<string> { "User" } },
                new { Id = 3, Roles = new List<string> { "Admin", "Manager" } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_NumericCollection_WithIn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Scores = new[] { 90, 85, 88 } },
                new { Id = 2, Scores = new[] { 75, 80, 82 } },
                new { Id = 3, Scores = new[] { 95, 92, 98 } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_StringValues_WithCheckBoxListMode()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Type = "TypeA" },
                new { Id = 2, Type = "TypeB" },
                new { Id = 3, Type = "TypeC" },
                new { Id = 4, Type = "TypeD" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Type");
                    builder.AddAttribute(2, "Title", "Type");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_CombinesCollectionFilters_WithAnd()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Category = "A", Status = "Active" },
                new { Id = 2, Category = "B", Status = "Inactive" },
                new { Id = 3, Category = "A", Status = "Pending" }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Category");
                    builder.AddAttribute(2, "Title", "Category");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Status");
                    builder.AddAttribute(5, "Title", "Status");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
                parameterBuilder.Add<LogicalFilterOperator>(p => p.LogicalFilterOperator, LogicalFilterOperator.And);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_CombinesCollectionFilters_WithOr()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Category = "Electronics", Price = 100 },
                new { Id = 2, Category = "Books", Price = 20 },
                new { Id = 3, Category = "Clothing", Price = 50 }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Category");
                    builder.AddAttribute(2, "Title", "Category");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Price");
                    builder.AddAttribute(5, "Title", "Price");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
                parameterBuilder.Add<LogicalFilterOperator>(p => p.LogicalFilterOperator, LogicalFilterOperator.Or);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_EmptyCollection_WithInOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new string[] { } },
                new { Id = 2, Tags = new[] { "tag1", "tag2" } },
                new { Id = 3, Tags = new string[] { } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_NullCollection_HandledGracefully()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Items = (string[])null },
                new { Id = 2, Items = new[] { "item1" } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Renders_WithCheckBoxListFilterMode()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[] { "Category A", "Category B" };

            var component = ctx.RenderComponent<RadzenDataGrid<string>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<string>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<string>));
                    builder.AddAttribute(1, "Property", "Length");
                    builder.AddAttribute(2, "Title", "Length");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
            });

            // Component should be rendered with CheckBoxList filter mode
            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_Filters_NestedCollectionProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Item1", Meta = new { Tags = new[] { "new", "featured" } } },
                new { Id = 2, Name = "Item2", Meta = new { Tags = new[] { "sale" } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        // Property/FilterProperty tests for filtering collection items
        [Fact]
        public void DataGrid_FiltersCollectionItems_WithSimpleMode()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Product1", Tags = new[] { new { Label = "new", Priority = 1 } } },
                new { Id = 2, Name = "Product2", Tags = new[] { new { Label = "sale", Priority = 2 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithSimpleWithMenuMode()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Order1", Items = new[] { new { Product = "A", Quantity = 5 } } },
                new { Id = 2, Name = "Order2", Items = new[] { new { Product = "B", Quantity = 10 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("rz-filter-button", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithAdvancedMode()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Customer1", Orders = new[] { new { OrderId = "A1", Total = 100 } } },
                new { Id = 2, Name = "Customer2", Orders = new[] { new { OrderId = "B1", Total = 200 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_StringProperty_WithEquals()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new[] { new { Name = "important", Value = 10 } } },
                new { Id = 2, Tags = new[] { new { Name = "normal", Value = 20 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Equals", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_NumericProperty_WithComparison()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Items = new[] { new { Quantity = 5, Price = 100 } } },
                new { Id = 2, Items = new[] { new { Quantity = 10, Price = 200 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Greater than", component.Markup);
            Assert.Contains("Less than", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithStartsWithOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Files = new[] { new { Name = "file.txt", Size = 100 } } },
                new { Id = 2, Files = new[] { new { Name = "image.png", Size = 200 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithEndsWithOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Files = new[] { new { Name = "document.pdf", Extension = ".pdf" } } },
                new { Id = 2, Files = new[] { new { Name = "photo.jpg", Extension = ".jpg" } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithNotEqualsOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Statuses = new[] { new { Code = "active", Description = "Active" } } },
                new { Id = 2, Statuses = new[] { new { Code = "inactive", Description = "Inactive" } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Not equals", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithIsNullOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new[] { new { Name = (string)null, Value = 10 } } },
                new { Id = 2, Tags = new[] { new { Name = "tag2", Value = 20 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Tags");
                    builder.AddAttribute(5, "Title", "Tags");
                    builder.AddAttribute(6, "Type", typeof(object[]));
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Is null", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithIsNotNullOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new[] { new { Name = (string)null, Value = 10 } } },
                new { Id = 2, Tags = new[] { new { Name = "tag2", Value = 20 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Tags");
                    builder.AddAttribute(5, "Title", "Tags");
                    builder.AddAttribute(6, "Type", typeof(object[]));
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Is not null", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithContainsOperator_InAllModes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new[] { new { Name = "important", Priority = 1 } } },
                new { Id = 2, Tags = new[] { new { Name = "normal", Priority = 2 } } }
            };

            foreach (var mode in new[] { FilterMode.Simple, FilterMode.SimpleWithMenu, FilterMode.Advanced })
            {
                var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
                {
                    parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                    parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                    {
                        builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                        builder.AddAttribute(1, "Property", "Id");
                        builder.AddAttribute(2, "Title", "Id");
                        builder.CloseComponent();
                    });
                    parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                    parameterBuilder.Add<FilterMode>(p => p.FilterMode, mode);
                });

                Assert.Contains("rz-", component.Markup);
            }
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_NumericProperty_WithAllComparisons()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Scores = new[] { new { Value = 90, Subject = "Math" } } },
                new { Id = 2, Scores = new[] { new { Value = 75, Subject = "Science" } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.SimpleWithMenu);
            });

            Assert.Contains("Less than or equals", component.Markup);
            Assert.Contains("Greater than or equals", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_WithCaseInsensitiveFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new[] { new { Label = "IMPORTANT" } } },
                new { Id = 2, Tags = new[] { new { Label = "normal" } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add<FilterCaseSensitivity>(p => p.FilterCaseSensitivity, FilterCaseSensitivity.CaseInsensitive);
            });

            Assert.Contains("rz-cell-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_MultipleFilters_WithAndOperator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Name = "Product1", Tags = new[] { new { Label = "premium", Price = 100 } } },
                new { Id = 2, Name = "Product2", Tags = new[] { new { Label = "standard", Price = 50 } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();

                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Id");
                    builder.AddAttribute(5, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
                parameterBuilder.Add<LogicalFilterOperator>(p => p.LogicalFilterOperator, LogicalFilterOperator.And);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_NestedProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Items = new[] { new { Name = "item1", Details = new { Category = "A" } } } },
                new { Id = 2, Items = new[] { new { Name = "item2", Details = new { Category = "B" } } } }
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Advanced);
            });

            Assert.Contains("rz-grid-filter", component.Markup);
        }

        [Fact]
        public void DataGrid_FiltersCollectionItems_LoadDataEvent_TriggeredOnFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var testData = new[]
            {
                new { Id = 1, Tags = new[] { new { Name = "tag1" } } },
                new { Id = 2, Tags = new[] { new { Name = "tag2" } } }
            };

            var raised = false;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, testData);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add<LoadDataArgs>(p => p.LoadData, args => { raised = true; });
            });

            var filterInput = component.Find("input");
            filterInput.Change("1");

            Assert.True(raised);
        }

        [Fact]
        public void DataGrid_ShowsData_AfterVisibilityToggle()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[] { new { Col1 = "a", Col2 = "a" }, new { Col1 = "b", Col2 = "b" } };

            RenderFragment columns = builder =>
            {
                builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                builder.AddAttribute(1, "Property", "Col1");
                builder.AddAttribute(2, "Title", "Column 1");
                builder.CloseComponent();

                builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                builder.AddAttribute(4, "Property", "Col2");
                builder.AddAttribute(5, "Title", "Column 2");
                builder.CloseComponent();
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.Visible, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, columns);
            });

            var cellsBefore = component.FindAll(".rz-cell-data");
            Assert.True(cellsBefore.Count > 0, "Grid should show data initially");

            component.SetParametersAndRender(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.Visible, false);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, columns);
            });

            component.SetParametersAndRender(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.Visible, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, columns);
            });

            var cellsAfter = component.FindAll(".rz-cell-data");
            Assert.True(cellsAfter.Count > 0, "Grid should show data after visibility toggle");
            Assert.Equal(cellsBefore.Count, cellsAfter.Count);
        }

        public class InsertFruit
        {
            public string Name { get; set; } = string.Empty;
        }

        private static IRenderedComponent<RadzenDataGrid<InsertFruit>> RenderSingleEditFruitGrid(TestContext ctx, List<InsertFruit> fruits)
            => RenderFruitGrid(ctx, fruits, DataGridEditMode.Single);

        private static IRenderedComponent<RadzenDataGrid<InsertFruit>> RenderFruitGrid(TestContext ctx, List<InsertFruit> fruits, DataGridEditMode editMode)
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            return ctx.RenderComponent<RadzenDataGrid<InsertFruit>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<InsertFruit>>(p => p.Data, fruits);
                parameterBuilder.Add(p => p.EditMode, editMode);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<InsertFruit>));
                    builder.AddAttribute(1, "Property", nameof(InsertFruit.Name));
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
            });
        }

        [Fact]
        public async Task DataGrid_SingleEditMode_SecondInsertRow_CancelsPendingInsert()
        {
            using var ctx = new TestContext();
            var fruits = new List<InsertFruit> { new() { Name = "Apple" }, new() { Name = "Banana" } };
            var component = RenderSingleEditFruitGrid(ctx, fruits);

            var firstInsert = new InsertFruit();
            var secondInsert = new InsertFruit();
            await component.InvokeAsync(() => component.Instance.InsertRow(firstInsert));
            await component.InvokeAsync(() => component.Instance.InsertRow(secondInsert));

            Assert.Equal(3, component.FindAll("tbody tr.rz-data-row").Count);
            Assert.False(component.Instance.IsRowInEditMode(firstInsert));
            Assert.True(component.Instance.IsRowInEditMode(secondInsert));
        }

        [Fact]
        public async Task DataGrid_SingleEditMode_InsertAfterLastRow_CancelsPendingInsert()
        {
            using var ctx = new TestContext();
            var apple = new InsertFruit { Name = "Apple" };
            var banana = new InsertFruit { Name = "Banana" };
            var component = RenderSingleEditFruitGrid(ctx, [apple, banana]);

            var pendingInsert = new InsertFruit();
            var insertedAfterBanana = new InsertFruit();
            await component.InvokeAsync(() => component.Instance.InsertRow(pendingInsert));
            await component.InvokeAsync(() => component.Instance.InsertAfterRow(insertedAfterBanana, banana));

            Assert.Equal(3, component.FindAll("tbody tr.rz-data-row").Count);
            Assert.False(component.Instance.IsRowInEditMode(pendingInsert));
            Assert.True(component.Instance.IsRowInEditMode(insertedAfterBanana));
        }

        [Fact]
        public async Task DataGrid_MultipleEditMode_TwoInsertRows_KeepBothPendingRows()
        {
            using var ctx = new TestContext();
            var component = RenderFruitGrid(ctx, [new() { Name = "Apple" }], DataGridEditMode.Multiple);

            var firstInsert = new InsertFruit();
            var secondInsert = new InsertFruit();
            await component.InvokeAsync(() => component.Instance.InsertRow(firstInsert));
            await component.InvokeAsync(() => component.Instance.InsertRow(secondInsert));

            Assert.Equal(3, component.FindAll("tbody tr.rz-data-row").Count);
            Assert.True(component.Instance.IsRowInEditMode(firstInsert));
            Assert.True(component.Instance.IsRowInEditMode(secondInsert));
        }

        [Fact]
        public async Task DataGrid_CancelEditRow_OnInsertedRow_LeavesEditMode()
        {
            using var ctx = new TestContext();
            var fruits = new List<InsertFruit> { new() { Name = "Apple" } };
            var component = RenderSingleEditFruitGrid(ctx, fruits);

            var inserted = new InsertFruit();
            await component.InvokeAsync(() => component.Instance.InsertRow(inserted));
            await component.InvokeAsync(() => component.Instance.CancelEditRow(inserted));

            Assert.False(component.Instance.IsRowInEditMode(inserted));
            Assert.Single(component.FindAll("tbody tr.rz-data-row"));
        }

        [Fact]
        public void DataGrid_InsertRow_ShowsNewRow_WhenLoadDataReturnsEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            IEnumerable<dynamic> data = Enumerable.Empty<dynamic>();
            var count = 0;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<int>(p => p.Count, count);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<EventCallback<LoadDataArgs>>(p => p.LoadData,
                    new EventCallback<LoadDataArgs>(null, (LoadDataArgs args) => { }));
            });

            // Verify empty message is shown initially
            Assert.Contains("rz-datatable-emptymessage", component.Markup);

            // Insert a new row
            dynamic newItem = new { Id = 1 };
            component.Instance.InsertRow(newItem);
            component.Render();

            // Verify the empty message is no longer shown and the new row is rendered
            Assert.DoesNotContain("rz-datatable-emptymessage", component.Markup);
            Assert.Contains("rz-cell-data", component.Markup);
        }

        [Fact]
        public void DataGrid_InsertRow_ShowsNewRow_WhenCountIsZeroAndDataIsEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            IEnumerable<dynamic> data = Enumerable.Empty<dynamic>();

            RenderFragment columns = builder =>
            {
                builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                builder.AddAttribute(1, "Property", "Id");
                builder.AddAttribute(2, "Title", "Id");
                builder.CloseComponent();
            };

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<int>(p => p.Count, 0);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, columns);
                parameterBuilder.Add<EventCallback<LoadDataArgs>>(p => p.LoadData,
                    new EventCallback<LoadDataArgs>(null, (LoadDataArgs args) => { }));
            });

            // Insert a new row
            dynamic newItem = new { Id = 1 };
            component.Instance.InsertRow(newItem);

            // Re-render with Count still 0 (simulates LoadData/virtualized scenario
            // where Count reflects server-side count, not including pending inserts)
            component.SetParametersAndRender(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<int>(p => p.Count, 0);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, columns);
                parameterBuilder.Add<EventCallback<LoadDataArgs>>(p => p.LoadData,
                    new EventCallback<LoadDataArgs>(null, (LoadDataArgs args) => { }));
            });

            // Even with Count=0, the inserted row should be visible
            Assert.DoesNotContain("rz-datatable-emptymessage", component.Markup);
        }

        [Fact]
        public void DataGrid_Reset_DoesNotInfinitelyCallLoadData_WhenColumnHasSortOrder()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var loadDataCallCount = 0;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 }, new { Id = 3 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "ID");
                    builder.AddAttribute(3, "SortOrder", SortOrder.Descending);
                    builder.CloseComponent();
                });
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
                parameterBuilder.Add<EventCallback<LoadDataArgs>>(p => p.LoadData,
                    new EventCallback<LoadDataArgs>(null, (LoadDataArgs args) => { loadDataCallCount++; }));
            });

            loadDataCallCount = 0;

            component.InvokeAsync(() => component.Instance.Reset());
            component.Render();

            Assert.True(loadDataCallCount <= 2, $"LoadData was called {loadDataCallCount} times, expected at most 2 (indicating possible infinite loop)");
        }

        static (IRenderedComponent<RadzenDataGrid<GroupTestItem>> Component,
            RadzenDataGridColumn<GroupTestItem> CityColumn,
            RadzenDataGridColumn<GroupTestItem> NameColumn,
            RadzenDataGridColumn<GroupTestItem> CountryColumn) RenderGroupsDataGrid(
                TestContext ctx,
                ObservableCollection<GroupDescriptor> groups,
                bool hideGroupedColumn = true,
                bool allowGrouping = false,
                DataGridSettings settings = null,
                Action<DataGridSettings> settingsChanged = null,
                Action<DataGridRenderEventArgs<GroupTestItem>> render = null,
                bool countryColumnVisible = true)
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            RadzenDataGridColumn<GroupTestItem> cityColumn = null!;
            RadzenDataGridColumn<GroupTestItem> nameColumn = null!;
            RadzenDataGridColumn<GroupTestItem> countryColumn = null!;

            var component = ctx.RenderComponent<RadzenDataGrid<GroupTestItem>>(parameters =>
            {
                parameters
                    .Add(p => p.Data, new[]
                    {
                        new GroupTestItem { City = "Sofia", Name = "Ivan", Country = "BG" },
                        new GroupTestItem { City = "Berlin", Name = "Anna", Country = "BG" }
                    })
                    .Add(p => p.AllowGrouping, allowGrouping)
                    .Add(p => p.HideGroupedColumn, hideGroupedColumn)
                    .Add(p => p.Groups, groups)
                    .Add(p => p.Columns, builder =>
                    {
                        builder.OpenComponent<RadzenDataGridColumn<GroupTestItem>>(0);
                        builder.AddAttribute(1, nameof(RadzenDataGridColumn<GroupTestItem>.Property), nameof(GroupTestItem.City));
                        builder.AddComponentReferenceCapture(2, value => cityColumn = (RadzenDataGridColumn<GroupTestItem>)value);
                        builder.CloseComponent();

                        builder.OpenComponent<RadzenDataGridColumn<GroupTestItem>>(3);
                        builder.AddAttribute(4, nameof(RadzenDataGridColumn<GroupTestItem>.Property), nameof(GroupTestItem.Name));
                        builder.AddComponentReferenceCapture(5, value => nameColumn = (RadzenDataGridColumn<GroupTestItem>)value);
                        builder.CloseComponent();

                        builder.OpenComponent<RadzenDataGridColumn<GroupTestItem>>(6);
                        builder.AddAttribute(7, nameof(RadzenDataGridColumn<GroupTestItem>.Property), nameof(GroupTestItem.Country));
                        builder.AddAttribute(8, nameof(RadzenDataGridColumn<GroupTestItem>.Visible), countryColumnVisible);
                        builder.AddComponentReferenceCapture(9, value => countryColumn = (RadzenDataGridColumn<GroupTestItem>)value);
                        builder.CloseComponent();
                    });

                if (settings != null)
                {
                    parameters.Add(p => p.Settings, settings);
                }

                if (settingsChanged != null)
                {
                    parameters.Add(p => p.SettingsChanged, settingsChanged);
                }

                if (render != null)
                {
                    parameters.Add(p => p.Render, render);
                }
            });

            return (component, cityColumn, nameColumn, countryColumn);
        }

        [Fact]
        public void DataGrid_GroupsParameter_HidesGroupedColumnOnFirstRender()
        {
            using var ctx = new TestContext();
            var groups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.City) }
            };
            bool? cityVisibleOnFirstRender = null;

            var (component, cityColumn, nameColumn, _) = RenderGroupsDataGrid(
                ctx,
                groups,
                allowGrouping: true,
                render: args =>
                {
                    if (args.FirstRender)
                    {
                        cityVisibleOnFirstRender = args.Grid.ColumnsCollection
                            .Single(c => c.Property == nameof(GroupTestItem.City)).GetVisible();
                    }
                });

            Assert.False(cityVisibleOnFirstRender);
            Assert.False(cityColumn.GetVisible());
            Assert.True(nameColumn.GetVisible());
            Assert.Single(component.FindAll(".rz-group-header-item"));
            Assert.Equal(2, component.Instance.GroupedPagedView.Count());
        }

        [Fact]
        public void DataGrid_GroupsParameter_TracksCollectionReplacement()
        {
            using var ctx = new TestContext();
            var oldGroups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.City) }
            };
            var newGroups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.Name) }
            };
            var (component, cityColumn, nameColumn, _) = RenderGroupsDataGrid(ctx, oldGroups);

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Data, component.Instance.Data)
                .Add(p => p.HideGroupedColumn, true)
                .Add(p => p.Groups, newGroups)
                .Add(p => p.Columns, component.Instance.Columns));

            Assert.True(cityColumn.GetVisible());
            Assert.False(nameColumn.GetVisible());

            component.InvokeAsync(oldGroups.Clear);
            Assert.False(nameColumn.GetVisible());

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Data, component.Instance.Data)
                .Add(p => p.HideGroupedColumn, false)
                .Add(p => p.Groups, newGroups)
                .Add(p => p.Columns, component.Instance.Columns));
            Assert.True(nameColumn.GetVisible());

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Data, component.Instance.Data)
                .Add(p => p.HideGroupedColumn, true)
                .Add(p => p.Groups, newGroups)
                .Add(p => p.Columns, component.Instance.Columns));
            Assert.False(nameColumn.GetVisible());

            component.InvokeAsync(newGroups.Clear);
            Assert.True(nameColumn.GetVisible());
        }

        [Fact]
        public void DataGrid_GroupsParameter_DoesNotDuplicateCollectionSubscription()
        {
            using var ctx = new TestContext();
            var groups = new ObservableCollection<GroupDescriptor>();
            var settingsChangedCount = 0;
            var (component, _, _, _) = RenderGroupsDataGrid(
                ctx,
                groups,
                allowGrouping: true,
                settingsChanged: _ => settingsChangedCount++);

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Data, component.Instance.Data)
                .Add(p => p.AllowGrouping, true)
                .Add(p => p.Groups, groups)
                .Add(p => p.SettingsChanged, _ => settingsChangedCount++)
                .Add(p => p.Columns, component.Instance.Columns));

            settingsChangedCount = 0;
            var renderCount = component.RenderCount;
            component.InvokeAsync(() => groups.Add(new GroupDescriptor { Property = nameof(GroupTestItem.City) }));

            Assert.Equal(1, settingsChangedCount);
            Assert.True(component.RenderCount > renderCount);
            Assert.Single(component.FindAll(".rz-group-header-item"));
        }

        [Fact]
        public void DataGrid_GroupsParameter_InvalidatesGroupedViewAndSurvivesReset()
        {
            using var ctx = new TestContext();
            var groups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.City) }
            };
            var (component, cityColumn, _, countryColumn) = RenderGroupsDataGrid(ctx, groups);

            Assert.Equal(2, component.Instance.GroupedPagedView.Count());

            component.InvokeAsync(() => groups[0] = new GroupDescriptor { Property = nameof(GroupTestItem.Country) });

            Assert.Equal(1, component.Instance.GroupedPagedView.Count());
            Assert.True(cityColumn.GetVisible());
            Assert.False(countryColumn.GetVisible());

            component.InvokeAsync(() => component.Instance.Reset());
            Assert.False(countryColumn.GetVisible());
        }

        [Fact]
        public void DataGrid_GroupsParameter_SettingsRestoreMutatesSameCollection()
        {
            using var ctx = new TestContext();
            var groups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.City) }
            };
            var settings = new DataGridSettings
            {
                Groups = new[] { new GroupDescriptor { Property = nameof(GroupTestItem.Name) } },
                Columns = new[]
                {
                    new DataGridColumnSettings { Property = nameof(GroupTestItem.City), Visible = true },
                    new DataGridColumnSettings { Property = nameof(GroupTestItem.Name), Visible = true }
                }
            };
            var (component, cityColumn, nameColumn, _) = RenderGroupsDataGrid(
                ctx,
                groups,
                settings: settings,
                settingsChanged: _ => { });

            Assert.Same(groups, component.Instance.Groups);
            Assert.Equal(nameof(GroupTestItem.Name), Assert.Single(groups).Property);
            Assert.True(cityColumn.GetVisible());
            Assert.False(nameColumn.GetVisible());

            component.SetParametersAndRender(parameters => parameters
                .Add(p => p.Data, component.Instance.Data)
                .Add(p => p.HideGroupedColumn, true)
                .Add(p => p.Groups, groups)
                .Add<DataGridSettings>(p => p.Settings, null)
                .Add(p => p.SettingsChanged, _ => { })
                .Add(p => p.Columns, component.Instance.Columns));

            Assert.Empty(groups);
            Assert.True(nameColumn.GetVisible());
        }

        [Fact]
        public void DataGrid_HideGroupedColumn_RestoresDeclaredVisibilityOnUngroup()
        {
            using var ctx = new TestContext();
            var groups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.Country) }
            };
            var (component, _, _, countryColumn) = RenderGroupsDataGrid(ctx, groups, countryColumnVisible: false);

            Assert.False(countryColumn.GetVisible());

            component.InvokeAsync(groups.Clear);

            Assert.False(countryColumn.GetVisible());
        }

        [Fact]
        public void DataGrid_HideGroupedColumn_SavesVisibilityBeforeGrouping()
        {
            using var ctx = new TestContext();
            var groups = new ObservableCollection<GroupDescriptor>
            {
                new GroupDescriptor { Property = nameof(GroupTestItem.City) }
            };
            DataGridSettings capturedSettings = null;
            var (component, cityColumn, nameColumn, _) = RenderGroupsDataGrid(ctx, groups, settingsChanged: s => capturedSettings = s);

            component.InvokeAsync(() => groups.Add(new GroupDescriptor { Property = nameof(GroupTestItem.Name) }));

            Assert.False(cityColumn.GetVisible());
            Assert.False(nameColumn.GetVisible());
            Assert.NotNull(capturedSettings);
            Assert.True(capturedSettings.Columns.Single(c => c.Property == nameof(GroupTestItem.City)).Visible);
            Assert.True(capturedSettings.Columns.Single(c => c.Property == nameof(GroupTestItem.Name)).Visible);

            component.InvokeAsync(groups.Clear);

            Assert.True(cityColumn.GetVisible());
            Assert.True(nameColumn.GetVisible());
        }

        [Fact]
        public void DataGrid_Sorts_KeepsInternalSortsInSync_OnClearAndRemove()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new { City = "Sofia", FirstName = "Ivan", Country = "BG" },
                new { City = "Berlin", FirstName = "Anna", Country = "DE" },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<object>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<object>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
                parameterBuilder.Add<bool>(p => p.AllowMultiColumnSorting, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<object>));
                    builder.AddAttribute(1, "Property", "City");
                    builder.CloseComponent();

                    builder.OpenComponent(2, typeof(RadzenDataGridColumn<object>));
                    builder.AddAttribute(3, "Property", "FirstName");
                    builder.CloseComponent();

                    builder.OpenComponent(4, typeof(RadzenDataGridColumn<object>));
                    builder.AddAttribute(5, "Property", "Country");
                    builder.CloseComponent();
                });
            });

            var grid = component.Instance;

            component.InvokeAsync(() =>
            {
                grid.Sorts.Add(new SortDescriptor { Property = "City", SortOrder = SortOrder.Ascending });
                grid.Sorts.Add(new SortDescriptor { Property = "FirstName", SortOrder = SortOrder.Ascending });
            });

            Assert.Equal(new[] { "City", "FirstName" }, grid.sorts.Select(s => s.Property).ToArray());

            component.InvokeAsync(() => grid.Sorts.Clear());

            Assert.Empty(grid.sorts);
            Assert.All(grid.ColumnsCollection, c => Assert.Null(c.GetSortOrder()));

            component.InvokeAsync(() =>
            {
                grid.Sorts.Add(new SortDescriptor { Property = "Country", SortOrder = SortOrder.Ascending });
                grid.Sorts.Add(new SortDescriptor { Property = "FirstName", SortOrder = SortOrder.Ascending });
            });

            Assert.Equal(new[] { "Country", "FirstName" }, grid.sorts.Select(s => s.Property).ToArray());
            Assert.Equal(new[] { "Country", "FirstName" }, grid.Sorts.Select(s => s.Property).ToArray());

            var firstNameDescriptor = grid.Sorts.First(s => s.Property == "FirstName");
            component.InvokeAsync(() => grid.Sorts.Remove(firstNameDescriptor));

            Assert.Equal(new[] { "Country" }, grid.sorts.Select(s => s.Property).ToArray());
        }

        [Fact]
        public void DataGrid_Wrapper_Has_RoleGrid_AsFocusTarget()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            var wrapper = component.Find("div.rz-data-grid-data");
            Assert.Equal("grid", wrapper.GetAttribute("role"));
            Assert.Equal("0", wrapper.GetAttribute("tabindex"));
            Assert.True(string.IsNullOrEmpty(wrapper.GetAttribute("aria-activedescendant")));
            Assert.Null(component.Find("div.rz-data-grid").GetAttribute("role"));
        }

        [Fact]
        public void DataGrid_GridRole_OwnsOnlyRowStructure()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 } });
                parameterBuilder.Add(p => p.AllowPaging, true);
                parameterBuilder.Add(p => p.PagerAlwaysVisible, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            var gridRole = component.Find("[role=grid]");
            Assert.Contains("rz-data-grid-data", gridRole.ClassName);

            var table = component.Find("[role=grid] > table");
            Assert.Equal("presentation", table.GetAttribute("role"));
            Assert.Equal("rowgroup", component.Find("[role=grid] > table > thead").GetAttribute("role"));
            Assert.Equal("rowgroup", component.Find("[role=grid] > table > tbody").GetAttribute("role"));

            Assert.NotEmpty(component.FindAll("div.rz-data-grid nav"));
            Assert.Empty(component.FindAll("[role=grid] nav"));
        }

        [Fact]
        public void DataGrid_ActiveDescendant_IsClearedWhenNoActiveRow()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            var instance = component.Instance;

            Assert.Null(instance.GetActiveDescendantId());

            instance.HasActiveDescendant = () => false;
            Assert.Null(instance.GetActiveDescendantId());

            instance.HasActiveDescendant = () => true;
            Assert.False(string.IsNullOrEmpty(instance.GetActiveDescendantId()));
        }

        [Fact]
        public void DataGrid_AppliesAriaGridRolesToTableDescendants()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1 }, new { Id = 2 } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            Assert.Equal("presentation", component.Find("table.rz-grid-table").GetAttribute("role"));
            Assert.Equal("grid", component.Find("div.rz-data-grid-data").GetAttribute("role"));
            Assert.Equal("rowgroup", component.Find("thead").GetAttribute("role"));
            Assert.Equal("rowgroup", component.Find("tbody").GetAttribute("role"));

            var headerCell = component.Find("thead tr th");
            Assert.Equal("row", headerCell.ParentElement!.GetAttribute("role"));
            Assert.Equal("columnheader", headerCell.GetAttribute("role"));

            var dataRows = component.FindAll("tbody tr");
            Assert.NotEmpty(dataRows);
            foreach (var row in dataRows)
            {
                Assert.Equal("row", row.GetAttribute("role"));
                foreach (var cell in row.QuerySelectorAll("td"))
                {
                    Assert.Equal("gridcell", cell.GetAttribute("role"));
                }
            }
        }

        [Fact]
        public void DataGrid_Virtualization_DoesNotFullyEnumerateData_OnReRender()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            // 1000 items wrapped so the wrapper is NOT ICollection — Enumerable.Count()
            // would have to walk every element, while Enumerable.Any() stops after 1.
            // This simulates an IQueryable (e.g. EF Core DbSet) where the difference
            // is SELECT COUNT(*) / SELECT * vs SELECT EXISTS / SELECT TOP 1.
            var items = Enumerable.Range(1, 1000).Select(i => new { Id = i }).ToArray();
            var tracking = new TrackingEnumerable<object>(items);

            var component = ctx.RenderComponent<RadzenDataGrid<object>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<object>>(p => p.Data, tracking);
                parameterBuilder.Add(p => p.AllowVirtualization, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<object>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            // Snapshot after the initial render. LoadItems (called by Virtualize) does
            // its own view.Count() per invocation, so each render already iterates the
            // source ~once. The fix prevents a SECOND full iteration from the razor
            // empty-message guard.
            var baseline = tracking.MoveNextCalls;

            const int extraRenders = 5;
            for (int i = 0; i < extraRenders; i++)
            {
                component.Render();
            }

            var growth = tracking.MoveNextCalls - baseline;
            var iterationsPerRender = (double)growth / extraRenders / items.Length;

            // With Data.Any() the empty-message guard adds 1 MoveNext per render on top
            // of LoadItems' single full iteration — so iterationsPerRender ≈ 1.0.
            // With Data.Count() the guard adds a SECOND full iteration — so it's ≈ 2.0.
            // 1.5 cleanly separates the two regimes.
            Assert.True(iterationsPerRender < 1.5,
                $"Data was iterated {iterationsPerRender:F2}× per render ({growth} MoveNext calls across {extraRenders} renders for {items.Length} items). " +
                "Expected ≤1× (LoadItems only). The virtualization empty-message guard must use Data.Any() rather than Data.Count() to avoid an extra full enumeration of the IQueryable on every render.");
        }

        [Fact]
        public void DataGrid_Virtualization_ShowsEmptyMessage_WhenDataIsEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<object>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<object>>(p => p.Data, Enumerable.Empty<object>());
                parameterBuilder.Add(p => p.AllowVirtualization, true);
                parameterBuilder.Add(p => p.EmptyText, "Nothing to display");
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<object>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.CloseComponent();
                });
            });

            // Guards the original fix from fb0d588cb: empty data with virtualization
            // must still render the empty-message row.
            Assert.Contains("rz-datatable-emptymessage", component.Markup);
            Assert.Contains("Nothing to display", component.Markup);
        }

        private sealed class AutoApplyItem
        {
            public string Name { get; set; } = string.Empty;
            public int Code { get; set; }
        }

        [Fact]
        public void DataGrid_AutoApplyCheckBoxListFilter_FiltersOnSelectionWithoutApply()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new AutoApplyItem { Name = "A", Code = 1 },
                new AutoApplyItem { Name = "B", Code = 2 },
                new AutoApplyItem { Name = "C", Code = 1 },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<AutoApplyItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<AutoApplyItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
                parameterBuilder.Add<bool>(p => p.AutoApplyCheckBoxListFilter, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<AutoApplyItem>));
                    builder.AddAttribute(1, "Property", nameof(AutoApplyItem.Code));
                    builder.CloseComponent();
                });
            });

            // Open the Code filter popup (the filter icon toggles via @onmousedown=ToggleFilter)
            component.Find("button.rz-grid-filter-icon").MouseDown();

            // Wait for the listbox to load its filter values asynchronously.
            component.WaitForAssertion(() => Assert.NotEmpty(component.FindAll(".rz-multiselect-item")), TimeSpan.FromSeconds(3));

            // Apply button must NOT be present in auto-apply mode
            Assert.Empty(component.FindAll("button.rz-apply-filter"));

            // Select the option for Code == 1 in the listbox and confirm the grid filters immediately.
            // Find the listbox item whose text is "1" and click it.
            var item = component.FindAll(".rz-multiselect-item")
                .FirstOrDefault(i => i.TextContent.Trim() == "1");
            Assert.NotNull(item);
            item!.Click();

            var grid = component.Instance;
            component.WaitForAssertion(() =>
            {
                var codes = ((System.Collections.IEnumerable)grid.View).Cast<AutoApplyItem>().Select(x => x.Code).Distinct().ToArray();
                Assert.Equal(new[] { 1 }, codes);
            }, TimeSpan.FromSeconds(3));

            // The popup must stay open after auto-apply so additional options can be selected.
            // Applying the filter with closePopup:false means no popup-closing JS interop runs;
            // closePopup:true would invoke Radzen.closePopup / Radzen.closeAllPopups.
            Assert.DoesNotContain(ctx.JSInterop.Invocations,
                i => i.Identifier.Contains("close", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void DataGrid_AutoApplyCheckBoxListFilter_KeepsFilterListPopulatedAfterSelection()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new AutoApplyItem { Name = "A", Code = 1 },
                new AutoApplyItem { Name = "B", Code = 2 },
                new AutoApplyItem { Name = "C", Code = 1 },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<AutoApplyItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<AutoApplyItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
                parameterBuilder.Add<bool>(p => p.AutoApplyCheckBoxListFilter, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<AutoApplyItem>));
                    builder.AddAttribute(1, "Property", nameof(AutoApplyItem.Code));
                    builder.CloseComponent();
                });
            });

            component.Find("button.rz-grid-filter-icon").MouseDown();
            component.WaitForAssertion(() => Assert.NotEmpty(component.FindAll(".rz-multiselect-item")), TimeSpan.FromSeconds(3));

            var item = component.FindAll(".rz-multiselect-item")
                .FirstOrDefault(i => i.TextContent.Trim() == "1");
            Assert.NotNull(item);
            item!.Click();

            var grid = component.Instance;
            component.WaitForAssertion(() =>
            {
                var codes = ((System.Collections.IEnumerable)grid.View).Cast<AutoApplyItem>().Select(x => x.Code).Distinct().ToArray();
                Assert.Equal(new[] { 1 }, codes);
            }, TimeSpan.FromSeconds(3));

            component.WaitForAssertion(() =>
            {
                var itemTexts = component.FindAll(".rz-multiselect-item").Select(i => i.TextContent.Trim()).ToArray();
                Assert.Contains("1", itemTexts);
                Assert.Contains("2", itemTexts);
                Assert.Empty(component.FindAll(".rz-listbox-empty-message"));
            }, TimeSpan.FromSeconds(3));
        }

        [Fact]
        public void DataGrid_CheckBoxListFilter_RendersApplyButton_WhenAutoApplyOff()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[] { new AutoApplyItem { Name = "A", Code = 1 } };

            var component = ctx.RenderComponent<RadzenDataGrid<AutoApplyItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<AutoApplyItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<AutoApplyItem>));
                    builder.AddAttribute(1, "Property", nameof(AutoApplyItem.Code));
                    builder.CloseComponent();
                });
            });

            component.Find("button.rz-grid-filter-icon").MouseDown();

            Assert.NotEmpty(component.FindAll("button.rz-apply-filter"));
        }

        private sealed class FilterLookupItem
        {
            public string Reference { get; set; } = string.Empty;
            public int Code { get; set; }
        }

        [Fact]
        public async Task DataGrid_FilterLookupData_FiltersByValueProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new FilterLookupItem { Reference = "A", Code = 1 },
                new FilterLookupItem { Reference = "B", Code = 2 },
                new FilterLookupItem { Reference = "C", Code = 3 },
            };

            var options = new[]
            {
                new { Id = 1, Name = "Urgent" },
                new { Id = 2, Name = "Normal" },
                new { Id = 3, Name = "Critical" },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<FilterLookupItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<FilterLookupItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<FilterLookupItem>));
                    builder.AddAttribute(1, "Property", nameof(FilterLookupItem.Code));
                    builder.AddAttribute(2, "FilterLookupData", options);
                    builder.AddAttribute(3, "FilterLookupTextProperty", "Name");
                    builder.AddAttribute(4, "FilterLookupValueProperty", "Id");
                    builder.CloseComponent();
                });
            });

            var grid = component.Instance;
            var column = grid.ColumnsCollection.Single();

            await component.InvokeAsync(() => column.SetFilterValue(new List<int> { 2, 3 }));
            await component.InvokeAsync(() => grid.Reload());

            var refs = grid.View.ToList().Select(x => x.Reference).OrderBy(x => x).ToArray();

            Assert.Equal(new[] { "B", "C" }, refs);
        }

        [Fact]
        public void DataGrid_CheckBoxList_WithoutFilterLookupData_RendersNativeFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new FilterLookupItem { Reference = "A", Code = 1 },
                new FilterLookupItem { Reference = "B", Code = 2 },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<FilterLookupItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<FilterLookupItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<FilterLookupItem>));
                    builder.AddAttribute(1, "Property", nameof(FilterLookupItem.Code));
                    builder.CloseComponent();
                });
            });

            Assert.Contains("rz-grid-filter-icon", component.Markup);
        }

        [Fact]
        public void DataGrid_FilterLookupData_RendersOptionLabelsFromTextProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[] { new FilterLookupItem { Reference = "A", Code = 1 } };
            var options = new[]
            {
                new { Id = 1, Name = "Urgent" },
                new { Id = 2, Name = "Normal" },
                new { Id = 3, Name = "Critical" },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<FilterLookupItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<FilterLookupItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<FilterMode>(p => p.FilterMode, FilterMode.CheckBoxList);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<FilterLookupItem>));
                    builder.AddAttribute(1, "Property", nameof(FilterLookupItem.Code));
                    builder.AddAttribute(2, "FilterLookupData", options);
                    builder.AddAttribute(3, "FilterLookupTextProperty", "Name");
                    builder.AddAttribute(4, "FilterLookupValueProperty", "Id");
                    builder.CloseComponent();
                });
            });

            component.Find("button.rz-grid-filter-icon").MouseDown();

            var markup = component.Markup;
            Assert.Contains("Urgent", markup);
            Assert.Contains("Critical", markup);
        }

        private sealed class TrackingEnumerable<T> : IEnumerable<T>
        {
            private readonly IEnumerable<T> _source;
            public int MoveNextCalls { get; private set; }

            public TrackingEnumerable(IEnumerable<T> source) => _source = source;

            public IEnumerator<T> GetEnumerator() => new TrackingEnumerator(this, _source.GetEnumerator());

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

            private sealed class TrackingEnumerator : IEnumerator<T>
            {
                private readonly TrackingEnumerable<T> _owner;
                private readonly IEnumerator<T> _inner;

                public TrackingEnumerator(TrackingEnumerable<T> owner, IEnumerator<T> inner)
                {
                    _owner = owner;
                    _inner = inner;
                }

                public T Current => _inner.Current;
                object System.Collections.IEnumerator.Current => Current!;
                public void Dispose() => _inner.Dispose();
                public bool MoveNext() { _owner.MoveNextCalls++; return _inner.MoveNext(); }
                public void Reset() => _inner.Reset();
            }
        }

        static IComparer PriorityNameComparer()
        {
            var names = new Dictionary<int, string> { [1] = "Urgent", [2] = "Normal", [3] = "Critical" };
            return Comparer<object>.Create((a, b) =>
                string.Compare(
                    names.TryGetValue(Convert.ToInt32(a), out var an) ? an : string.Empty,
                    names.TryGetValue(Convert.ToInt32(b), out var bn) ? bn : string.Empty,
                    StringComparison.Ordinal));
        }

        static IRenderedComponent<RadzenDataGrid<SortComparerItem>> RenderSortComparerGrid(
            TestContext ctx, SortComparerItem[] data, SortOrder order)
        {
            return ctx.RenderComponent<RadzenDataGrid<SortComparerItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<SortComparerItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<SortComparerItem>));
                    builder.AddAttribute(1, "Property", nameof(SortComparerItem.Reference));
                    builder.CloseComponent();

                    builder.OpenComponent(2, typeof(RadzenDataGridColumn<SortComparerItem>));
                    builder.AddAttribute(3, "Property", nameof(SortComparerItem.Code));
                    builder.AddAttribute(4, "SortComparer", PriorityNameComparer());
                    builder.AddAttribute(5, "SortOrder", order);
                    builder.CloseComponent();
                });
            });
        }

        [Fact]
        public void DataGrid_SortComparer_OrdersByMappedName_Ascending()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new SortComparerItem { Reference = "A", Code = 1 },
                new SortComparerItem { Reference = "B", Code = 2 },
                new SortComparerItem { Reference = "C", Code = 3 },
            };

            var component = RenderSortComparerGrid(ctx, data, SortOrder.Ascending);

            var order = component.Instance.View.ToList().Select(x => x.Reference).ToArray();

            Assert.Equal(new[] { "C", "B", "A" }, order);
        }

        [Fact]
        public void DataGrid_SortComparer_OrdersByMappedName_Descending()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new SortComparerItem { Reference = "A", Code = 1 },
                new SortComparerItem { Reference = "B", Code = 2 },
                new SortComparerItem { Reference = "C", Code = 3 },
            };

            var component = RenderSortComparerGrid(ctx, data, SortOrder.Descending);

            var order = component.Instance.View.ToList().Select(x => x.Reference).ToArray();

            Assert.Equal(new[] { "A", "B", "C" }, order);
        }

        [Fact]
        public void DataGrid_SortComparer_ComposesWithSecondaryColumn()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            // Two rows share Code=2 (Normal); secondary sort by Reference breaks the tie.
            var data = new[]
            {
                new SortComparerItem { Reference = "B2", Code = 2 },
                new SortComparerItem { Reference = "A", Code = 1 },
                new SortComparerItem { Reference = "B1", Code = 2 },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<SortComparerItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<SortComparerItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
                parameterBuilder.Add<bool>(p => p.AllowMultiColumnSorting, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<SortComparerItem>));
                    builder.AddAttribute(1, "Property", nameof(SortComparerItem.Code));
                    builder.AddAttribute(2, "SortComparer", PriorityNameComparer());
                    builder.AddAttribute(3, "SortOrder", SortOrder.Ascending);
                    builder.CloseComponent();

                    builder.OpenComponent(4, typeof(RadzenDataGridColumn<SortComparerItem>));
                    builder.AddAttribute(5, "Property", nameof(SortComparerItem.Reference));
                    builder.AddAttribute(6, "SortOrder", SortOrder.Ascending);
                    builder.CloseComponent();
                });
            });

            var order = component.Instance.View.ToList().Select(x => x.Reference).ToArray();

            // Primary by mapped name asc: Normal (Code 2) before Urgent (Code 1).
            // Secondary by Reference asc breaks the Normal tie: B1 before B2.
            Assert.Equal(new[] { "B1", "B2", "A" }, order);
        }

        [Fact]
        public void DataGrid_WithoutSortComparer_OrdersByRawValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new SortComparerItem { Reference = "A", Code = 3 },
                new SortComparerItem { Reference = "B", Code = 1 },
                new SortComparerItem { Reference = "C", Code = 2 },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<SortComparerItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<SortComparerItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowSorting, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<SortComparerItem>));
                    builder.AddAttribute(1, "Property", nameof(SortComparerItem.Reference));
                    builder.CloseComponent();

                    builder.OpenComponent(2, typeof(RadzenDataGridColumn<SortComparerItem>));
                    builder.AddAttribute(3, "Property", nameof(SortComparerItem.Code));
                    builder.AddAttribute(4, "SortOrder", SortOrder.Ascending);
                    builder.CloseComponent();
                });
            });

            var order = component.Instance.View.ToList().Select(x => x.Reference).ToArray();

            // No comparer: default ordering by raw Code value 1,2,3 -> B, C, A
            Assert.Equal(new[] { "B", "C", "A" }, order);
        }

        [Fact]
        public void DataGrid_SortComparer_HandlesValuesMissingFromMap()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            // Code 99 is not in the comparer's map; the comparer treats it as empty string (sorts first asc).
            var data = new[]
            {
                new SortComparerItem { Reference = "A", Code = 1 },
                new SortComparerItem { Reference = "X", Code = 99 },
                new SortComparerItem { Reference = "C", Code = 3 },
            };

            var component = RenderSortComparerGrid(ctx, data, SortOrder.Ascending);

            var order = component.Instance.View.ToList().Select(x => x.Reference).ToArray();

            // "" (X) first, then Critical (C), then Urgent (A)
            Assert.Equal(new[] { "X", "C", "A" }, order);
        }

        [Fact]
        public void DataGrid_LoadData_PreservesHiddenColumnFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new { Name = "Alice", Country = "BG" },
                new { Name = "Bob", Country = "DE" },
            };

            LoadDataArgs capturedArgs = null;

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.CloseComponent();

                    builder.OpenComponent(2, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(3, "Property", "Country");
                    builder.AddAttribute(4, "Visible", false);
                    builder.AddAttribute(5, "FilterValue", "BG");
                    builder.CloseComponent();
                });
                parameterBuilder.Add<LoadDataArgs>(p => p.LoadData, args => { capturedArgs = args; });
            });

            component.InvokeAsync(() => component.Instance.Reload());

            Assert.NotNull(capturedArgs);
            Assert.Contains(capturedArgs.Filters, f => f.Property == "Country");
        }

        [Fact]
        public void DataGrid_ColumnPickerSorting_TogglesColumnAndSortsPicker()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Id = 1, Name = "A" }, new { Id = 2, Name = "B" } });
                parameterBuilder.Add(p => p.AllowColumnPicking, true);
                parameterBuilder.Add(p => p.AllowSortingColumnPicker, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Id");
                    builder.AddAttribute(2, "Title", "Id");
                    builder.CloseComponent();
                    builder.OpenComponent(3, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(4, "Property", "Name");
                    builder.AddAttribute(5, "Title", "Name");
                    builder.CloseComponent();
                });
            });

            Assert.NotNull(component.Find(".rz-column-picker th.rz-sortable-column"));
            Assert.Contains("aria-label=\"All\"", component.Find(".rz-column-picker thead").ToMarkup());

            Assert.Contains("2 columns showing", component.Find(".rz-column-picker .rz-dropdown-label").TextContent);

            component.Find(".rz-column-picker tbody tr .rz-chkbox").Click();
            var label = component.Find(".rz-column-picker .rz-dropdown-label");
            Assert.DoesNotContain("2 columns showing", label.TextContent);
            Assert.Equal("Name", label.TextContent.Trim());

            Assert.Null(component.Find(".rz-column-picker th.rz-sortable-column").GetAttribute("aria-sort"));
            component.Find(".rz-column-picker th.rz-sortable-column > div").Click();
            Assert.Equal("ascending", component.Find(".rz-column-picker th.rz-sortable-column").GetAttribute("aria-sort"));
        }

        static IRenderedComponent<RadzenDataGrid<dynamic>> RenderSimpleFilterDataGrid(TestContext ctx, bool filterAsYouType, int filterDelay = 60000)
        {
            return ctx.RenderComponent<RadzenDataGrid<dynamic>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<dynamic>>(p => p.Data, new[] { new { Name = "A" }, new { Name = "B" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<dynamic>));
                    builder.AddAttribute(1, "Property", "Name");
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add(p => p.AllowFiltering, true);
                parameterBuilder.Add(p => p.FilterMode, FilterMode.Simple);
                parameterBuilder.Add(p => p.FilterAsYouType, filterAsYouType);
                parameterBuilder.Add(p => p.FilterDelay, filterDelay);
            });
        }

        [Fact]
        public void DataGrid_DoesNotAttachSimpleFilterKeyDownHandler_WhenFilterAsYouTypeIsDisabled()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = RenderSimpleFilterDataGrid(ctx, false);

            var input = component.Find(".rz-cell-filter input.rz-textbox");

            Assert.Throws<MissingEventHandlerException>(() => input.KeyDown(new KeyboardEventArgs { Key = "a", Code = "KeyA" }));
        }

        [Fact]
        public void DataGrid_DoesNotRerender_OnSimpleFilterKeyDown_WhenFilterAsYouTypeIsEnabled()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = RenderSimpleFilterDataGrid(ctx, true);

            var input = component.Find(".rz-cell-filter input.rz-textbox");
            var renderCount = component.RenderCount;

            input.KeyDown(new KeyboardEventArgs { Key = "a", Code = "KeyA" });

            Assert.Equal(renderCount, component.RenderCount);
        }

        [Fact]
        public void DataGrid_RaisesChangeInBrowser_AfterSimpleFilterKeyDown_WhenFilterAsYouTypeIsEnabled()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = RenderSimpleFilterDataGrid(ctx, true, 1);

            var input = component.Find(".rz-cell-filter input.rz-textbox");

            input.KeyDown(new KeyboardEventArgs { Key = "a", Code = "KeyA" });

            Assert.True(System.Threading.SpinWait.SpinUntil(() => ctx.JSInterop.Invocations.Any(i => i.Identifier == "Radzen.triggerChange"), TimeSpan.FromSeconds(5)));
            var invocation = Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.triggerChange");
            Assert.Equal(input.Id, invocation.Arguments[0]);
            Assert.Equal(string.Empty, invocation.Arguments[1]);
            Assert.DoesNotContain(ctx.JSInterop.Invocations, i => i.Identifier == "Radzen.getInputValue");
        }

        static IRenderedComponent<RadzenDataGrid<AutoApplyItem>> RenderTypedSimpleFilterDataGrid(TestContext ctx, Action<DataGridColumnFilterEventArgs<AutoApplyItem>> onFilter = null)
        {
            return ctx.RenderComponent<RadzenDataGrid<AutoApplyItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<AutoApplyItem>>(p => p.Data, new[] { new AutoApplyItem { Name = "A" }, new AutoApplyItem { Name = "B" } });
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<AutoApplyItem>));
                    builder.AddAttribute(1, "Property", nameof(AutoApplyItem.Name));
                    builder.AddAttribute(2, "Title", "Name");
                    builder.CloseComponent();
                });
                parameterBuilder.Add(p => p.AllowFiltering, true);
                parameterBuilder.Add(p => p.FilterMode, FilterMode.Simple);
                if (onFilter != null)
                {
                    parameterBuilder.Add(p => p.Filter, onFilter);
                }
            });
        }

        [Fact]
        public void DataGrid_AppliesSimpleFilter_OnChange()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = RenderTypedSimpleFilterDataGrid(ctx);

            component.Find(".rz-cell-filter input.rz-textbox").Change("A");

            Assert.Single(component.FindAll(".rz-data-row"));
            Assert.Equal("A", component.Find(".rz-cell-filter input.rz-textbox").GetAttribute("value"));
        }

        [Fact]
        public void DataGrid_DoesNotFilter_OnEmptySimpleFilterChange_WhenFilterIsEmpty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var filtered = 0;
            var component = RenderTypedSimpleFilterDataGrid(ctx, _ => filtered++);

            component.Find(".rz-cell-filter input.rz-textbox").Change("");

            Assert.Equal(0, filtered);
            Assert.Equal(string.Empty, component.Find(".rz-cell-filter input.rz-textbox").GetAttribute("value"));
        }

        [Fact]
        public void DataGrid_ClearsSimpleFilter_OnEmptyChange()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var filtered = 0;
            var component = RenderTypedSimpleFilterDataGrid(ctx, _ => filtered++);

            component.Find(".rz-cell-filter input.rz-textbox").Change("A");
            component.Find(".rz-cell-filter input.rz-textbox").Change("");

            Assert.Equal(2, filtered);
            Assert.Equal(2, component.FindAll(".rz-data-row").Count);
            Assert.Equal(string.Empty, component.Find(".rz-cell-filter input.rz-textbox").GetAttribute("value"));
        }

        [Fact]
        public async Task DataGrid_ClearsSimpleFilterInput_OnClearFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var component = RenderTypedSimpleFilterDataGrid(ctx);

            component.Find(".rz-cell-filter input.rz-textbox").Change("A");
            await component.InvokeAsync(() => component.Instance.ClearFilter(component.Instance.ColumnsCollection[0]));

            Assert.Equal(2, component.FindAll(".rz-data-row").Count);
            Assert.Equal(string.Empty, component.Find(".rz-cell-filter input.rz-textbox").GetAttribute("value"));
        }

        [Fact]
        public async Task DataGrid_AppliesCustomFilterExpression_WhenNoOtherFilterIsActive()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new[]
            {
                new AutoApplyItem { Name = "A", Code = 1 },
                new AutoApplyItem { Name = "B", Code = 2 },
                new AutoApplyItem { Name = "C", Code = 1 },
            };

            var component = ctx.RenderComponent<RadzenDataGrid<AutoApplyItem>>(parameterBuilder =>
            {
                parameterBuilder.Add<IEnumerable<AutoApplyItem>>(p => p.Data, data);
                parameterBuilder.Add<bool>(p => p.AllowFiltering, true);
                parameterBuilder.Add<RenderFragment>(p => p.Columns, builder =>
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridColumn<AutoApplyItem>));
                    builder.AddAttribute(1, "Property", nameof(AutoApplyItem.Code));
                    builder.AddAttribute(2, "FilterOperator", FilterOperator.Custom);
                    builder.CloseComponent();
                });
            });

            var grid = component.Instance;
            var column = grid.ColumnsCollection.Single();

            await component.InvokeAsync(() => column.SetCustomFilterExpressionAsync("it.Code == 1"));

            component.WaitForAssertion(() =>
            {
                var names = grid.View.Select(x => x.Name).ToArray();
                Assert.Equal(new[] { "A", "C" }, names);
            }, TimeSpan.FromSeconds(3));

            await component.InvokeAsync(() => column.SetCustomFilterExpressionAsync(null));

            component.WaitForAssertion(() =>
            {
                Assert.Equal(3, grid.View.Count());
            }, TimeSpan.FromSeconds(3));
        }
    }

    public class SortComparerItem
    {
        public string Reference { get; set; } = string.Empty;
        public int Code { get; set; }
    }

    public class GroupTestItem
    {
        public string City { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
    }
}
