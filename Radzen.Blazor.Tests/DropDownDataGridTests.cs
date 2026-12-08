using Bunit;
using Xunit;
using System.Collections.Generic;
using System.Linq;

namespace Radzen.Blazor.Tests
{
    public class DropDownDataGridTests
    {
        class Customer
        {
            public int Id { get; set; }
            public string CompanyName { get; set; }
            public string ContactName { get; set; }
        }

        [Fact]
        public void DropDownDataGrid_Ignores_Row_Click_After_Disabling()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var value = "Apple";
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters => parameters
                .Add(p => p.Data, new[] { new DisabledPopupChoice("Apple"), new DisabledPopupChoice("Orange") })
                .Add(p => p.TextProperty, nameof(DisabledPopupChoice.Name))
                .Add(p => p.ValueProperty, nameof(DisabledPopupChoice.Name))
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, (string selected) => { value = selected; }));

            component.Find("[role=combobox]").Click();
            component.SetParametersAndRender(parameters => parameters.Add(p => p.Disabled, true));
            component.FindAll("tbody tr").Single(row => row.TextContent.Trim() == "Orange").Click();

            Assert.Equal("Apple", value);
        }

        public record DisabledPopupChoice(string Name);

        [Fact]
        public void DropDownDataGrid_Renders_WithClassName()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>();

            Assert.Contains(@"rz-dropdown", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_DropdownTrigger()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>();

            Assert.Contains("rz-dropdown-trigger", component.Markup);
            Assert.Contains("rzi-chevron-down", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_TriggerIcon_IsHiddenFromAssistiveTechnology()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>();

            var icon = component.Find(".rz-dropdown-trigger-icon");

            Assert.Equal("true", icon.GetAttribute("aria-hidden"));
        }

        [Fact]
        public void DropDownDataGrid_Renders_WithData()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2", "Item3" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
            });

            Assert.Contains("rz-lookup-panel", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_WithCustomTextValueProperties()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp", ContactName = "John Doe" },
                new Customer { Id = 2, CompanyName = "Tech Inc", ContactName = "Jane Smith" }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
            });

            Assert.Contains("rz-lookup-panel", component.Markup);
            Assert.Contains("rz-data-grid", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_DataGrid()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
            });

            // DropDownDataGrid embeds a DataGrid
            Assert.Contains("rz-data-grid", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_AllowFiltering()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.AllowFiltering, true);
                parameters.Add(p => p.Data, data);
            });

            Assert.Contains("rz-lookup-search", component.Markup);
            Assert.Contains("rz-lookup-search-input", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_SearchInput_HasComboboxAriaAttributes()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.AllowFiltering, true);
                parameters.Add(p => p.Data, data);
            });

            var searchInput = component.Find("input.rz-lookup-search-input");
            var grid = component.Find("div[role='grid']");

            Assert.Equal("combobox", searchInput.GetAttribute("role"));
            Assert.Equal(grid.Id, searchInput.GetAttribute("aria-controls"));
            Assert.Equal("grid", searchInput.GetAttribute("aria-haspopup"));
            Assert.Equal("list", searchInput.GetAttribute("aria-autocomplete"));
            Assert.NotNull(searchInput.GetAttribute("aria-expanded"));
        }

        [Fact]
        public void DropDownDataGrid_EmbeddedGrid_IsNotTabbable()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
            });

            var grid = component.Find("div[role='grid']");

            Assert.Equal("-1", grid.GetAttribute("tabindex"));
        }

        [Fact]
        public void DropDownDataGrid_Renders_Placeholder()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Placeholder, "Select an item");
            });

            Assert.Contains("Select an item", component.Markup);
            Assert.Contains("rz-placeholder", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_AllowClear_WithValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.AllowClear, true);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, "Item1");
            });

            Assert.Contains("rz-dropdown-clear-icon", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_DoesNotRender_AllowClear_WhenNotAllowed()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.AllowClear, false);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, "Item1");
            });

            Assert.DoesNotContain("rz-dropdown-clear-icon", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_Disabled()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Disabled, true);
            });

            Assert.Contains("disabled", component.Markup);
            Assert.Contains("rz-state-disabled", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_Multiple_Panel()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
            });

            Assert.Contains("rz-multiselect-panel", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_Multiple_WithChips()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };
            var selectedItems = new List<string> { "Item1" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<string>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, true);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, selectedItems);
            });

            Assert.Contains("rz-dropdown-chips-wrapper", component.Markup);
            Assert.Contains("rz-chip", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_Multiple_WithChips_SelectedItemsTitle()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Company1" },
                new Customer { Id = 2, CompanyName = "Company2" },
                new Customer { Id = 3, CompanyName = "Company3" }
            };
            var selectedItems = new List<int> { 1, 2 };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, true);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, selectedItems);
            });

            var wrapper = component.Find(".rz-dropdown-chips-wrapper");
            Assert.Equal("Company1,Company2", wrapper.GetAttribute("title"));
        }

        [Fact]
        public void DropDownDataGrid_Multiple_DoesNotDuplicateItemsForRepeatedBoundValues()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Company1" },
                new Customer { Id = 2, CompanyName = "Company2" },
                new Customer { Id = 3, CompanyName = "Company3" }
            };
            // A value repeated in the bound collection must map to its item exactly once.
            var selectedItems = new List<int> { 1, 1, 2 };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, true);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, selectedItems);
            });

            var wrapper = component.Find(".rz-dropdown-chips-wrapper");
            Assert.Equal("Company1,Company2", wrapper.GetAttribute("title"));
        }

        enum CustomerRating { Bronze = 1, Silver = 2, Gold = 3 }

        class RatedCustomer
        {
            public string CompanyName { get; set; }
            public CustomerRating Rating { get; set; }
        }

        [Fact]
        public void DropDownDataGrid_Multiple_ResolvesEnumValuePropertyFromIntegerValues()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<RatedCustomer>
            {
                new RatedCustomer { CompanyName = "Company1", Rating = CustomerRating.Bronze },
                new RatedCustomer { CompanyName = "Company2", Rating = CustomerRating.Silver },
                new RatedCustomer { CompanyName = "Company3", Rating = CustomerRating.Gold }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, true);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Rating");
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, new List<int> { 1, 3 });
            });

            var wrapper = component.Find(".rz-dropdown-chips-wrapper");
            Assert.Equal("Company1,Company3", wrapper.GetAttribute("title"));
        }

        [Fact]
        public void DropDownDataGrid_Renders_Multiple_WithLabel_SelectedItemsTitle()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Company1" },
                new Customer { Id = 2, CompanyName = "Company2" },
                new Customer { Id = 3, CompanyName = "Company3" }
            };
            var selectedItems = new List<int> { 1, 2 };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, false);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, selectedItems);
            });

            var label = component.Find("label.rz-dropdown-label");
            Assert.Equal("Company1,Company2", label.GetAttribute("title"));
        }

        [Fact]
        public void DropDownDataGrid_DoesNotRender_Multiple_SelectedItemsTitle_WithoutTextProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2", "Item3" };
            var selectedItems = new List<string> { "Item1", "Item3" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<string>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, true);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, selectedItems);
            });

            var wrapper = component.Find(".rz-dropdown-chips-wrapper");
            Assert.False(wrapper.HasAttribute("title"));
        }

        [Fact]
        public void DropDownDataGrid_Renders_Multiple_SelectedItemsTitle_CustomSeparator()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Company1" },
                new Customer { Id = 2, CompanyName = "Company2" },
                new Customer { Id = 3, CompanyName = "Company3" }
            };
            var selectedItems = new List<int> { 1, 2, 3 };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, false);
                parameters.Add(p => p.Separator, "; ");
                parameters.Add(p => p.MaxSelectedLabels, 1);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, selectedItems);
            });

            var label = component.Find("label.rz-dropdown-label");
            Assert.Equal("Company1; Company2; Company3", label.GetAttribute("title"));
        }

        [Fact]
        public void DropDownDataGrid_Renders_AllowSorting()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme" }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.AllowSorting, true);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
            });

            Assert.Contains("rz-data-grid", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_SearchTextPlaceholder()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.AllowFiltering, true);
                parameters.Add(p => p.SearchTextPlaceholder, "Type to filter...");
                parameters.Add(p => p.Data, data);
            });

            Assert.Contains("placeholder=\"Type to filter...\"", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_EmptyText()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, new List<string>());
                parameters.Add(p => p.EmptyText, "No items found");
            });

            Assert.Contains("No items found", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_PageSize()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = Enumerable.Range(1, 20).Select(i => $"Item {i}").ToList();

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.PageSize, 10);
            });

            // DataGrid with paging should be present
            Assert.Contains("rz-data-grid", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Renders_AllowRowSelectOnRowClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.AllowRowSelectOnRowClick, true);
                parameters.Add(p => p.Data, data);
            });

            Assert.Contains("rz-data-grid", component.Markup);
        }

        // Regression test for https://github.com/radzenhq/radzen-blazor/issues/2546
        [Fact]
        public void DropDownDataGrid_LoadData_ReceivesSorts_OnColumnHeaderClick()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");

            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp", ContactName = "John Doe" }
            };

            LoadDataArgs capturedArgs = null;

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Count, 1);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.AllowSorting, true);
                parameters.Add(p => p.LoadData, args => { capturedArgs = args; });
            });

            component.Find(".rz-sortable-column").FirstElementChild.Click();

            Assert.NotNull(capturedArgs);
            Assert.NotNull(capturedArgs.Sorts);
            Assert.Single(capturedArgs.Sorts);
            Assert.Equal("CompanyName", capturedArgs.Sorts.First().Property);
            Assert.Equal(SortOrder.Ascending, capturedArgs.Sorts.First().SortOrder);
            Assert.Equal("CompanyName asc", capturedArgs.OrderBy);
        }

        [Fact]
        public void DropDownDataGrid_LoadData_ReceivesFilter_OnSearchInputChange()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            ctx.JSInterop.Setup<string>("Radzen.getInputValue", _ => true).SetResult("foo");

            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp", ContactName = "John Doe" }
            };

            var loadDataCalls = new List<LoadDataArgs>();

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Count, 1);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.AllowFiltering, true);
                parameters.Add(p => p.LoadData, args => loadDataCalls.Add(args));
            });

            component.Find(".rz-lookup-search-input").Change("foo");

            Assert.Contains(loadDataCalls, c => c.Filter == "foo");
        }

        [Fact]
        public void DropDownDataGrid_Forwards_IsLoading_ToInnerDataGrid()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.IsLoading, true);
            });

            Assert.Contains("rz-datatable-loading", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_Forwards_LoadingTemplate_ToInnerDataGrid()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<string> { "Item1", "Item2" };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.IsLoading, true);
                parameters.Add(p => p.LoadingTemplate, b => b.AddMarkupContent(0, "<span class=\"loading-marker\">Loading...</span>"));
            });

            Assert.Contains("loading-marker", component.Markup);
        }

        [Fact]
        public void DropDownDataGrid_OpenOnFocus_FocusThenClick_OpensPopupOnce()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.OpenOnFocus, true);
            });

            var root = component.Find("div.rz-dropdown");
            root.Focus(new Microsoft.AspNetCore.Components.Web.FocusEventArgs());
            root.Click();

            Assert.Equal(1, ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.openPopup"));
            Assert.Equal(0, ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.closePopup"));
        }

        [Fact]
        public void DropDownDataGrid_OpenOnFocus_ClickWhileOpen_ClosesPopup()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.OpenOnFocus, true);
            });

            var root = component.Find("div.rz-dropdown");
            root.Focus(new Microsoft.AspNetCore.Components.Web.FocusEventArgs());
            root.Click();
            root.Click();

            Assert.Equal(1, ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.openPopup"));
            Assert.Equal(1, ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.closePopup"));
        }

        [Fact]
        public void DropDownDataGrid_Multiple_CtrlA_SelectsAllItems()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" },
                new Customer { Id = 2, CompanyName = "Tech Inc" }
            };

            IEnumerable<int> value = null;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.ValueChanged, v => value = v);
            });

            var root = component.Find("div.rz-dropdown");
            root.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a", Code = "KeyA", CtrlKey = true });

            Assert.Equal(new[] { 1, 2 }, value);
        }

        [Fact]
        public void DropDownDataGrid_Multiple_CtrlA_DoesNothingWhenSelectAllNotAllowed()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" },
                new Customer { Id = 2, CompanyName = "Tech Inc" }
            };

            IEnumerable<int> value = null;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.AllowSelectAll, false);
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.ValueChanged, v => value = v);
            });

            var root = component.Find("div.rz-dropdown");
            root.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a", Code = "KeyA", CtrlKey = true });

            Assert.Null(value);
        }

        [Fact]
        public void DropDownDataGrid_ComboboxAriaLabel_UsesTextProperty()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" },
                new Customer { Id = 2, CompanyName = "Tech Inc" }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Value, 2);
            });

            var combobox = component.Find("div.rz-dropdown[role='combobox']");

            Assert.Equal("Tech Inc", combobox.GetAttribute("aria-label"));
        }

        [Fact]
        public void DropDownDataGrid_OmitsComboboxAriaLabel_WhenSelectedItemHasNoText()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer> { new Customer { Id = 1, CompanyName = "Acme Corp" } };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Value, 1);
            });

            var combobox = component.Find("div.rz-dropdown[role='combobox']");

            Assert.False(combobox.HasAttribute("aria-label"));
            Assert.DoesNotContain(typeof(Customer).FullName, combobox.GetAttribute("aria-label") ?? string.Empty);
        }

        [Fact]
        public void DropDownDataGrid_Multiple_AriaLabelAndChipsFallBackToCount_WhenItemsHaveNoText()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Company1" },
                new Customer { Id = 2, CompanyName = "Company2" }
            };

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters =>
            {
                parameters.Add(p => p.Multiple, true);
                parameters.Add(p => p.Chips, true);
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.Value, new List<int> { 1, 2 });
            });

            var combobox = component.Find("div.rz-dropdown[role='combobox']");

            Assert.Equal($"2 {component.Instance.SelectedItemsText}", combobox.GetAttribute("aria-label"));

            var buttons = component.FindAll(".rz-chip button");

            Assert.NotEmpty(buttons);
            Assert.All(buttons, b => Assert.Equal(component.Instance.RemoveChipTitle, b.GetAttribute("aria-label")));
        }
    

        [Fact]
        public void DropDownDataGrid_WithName_LinksLabelOnClient()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters => parameters
                .Add(p => p.Name, "colour")
                .Add(p => p.Data, new[] { "Red", "Green" }));

            var invocation = ctx.JSInterop.VerifyInvoke("Radzen.linkLabel");

            Assert.Equal("colour", invocation.Arguments[1]);
        }

        [Fact]
        public void DropDownDataGrid_Backspace_ClearsValue_WhenAllowClear()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" },
                new Customer { Id = 2, CompanyName = "Tech Inc" }
            };

            var value = 1;
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.AllowClear, true);
                parameters.Add(p => p.Value, value);
                parameters.Add(p => p.ValueChanged, v => value = v);
            });

            component.Find("div.rz-dropdown").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Backspace", Code = "Backspace" });

            Assert.Equal(0, value);
        }

        class FilterKeyPressDropDownDataGrid<T> : RadzenDropDownDataGrid<T>
        {
            public System.Threading.Tasks.Task FilterKeyPress(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs args) => OnFilterKeyPress(args);
        }

        [Fact]
        public async System.Threading.Tasks.Task DropDownDataGrid_Backspace_InFilterInput_DoesNotClearValue()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var data = new List<Customer>
            {
                new Customer { Id = 1, CompanyName = "Acme Corp" },
                new Customer { Id = 2, CompanyName = "Tech Inc" }
            };

            var value = 1;
            var component = ctx.RenderComponent<FilterKeyPressDropDownDataGrid<int>>(parameters =>
            {
                parameters.Add(p => p.Data, data);
                parameters.Add(p => p.TextProperty, "CompanyName");
                parameters.Add(p => p.ValueProperty, "Id");
                parameters.Add(p => p.AllowClear, true);
                parameters.Add(p => p.AllowFiltering, true);
                parameters.Add(p => p.Value, value);
                parameters.Add(p => p.ValueChanged, v => value = v);
            });

            await component.InvokeAsync(() => component.Instance.FilterKeyPress(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Backspace", Code = "Backspace" }));

            Assert.Equal(1, value);
        }

        [Fact]
        public void DropDownDataGrid_Multiple_LoadData_CtrlA_KeepsSelectedItemsNotInData()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            IEnumerable<int> value = new List<int> { 1 };
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters => parameters
                .Add(p => p.Multiple, true)
                .Add(p => p.Data, new List<Customer> { new Customer { Id = 1, CompanyName = "Acme Corp" } })
                .Add(p => p.TextProperty, "CompanyName")
                .Add(p => p.ValueProperty, "Id")
                .Add(p => p.LoadData, (LoadDataArgs args) => { })
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, (IEnumerable<int> values) => value = values.ToList()));

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Data, new List<Customer> { new Customer { Id = 2, CompanyName = "Tech Inc" }, new Customer { Id = 3, CompanyName = "Data Ltd" } }));

            component.Find("div.rz-dropdown").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a", Code = "KeyA", CtrlKey = true });
            Assert.Equal(new[] { 1, 2, 3 }, value.OrderBy(v => v));

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Value, value));
            component.Find("div.rz-dropdown").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a", Code = "KeyA", CtrlKey = true });
            Assert.Equal(new[] { 1 }, value);
        }

        [Fact]
        public void DropDownDataGrid_Multiple_Filtered_CtrlA_KeepsSelectedItemsHiddenByFilter()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;

            IEnumerable<int> value = new List<int> { 1 };
            var component = ctx.RenderComponent<RadzenDropDownDataGrid<IEnumerable<int>>>(parameters => parameters
                .Add(p => p.Multiple, true)
                .Add(p => p.AllowFiltering, true)
                .Add(p => p.Data, new List<Customer>
                {
                    new Customer { Id = 1, CompanyName = "Acme Corp" },
                    new Customer { Id = 2, CompanyName = "Tech Inc" },
                    new Customer { Id = 3, CompanyName = "Tech Ltd" },
                })
                .Add(p => p.TextProperty, "CompanyName")
                .Add(p => p.ValueProperty, "Id")
                .Add(p => p.Value, value)
                .Add(p => p.ValueChanged, (IEnumerable<int> values) => value = values.ToList()));

            component.SetParametersAndRender(parameters => parameters.Add(p => p.SearchText, "Tech"));

            component.Find("div.rz-dropdown").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a", Code = "KeyA", CtrlKey = true });
            Assert.Equal(new[] { 1, 2, 3 }, value);

            component.SetParametersAndRender(parameters => parameters.Add(p => p.Value, value));
            component.Find("div.rz-dropdown").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a", Code = "KeyA", CtrlKey = true });
            Assert.Equal(new[] { 1 }, value);
        }
    
        [Fact]
        public void DropDownDataGrid_SearchInput_KeepsTypedText_WhenOlderSearchTextIsApplied()
        {
            using var ctx = new TestContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
            ctx.JSInterop.Setup<string>("Radzen.getInputValue", _ => true).SetResult("ab");

            var component = ctx.RenderComponent<RadzenDropDownDataGrid<string>>(parameters =>
            {
                parameters.Add(p => p.Data, new[] { "abc", "abd", "xyz" });
                parameters.Add(p => p.AllowFiltering, true);
                parameters.Add(p => p.FilterDelay, 20);
            });

            component.Find("input.rz-lookup-search-input").Input("ab");
            component.Find("input.rz-lookup-search-input").Input("abc");

            component.WaitForAssertion(() => Assert.Equal("ab", component.Instance.SearchText));

            Assert.Equal("abc", component.Find("input.rz-lookup-search-input").GetAttribute("value"));
        }
    }
}
