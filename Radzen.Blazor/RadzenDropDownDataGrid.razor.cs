using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// A dropdown component that displays items in a DataGrid within the popup instead of a simple list.
    /// RadzenDropDownDataGrid combines dropdown selection with grid features like multiple columns, sorting, filtering, and paging.
    /// Ideal when dropdown items have multiple properties you want to display in columns. Instead of showing just one property per item, the grid popup can display multiple columns.
    /// Perfect for scenarios like selecting products with columns for Name/SKU/Price/Stock, choosing employees with Name/Department/Email columns, or picking customers with Company/Contact/Location columns.
    /// Features full DataGrid with columns/sorting/filtering in the dropdown popup, column definition using RadzenDropDownDataGridColumn, built-in column filtering in the grid,
    /// multiple selection with checkboxes, optional paging for large datasets, and custom column templates for rich item display.
    /// Define columns as child components to specify what data to show in the grid popup.
    /// </summary>
    /// <typeparam name="TValue">The type of the selected value. Can be a single value or IEnumerable for multiple selection.</typeparam>
    /// <example>
    /// Basic dropdown with grid:
    /// <code>
    /// &lt;RadzenDropDownDataGrid @bind-Value=@selectedCustomerId TValue="int" 
    ///                          Data=@customers ValueProperty="CustomerId"&gt;
    ///     &lt;Columns&gt;
    ///         &lt;RadzenDropDownDataGridColumn Property="CompanyName" Title="Company" /&gt;
    ///         &lt;RadzenDropDownDataGridColumn Property="ContactName" Title="Contact" /&gt;
    ///         &lt;RadzenDropDownDataGridColumn Property="City" Title="City" /&gt;
    ///     &lt;/Columns&gt;
    /// &lt;/RadzenDropDownDataGrid&gt;
    /// </code>
    /// Multiple selection with filtering:
    /// <code>
    /// &lt;RadzenDropDownDataGrid @bind-Value=@selectedIds TValue="IEnumerable&lt;int&gt;" 
    ///                          Multiple="true" AllowFiltering="true" Data=@products&gt;
    ///     &lt;Columns&gt;
    ///         &lt;RadzenDropDownDataGridColumn Property="Name" Title="Product" /&gt;
    ///         &lt;RadzenDropDownDataGridColumn Property="Price" Title="Price" FormatString="{0:C}" /&gt;
    ///     &lt;/Columns&gt;
    /// &lt;/RadzenDropDownDataGrid&gt;
    /// </code>
    /// </example>
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2067, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2070, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2072, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2087, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2091, Justification = TrimMessages.DataTypePreserved)]
    public partial class RadzenDropDownDataGrid<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] TValue> : DropDownBase<TValue>
    {
        bool stopKeydownPropagation = true;
        void OnGuardKeyDown(KeyboardEventArgs args)
        {
            var key = args.Code ?? args.Key;
            stopKeydownPropagation = key != "Escape";
        }

        /// <summary>
        /// Specifies additional custom attributes that will be rendered by the input.
        /// </summary>
        /// <value>The attributes.</value>
        [Parameter]
        public IReadOnlyDictionary<string, object>? InputAttributes { get; set; }

        /// <summary>
        /// Gets or sets the row render callback. Use it to set row attributes.
        /// </summary>
        /// <value>The row render callback.</value>
        [Parameter]
        public Action<RowRenderEventArgs<object>>? RowRender { get; set; }

        /// <summary>
        /// Gets or sets the cell render callback. Use it to set cell attributes.
        /// </summary>
        /// <value>The cell render callback.</value>
        [Parameter]
        public Action<DataGridCellRenderEventArgs<object>>? CellRender { get; set; }

        /// <summary>
        /// Gets or sets the load child data callback.
        /// </summary>
        /// <value>The load child data callback.</value>
        [Parameter]
        public EventCallback<Radzen.DataGridLoadChildDataEventArgs<object>> LoadChildData { get; set; }

        /// <summary>
        /// Gets or sets the column resized callback.
        /// </summary>
        /// <value>The column resized callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnResizedEventArgs<object>> ColumnResized { get; set; }

        /// <summary>
        /// Gets or sets the column reordering callback.
        /// </summary>
        /// <value>The column reordering callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnReorderingEventArgs<object>> ColumnReordering { get; set; }

        /// <summary>
        /// Gets or sets the column reordered callback.
        /// </summary>
        /// <value>The column reordered callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnReorderedEventArgs<object>> ColumnReordered { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked when the user right-clicks the component.
        /// Commonly used with <see cref="ContextMenuService"/> to display context menus.
        /// Receives mouse event arguments containing click position.
        /// </summary>
        /// <value>The context menu (right-click) event callback.</value>
        [Parameter]
        public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> ContextMenuDataGrid { get; set; }

        /// <summary>
        /// Gets or sets the footer template.
        /// </summary>
        /// <value>The footer template.</value>
        [Parameter]
        public RenderFragment? FooterTemplate { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the selected items will be displayed as chips. Set to <c>false</c> by default.
        /// Requires <see cref="DropDownBase{T}.Multiple" /> to be set to <c>true</c>.
        /// </summary>
        /// <value><c>true</c> to display the selected items as chips; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool Chips { get; set; }

        /// <summary>
        /// Gets or sets the grid lines.
        /// </summary>
        /// <value>The grid lines.</value>
        [Parameter]
        public DataGridGridLines GridLines { get; set; } = DataGridGridLines.Default;

        /// <summary>
        /// Gets or sets the Popup style.
        /// </summary>
        /// <value>The number Popup style.</value>
        [Parameter]
        public string PopupStyle { get; set; } = "display:none;min-width:400px;padding:0px;";

        /// <summary>
        /// Executes CellRender callback.
        /// </summary>
        protected virtual void OnCellRender(DataGridCellRenderEventArgs<object> args)
        {
            if (CellRender != null)
            {
                CellRender(args);
            }
        }

        /// <summary>
        /// Executes RowRender callback.
        /// </summary>
        protected virtual void OnRowRender(RowRenderEventArgs<object> args)
        {
            ArgumentNullException.ThrowIfNull(args);
            if (disabledPropertyGetter != null && args.Data != null && disabledPropertyGetter(args.Data) as bool? == true)
            {
                args.Attributes.Add("class", "rz-data-row rz-state-disabled");
            }

            if (RowRender != null)
            {
                RowRender(args);
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether popup should open on focus. Set to <c>false</c> by default.
        /// </summary>
        /// <value><c>true</c> if popup should open on focus; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool OpenOnFocus { get; set; }

        /// <summary>
        /// Gets or sets the keyboard key that triggers opening the popup when <see cref="OpenOnFocus"/> is enabled.
        /// Default is <c>"Enter"</c>.
        /// </summary>
        /// <value>The keyboard key used to open the popup.</value>
        [Parameter]
        public string OpenPopupKey { get; set; } = "Enter";

        bool openedOnFocus;

        private async Task OnFocus()
        {
            if (OpenOnFocus)
            {
                openedOnFocus = true;
                await OpenPopup(OpenPopupKey, false);
            }
        }

        /// <summary>
        /// Opens the popup.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="isFilter">if set to <c>true</c> [is filter].</param>
        /// <param name="isFromClick">if set to <c>true</c> [is from click].</param>
        protected override async System.Threading.Tasks.Task OpenPopup(string key = "ArrowDown", bool isFilter = false, bool isFromClick = false)
        {
            if (Disabled)
            {
                return;
            }

            if (OpenOnFocus && isFromClick)
            {
                var fromFocus = openedOnFocus;
                openedOnFocus = false;

                if (isPopupOpen)
                {
                    if (fromFocus)
                    {
                        return;
                    }

                    await ClosePopup(key);
                    return;
                }
            }

            if (IsVirtualizationAllowed() && grid != null)
            {
                await grid.RefreshDataAsync();
            }

            isPopupOpen = true;

            if (JSRuntime != null)
            {
                if (OpenOnFocus)
                {
                    await JSRuntime.InvokeVoidAsync("Radzen.openPopup", Element, PopupID, true, null, null, null, Reference, nameof(OnClose));
                }
                else
                {
                    await JSRuntime.InvokeVoidAsync("Radzen.togglePopup", Element, PopupID, true, Reference, nameof(OnClose));
                }

                if (FocusFilterOnPopup)
                {
                    await JSRuntime.InvokeVoidAsync("Radzen.focusElement", isFilter ? UniqueID : SearchID);
                }
            }

            if (list != null && JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.selectListItem", search, list, selectedIndex);
            }
        }

        internal override async Task ClosePopup(string key)
        {
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.closePopup", PopupID, Reference, nameof(OnClose), null, key == "Tab");
            }

            isPopupOpen = false;
        }

        /// <summary>
        /// Called when popup is closed.
        /// </summary>
        [JSInvokable]
        public Task OnClose()
        {
            isPopupOpen = false;
            openedOnFocus = false;
            return Task.CompletedTask;
        }

        /// <summary>
        /// Opens the dropdown popup programmatically.
        /// </summary>
        public Task OpenPopup()
        {
            return OpenPopup("ArrowDown", false, false);
        }

        /// <summary>
        /// Closes the dropdown popup programmatically.
        /// </summary>
        public Task ClosePopup()
        {
            return ClosePopup(string.Empty);
        }

        /// <summary>
        /// Toggles the dropdown popup, opening it if it is closed and closing it if it is open.
        /// </summary>
        public Task TogglePopup()
        {
            return isPopupOpen ? ClosePopup() : OpenPopup();
        }

        /// <summary>
        /// Gets or sets the value template.
        /// </summary>
        /// <value>The value template.</value>
        [Parameter]
        public RenderFragment<dynamic>? ValueTemplate { get; set; }

        /// <summary>
        /// Gets or sets whether <see cref="ValueTemplate"/> is rendered even when there is no selected item.
        /// When <c>true</c>, the template is invoked with a <c>null</c> context so it can render an editor
        /// (e.g. a text box) for an empty value. Templates must handle a null context.
        /// </summary>
        /// <value><c>true</c> to render <see cref="ValueTemplate"/> on empty value; otherwise <c>false</c>. Default is <c>false</c>.</value>
        [Parameter]
        public bool ShowValueTemplateOnEmpty { get; set; }

        /// <summary>
        /// Gets or sets a value indicating DataGrid density.
        /// </summary>
        [Parameter]
        public Density Density { get; set; }

        /// <summary>
        /// Gets or sets the empty template shown when Data is empty collection.
        /// </summary>
        /// <value>The empty template.</value>
        [Parameter]
        public RenderFragment? EmptyTemplate { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether pager is visible even when not enough data for paging.
        /// </summary>
        /// <value><c>true</c> if pager is visible even when not enough data for paging otherwise, <c>false</c>.</value>
        [Parameter]
        public bool PagerAlwaysVisible { get; set; }

        /// <summary>
        /// Gets or sets the horizontal align.
        /// </summary>
        /// <value>The horizontal align.</value>
        [Parameter]
        public HorizontalAlign PagerHorizontalAlign { get; set; } = HorizontalAlign.Justify;

        /// <summary>
        /// Gets or sets a value indicating whether column resizing is allowed.
        /// </summary>
        /// <value><c>true</c> if column resizing is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowColumnResize { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether column reorder is allowed.
        /// </summary>
        /// <value><c>true</c> if column reorder is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowColumnReorder { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether column picking is allowed.
        /// </summary>
        /// <value><c>true</c> if column picking is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowColumnPicking { get; set; }

        /// <summary>
        /// Gets or sets the width of all columns.
        /// </summary>
        /// <value>The width of all columns.</value>
        [Parameter]
        public string ColumnWidth { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether this <see cref="RadzenDropDownDataGrid{TValue}"/> is responsive.
        /// </summary>
        /// <value><c>true</c> if responsive; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool Responsive { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether search button is shown.
        /// </summary>
        /// <value><c>true</c> if search button is shown; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowSearch { get; set; } = true;
        /// <summary>
        /// Gets or sets the action to be executed when the Add button is clicked.
        /// </summary>
        [Parameter]
        public EventCallback<MouseEventArgs> Add { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the create button is shown.
        /// </summary>
        /// <value><c>true</c> if the create button is shown; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowAdd { get; set; } = false;

        /// <summary>
        /// Gets or sets preserving the selected row index on pageing.
        /// </summary>
        /// <value>Row selection preservation on pageing.</value>
        [Parameter]
        public bool PreserveRowSelectionOnPaging { get; set; } = false;

        /// <summary>
        /// Gets or sets the page size options.</summary>
        /// <value>The page size options.</value>
        [Parameter]
        public IEnumerable<int> PageSizeOptions { get; set; } = Array.Empty<int>();

        /// <summary>
        /// Gets or sets the page numbers count.
        /// </summary>
        /// <value>The page numbers count.</value>
        [Parameter]
        public int PageNumbersCount { get; set; } = 2;

        /// <summary>
        /// Gets or sets the pager summary visibility.
        /// </summary>
        /// <value>The pager summary visibility.</value>
        [Parameter]
        public bool ShowPagingSummary { get; set; } = false;

        private string? pagingSummaryFormat;

        /// <summary>
        /// Gets or sets the pager summary format.
        /// </summary>
        /// <value>The pager summary format.</value>
        [Parameter]
        public string PagingSummaryFormat { get => pagingSummaryFormat ?? Localize(nameof(RadzenStrings.DropDownDataGrid_PagingSummaryFormat)); set => pagingSummaryFormat = value; }

        private string? firstPageTitle;

        /// <summary>
        /// Gets or sets the pager's first page button's title attribute.
        /// </summary>
        [Parameter]
        public string FirstPageTitle { get => firstPageTitle ?? Localize(nameof(RadzenStrings.DropDownDataGrid_FirstPageTitle)); set => firstPageTitle = value; }

        private string? firstPageAriaLabel;

        /// <summary>
        /// Gets or sets the pager's first page button's aria-label attribute.
        /// </summary>
        [Parameter]
        public string FirstPageAriaLabel { get => firstPageAriaLabel ?? Localize(nameof(RadzenStrings.DropDownDataGrid_FirstPageAriaLabel)); set => firstPageAriaLabel = value; }

        private string? prevPageTitle;

        /// <summary>
        /// Gets or sets the pager's previous page button's title attribute.
        /// </summary>
        [Parameter]
        public string PrevPageTitle { get => prevPageTitle ?? Localize(nameof(RadzenStrings.DropDownDataGrid_PrevPageTitle)); set => prevPageTitle = value; }

        private string? prevPageAriaLabel;

        /// <summary>
        /// Gets or sets the pager's previous page button's aria-label attribute.
        /// </summary>
        [Parameter]
        public string PrevPageAriaLabel { get => prevPageAriaLabel ?? Localize(nameof(RadzenStrings.DropDownDataGrid_PrevPageAriaLabel)); set => prevPageAriaLabel = value; }

        private string? lastPageTitle;

        /// <summary>
        /// Gets or sets the pager's last page button's title attribute.
        /// </summary>
        [Parameter]
        public string LastPageTitle { get => lastPageTitle ?? Localize(nameof(RadzenStrings.DropDownDataGrid_LastPageTitle)); set => lastPageTitle = value; }

        private string? lastPageAriaLabel;

        /// <summary>
        /// Gets or sets the pager's last page button's aria-label attribute.
        /// </summary>
        [Parameter]
        public string LastPageAriaLabel { get => lastPageAriaLabel ?? Localize(nameof(RadzenStrings.DropDownDataGrid_LastPageAriaLabel)); set => lastPageAriaLabel = value; }

        private string? nextPageTitle;

        /// <summary>
        /// Gets or sets the pager's next page button's title attribute.
        /// </summary>
        [Parameter]
        public string NextPageTitle { get => nextPageTitle ?? Localize(nameof(RadzenStrings.DropDownDataGrid_NextPageTitle)); set => nextPageTitle = value; }

        private string? nextPageAriaLabel;

        /// <summary>
        /// Gets or sets the pager's next page button's aria-label attribute.
        /// </summary>
        [Parameter]
        public string NextPageAriaLabel { get => nextPageAriaLabel ?? Localize(nameof(RadzenStrings.DropDownDataGrid_NextPageAriaLabel)); set => nextPageAriaLabel = value; }

        private string? pageTitleFormat;

        /// <summary>
        /// Gets or sets the pager's numeric page number buttons' title attributes.
        /// </summary>
        [Parameter]
        public string PageTitleFormat { get => pageTitleFormat ?? Localize(nameof(RadzenStrings.DropDownDataGrid_PageTitleFormat)); set => pageTitleFormat = value; }

        private string? pageAriaLabelFormat;

        /// <summary>
        /// Gets or sets the pager's numeric page number buttons' aria-label attributes.
        /// </summary>
        [Parameter]
        public string PageAriaLabelFormat { get => pageAriaLabelFormat ?? Localize(nameof(RadzenStrings.DropDownDataGrid_PageAriaLabelFormat)); set => pageAriaLabelFormat = value; }

        private string? emptyText;

        /// <summary>
        /// Gets or sets the empty text.
        /// </summary>
        /// <value>The empty text.</value>
        [Parameter]
        public string EmptyText { get => emptyText ?? Localize(nameof(RadzenStrings.DropDownDataGrid_EmptyText)); set => emptyText = value; }

        private string? searchTextPlaceholder;

        /// <summary>
        /// Gets or sets the search input placeholder text.
        /// </summary>
        /// <value>The search input placeholder text.</value>
        [Parameter]
        public string SearchTextPlaceholder { get => searchTextPlaceholder ?? Localize(nameof(RadzenStrings.DropDownDataGrid_SearchTextPlaceholder)); set => searchTextPlaceholder = value; }

        private string? addAriaLabel;

        /// <summary>
        /// Gets or sets the add button aria-label attribute.
        /// </summary>
        [Parameter]
        public string AddAriaLabel { get => addAriaLabel ?? Localize(nameof(RadzenStrings.DropDownDataGrid_AddAriaLabel)); set => addAriaLabel = value; }

        /// <summary>
        /// Gets or sets the selected value.
        /// </summary>
        /// <value>The selected value.</value>
        [Parameter]
        public object? SelectedValue { get; set; }

        /// <summary>
        /// Gets or sets the columns.
        /// </summary>
        /// <value>The columns.</value>
        [Parameter]
        public RenderFragment? Columns { get; set; }

        RadzenDataGrid<object>? grid;
        IEnumerable<object>? pagedData;
        int count;

        /// <summary>
        /// Gets the identifier of the currently active (keyboard highlighted) grid row, or null when none is active.
        /// </summary>
        /// <returns>The active row identifier or null.</returns>
        internal string? ActiveDescendantId => selectedIndex >= 0 && grid != null ? $"{grid.GridId()}-active-item" : null;

        internal string GridID => $"{PopupID}-grid";

        internal string GridDataID => $"{GridID}-data";

        internal string? SelectedAriaLabel
        {
            get
            {
                if (!Multiple)
                {
                    if (selectedItem != null)
                    {
                        return GetItemAriaLabel(selectedItem);
                    }

                    return SelectedValue != null && !(SelectedValue is IEnumerable && SelectedValue is not string) ? GetItemAriaLabel(SelectedValue) : EmptyAriaLabel;
                }

                var itemsToUse = SelectedValue is IEnumerable && SelectedValue is not string ? ((IEnumerable)SelectedValue).Cast<object>().ToHashSet() : selectedItems;

                if (itemsToUse.Count == 0)
                {
                    return EmptyAriaLabel;
                }

                if (itemsToUse.Count < MaxSelectedLabels)
                {
                    var labels = itemsToUse.Select(GetItemAriaLabel).ToList();

                    if (labels.All(label => label != null))
                    {
                        return string.Join(Separator, labels);
                    }
                }

                return $"{itemsToUse.Count} {SelectedItemsText}";
            }
        }

        /// <summary>
        /// Gets or sets the number of maximum selected labels.
        /// </summary>
        /// <value>The maximum selected labels.</value>
        [Parameter]
        public int MaxSelectedLabels { get; set; } = 4;

        private string? selectedItemsText;

        /// <summary>
        /// Gets or sets the selected items text.
        /// </summary>
        /// <value>The selected items text.</value>
        [Parameter]
        public string SelectedItemsText { get => selectedItemsText ?? Localize(nameof(RadzenStrings.DropDownDataGrid_SelectedItemsText)); set => selectedItemsText = value; }

        /// <summary>
        /// Gets or sets whether popup automatically focuses on filter input.
        /// </summary>
        /// <value><c>true</c> if filter input should auto focus when opened; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool FocusFilterOnPopup { get; set; } = true;

        /// <summary>
        /// Gets popup element reference.
        /// </summary>
        protected ElementReference popup;

        bool isFirstRender;
        /// <summary>
        /// Called when [after render asynchronous].
        /// </summary>
        /// <param name="firstRender">if set to <c>true</c> [first render].</param>
        /// <returns>Task.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            isFirstRender = firstRender;

            if (grid != null)
            {
                grid.HasActiveDescendant ??= () => selectedIndex >= 0;
            }

            if (firstRender)
            {
                if(Visible && LoadData.HasDelegate && Data == null)
                {
                    await LoadData.InvokeAsync(new Radzen.LoadDataArgs() { Skip = 0, Top = PageSize, Filter = searchText });
                }

                StateHasChanged();

                await FocusItem();
            }

            await base.OnAfterRenderAsync(firstRender);

            await LinkLabelAsync(Element);
        }

        async Task FocusItem()
        {
            if (!Multiple && grid != null && SelectedItem != null)
            {
                var items = (LoadData.HasDelegate ? Data != null ? Data : Enumerable.Empty<object>() : (pagedData != null ? pagedData : Enumerable.Empty<object>())).OfType<object>().ToList();
                if (items.Count > 0)
                {
                    selectedIndex = items.IndexOf(SelectedItem);
                    if (selectedIndex >= 0 && JSRuntime != null)
                    {
                        await JSRuntime.InvokeAsync<int[]>("Radzen.focusTableRow", grid.GridId(), "ArrowDown", selectedIndex - 1, null);
                    }
                }
            }
        }

        /// <summary>
        /// Called when data is changed.
        /// </summary>
        protected override async Task OnDataChanged()
        {
            await base.OnDataChanged();

            if (!LoadData.HasDelegate)
            {
                searchText = null;
                ResetFilterInput();
                await OnLoadData(new Radzen.LoadDataArgs() { Skip = 0, Top = PageSize, OrderBy = "" });
            }
        }

        /// <summary>
        /// Set parameters as an asynchronous operation.
        /// </summary>
        /// <param name="parameters">The parameters.</param>
        /// <returns>A Task representing the asynchronous operation.</returns>
        public override async Task SetParametersAsync(ParameterView parameters)
        {
            await base.SetParametersAsync(parameters);

            if (!string.IsNullOrEmpty(searchText) && !LoadData.HasDelegate)
            {
                await OnLoadData(new Radzen.LoadDataArgs() { Skip = skip, Top = PageSize, OrderBy = "" });
            }
        }

        /// <summary>
        /// Reloads this instance.
        /// </summary>
        public async Task Reload()
        {
            searchText = null;
            ResetFilterInput();
            await OnLoadData(new Radzen.LoadDataArgs() { Skip = 0, Top = PageSize, OrderBy = "" });
        }

        private string GetPropertyFilterExpression(string property, string filterCaseSensitivityOperator)
        {
            if (property == null)
            {
                property = "it";
            }
            var p = $@"({property} == null ? """" : {property})";
            return $"{p}{filterCaseSensitivityOperator}.{Enum.GetName<StringFilterOperator>(FilterOperator)}(@0)";
        }

        private bool IsColumnFilterPropertyTypeString(RadzenDataGridColumn<object> column)
        {
            if (column.Type == typeof(string))
            {
                return true;
            }

            var property = column.GetFilterProperty();
            if(property is not null)
            {
                var itemType = Data != null ? Data.AsQueryable().ElementType : typeof(object);
                var type = PropertyAccess.GetPropertyType(itemType, property);

                return type == typeof(string);
            }
            else
            {
                return false;
            }
        }

        string? prevSearch;
        string prevOrder = "";
        int? skip;
        async Task OnLoadData(LoadDataArgs args)
        {
            skip = args.Skip;

            if (prevSearch != searchText)
            {
                prevSearch = searchText;
                skip = 0;
            }

            if (!LoadData.HasDelegate)
            {
                var query = Query;

                if (query == null)
                {
                    return;
                }

                var filterOperator = FilterOperator == StringFilterOperator.Contains ?
                                        Radzen.FilterOperator.Contains :
                                            FilterOperator == StringFilterOperator.StartsWith ? Radzen.FilterOperator.StartsWith :
                                               FilterOperator == StringFilterOperator.EndsWith ? Radzen.FilterOperator.EndsWith : Radzen.FilterOperator.Equals;

                if (!string.IsNullOrEmpty(searchText))
                {
                    if (AllowFilteringByAllStringColumns && grid != null)
                    {
                        if (AllowFilteringByWord)
                        {
                            var words = searchText.Split(' ').Take(AllowFilteringByWordCount);

                            foreach (string word in words)
                            {
                                query = query.Where(grid.ColumnsCollection.Where(c => c.Filterable && IsColumnFilterPropertyTypeString(c))
                                    .Select(c => new FilterDescriptor() { Property = c.GetFilterProperty(), FilterValue = word, FilterOperator = filterOperator, Type = c.Type }), 
                                        LogicalFilterOperator.Or, FilterCaseSensitivity);
                            }
                        }
                        else
                        {
                            query = query.Where(grid.ColumnsCollection.Where(c => c.Filterable && IsColumnFilterPropertyTypeString(c))
                                .Select(c => new FilterDescriptor() { Property = c.GetFilterProperty(), FilterValue = searchText, FilterOperator = filterOperator, Type = c.Type }), 
                                    LogicalFilterOperator.Or, FilterCaseSensitivity);
                        }
                    }
                    else
                    {
                        if (AllowFilteringByWord)
                        {
                            var words = searchText.Split(' ').Take(AllowFilteringByWordCount);

                            foreach (string word in words)
                            {
                                query = query.Where(TextProperty!, word, FilterOperator, FilterCaseSensitivity);
                            }
                        }
                        else
                        {
                            query = query.Where(TextProperty!, searchText, FilterOperator, FilterCaseSensitivity);
                        }
                    }
                }

                if (!string.IsNullOrEmpty(args.OrderBy))
                {
                    query = query.OrderBy(args.OrderBy);
                }

                count = await Task.FromResult(query.Cast<object>().Count());

                pagedData = await Task.FromResult(query.Cast<object>().Skip(skip.HasValue ? skip.Value : 0).Take(args.Top.HasValue ? args.Top.Value : PageSize).ToList());

                internalView = query;

                if (prevOrder != args.OrderBy && JSRuntime != null)
                {
                    prevOrder = args.OrderBy!;
                    await JSRuntime.InvokeVoidAsync("Radzen.noop");
                }
            }
            else
            {
                await LoadData.InvokeAsync(new Radzen.LoadDataArgs() { Skip = skip, Top = args.Top, OrderBy = args.OrderBy, Sorts = args.Sorts, Filters = args.Filters, GetFilter = args.GetFilter, Filter = searchText });
            }
            
            if(PreserveRowSelectionOnPaging && selectedIndex != -1)
            {	
                var items = (LoadData.HasDelegate ? Data != null ? Data : Enumerable.Empty<object>() : (pagedData != null ? pagedData : Enumerable.Empty<object>())).OfType<object>().ToList();
                selectedIndex = Math.Clamp(selectedIndex, 0, items.Count - 1);
                
                if (grid != null && JSRuntime != null)
                {
                    await JSRuntime.InvokeAsync<int[]>("Radzen.focusTableRow", grid.GridId(), "ArrowDown", selectedIndex - 1, null);

                    await grid.OnRowSelect(items[selectedIndex], false);
                }
            }

        }

        private IEnumerable internalView = Enumerable.Empty<object>();

        /// <summary>
        /// Gets the view. The data with sorting, filtering and paging applied.
        /// </summary>
        /// <value>The view.</value>
        public new IEnumerable View
        {
            get
            {
                return internalView;
            }
        }

        /// <summary>
        /// Gets the items.
        /// </summary>
        /// <value>The items.</value>
        protected override IEnumerable<object> Items
        {
            get
            {
                return pagedData != null ? pagedData : Enumerable.Empty<object>();
            }
        }

        /// <summary>
        /// Selects the item from value.
        /// </summary>
        /// <param name="value">The value.</param>
        protected override void SelectItemFromValue(object? value)
        {
            if (value != null && Query != null)
            {
                if (!Multiple)
                {
                    bool raiseChange = false;

                    if (!string.IsNullOrEmpty(ValueProperty))
                    {
                        var item = Query.Where(new FilterDescriptor[]
                            { 
                                new FilterDescriptor() { Property = ValueProperty, FilterValue = value } 
                            }, LogicalFilterOperator.And, FilterCaseSensitivity.Default).FirstOrDefault();

                        if (item != null && SelectedItem != item)
                        {
                            SelectedItem = item;
                            raiseChange = true;
                        }
                    }
                    else
                    {
                        if (SelectedItem != internalValue)
                        {
                            SelectedItem = internalValue;
                            raiseChange = true;
                        }
                    }

                    if (raiseChange)
                    {
                        SelectedItemChanged.InvokeAsync(SelectedItem);
                        selectedItems.Clear();
                        selectedItems.Add(SelectedItem!);
                        try
                        {
                            if (grid != null && !isFirstRender && JSRuntime != null)
                            {
                                InvokeAsync(() => grid.SelectRow(SelectedItem!, false));
                                JSRuntime.InvokeVoid("Radzen.focusTableRow", grid.GridId(), "ArrowDown", Items.ToList().IndexOf(SelectedItem!) - 1, null);
                            }
                        }
                        catch { }
                    }
                }
                else
                {
                    var values = value as IEnumerable;
                    if (values != null)
                    {
                        var valueList = values.Cast<object>().ToList();
                        if (!string.IsNullOrEmpty(ValueProperty))
                        {
                            if (typeof(EnumerableQuery).IsAssignableFrom(Query.GetType()))
                            {
                                AddSelectedItemsByValue(Query, valueList);
                            }
                            else
                            {
                                // Non-in-memory (e.g. EF): keep the per-value query so the lookup stays server-side.
                                foreach (object v in valueList)
                                {
                                    var item = Query.Where(new FilterDescriptor[]
                                        {
                                            new FilterDescriptor() { Property = ValueProperty, FilterValue = v }
                                        }, LogicalFilterOperator.And, FilterCaseSensitivity.Default).FirstOrDefault();

                                    if (item != null && !selectedItems.AsQueryable().Where(i => object.Equals(GetItemOrValueFromProperty(i, ValueProperty), v)).Any())
                                    {
                                        selectedItems.Add(item);
                                    }
                                }
                            }
                        }
                        else
                        {
                            foreach (object v in valueList)
                            {
                                selectedItems.Add(v);
                            }
                        }

                    }
                }
            }
            else
            {
                selectedItem = null;
                selectedItems.Clear();
                if (grid != null)
                {
                    grid.selectedItems.Clear();
                }
            }
        }

        async System.Threading.Tasks.Task Clear()
        {
            if (Disabled)
            {
                return;
            }

            var canRequest = searchText != null;

            searchText = null;

            ResetFilterInput();
            internalValue = default(TValue);
            selectedItem = null;

            selectedItems.Clear();

            await ValueChanged.InvokeAsync((TValue?)(object?)internalValue);
            if (FieldIdentifier.FieldName != null) { EditContext?.NotifyFieldChanged(FieldIdentifier); }
            await Change.InvokeAsync(internalValue);

            if (!Multiple && grid != null)
            {
                await grid.SelectRow(default!, false);
            }

            if (canRequest)
            {
                await OnLoadData(new Radzen.LoadDataArgs() { Skip = 0, Top = PageSize, OrderBy = "" });
            }
        }

        string? previousSearch;

        /// <inheritdoc />
        protected override async Task HandleKeyPress(KeyboardEventArgs args, bool isFilter, bool? shouldSelectOnChange = null)
        {
            ArgumentNullException.ThrowIfNull(args);
            var gridInstance = grid;
            if (gridInstance == null)
            {
                return;
            }

            var items = (LoadData.HasDelegate ? Data != null ? Data : Enumerable.Empty<object>() : (pagedData != null ? pagedData : Enumerable.Empty<object>())).OfType<object>().ToList();

            var key = args.Code != null ? args.Code : args.Key;

            if (!args.AltKey && (key == "ArrowDown" || key == "ArrowUp"))
            {
                preventKeydown = true;

                try
                {
                    var newSelectedIndex = Math.Clamp(selectedIndex + (key == "ArrowUp" ? -1 : 1), 0, items.Count - 1);
                    var shouldChange = newSelectedIndex != selectedIndex;
                    if (shouldChange && JSRuntime != null)
                    {
                        selectedIndex = newSelectedIndex;
                        await JSRuntime.InvokeAsync<int[]>("Radzen.focusTableRow", gridInstance.GridId(), key, selectedIndex + (key == "ArrowUp" ? 1 : -1), null);
                        await gridInstance.OnRowSelect(items[selectedIndex], false);
                    }

                    if (!Multiple && JSRuntime != null)
                    {
                        var popupOpened = await JSRuntime.InvokeAsync<bool>("Radzen.popupOpened", PopupID);

                        if (shouldChange && (!popupOpened || gridInstance.IsVirtualizationAllowed()))
                        {
                            await OnSelectItem(items[selectedIndex], true);
                        }
                    }
                }
                catch (Exception)
                {
                    //
                }
            }
            else if (key == "Home" || key == "End")
            {
                preventKeydown = true;

                try
                {
                    var newSelectedIndex = key == "Home" ? 0 : items.Count - 1;
                    var shouldChange = newSelectedIndex != selectedIndex && newSelectedIndex >= 0;
                    if (shouldChange && JSRuntime != null)
                    {
                        selectedIndex = newSelectedIndex;
                        await JSRuntime.InvokeAsync<int[]>("Radzen.focusTableRow", gridInstance.GridId(), key == "Home" ? "ArrowDown" : "ArrowUp", key == "Home" ? selectedIndex - 1 : selectedIndex + 1, null);
                        await gridInstance.OnRowSelect(items[selectedIndex], false);
                    }

                    if (!Multiple && JSRuntime != null)
                    {
                        var popupOpened = await JSRuntime.InvokeAsync<bool>("Radzen.popupOpened", PopupID);

                        if (shouldChange && (!popupOpened || gridInstance.IsVirtualizationAllowed()))
                        {
                            await OnSelectItem(items[selectedIndex], true);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            else if (key == "PageUp" || key == "PageDown")
            {
                preventKeydown = true;

                try
                {
                    var pageStep = PageSize > 0 ? PageSize : 1;
                    var startIndex = selectedIndex >= 0 ? selectedIndex : (key == "PageDown" ? -1 : items.Count);
                    var newSelectedIndex = Math.Clamp(startIndex + (key == "PageUp" ? -pageStep : pageStep), 0, items.Count - 1);
                    var shouldChange = newSelectedIndex != selectedIndex && newSelectedIndex >= 0;
                    if (shouldChange && JSRuntime != null)
                    {
                        var previousIndex = selectedIndex;
                        selectedIndex = newSelectedIndex;
                        await JSRuntime.InvokeAsync<int[]>("Radzen.focusTableRow", gridInstance.GridId(), key == "PageUp" ? "ArrowUp" : "ArrowDown", previousIndex, null);
                        await gridInstance.OnRowSelect(items[selectedIndex], false);
                    }

                    if (!Multiple && JSRuntime != null)
                    {
                        var popupOpened = await JSRuntime.InvokeAsync<bool>("Radzen.popupOpened", PopupID);

                        if (shouldChange && (!popupOpened || gridInstance.IsVirtualizationAllowed()))
                        {
                            await OnSelectItem(items[selectedIndex], true);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            else if ((key == "ArrowLeft" || key == "ArrowRight") && !gridInstance.IsVirtualizationAllowed())
            {
                if (key == "ArrowLeft")
                {
                    await gridInstance.PrevPage();
                }
                else
                {
                    await gridInstance.NextPage();
                }
            }
            else if (key == "Enter" || key == "NumpadEnter")
            {
                preventKeydown = false;

                if (JSRuntime == null)
                {
                    return;
                }

                var popupOpened = await JSRuntime.InvokeAsync<bool>("Radzen.popupOpened", PopupID);

                if (!popupOpened)
                {
                    await OpenPopup(key, isFilter);
                }
                else
                {
                    if (!gridInstance.IsVirtualizationAllowed())
                    {
                        if (selectedIndex >= 0 && selectedIndex <= items.Count - 1)
                        {
                            await OnSelectItem(items[selectedIndex], true);
                        }
                    }

                    await CloseAndFocus();
                }
            }
            else if (args.AltKey && key == "ArrowDown")
            {
                preventKeydown = true;

                await OpenPopup(key, isFilter);
            }
            else if (key == "Escape" && JSRuntime != null)
            {
                preventKeydown = false;
                await ClosePopup(key);
                await JSRuntime.InvokeVoidAsync("Radzen.focusElement", UniqueID);
            }
            else if (key == "Tab")
            {
                preventKeydown = false;

                await ClosePopup(key);

                if (JSRuntime != null)
                {
                    await JSRuntime.InvokeVoidAsync("Radzen.focusNext", Element, args.ShiftKey, PopupID);
                }
            }
            else if ((key == "Delete" || key == "Backspace" && !isFilter) && AllowClear)
            {
                preventKeydown = true;

                if (!Multiple && selectedItem != null)
                {
                    selectedIndex = -1;
                    await OnSelectItem(null, true);
                }

                if (Multiple && !isFilter && (selectedItems.Count > 0 || SelectedValue is IEnumerable && SelectedValue is not string))
                {
                    selectedIndex = -1;
                    await Clear();
                }

                if (AllowFiltering && isFilter)
                {
                    Debounce(DebounceFilter, FilterDelay);
                }
            }
            else if (args.CtrlKey && (key == "KeyA" || key == "a" || key == "A") && Multiple && AllowSelectAll)
            {
                preventKeydown = true;

                await SelectAll();
            }
            else if (AllowFiltering && isFilter && FilterAsYouType)
            {
                preventKeydown = true;
                selectedIndex = -1;
            }
            else
            {
                preventKeydown = false;
            }
        }

        Task DebounceFilter()
        {
            return DebounceFilter(null);
        }

        async Task DebounceFilter(string? value)
        {
            if (value == null && JSRuntime != null)
            {
                value = await JSRuntime.InvokeAsync<string>("Radzen.getInputValue", search) ?? string.Empty;
            }

            if (value != null)
            {
                // The debouncer calls this from a timer thread; the filter input state belongs to the renderer.
                await InvokeAsync(() =>
                {
                    ApplyFilterInput(value);
                    return SearchTextChanged.InvokeAsync(SearchText);
                });
            }

            if (searchText != previousSearch)
            {
                previousSearch = searchText;
                _view = null;
                await InvokeAsync(RefreshAfterFilter);
            }
        }

        /// <inheritdoc />
        protected override async Task OnSearchTextChanged()
        {
            previousSearch = searchText;
            _view = null;
            await RefreshAfterFilter();
        }

        async Task CloseOnEscape(KeyboardEventArgs args)
        {
            var key = args.Code != null ? args.Code : args.Key;
            if (key == "Escape" && JSRuntime != null)
            {
                await ClosePopup(key);
                await JSRuntime.InvokeVoidAsync("Radzen.focusElement", UniqueID);
            }
        }

        async Task RefreshAfterFilter()
        {
            if (IsVirtualizationAllowed() && grid != null)
            {
                if(string.IsNullOrEmpty(searchText))
                {
                    if(LoadData.HasDelegate)
                    {
                        Data = Enumerable.Empty<object>();
                        await grid.Reload();
                    }
                    else
                    {
                        pagedData = null;
                        StateHasChanged();
                    }
                }

                if (grid.Virtualize != null)
                {
                    await grid.RefreshDataAsync();
                }
                else
                {
                    if(grid.LoadData.HasDelegate)
                    {
                        await grid.InvokeLoadData(0, PageSize);
                    }
                    else
                    {
                        await grid.Reload();
                    }
                }
            }

            StateHasChanged();

            if (!IsVirtualizationAllowed() && grid != null)
            {
                await grid.FirstPage(true);
            }

            if (JSRuntime != null)
            {
                await JSRuntime.InvokeAsync<string>("Radzen.repositionPopup", Element, PopupID);
            }
        }

        /// <inheritdoc />
        protected override Task OnFilterInput(ChangeEventArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);

            if (FilterAsYouType)
            {
                if (ResetSelectedIndexOnFilter)
                {
                    selectedIndex = -1;
                }

                Debounce(DebounceFilter, FilterDelay);
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Handles the filter event.
        /// </summary>
        /// <param name="args">The <see cref="ChangeEventArgs"/> instance containing the event data.</param>
        protected override async Task OnFilter(ChangeEventArgs args)
        {
            await DebounceFilter(args?.Value?.ToString());
        }

        async Task ClearSearchText()
        {
            searchText = null;
            ResetFilterInput();
            _view = null;
            await SearchTextChanged.InvokeAsync(searchText);
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeAsync<string>("Radzen.setInputValue", search, "");
            }
            await DebounceFilter();
        }

        /// <summary>
        /// Gets or sets a value indicating whether sorting is allowed.
        /// </summary>
        /// <value><c>true</c> if sorting is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowSorting { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether filtering is allowed.
        /// </summary>
        /// <value><c>true</c> if filtering is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public override bool AllowFiltering { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether filtering by all string columns is allowed.
        /// </summary>
        /// <value><c>true</c> if filtering by all string columns is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowFilteringByAllStringColumns { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether filtering by each entered word in the search term, sperated by a space, is allowed.
        /// </summary>
        /// <value><c>true</c> if filtering by individual words is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowFilteringByWord { get; set; }

        /// <summary>
        /// Gets or sets the AllowFilteringByWord max count.
        /// </summary>
        /// <value>The AllowFilteringByWord max count.</value>
        [Parameter]
        public int AllowFilteringByWordCount { get; set; } = 10;

        /// <summary>
        /// Gets or sets a value indicating whether DataGrid row can be selected on row click.
        /// </summary>
        /// <value><c>true</c> if DataGrid row can be selected on row click; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowRowSelectOnRowClick { get; set; } = true;

        async Task OnRowSelect(object item)
        {
            if (Disabled)
            {
                return;
            }

            await CloseAndFocus();

            if (AllowRowSelectOnRowClick)
            {
                await SelectItem(item);
                await FocusItem();
            }
        }
        /// <summary>
        /// Closes the dropdown popup and sets focus to the input element.
        /// </summary>
        /// <returns>A task that represents the asynchronous operation.</returns>
        public async Task CloseAndFocus()
        {
            if (!Disabled && !Multiple && JSRuntime != null)
            {
                await ClosePopup("Enter");
            }

            var of = OpenOnFocus;
            OpenOnFocus = false;

            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.focusElement", UniqueID, true);
            }

            OpenOnFocus = of;
        }

        /// <summary>
        /// Event handler for when an item is unselected by clicking a chip
        /// </summary>
        /// <param name="item">The item that is to be removed</param>
        protected virtual async Task OnChipRemove(object item)
        {
            if (!Disabled)
            {
                await SelectItem(item);
            }
        }

        /// <summary>
        /// Gets or sets the size of the component.
        /// </summary>
        [Parameter]
        public InputSize InputSize { get; set; } = InputSize.Medium;

        /// <inheritdoc />
        protected override string GetComponentCssClass()
        {
            return GetClassList("rz-dropdown").AddInputSize(InputSize).Add("rz-dropdown-chips", Chips && selectedItems.Count > 0).Add("rz-clear", AllowClear).ToString();
        }

        string PopupCssClass => ClassList.Create(Multiple ? "rz-multiselect-panel" : "rz-dropdown-panel")
                                         .AddInputSize(InputSize)
                                         .ToString();

        /// <inheritdoc />
        public override void Dispose()
        {
            base.Dispose();

            if (IsJSRuntimeAvailable && JSRuntime != null)
            {
                JSRuntime.InvokeVoid("Radzen.destroyPopup", PopupID);
            }

            GC.SuppressFinalize(this);
        }

        bool clicking;
        /// <summary>
        /// Handles the click event.
        /// </summary>
        /// <param name="args">The <see cref="MouseEventArgs"/> instance containing the event data.</param>
        public async Task OnAddClick(MouseEventArgs args)
        {
            if (clicking)
            {
                return;
            }

            try
            {
                clicking = true;

                await Add.InvokeAsync(args);
            }
            finally
            {
                clicking = false;
            }
        }

        /// <summary>
        /// Handles the reference to the DataGrid component.
        /// </summary>
        public RadzenDataGrid<object>? DataGrid
        {
            get
            {
                return grid;
            }
        }

        /// <summary>
        /// Resets component and deselects row
        /// </summary>
        public new async Task Reset() {
            base.Reset();

            if (!Multiple && grid != null)
            {
                await grid.SelectRow(default!, false);
            }
        }
    }
}
