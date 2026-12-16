using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// A powerful data grid component for displaying and manipulating tabular data with support for sorting, filtering, paging, grouping, editing, and selection.
    /// RadzenDataGrid provides a full-featured table with inline editing, master-detail views, virtualization, export capabilities, and extensive customization options.
    /// Supports single/multiple column sorting, simple/advanced filtering, grouping with aggregation, inline/cell editing with validation, and single/multiple row selection with checkbox columns.
    /// Features on-demand data loading via LoadData event for server-side operations, export to Excel and CSV formats, column/row templates, group headers/footers, and density modes (Default/Compact) for responsive layouts.
    /// The grid can work with in-memory collections or load data on-demand from APIs.
    /// Columns are defined using RadzenDataGridColumn components within the Columns template.
    /// </summary>
    /// <typeparam name="TItem">The type of data items displayed in the grid. Each row represents one instance of TItem.</typeparam>
    /// <example>
    /// Basic data grid with sorting, paging, and filtering:
    /// <code>
    /// &lt;RadzenDataGrid Data=@orders TItem="Order" AllowSorting="true" AllowPaging="true" AllowFiltering="true" PageSize="10"&gt;
    ///     &lt;Columns&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Property="OrderId" Title="Order ID" /&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Property="OrderDate" Title="Order Date" FormatString="{0:d}" /&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Property="CustomerName" Title="Customer" /&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Property="Total" Title="Total" FormatString="{0:C}" /&gt;
    ///     &lt;/Columns&gt;
    /// &lt;/RadzenDataGrid&gt;
    /// </code>
    /// Grid with inline editing:
    /// <code>
    /// &lt;RadzenDataGrid @ref=grid Data=@orders TItem="Order" EditMode="DataGridEditMode.Single"&gt;
    ///     &lt;Columns&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Property="OrderId" Title="ID" Frozen="true"&gt;
    ///             &lt;EditTemplate Context="order"&gt;
    ///                 &lt;RadzenNumeric @bind-Value="order.OrderId" Style="width:100%" /&gt;
    ///             &lt;/EditTemplate&gt;
    ///         &lt;/RadzenDataGridColumn&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Context="order" Filterable="false" Sortable="false" TextAlign="TextAlign.Right"&gt;
    ///             &lt;Template Context="order"&gt;
    ///                 &lt;RadzenButton Icon="edit" ButtonStyle="ButtonStyle.Light" Click="@(args =&gt; EditRow(order))" /&gt;
    ///             &lt;/Template&gt;
    ///             &lt;EditTemplate Context="order"&gt;
    ///                 &lt;RadzenButton Icon="check" ButtonStyle="ButtonStyle.Success" Click="@(args =&gt; SaveRow(order))" /&gt;
    ///                 &lt;RadzenButton Icon="close" ButtonStyle="ButtonStyle.Light" Click="@(args =&gt; CancelEdit(order))" /&gt;
    ///             &lt;/EditTemplate&gt;
    ///         &lt;/RadzenDataGridColumn&gt;
    ///     &lt;/Columns&gt;
    /// &lt;/RadzenDataGrid&gt;
    /// </code>
    /// Server-side data with LoadData:
    /// <code>
    /// &lt;RadzenDataGrid Data=@orders TItem="Order" LoadData=@LoadData Count=@count IsLoading=@isLoading
    ///                 AllowSorting="true" AllowFiltering="true" AllowPaging="true" PageSize="20"&gt;
    ///     &lt;Columns&gt;
    ///         &lt;RadzenDataGridColumn TItem="Order" Property="OrderId" Title="ID" /&gt;
    ///     &lt;/Columns&gt;
    /// &lt;/RadzenDataGrid&gt;
    /// 
    /// @code {
    ///     IEnumerable&lt;Order&gt; orders;
    ///     int count;
    ///     bool isLoading;
    /// 
    ///     async Task LoadData(LoadDataArgs args)
    ///     {
    ///         isLoading = true;
    ///         var result = await orderService.GetOrders(args.Skip, args.Top, args.OrderBy, args.Filter);
    ///         orders = result.Data;
    ///         count = result.Count;
    ///         isLoading = false;
    ///     }
    /// }
    /// </code>
    /// </example>
    [CascadingTypeParameter(nameof(TItem))]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2046, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2055, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2060, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2067, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2072, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2075, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2080, Justification = TrimMessages.DataTypePreserved)]
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2091, Justification = TrimMessages.DataTypePreserved)]
    public partial class RadzenDataGrid<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] TItem> : PagedDataBoundComponent<TItem> where TItem : notnull
    {
        private static readonly string[] DefaultGroupProperty = new string[] { "it" };

        /// <summary>
        /// Gets whether all inline edit validators in the DataGrid are currently valid.
        /// Use this property to check validation state before saving edited rows.
        /// </summary>
        /// <value><c>true</c> if all edit form validators are valid; otherwise, <c>false</c>. Returns <c>true</c> if no rows are being edited.</value>
        /// <remarks>
        /// Runs synchronous validators only. On .NET 11 and later it throws <see cref="InvalidOperationException"/> when a validator of an edited row
        /// registers asynchronous work. Use <see cref="IsValidAsync"/> in that case.
        /// </remarks>
        public bool IsValid
        {
            get
            {
                if (editContexts.Count == 0)
                {
                    return true;
                }

#pragma warning disable CS0618
                return editContexts.All(c => 
                { 
                    c.Value.Validate();
                    return !c.Value.GetValidationMessages().Any(); 
                });
#pragma warning restore CS0618
            }
        }

        /// <summary>
        /// Validates all rows that are being edited and awaits their asynchronous validators.
        /// Use this method instead of <see cref="IsValid"/> when the edited rows use asynchronous validation.
        /// </summary>
        /// <returns><c>true</c> if all edit form validators are valid; otherwise, <c>false</c>. Returns <c>true</c> if no rows are being edited.</returns>
        public async Task<bool> IsValidAsync()
        {
            foreach (var editContext in editContexts.Values.ToList())
            {
#if NET11_0_OR_GREATER
                if (!await editContext.ValidateAsync())
                {
                    return false;
                }
#else
                editContext.Validate();
#endif

                if (editContext.GetValidationMessages().Any())
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Gets whether the filter row (containing filter input controls for each column) is currently visible in the DataGrid.
        /// The filter row appears below the header row when filtering is enabled and at least one column is filterable.
        /// </summary>
        /// <value><c>true</c> if AllowFiltering is enabled, FilterMode includes Simple mode, and at least one filterable column exists; otherwise, <c>false</c>.</value>
        public bool FilterRowActive
        {
            get
            {
                return AllowFiltering && (columns.Where(c => c.GetVisible()).Any(c => c.FilterMode == FilterMode.Simple || c.FilterMode == FilterMode.SimpleWithMenu) || FilterMode == FilterMode.Simple || FilterMode == FilterMode.SimpleWithMenu) && columns.Where(column => column.Filterable && (!string.IsNullOrEmpty(column.GetFilterProperty()) || column.FilterTemplate != null)).Any();
            }
        }

        /// <summary>
        /// Gets or sets whether the DataGrid uses virtualization to improve performance with large datasets.
        /// When enabled, only visible rows are rendered in the DOM, with additional rows loaded as the user scrolls.
        /// Virtualization significantly reduces memory usage and initial render time for grids with thousands of rows.
        /// </summary>
        /// <value><c>true</c> to enable row virtualization; otherwise, <c>false</c>. Default is <c>false</c>.</value>
        [Parameter]
        public bool AllowVirtualization { get; set; }

        /// <summary>
        /// Gets or sets the number of additional rows to render before and after the visible viewport when virtualization is enabled.
        /// A higher overscan count reduces the chance of seeing blank space during fast scrolling, but increases the number of rendered elements.
        /// The optimal value depends on row height and typical scroll speed.
        /// </summary>
        /// <value>The number of extra rows to render outside the viewport. Default is 3 (determined by the Virtualize component).</value>
        [Parameter]
        public int VirtualizationOverscanCount { get; set; }

        internal void SetAllowVirtualization(bool allowVirtualization)
        {
            AllowVirtualization = allowVirtualization;
        }

        internal Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<TItem>? virtualize;
        internal Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<GroupResult>? groupVirtualize;

        /// <summary>
        /// Gets a reference to the underlying Blazor Virtualize component used for row virtualization.
        /// This reference can be used to programmatically control virtualization behavior or access virtualization state.
        /// Only available when <see cref="AllowVirtualization"/> is enabled and items are not grouped.
        /// </summary>
        /// <value>The Virtualize component reference, or null if virtualization is not active.</value>
        public Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<TItem>? Virtualize
        {
            get
            {
                return virtualize;
            }
        }

        List<TItem> virtualDataItems = new List<TItem>();

        int virtualItemsStartIndex;

        /// <summary>
        /// Clears the internal data cache and refreshes the DataGrid, reloading data from the source.
        /// When virtualization is enabled, this method refreshes the Virtualize component. Otherwise, it triggers a standard reload.
        /// Call this method after external data changes to ensure the grid displays current data.
        /// </summary>
        /// <returns>A task representing the asynchronous refresh operation.</returns>
        public async Task RefreshDataAsync()
        {
            reloadVersion++;
            ResetLoadData();

            if (Virtualize != null)
            {
                await Virtualize.RefreshDataAsync();
            }
            else
            {
                await ReloadInternal();
            }
        }

        /// <summary>
        /// Resets the internal LoadData state, forcing the next data operation to reload from the source.
        /// This is useful when you've made changes to the underlying data source and want to ensure the next load operation fetches fresh data
        /// instead of using cached arguments. Typically called before RefreshDataAsync or when manually managing data reload.
        /// </summary>
        public void ResetLoadData()
        {
            lastLoadDataArgs = null;
            pendingLoadDataArgs = null;
            loadDataResetVersion++;
        }

        string? lastLoadDataArgs;
        string? pendingLoadDataArgs;
        int loadDataResetVersion;
        int lastLoadDataStart;
        int lastLoadDataTop;
        CancellationTokenSource? loadDataCancellation;
        Task<bool> lastLoadDataTask = Task.FromResult(true);
        int reloadVersion;
        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        private async ValueTask<Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderResult<TItem>> LoadItems(Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderRequest request)
        {
            var view = AllowPaging ? PagedView : View;
            var top = request.Count;

            if(top <= 0)
            {
                top = PageSize;
            }

            var filter = isOData == true ?
                    allColumns.ToList().ToODataFilterString<TItem>() : allColumns.ToList().ToFilterString<TItem>();
            var loadDataArgs = $"{request.StartIndex}|{top}{GetOrderBy()}{filter}";

            if (lastLoadDataArgs != loadDataArgs)
            {
                var resetVersion = loadDataResetVersion;
                var loadTask = lastLoadDataTask;

                if (pendingLoadDataArgs != loadDataArgs || loadTask.IsCompleted)
                {
                    lastLoadDataTask = loadTask = InvokeLoadData(request.StartIndex, top, loadDataArgs: loadDataArgs);
                }

                if (!await loadTask)
                {
                    lastLoadDataArgs = null;
                    request.CancellationToken.ThrowIfCancellationRequested();
                    return new Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderResult<TItem>(virtualDataItems, Count + itemsToInsert.Count);
                }

                if (resetVersion == loadDataResetVersion)
                {
                    lastLoadDataArgs = loadDataArgs;
                }
            }
            else if (pendingLoadDataArgs != null)
            {
                pendingLoadDataArgs = null;
                CancelLoadData(Interlocked.Exchange(ref loadDataCancellation, null));
            }

            var totalItemsCount = (LoadData.HasDelegate ? Count : view.Count()) + itemsToInsert.Count;

            virtualDataItems = (LoadData.HasDelegate ? (itemsToInsert.Count > 0 ? itemsToInsert.ToList().Concat(Data ?? Enumerable.Empty<TItem>()) : Data) : itemsToInsert.Count > 0 ? itemsToInsert.ToList().Concat(view.Skip(request.StartIndex).Take(top)) : view.Skip(request.StartIndex).Take(top))?.ToList() ?? new List<TItem>();

            virtualItemsStartIndex = request.StartIndex;

            return new Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderResult<TItem>(virtualDataItems, totalItemsCount);
        }

        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        private async ValueTask<Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderResult<GroupResult>> LoadGroups(Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderRequest request)
        {
            var top = request.Count;

            if(top <= 0)
            {
                top = PageSize;
            }

            var view = AllowPaging ? PagedView : View;

            var query = Enumerable.Empty<TItem>().AsQueryable();
            var totalItemsCount = 0;
            _groupedPagedView = Enumerable.Empty<GroupResult>();

            if (Groups.Count > 0)
            {
                query = view.AsQueryable().OrderBy(Groups.Count > 0 ? string.Join(',', Groups.Select(g => g.Property)) : null);
                _groupedPagedView = await Task.FromResult(query.GroupByMany(Groups.Count > 0 ? Groups.Select(g => g.Property).ToArray() : DefaultGroupProperty).ToList());

                totalItemsCount = await Task.FromResult(_groupedPagedView.Count());
            }

            _view = view;

            return new Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderResult<GroupResult>(_groupedPagedView.Any() ? _groupedPagedView.Skip(request.StartIndex).Take(top) : _groupedPagedView, totalItemsCount);
        }

        RenderFragment DrawRows(IList<RadzenDataGridColumn<TItem>> visibleColumns)
        {
            return new RenderFragment(builder =>
            {
                if (AllowVirtualization)
                {
                    if(AllowGrouping && Groups.Count > 0 && !LoadData.HasDelegate)
                    {
                        builder.OpenComponent(0, typeof(Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<GroupResult>));
                        builder.AddAttribute(1, "ItemsProvider", new Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderDelegate<GroupResult>(LoadGroups));

                        builder.AddAttribute(2, "ChildContent", (RenderFragment<GroupResult>)((context) =>
                        {
                            return (RenderFragment)((b) =>
                            {
                                b.OpenComponent(3, typeof(RadzenDataGridGroupRow<TItem>));
                                b.AddAttribute(4, "Columns", visibleColumns);
                                b.AddAttribute(5, "Grid", this);
                                b.AddAttribute(6, "GroupResult", context);
                                b.AddAttribute(7, "Builder", b);
                                b.SetKey(context);
                                b.CloseComponent();
                            });
                        }));

                        builder.AddComponentReferenceCapture(8, c => { groupVirtualize = (Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<GroupResult>)c; });
                    }
                    else
                    {
                        builder.OpenComponent(0, typeof(Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<TItem>));
                        builder.AddAttribute(1, "ItemsProvider", new Microsoft.AspNetCore.Components.Web.Virtualization.ItemsProviderDelegate<TItem>(LoadItems));

                        builder.AddAttribute(2, "ChildContent", (RenderFragment<TItem>)((context) =>
                        {
                            return (RenderFragment)((b) =>
                            {
                                b.OpenComponent<RadzenDataGridRow<TItem>>(3);
                                b.AddAttribute(4, "Columns", visibleColumns);
                                b.AddAttribute(5, "Grid", this);
                                b.AddAttribute(6, "TItem", typeof(TItem));
                                b.AddAttribute(7, "Item", context);
                                b.AddAttribute(8, "InEditMode", IsRowInEditMode(context));
                                b.AddAttribute(9, "Index", virtualDataItems.IndexOf(context));

                                // Always supply the value because omitted parameters retain their previous value.
                                editContexts.TryGetValue(context, out EditContext? editContext);

                                b.AddAttribute(10, nameof(RadzenDataGridRow<TItem>.EditContext), editContext);

                                b.SetKey(context);
                                b.CloseComponent();
                            });
                        }));

                        if(VirtualizationOverscanCount != default(int))
                        {
                            builder.AddAttribute(1, "OverscanCount", VirtualizationOverscanCount);
                        }

                        builder.AddComponentReferenceCapture(8, c => { virtualize = (Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize<TItem>)c; });

                    }

                    builder.CloseComponent();
                }
                else
                {
                    DrawGroupOrDataRows(builder, visibleColumns);
                }
            });
        }

        internal void DrawGroupOrDataRows(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, IList<RadzenDataGridColumn<TItem>> visibleColumns)
        {
            if (Groups.Count > 0)
            {
                foreach (var group in GroupedPagedView)
                {
                    builder.OpenComponent(0, typeof(RadzenDataGridGroupRow<TItem>));
                    builder.AddAttribute(1, "Columns", visibleColumns);
                    builder.AddAttribute(3, "Grid", this);
                    builder.AddAttribute(5, "GroupResult", group);
                    builder.AddAttribute(6, "Builder", builder);
                    builder.CloseComponent();
                }
            }
            else
            {
                int i = 0;
                foreach (var item in PagedView)
                {
                    builder.OpenComponent<RadzenDataGridRow<TItem>>(0);
                    builder.AddAttribute(1, "Columns", visibleColumns);
                    builder.AddAttribute(2, "Index", i);
                    builder.AddAttribute(3, "Grid", this);
                    builder.AddAttribute(4, "TItem", typeof(TItem));
                    builder.AddAttribute(5, "Item", item);
                    builder.AddAttribute(6, "InEditMode", IsRowInEditMode(item));

                    // Always supply the value because omitted parameters retain their previous value.
                    editContexts.TryGetValue(item, out EditContext? editContext);

                    builder.AddAttribute(7, nameof(RadzenDataGridRow<TItem>.EditContext), editContext);

                    builder.SetKey(item);

                    builder.CloseComponent();
                    i++;
                }
            }
        }


        /// <summary>
        /// Gets or sets the callback used to load column filter data for DataGrid FilterMode.CheckBoxList filter mode.
        /// </summary>
        /// <value>The load filter data event callback.</value>
        [Parameter]
        public EventCallback<DataGridLoadColumnFilterDataEventArgs<TItem>> LoadColumnFilterData { get; set; }

        /// <summary>
        /// Gets or sets the load child data callback.
        /// </summary>
        /// <value>The load child data callback.</value>
        [Parameter]
        public EventCallback<Radzen.DataGridLoadChildDataEventArgs<TItem>> LoadChildData { get; set; }

        /// <summary>
        /// Gets or sets the accessible name of the grid, exposed via the <c>aria-label</c> attribute on the <c>role="grid"</c> or <c>role="treegrid"</c> element.
        /// When not set, an <c>aria-label</c> attribute supplied through <see cref="RadzenComponent.Attributes"/> is used.
        /// </summary>
        [Parameter]
        public string? AriaLabel { get; set; }

        /// <summary>
        /// Gets or sets the id of the element that labels the grid, exposed via the <c>aria-labelledby</c> attribute on the <c>role="grid"</c> or <c>role="treegrid"</c> element.
        /// When not set, an <c>aria-labelledby</c> attribute supplied through <see cref="RadzenComponent.Attributes"/> is used.
        /// </summary>
        [Parameter]
        public string? AriaLabelledBy { get; set; }

        static readonly string[] gridNameAttributes = { "aria-label", "aria-labelledby" };

        internal string? GridAriaLabel => AriaLabel ?? GetAttributeString("aria-label");

        internal string? GridAriaLabelledBy => AriaLabelledBy ?? GetAttributeString("aria-labelledby");

        string? GetAttributeString(string name)
        {
            return Attributes != null && Attributes.TryGetValue(name, out var value) ? Convert.ToString(value, Culture) : null;
        }

        IReadOnlyDictionary<string, object>? wrapperAttributesSource;
        IReadOnlyDictionary<string, object>? wrapperAttributes;

        internal IReadOnlyDictionary<string, object>? WrapperAttributes
        {
            get
            {
                if (Attributes == null || !gridNameAttributes.Any(Attributes.ContainsKey))
                {
                    return Attributes;
                }

                if (!ReferenceEquals(wrapperAttributesSource, Attributes))
                {
                    wrapperAttributesSource = Attributes;
                    wrapperAttributes = Attributes.Where(a => !gridNameAttributes.Contains(a.Key)).ToDictionary(a => a.Key, a => a.Value);
                }

                return wrapperAttributes;
            }
        }

        private string? expandChildItemAriaLabel;

        /// <summary>
        /// Gets or sets the expand child item aria label text.
        /// </summary>
        /// <value>The expand child item aria label text.</value>
        [Parameter]
        public string? ExpandChildItemAriaLabel { get => expandChildItemAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_ExpandChildItemAriaLabel)); set => expandChildItemAriaLabel = value; }

        private string? expandGroupAriaLabel;

        /// <summary>
        /// Gets or sets the expand group aria label text.
        /// </summary>
        /// <value>The expand group aria label text.</value>
        [Parameter]
        public string? ExpandGroupAriaLabel { get => expandGroupAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_ExpandGroupAriaLabel)); set => expandGroupAriaLabel = value; }

        private string? filterToggleAriaLabel;

        /// <summary>
        /// Gets or sets the date simple filter toggle aria label text.
        /// </summary>
        /// <value>The date simple filter toggle aria label text.</value>
        [Parameter]
        public string? FilterToggleAriaLabel { get => filterToggleAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_FilterToggleAriaLabel)); set => filterToggleAriaLabel = value; }

        /// <summary>
        /// Gets or sets a value indicating whether DataGrid data cells will follow the header cells structure in composite columns.
        /// </summary>
        /// <value><c>true</c> if DataGrid data cells will follow the header cells structure in composite columns; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowCompositeDataCells { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether DataGrid data body show empty message.
        /// </summary>
        [Parameter]
        public bool ShowEmptyMessage { get; set; } = true;

        /// <summary>
        /// Gets or sets value if headers are shown.
        /// </summary>
        /// <value>If headers are shown value.</value>
        [Parameter]
        public bool ShowHeader { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether DataGrid is responsive.
        /// </summary>
        /// <value><c>true</c> if DataGrid is Responsive; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool Responsive { get; set; }

        /// <summary>
        /// Gets or sets a function that translates the display text of enum values shown in the cells, the exported values, the enum filter options
        /// and the check-box list filter. It receives the <see cref="System.ComponentModel.DataAnnotations.DisplayAttribute"/> description or name,
        /// the <see cref="System.ComponentModel.DescriptionAttribute"/> description or the member name of the enum value.
        /// Use <see cref="EnumTranslationFunc"/> when the translation needs the enum value or its type.
        /// </summary>
        [Parameter]
        public Func<string, string>? EnumFilterTranslationFunc { get; set; }

        /// <summary>
        /// Gets or sets a function that translates enum values shown in the cells, the exported values, the enum filter options
        /// and the check-box list filter. It receives the enum value itself, so it can tell apart members of different enums that share a name
        /// and can call a typed localization service. It takes precedence over <see cref="EnumFilterTranslationFunc"/>;
        /// return <c>null</c> to fall back to the display text and <see cref="EnumFilterTranslationFunc"/> for that value.
        /// </summary>
        [Parameter]
        public Func<Enum, string?>? EnumTranslationFunc { get; set; }

        /// <summary>
        /// The grouped and paged View
        /// </summary>
        IEnumerable<GroupResult>? _groupedPagedView;
        /// <summary>
        /// Gets the view grouped and paged.
        /// </summary>
        /// <value>The grouped paged view.</value>
        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        public IEnumerable<GroupResult> GroupedPagedView
        {
            get
            {
                if (_groupedPagedView == null)
                {
                    var orderBy = GetOrderBy();
                    var query = Groups.Count(g => g.SortOrder == null) == Groups.Count || !string.IsNullOrEmpty(orderBy) ? View : View.OrderBy(string.Join(',', Groups.Select(g => $"{g.Property} {(g.SortOrder == null ? "" : g.SortOrder == SortOrder.Ascending ? " asc" : " desc")}")));
                    var v = (AllowPaging && !LoadData.HasDelegate ? query.Skip(skip).Take(PageSize) : query).ToList().AsQueryable();
                    _groupedPagedView = v.GroupByMany(Groups.Select(g => g.Property).ToArray()).ToList();
                }
                return _groupedPagedView;
            }
        }

        internal async Task RemoveGroupAsync(GroupDescriptor gd)
        {
            Groups.Remove(gd);
            _groupedPagedView = null;

            var column = columns.Where(c => c.GetGroupProperty() == gd.Property).FirstOrDefault();
            if (column != null)
            {
                await Group.InvokeAsync(new DataGridColumnGroupEventArgs<TItem>() { Column = column, GroupDescriptor = null });
            }

            if (IsVirtualizationAllowed())
            {
                StateHasChanged();
                await InvokeAsync(Reload);
            }
        }

        /// <summary>
        /// Gets or sets the column group callback.
        /// </summary>
        /// <value>The column group callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnGroupEventArgs<TItem>> Group { get; set; }

        internal string getFrozenColumnClass(RadzenDataGridColumn<TItem> column)
        {
            if (!column.IsFrozen())
            {
                return "";
            }

            // Frozen columns are grouped to:
            // - left frozen columns: all of the frozen columns marked by FrozenColumnPosition.Left from left till the first not frozen column
            // - left inner frozen columns: any frozen column marked by FrozenColumnPosition.Left which are not "left frozen columns"
            // - right frozen columns: all of the frozen columns marked by FrozenColumnPosition.Right from right till the first not frozen column
            // - right inner frozen columns: any frozen column marked by FrozenColumnPosition.Right which are not "right frozen columns"

            // According to https://github.com/w3c/csswg-drafts/issues/1656 stucked columns cannot be detected by pseudo classes, so the stucked state had to be managed somehow.

            // A good solution for the problem, might be:
            // https://stackoverflow.com/questions/25308823/targeting-positionsticky-elements-that-are-currently-in-a-stuck-state
            // https://codepen.io/TomAnthony/pen/qBqgErK
            // It seemed too complicated, so left + right frozen columns problme has been solved by following css classes:
            // - rz-frozen-cell-left            all of the "left frozen columns" get this class
            // - rz-frozen-cell-left-end        the most right column of the "left frozen columns" get this class to draw the shadow for it
            // - rz-frozen-cell-left-inner      all of the "left inner frozen columns" get this class
            // - rz-frozen-cell-right           all of the "right frozen columns" get this class
            // - rz-frozen-cell-right-end       the most left column of the "right frozen columns" get this class to draw the shadow for it
            // - rz-frozen-cell-right-inner     all of the "right inner frozen columns" get this class

            if (column.FrozenPosition == FrozenColumnPosition.Left)
            {
                for(var i=0; i<ColumnsCollection.Count; i++)
                {
                    if (ColumnsCollection[i] == column)
                    {
                        if (i + 1 < ColumnsCollection.Count && (!ColumnsCollection[i + 1].IsFrozen() || ColumnsCollection[i + 1].FrozenPosition == FrozenColumnPosition.Right))
                        {
                            return "rz-frozen-cell rz-frozen-cell-left rz-frozen-cell-left-end";
                        }
                        else
                        {
                            return "rz-frozen-cell rz-frozen-cell-left";
                        }
                    }
                    if(!ColumnsCollection[i].IsFrozen())
                    {
                        break;
                    }
                }
                return "rz-frozen-cell rz-frozen-cell-left-inner";
            }

            for (var i = ColumnsCollection.Count-1; i >=0; i--)
            {
                if (ColumnsCollection[i] == column)
                {
                    if (i - 1 >=0 && (!ColumnsCollection[i-1].IsFrozen() || ColumnsCollection[i-1].FrozenPosition == FrozenColumnPosition.Left))
                    {
                        return "rz-frozen-cell rz-frozen-cell-right rz-frozen-cell-right-end";
                    }
                    else
                    {
                        return "rz-frozen-cell rz-frozen-cell-right";
                    }
                }
                if (!ColumnsCollection[i].IsFrozen())
                {
                    break;
                }
            }
            return "rz-frozen-cell rz-frozen-cell-right-inner";
        }

        internal string getColumnAlignClass(RadzenDataGridColumn<TItem> column)
        {
            return $"rz-text-align-{column.TextAlign.ToString().ToLower(CultureInfo.InvariantCulture)}";
        }

        /// <summary>
        /// The filter operator style for dates.
        /// </summary>
        /// <param name="column">The column.</param>
        /// <param name="value">The value.</param>
        /// <returns>System.String.</returns>
        protected string DateFilterOperatorStyle(RadzenDataGridColumn<TItem> column, FilterOperator value)
        {
            ArgumentNullException.ThrowIfNull(column);

            return column.GetFilterOperator() == value ?
                "rz-listbox-item  rz-state-highlight" :
                "rz-listbox-item ";
        }

        bool preventKeyDown = true;
        bool stopKeydownPropagation;

        int focusedIndex = -1;
        int focusedCellIndex;
        int focusedVirtualRowIndex = -1;

        TItem? GetFocusedItem()
        {
            return GetFocusedItem(out _);
        }

        TItem? GetFocusedItem(out int index)
        {
            if (IsVirtualizationAllowed() && focusedVirtualRowIndex > 0)
            {
                index = focusedVirtualRowIndex - HeaderRowCount() - 1 - virtualItemsStartIndex;
                return virtualDataItems.ElementAtOrDefault(index);
            }

            var rowIndex = focusedIndex - 1;
            if (FilterRowActive)
            {
                rowIndex = rowIndex - 1;
            }

            if (!HasDetailRows())
            {
                index = rowIndex;
                return PagedView.ElementAtOrDefault(index);
            }

            var row = 0;
            index = 0;
            foreach (var item in PagedView)
            {
                if (row == rowIndex)
                {
                    return item;
                }

                row++;

                if (HasDetailRow(item))
                {
                    if (row == rowIndex)
                    {
                        break;
                    }

                    row++;
                }

                index++;
            }

            index = -1;
            return default;
        }

        int DetailRowsAbove(List<TItem> pagedItems, int index)
        {
            return HasDetailRows() ? pagedItems.Take(index).Count(HasDetailRow) : 0;
        }

        bool TryGetFocusedRowItem([NotNullWhen(true)] out TItem? item)
        {
            item = focusedIndex > 0 && !IsVirtualizationAllowed() ? GetFocusedItem() : default;
            return item != null;
        }

        void SyncFocusedIndex(TItem item)
        {
            var pagedItems = PagedView.ToList();
            var index = pagedItems.FindIndex(x => ItemEquals(x, item));

            if (index >= 0)
            {
                focusedIndex = index + DetailRowsAbove(pagedItems, index) + 1 + (FilterRowActive ? 1 : 0);
            }
        }

        bool HasDetailRows()
        {
            return expandedItems.Count > 0 && (Template != null || EditTemplate != null);
        }

        bool HasDetailRow(TItem item)
        {
            return (Template != null || (EditTemplate != null && IsRowInEditMode(item))) && IsRowExpanded(item);
        }

        internal Func<bool>? HasActiveDescendant { get; set; }

        bool hasActiveRow;

        internal string? GetActiveDescendantId()
        {
            if (HasActiveDescendant != null)
            {
                return HasActiveDescendant() ? $"{GetId()}-active-item" : null;
            }

            return hasActiveRow ? $"{GetId()}-active-item" : null;
        }

        internal string? GridId()
        {
            return GetId();
        }

        /// <summary>
        /// Gets or sets the tabindex applied to the grid element. Set to <c>0</c> by default so the grid is a tab stop.
        /// Embedding components can set it to <c>-1</c> to remove the grid from the tab order.
        /// </summary>
        /// <value>The tabindex of the grid element.</value>
        [Parameter]
        public int TabIndex { get; set; }

        async Task FocusRow(string key)
        {
            try
            {
                if (JSRuntime != null)
                {
                    var result = await JSRuntime.InvokeAsync<int[]>("Radzen.focusTableRow", UniqueID, key, focusedIndex, focusedCellIndex, IsVirtualizationAllowed(), columnWindow?.All.Count, focusedVirtualRowIndex > 0 ? focusedVirtualRowIndex : null);
                    focusedIndex = result[0];
                    focusedCellIndex = result[1];
                    focusedVirtualRowIndex = result.Length > 2 ? result[2] : -1;
                    hasActiveRow = true;

                    if (columnWindow != null && (key == "ArrowLeft" || key == "ArrowRight"))
                    {
                        await FocusVirtualCell(focusedIndex, focusedCellIndex);
                    }
                }
            }
            catch (Exception)
            {
                //
            }
        }

        /// <summary>
        /// Gets or sets key down callback.
        /// </summary>
        /// <value>The key down callback.</value>
        [Parameter]
        public EventCallback<KeyboardEventArgs> KeyDown { get; set; }

        /// <summary>
        /// Handles the blur event.
        /// </summary>
        /// <param name="args">The <see cref="FocusEventArgs"/> instance containing the event data.</param>
        protected virtual async Task OnBlur(FocusEventArgs args)
        {
            focusedVirtualColumn = -1;

            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.clearFocusedHeaderCell", UniqueID);
            }
        }

        /// <summary>
        /// Handles the key down event.
        /// </summary>
        /// <param name="args">The <see cref="KeyboardEventArgs"/> instance containing the event data.</param>
        protected virtual async Task OnKeyDown(KeyboardEventArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            await KeyDown.InvokeAsync(args);

            var key = args.Code != null ? args.Code : args.Key;

            if (key == "ArrowDown" || key == "ArrowUp" || key == "ArrowLeft" || key == "ArrowRight")
            {
                preventKeyDown = true;
                stopKeydownPropagation = true;

                if (focusedIndex == 0 && AllowFiltering && (FilterMode == FilterMode.Advanced || FilterMode == FilterMode.CheckBoxList) && key == "ArrowDown" && args.AltKey)
                {
                    var column = ColumnsCollection.Where(c => c.GetVisible()).ElementAtOrDefault(focusedCellIndex);
                    if (column != null && column.headerCell != null && column.Filterable)
                    {
                        await column.headerCell.OpenFilter();
                    }
                    return;
                }
                else if ((Template != null || LoadChildData.HasDelegate) && (key == "ArrowLeft" || key == "ArrowRight"))
                {
                    var item = GetFocusedItem(out var itemIndex);
                    if (item != null)
                    {
                        if (key == "ArrowLeft")
                        {
                            await CollapseItem(item);
                            return;
                        }
                        else if (key == "ArrowRight")
                        {
                            if (IsItemExpandable(item, itemIndex))
                            {
                                await ExpandItem(item);
                            }
                            return;
                        }
                    }
                }

                await FocusRow(key);
            }
            else if (key == "PageUp" || key == "PageDown" || key == "Home" || key == "End")
            {
                preventKeyDown = true;
                stopKeydownPropagation = true;

                await FocusRow(key);
            }
            else if (key == "Space" || key == "Enter")
            {
                preventKeyDown = true;
                stopKeydownPropagation = true;

                if (focusedIndex == 0)
                {
                    var column = ColumnsCollection.Where(c => c.GetVisible()).ElementAtOrDefault(focusedCellIndex);
                    if (column != null)
                    {
                        await OnSort(args, column);
                    }
                }
                else
                {
                    var itemToSelect = GetFocusedItem();
                    if (itemToSelect != null)
                    {
                        if (SelectionMode == DataGridSelectionMode.Multiple && !args.ShiftKey)
                        {
                            selectedItems.Clear();
                        }

                        await SelectRow(itemToSelect, true);
                    }
                }
            }
            else
            {
                // Nothing changed for a key the grid does not handle, so skip the re-render - holding a key repeats keydown.
                skipKeyDownRender = !preventKeyDown && !stopKeydownPropagation && !KeyDown.HasDelegate;

                preventKeyDown = false;
                stopKeydownPropagation = false;
            }
        }

        bool skipKeyDownRender;

        /// <inheritdoc />
        protected override bool ShouldRender()
        {
            if (skipKeyDownRender)
            {
                skipKeyDownRender = false;
                return false;
            }

            return !exporting && base.ShouldRender();
        }

        /// <summary>
        /// Called when filter key pressed.
        /// </summary>
        /// <param name="args">The <see cref="EventArgs"/> instance containing the event data.</param>
        /// <param name="column">The column.</param>
        protected virtual void OnFilterKeyPress(EventArgs args, RadzenDataGridColumn<TItem> column)
        {
            if (FilterAsYouType)
            {
                Debounce(() => DebounceFilter(column), FilterDelay);
            }
        }

        EventCallback<KeyboardEventArgs> getFilterKeyDownHandler(RadzenDataGridColumn<TItem> column)
        {
            return FilterAsYouType ?
                EventCallback.Factory.Create(this, new Action<KeyboardEventArgs>(args => OnFilterKeyPress(args, column)).AsNonRenderingEventHandler()) :
                default;
        }

        async Task DebounceFilter(RadzenDataGridColumn<TItem> column)
        {
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.triggerChange", getFilterInputId(column), getFilterInputText(column));
            }
        }

        static string getFilterInputText(RadzenDataGridColumn<TItem> column)
        {
            return column.GetFilterInputValue()?.ToString() ?? string.Empty;
        }

        Task OnSimpleFilterChange(string? value, RadzenDataGridColumn<TItem> column)
        {
            if (string.IsNullOrEmpty(value) && column.GetFilterInputValue() == null)
            {
                return Task.CompletedTask;
            }

            return OnFilter(new ChangeEventArgs() { Value = value }, column);
        }

        /// <summary>
        /// Applies the date filter by filter operator.
        /// </summary>
        /// <param name="column">The column.</param>
        /// <param name="filterOperator">The filter operator.</param>
        protected void ApplyDateFilterByFilterOperator(RadzenDataGridColumn<TItem> column, FilterOperator filterOperator)
        {
            ArgumentNullException.ThrowIfNull(column);
            column.SetFilterOperator(filterOperator);
            SaveSettings();
        }

        internal IJSRuntime? GetJSRuntime()
        {
            return JSRuntime;
        }

        private List<RadzenDataGridColumn<TItem>> columns = new List<RadzenDataGridColumn<TItem>>();
        internal readonly List<RadzenDataGridColumn<TItem>> childColumns = new List<RadzenDataGridColumn<TItem>>();
        internal List<RadzenDataGridColumn<TItem>> allColumns = new List<RadzenDataGridColumn<TItem>>();
        private List<RadzenDataGridColumn<TItem>> allPickableColumns = new List<RadzenDataGridColumn<TItem>>();

        /// <summary>
        /// Gives the grid a custom header, allowing the adding of components to create custom tool bars in addtion to column grouping and column picker
        /// </summary>
        [Parameter]
        public RenderFragment? HeaderTemplate { get; set; }

        /// <summary>
        /// Gives the grid a custom footer, allowing the adding of components to create custom tool bars or custom pagination
        /// </summary>
        [Parameter]
        public RenderFragment? FooterTemplate { get; set; }

        internal object? selectedColumns;

        RadzenDropDownDataGrid<object>? columnPickerGrid;

        IEnumerable<object> SelectedPickableColumns => selectedColumns as IEnumerable<object> ?? Enumerable.Empty<object>();

        bool? AllColumnsPickerState => !SelectedPickableColumns.Any()
            ? false
            : SelectedPickableColumns.Count() >= allPickableColumns.Count ? true : (bool?)null;

        async Task ToggleAllColumnsPicker()
        {
            var allSelected = SelectedPickableColumns.Count() >= allPickableColumns.Count;
            selectedColumns = allSelected ? new List<object>() : allPickableColumns.Cast<object>().ToList();
            await ToggleColumns();
        }

        /// <summary>
        /// Gets or sets the columns.
        /// </summary>
        /// <value>The columns.</value>
        [Parameter]
        public RenderFragment? Columns { get; set; }

        internal void UpdateColumnsOrder()
        {
            if (allColumns.Any(c => c.GetOrderIndex().HasValue))
            {
                var columnsWithoutOrderIndex = columns.Where(c => !c.GetOrderIndex().HasValue).ToList();
                for (var i = 0; i < columnsWithoutOrderIndex.Count; i++)
                {
                    columnsWithoutOrderIndex[i].SetOrderIndex(columns.IndexOf(columnsWithoutOrderIndex[i]));
                }

                columns = columns.OrderBy(c => c.GetOrderIndex()).ToList();

                if (AllowColumnPicking)
                {
                    allPickableColumns = allColumns.Where(c => c.Pickable).OrderBy(c => c.GetOrderIndex()).ToList();
                }
            }
        }

        internal void AddColumn(RadzenDataGridColumn<TItem> column)
        {
            if (!columns.Contains(column) && column.Parent == null)
            {
                columns.Add(column);
            }

            if (!childColumns.Contains(column) && column.Parent != null)
            {
                childColumns.Add(column);

                var level = column.GetLevel();
                if (level > deepestChildColumnLevel)
                {
                    deepestChildColumnLevel = level;
                }
            }

            var descriptor = sorts.Where(d => d.Property == column?.GetSortProperty()).FirstOrDefault();
            if (descriptor == null && column.SortOrder.HasValue)
            {
                descriptor = new SortDescriptor() { Property = column.GetSortProperty(), SortOrder = column.SortOrder.Value };
                sorts.Add(descriptor);
            }

            if (!allColumns.Contains(column))
            {
                allColumns.Add(column);
            }

            ApplyGroupedColumnVisibility(column);

            if (AllowColumnPicking)
            {
                selectedColumns = allColumns.Where(c => c.Pickable && c.GetVisible()).ToList();
                allPickableColumns = allColumns.Where(c => c.Pickable).ToList();
            }

            UpdateColumnsOrder();

            StateHasChanged();
        }

        internal void UpdatePickableColumn(RadzenDataGridColumn<TItem> column, bool visible)
        {
            if (selectedColumns == null)
            {
                return;
            }

            var columnsList = ((IEnumerable<object>)selectedColumns).ToList();
            if (visible)
            {
                if (!columnsList.Contains(column))
                {
                    columnsList.Add(column);
                }
            }
            else
            {
                if (columnsList.Contains(column))
                {
                    columnsList.Remove(column);
                }
            }

            selectedColumns = columnsList;
        }

        /// <summary>
        /// Updates pickable columns.
        /// </summary>
        public void UpdatePickableColumns()
        {
            if (allColumns.Any(c => c.Pickable))
            {
                if (AllowColumnPicking)
                {
                    allPickableColumns = allColumns.Where(c => c.Pickable).OrderBy(c => c.GetOrderIndex()).ToList();
                }
            }
        }

        internal void RemoveColumn(RadzenDataGridColumn<TItem> column)
        {
            columns.Remove(column);

            childColumns.Remove(column);

            allColumns.Remove(column);

            groupedColumns.Remove(column);

            UpdateColumnsOrder();

            if (!disposed)
            {
                try { InvokeAsync(StateHasChanged); } catch { }
            }
        }

        async Task ToggleColumns()
        {
            if (selectedColumns == null)
            {
                selectedColumns = Array.Empty<RadzenDataGridColumn<TItem>>();
            }

            var selected = ((IEnumerable<object>)selectedColumns).Cast<RadzenDataGridColumn<TItem>>();

            foreach (var c in allPickableColumns)
            {
                c.SetVisible(selected.Contains(c));
            }

            await PickedColumnsChanged.InvokeAsync(new DataGridPickedColumnsChangedEventArgs<TItem>() { Columns = selected });
            SaveSettings();

            if (QueryOnlyVisibleColumns)
            {
                await Reload();
            }
        }

        /// <summary>
        /// Gets or sets the picked columns changed callback.
        /// </summary>
        /// <value>The picked columns changed callback.</value>
        [Parameter]
        public EventCallback<DataGridPickedColumnsChangedEventArgs<TItem>> PickedColumnsChanged { get; set; }

        internal string getFilterInputId(RadzenDataGridColumn<TItem> column)
        {
            return string.Join("", $"{UniqueID}".Split('.')) + column.GetFilterProperty();
        }

        internal string getFilterDateFormat(RadzenDataGridColumn<TItem> column)
        {
            if (column != null && !string.IsNullOrEmpty(column.FormatString))
            {
                return column.FormatString.Replace("{0:", "", StringComparison.Ordinal).Replace("}", "", StringComparison.Ordinal);
            }

            return FilterDateFormat;
        }

        internal RenderFragment DrawNumericFilter(RadzenDataGridColumn<TItem> column, bool force = true, bool isFirst = true)
        {
            return new RenderFragment(builder =>
            {
                var type = column.FilterPropertyType != null && Nullable.GetUnderlyingType(column.FilterPropertyType) != null ?
                    column.FilterPropertyType : (column.FilterPropertyType != null ? typeof(Nullable<>).MakeGenericType(column.FilterPropertyType) : typeof(object));

                var numericType = typeof(RadzenNumeric<>).MakeGenericType(type);

                builder.OpenComponent(0, numericType);

                builder.AddAttribute(1, "Value", isFirst ? column.GetFilterValue() : column.GetSecondFilterValue());
                builder.AddAttribute(2, "ShowUpDown", column.ShowUpDownForNumericFilter());
                builder.AddAttribute(3, "Style", "width:100%");
                builder.AddAttribute(4, "InputAttributes", new Dictionary<string,object>(){ { "aria-label", column.Title + $"{(!isFirst ? " second " : " ")}filter value " + (isFirst ? column.GetFilterValue() : column.GetSecondFilterValue()) } });
                builder.AddAttribute(5, "id", getFilterInputId(column) + (isFirst ? "f" : "s"));

                Action<object> action;
                if (force)
                {
                    action = args => InvokeAsync(() => OnFilter(new ChangeEventArgs() { Value = args }, column, isFirst));
                }
                else
                {
                    action = args => { column.SetFilterValue(args, isFirst); SaveSettings(); };
                }

                var createMethod = typeof(NumericFilterEventCallback).GetMethod("Create");
                var actionMethod = typeof(NumericFilterEventCallback).GetMethod("Action");
                if (createMethod != null && actionMethod != null)
                {
                    var eventCallbackGenericCreate = createMethod.MakeGenericMethod(type);
                    var eventCallbackGenericAction = actionMethod.MakeGenericMethod(type);

                    builder.AddAttribute(3, "Change", eventCallbackGenericCreate.Invoke(this,
                        new object[] { this, eventCallbackGenericAction.Invoke(this, new object[] { action })! })!);
                }

                builder.AddAttribute(4, "Disabled", !column.CanSetFilterValue());

                builder.CloseComponent();
            });
        }

        /// <summary>
        /// Called when filter.
        /// </summary>
        /// <param name="args">The <see cref="ChangeEventArgs"/> instance containing the event data.</param>
        /// <param name="column">The column.</param>
        /// <param name="force">if set to <c>true</c> [force].</param>
        /// <param name="isFirst">if set to <c>true</c> [is first].</param>
        protected virtual async Task OnFilter(ChangeEventArgs args, RadzenDataGridColumn<TItem> column, bool force = false, bool isFirst = true)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(column);
            string property = column.GetFilterProperty();
            if (AllowFiltering && column.Filterable)
            {
                if (!object.Equals(isFirst ? column.GetFilterValue() : column.GetSecondFilterValue(), args.Value) || force)
                {
                    column.SetFilterValue(args.Value, isFirst);
                    skip = 0;
                    CurrentPage = 0;

                    await Filter.InvokeAsync(new DataGridColumnFilterEventArgs<TItem>()
                    {
                        Column = column,
                        FilterValue = column.GetFilterValue(),
                        SecondFilterValue = column.GetSecondFilterValue(),
                        FilterOperator = column.GetFilterOperator(),
                        SecondFilterOperator = column.GetSecondFilterOperator(),
                        LogicalFilterOperator = column.GetLogicalFilterOperator()
                    });

                    if (FilterMode == FilterMode.CheckBoxList)
                    {
                        allColumns.ToList().ForEach(c =>
                        {
                            c.ClearFilterValues();
                        });
                    }

                    SaveSettings();

                    if (LoadData.HasDelegate && IsVirtualizationAllowed())
                    {
                        isOData = Data != null && typeof(ODataEnumerable<TItem>).IsAssignableFrom(Data.GetType());
                        Data = null;
                        ResetLoadData();
                    }

                    await InvokeAsync(ReloadInternal);

                    if (IsVirtualizationAllowed())
                    {
                        StateHasChanged();
                    }
                }
            }
        }


        /// <summary>
        /// Gets the columns collection.
        /// </summary>
        /// <value>The columns collection.</value>
        public IList<RadzenDataGridColumn<TItem>> ColumnsCollection
        {
            get
            {
                return columns;
            }
        }

        /// <summary>
        /// Gets or sets the column sort callback.
        /// </summary>
        /// <value>The column sort callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnSortEventArgs<TItem>> Sort { get; set; }

        internal async Task OnSort(EventArgs args, RadzenDataGridColumn<TItem> column)
        {
            if (AllowSorting && column.Sortable)
            {
                if (GotoFirstPageOnSort)
                {
                    topPager?.FirstPage();
                    bottomPager?.FirstPage();
                    CurrentPage = 0;
                }

                var property = column.GetSortProperty();

                SetNextColumnSortOrder(column);
                await Sort.InvokeAsync(new DataGridColumnSortEventArgs<TItem>() { Column = column, SortOrder = column.GetSortOrder() });
                SaveSettings();

                if (LoadData.HasDelegate && IsVirtualizationAllowed())
                {
                    Data = null;
                    ResetLoadData();
                }

                await InvokeAsync(ReloadInternal);

                if (IsVirtualizationAllowed())
                {
                    StateHasChanged();
                }
            }
        }

        /// <summary>
        /// Gets or sets the column filter callback.
        /// </summary>
        /// <value>The column filter callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnFilterEventArgs<TItem>> Filter { get; set; }

        /// <summary>
        /// Gets or sets the column filter cleared callback.
        /// </summary>
        /// <value>The column filter callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnFilterEventArgs<TItem>> FilterCleared { get; set; }

        /// <summary>
        /// Gets or sets the render mode.
        /// </summary>
        /// <value>The render mode.</value>
        [Parameter]
        public PopupRenderMode FilterPopupRenderMode { get; set; } = PopupRenderMode.Initial;

        /// <summary>
        /// ?lear filter on the specified column
        /// </summary>
        public async Task ClearFilter(RadzenDataGridColumn<TItem> column, bool closePopup = false, bool shouldReload = true)
        {
            ArgumentNullException.ThrowIfNull(column);
            if (closePopup)
            {
                if (column.headerCell != null)
                {
                    await column.headerCell.CloseFilter();
                }
                else
                {
                    if (JSRuntime != null)
                    {
                        await JSRuntime.InvokeVoidAsync("Radzen.closePopup", $"{PopupID}{column.GetFilterProperty()}");
                    }
                }
            }

            column.ClearFilters();

            if (FilterMode == FilterMode.CheckBoxList)
            {
                allColumns.ToList().ForEach(c =>
                {
                    c.ClearFilterValues();
                });
            }

            skip = 0;
            CurrentPage = 0;

            SaveSettings();

            await FilterCleared.InvokeAsync(new DataGridColumnFilterEventArgs<TItem>()
            {
                Column = column,
                FilterValue = column.GetFilterValue(),
                SecondFilterValue = column.GetSecondFilterValue(),
                FilterOperator = column.GetFilterOperator(),
                SecondFilterOperator = column.GetSecondFilterOperator(),
                LogicalFilterOperator = column.GetLogicalFilterOperator()
            });

            if (LoadData.HasDelegate && IsVirtualizationAllowed() && shouldReload)
            {
                Data = null;
                ResetLoadData();
            }

            if (closePopup && JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.closeAllPopups", $"{PopupID}{column.GetFilterProperty()}");
            }

            if (shouldReload)
            {
                await InvokeAsync(ReloadInternal);
            }
        }

        /// <summary>
        /// Apply filter to the specified column
        /// </summary>
        public async Task ApplyFilter(RadzenDataGridColumn<TItem> column, bool closePopup = false)
        {
            ArgumentNullException.ThrowIfNull(column);
            if (closePopup)
            {
                if (column.headerCell != null)
                {
                    await column.headerCell.CloseFilter();
                }
                else
                {
                    if (JSRuntime != null)
                    {
                        await JSRuntime.InvokeVoidAsync("Radzen.closePopup", $"{PopupID}{column.GetFilterProperty()}");
                    }
                }
            }
            await OnFilter(new ChangeEventArgs() { Value = column.GetFilterValue() }, column, true);

            if (closePopup && JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.closeAllPopups", $"{PopupID}{column.GetFilterProperty()}");
            }
        }

        static readonly IReadOnlyDictionary<string, object> EmptyAttributes =
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(new Dictionary<string, object>());

        internal IReadOnlyDictionary<string, object> CellAttributes(TItem item, RadzenDataGridColumn<TItem> column)
        {
            // Without a CellRender handler there are no custom attributes; return a shared empty dictionary
            // instead of allocating event args and a dictionary per cell. Callers only read the result.
            if (CellRender == null)
            {
                return EmptyAttributes;
            }

            var args = new Radzen.DataGridCellRenderEventArgs<TItem>() { Data = item, Column = column };

            CellRender(args);

            return new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(args.Attributes);
        }

        internal IReadOnlyDictionary<string, object> HeaderCellAttributes(RadzenDataGridColumn<TItem> column)
        {
            var args = new Radzen.DataGridCellRenderEventArgs<TItem>() { Column = column };

            if (HeaderCellRender != null)
            {
                HeaderCellRender(args);
            }

            var sortOrder = column.GetSortOrder();
            switch (sortOrder)
            {
                case SortOrder.Ascending:
                    args.Attributes.Add("aria-sort", "ascending");
                    break;
                case SortOrder.Descending:
                    args.Attributes.Add("aria-sort", "descending");
                    break;
            }

            return args.HasAttributes
                ? new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(args.Attributes)
                : EmptyAttributes;
        }

        internal IReadOnlyDictionary<string, object> FooterCellAttributes(RadzenDataGridColumn<TItem> column)
        {
            if (FooterCellRender == null)
            {
                return EmptyAttributes;
            }

            var args = new Radzen.DataGridCellRenderEventArgs<TItem>() { Column = column };

            FooterCellRender(args);

            return args.HasAttributes
                ? new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(args.Attributes)
                : EmptyAttributes;
        }

        internal Dictionary<int, int> rowSpans = new Dictionary<int, int>();

        /// <summary>
        /// Gets or sets the logical filter operator.
        /// </summary>
        /// <value>The logical filter operator.</value>
        [Parameter]
        public LogicalFilterOperator LogicalFilterOperator { get; set; } = LogicalFilterOperator.And;

        /// <summary>
        /// Gets or sets the filter mode.
        /// </summary>
        /// <value>The filter mode.</value>
        [Parameter]
        public FilterMode FilterMode { get; set; } = FilterMode.Advanced;

        /// <summary>
        /// Gets or sets the expand mode.
        /// </summary>
        /// <value>The expand mode.</value>
        [Parameter]
        public DataGridExpandMode ExpandMode { get; set; } = DataGridExpandMode.Multiple;

        /// <summary>
        /// Gets or sets whether the expandable indicator column is visible.
        /// </summary>
        /// <value>The expandable indicator column visibility.</value>
        [Parameter]
        public bool ShowExpandColumn { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether all rows can be expanded at once from the header.
        /// Setting is only available when <see cref="ExpandMode"/> is set to DataGridExpandMode.Multiple.
        /// </summary>
        /// <value>The expandAll button in header visibility indicator</value>
        [Parameter]
        public bool ShowExpandAll { get; set; }

        /// <summary>
        /// Gets or sets the edit mode.
        /// </summary>
        /// <value>The edit mode.</value>
        [Parameter]
        public DataGridEditMode EditMode { get; set; } = DataGridEditMode.Multiple;

        /// <summary>
        /// Gets or set the filter icon to use.
        /// </summary>
        [Parameter]
        public string FilterIcon { get; set; } = "filter_alt";

        private string? filterText;

        /// <summary>
        /// Gets or sets the filter text.
        /// </summary>
        /// <value>The filter text.</value>
        [Parameter]
        public string FilterText { get => filterText ?? Localize(nameof(RadzenStrings.DataGrid_FilterText)); set => filterText = value; }

        private string? enumFilterSelectText;

        /// <summary>
        /// Gets or sets the enum filter select text.
        /// </summary>
        /// <value>The enum filter select text.</value>
        [Parameter]
        public string EnumFilterSelectText { get => enumFilterSelectText ?? Localize(nameof(RadzenStrings.DataGrid_EnumFilterSelectText)); set => enumFilterSelectText = value; }

        private string? enumNullFilterText;

        /// <summary>
        /// Gets or sets the nullable enum for null value filter text.
        /// </summary>
        /// <value>The enum filter select text.</value>
        [Parameter]
        public string EnumNullFilterText { get => enumNullFilterText ?? Localize(nameof(RadzenStrings.DataGrid_EnumNullFilterText)); set => enumNullFilterText = value; }

        private string? andOperatorText;

        /// <summary>
        /// Gets or sets the and operator text.
        /// </summary>
        /// <value>The and operator text.</value>
        [Parameter]
        public string AndOperatorText { get => andOperatorText ?? Localize(nameof(RadzenStrings.DataGrid_AndOperatorText)); set => andOperatorText = value; }

        private string? orOperatorText;

        /// <summary>
        /// Gets or sets the or operator text.
        /// </summary>
        /// <value>The or operator text.</value>
        [Parameter]
        public string OrOperatorText { get => orOperatorText ?? Localize(nameof(RadzenStrings.DataGrid_OrOperatorText)); set => orOperatorText = value; }

        private string? applyFilterText;

        /// <summary>
        /// Gets or sets the apply filter text.
        /// </summary>
        /// <value>The apply filter text.</value>
        [Parameter]
        public string ApplyFilterText { get => applyFilterText ?? Localize(nameof(RadzenStrings.DataGrid_ApplyFilterText)); set => applyFilterText = value; }

        private string? clearFilterText;

        /// <summary>
        /// Gets or sets the clear filter text.
        /// </summary>
        /// <value>The clear filter text.</value>
        [Parameter]
        public string ClearFilterText { get => clearFilterText ?? Localize(nameof(RadzenStrings.DataGrid_ClearFilterText)); set => clearFilterText = value; }

        private string? equalsText;

        /// <summary>
        /// Gets or sets the equals text.
        /// </summary>
        /// <value>The equals text.</value>
        [Parameter]
        public string EqualsText { get => equalsText ?? Localize(nameof(RadzenStrings.DataGrid_EqualsText)); set => equalsText = value; }

        private string? notEqualsText;

        /// <summary>
        /// Gets or sets the not equals text.
        /// </summary>
        /// <value>The not equals text.</value>
        [Parameter]
        public string NotEqualsText { get => notEqualsText ?? Localize(nameof(RadzenStrings.DataGrid_NotEqualsText)); set => notEqualsText = value; }

        private string? lessThanText;

        /// <summary>
        /// Gets or sets the less than text.
        /// </summary>
        /// <value>The less than text.</value>
        [Parameter]
        public string LessThanText { get => lessThanText ?? Localize(nameof(RadzenStrings.DataGrid_LessThanText)); set => lessThanText = value; }

        private string? lessThanOrEqualsText;

        /// <summary>
        /// Gets or sets the less than or equals text.
        /// </summary>
        /// <value>The less than or equals text.</value>
        [Parameter]
        public string LessThanOrEqualsText { get => lessThanOrEqualsText ?? Localize(nameof(RadzenStrings.DataGrid_LessThanOrEqualsText)); set => lessThanOrEqualsText = value; }

        private string? greaterThanText;

        /// <summary>
        /// Gets or sets the greater than text.
        /// </summary>
        /// <value>The greater than text.</value>
        [Parameter]
        public string GreaterThanText { get => greaterThanText ?? Localize(nameof(RadzenStrings.DataGrid_GreaterThanText)); set => greaterThanText = value; }

        private string? greaterThanOrEqualsText;

        /// <summary>
        /// Gets or sets the greater than or equals text.
        /// </summary>
        /// <value>The greater than or equals text.</value>
        [Parameter]
        public string GreaterThanOrEqualsText { get => greaterThanOrEqualsText ?? Localize(nameof(RadzenStrings.DataGrid_GreaterThanOrEqualsText)); set => greaterThanOrEqualsText = value; }

        private string? endsWithText;

        /// <summary>
        /// Gets or sets the ends with text.
        /// </summary>
        /// <value>The ends with text.</value>
        [Parameter]
        public string EndsWithText { get => endsWithText ?? Localize(nameof(RadzenStrings.DataGrid_EndsWithText)); set => endsWithText = value; }

        private string? containsText;

        /// <summary>
        /// Gets or sets the contains text.
        /// </summary>
        /// <value>The contains text.</value>
        [Parameter]
        public string ContainsText { get => containsText ?? Localize(nameof(RadzenStrings.DataGrid_ContainsText)); set => containsText = value; }

        private string? doesNotContainText;

        /// <summary>
        /// Gets or sets the does not contain text.
        /// </summary>
        /// <value>The does not contain text.</value>
        [Parameter]
        public string DoesNotContainText { get => doesNotContainText ?? Localize(nameof(RadzenStrings.DataGrid_DoesNotContainText)); set => doesNotContainText = value; }

        private string? inText;

        /// <summary>
        /// Gets or sets the in operator text.
        /// </summary>
        /// <value>The in operator text.</value>
        [Parameter]
        public string InText { get => inText ?? Localize(nameof(RadzenStrings.DataGrid_InText)); set => inText = value; }

        private string? notInText;

        /// <summary>
        /// Gets or sets the not in operator text.
        /// </summary>
        /// <value>The not in operator text.</value>
        [Parameter]
        public string NotInText { get => notInText ?? Localize(nameof(RadzenStrings.DataGrid_NotInText)); set => notInText = value; }

        private string? startsWithText;

        /// <summary>
        /// Gets or sets the starts with text.
        /// </summary>
        /// <value>The starts with text.</value>
        [Parameter]
        public string StartsWithText { get => startsWithText ?? Localize(nameof(RadzenStrings.DataGrid_StartsWithText)); set => startsWithText = value; }

        private string? isNotNullText;

        /// <summary>
        /// Gets or sets the not null text.
        /// </summary>
        /// <value>The not null text.</value>
        [Parameter]
        public string IsNotNullText { get => isNotNullText ?? Localize(nameof(RadzenStrings.DataGrid_IsNotNullText)); set => isNotNullText = value; }

        private string? isNullText;

        /// <summary>
        /// Gets or sets the is null text.
        /// </summary>
        /// <value>The null text.</value>
        [Parameter]
        public string IsNullText { get => isNullText ?? Localize(nameof(RadzenStrings.DataGrid_IsNullText)); set => isNullText = value; }

        private string? isEmptyText;

        /// <summary>
        /// Gets or sets the is empty text.
        /// </summary>
        /// <value>The empty text.</value>
        [Parameter]
        public string IsEmptyText { get => isEmptyText ?? Localize(nameof(RadzenStrings.DataGrid_IsEmptyText)); set => isEmptyText = value; }

        private string? isNotEmptyText;

        /// <summary>
        /// Gets or sets the is not empty text.
        /// </summary>
        /// <value>The not empty text.</value>
        [Parameter]
        public string IsNotEmptyText { get => isNotEmptyText ?? Localize(nameof(RadzenStrings.DataGrid_IsNotEmptyText)); set => isNotEmptyText = value; }

        private string? customText;

        /// <summary>
        /// Gets or sets the custom filter operator text.
        /// </summary>
        /// <value>The custom filter operator text.</value>
        [Parameter]
        public string CustomText { get => customText ?? Localize(nameof(RadzenStrings.DataGrid_CustomText)); set => customText = value; }

        internal class NumericFilterEventCallback
        {
            public static EventCallback<T> Create<T>(object receiver, Action<T> action)
            {
                return EventCallback.Factory.Create<T>(receiver, action);
            }

            public static Action<T> Action<T>(Action<object?> action)
            {
                return args => action(args);
            }
        }

        /// <summary>
        /// Gets or sets the filter case sensitivity.
        /// </summary>
        /// <value>The filter case sensitivity.</value>
        [Parameter]
        public FilterCaseSensitivity FilterCaseSensitivity { get; set; } = FilterCaseSensitivity.Default;

        /// <summary>
        /// Gets or sets the filter delay.
        /// </summary>
        /// <value>The filter delay.</value>
        [Parameter]
        public int FilterDelay { get; set; } = 500;

        /// <summary>
        /// Gets or sets a value indicating whether filtering is performed as you type. Set to <c>true</c> by default.
        /// When set to <c>false</c>, the filter is only applied when the user presses Enter or leaves the filter input.
        /// </summary>
        /// <value><c>true</c> if filtering as you type is enabled; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool FilterAsYouType { get; set; } = true;

        /// <summary>
        /// Gets or sets the filter date format.
        /// </summary>
        /// <value>The filter date format.</value>
        [Parameter]
        public string FilterDateFormat { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether input is allowed in filter DatePicker.
        /// </summary>
        /// <value><c>true</c> if input is allowed in filter DatePicker; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowFilterDateInput { get; set; }

        /// <summary>
        /// Gets or sets the width of all columns.
        /// </summary>
        /// <value>The width of the columns.</value>
        [Parameter]
        public string ColumnWidth { get; set; } = string.Empty;

        private string? emptyText;
        /// <summary>
        /// Gets or sets the empty text shown when Data is empty collection.
        /// </summary>
        /// <value>The empty text.</value>
        [Parameter]
        public string EmptyText
        {
            get { return emptyText ?? Localize(nameof(RadzenStrings.DataGrid_EmptyText)); }
            set { emptyText = value; }
        }

        /// <summary>
        /// Gets or sets the empty template shown when Data is empty collection.
        /// </summary>
        /// <value>The empty template.</value>
        [Parameter]
        public RenderFragment? EmptyTemplate { get; set; }

        /// <summary>
        /// Gets or sets the edit template.
        /// </summary>
        /// <value>The template.</value>
        [Parameter]
        public RenderFragment<TItem>? EditTemplate { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this instance loading indicator is shown.
        /// </summary>
        /// <value><c>true</c> if this instance loading indicator is shown; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool IsLoading { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether sorting is allowed.
        /// </summary>
        /// <value><c>true</c> if sorting is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowSorting { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether multi column sorting is allowed.
        /// </summary>
        /// <value><c>true</c> if multi column sorting is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowMultiColumnSorting { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether multi column sorting index is shown.
        /// </summary>
        /// <value><c>true</c> if multi column sorting index is shown; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowMultiColumnSortingIndex { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether filtering is allowed.
        /// </summary>
        /// <value><c>true</c> if filtering is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowFiltering { get; set; }

        /// <summary>
        /// Gets or sets whether CheckBoxList column filters are applied immediately as options are
        /// selected, instead of requiring the filter popup's Apply button. Default is false.
        /// </summary>
        /// <value>True to apply CheckBoxList filters on each selection change; otherwise false.</value>
        [Parameter]
        public bool AutoApplyCheckBoxListFilter { get; set; }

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
        /// Gets or sets a value indicating whether sorting in column picker is allowed.
        /// </summary>
        /// <value><c>true</c> if sorting in column picker is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowSortingColumnPicker { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether cell data should be shown as tooltip.
        /// </summary>
        /// <value><c>true</c> if cell data is shown as tooltip; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowCellDataAsTooltip { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether column title should be shown as tooltip.
        /// </summary>
        /// <value><c>true</c> if column title is shown as tooltip; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowColumnTitleAsTooltip { get; set; } = true;

        private string? columnsShowingText;

        /// <summary>
        /// Gets or sets the column picker columns showing text.
        /// </summary>
        /// <value>The column picker columns showing text.</value>
        [Parameter]
        public string ColumnsShowingText { get => columnsShowingText ?? Localize(nameof(RadzenStrings.DataGrid_ColumnsShowingText)); set => columnsShowingText = value; }

        /// <summary>
        /// Gets or sets the column picker max selected labels.
        /// </summary>
        /// <value>The column picker max selected labels.</value>
        [Parameter]
        public int ColumnsPickerMaxSelectedLabels { get; set; } = 2;

        /// <summary>
        /// Gets or sets a value indicating whether only visible columns are included in the query.
        /// </summary>
        /// <value><c>true</c> if only visible columns are included; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool QueryOnlyVisibleColumns { get; set; }

        private string? allColumnsText;

        /// <summary>
        /// Gets or sets the column picker all columns text.
        /// </summary>
        /// <value>The column picker all columns text.</value>
        [Parameter]
        public string AllColumnsText { get => allColumnsText ?? Localize(nameof(RadzenStrings.DataGrid_AllColumnsText)); set => allColumnsText = value; }

        private string? columnsText;

        /// <summary>
        /// Gets or sets the column picker columns text.
        /// </summary>
        /// <value>The column picker columns text.</value>
        [Parameter]
        public string ColumnsText { get => columnsText ?? Localize(nameof(RadzenStrings.DataGrid_ColumnsText)); set => columnsText = value; }

        private string? removeGroupAriaLabel;

        /// <summary>
        /// Gets or sets the remove group button aria label text.
        /// </summary>
        /// <value>The remove group button aria label text.</value>
        [Parameter]
        public string RemoveGroupAriaLabel { get => removeGroupAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_RemoveGroupAriaLabel)); set => removeGroupAriaLabel = value; }

        private string? selectVisibleColumnsAriaLabel;

        /// <summary>
        /// Gets or sets the select visible columns aria label text.
        /// </summary>
        /// <value>The select visible columns aria label text.</value>
        [Parameter]
        public string SelectVisibleColumnsAriaLabel { get => selectVisibleColumnsAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_SelectVisibleColumnsAriaLabel)); set => selectVisibleColumnsAriaLabel = value; }

        private string? logicalOperatorAriaLabel;

        /// <summary>
        /// Gets or sets the column logical filter value aria label text.
        /// </summary>
        /// <value>The the column logical filter value aria label text.</value>
        [Parameter]
        public string LogicalOperatorAriaLabel { get => logicalOperatorAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_LogicalOperatorAriaLabel)); set => logicalOperatorAriaLabel = value; }

        private string? filterOperatorAriaLabel;

        /// <summary>
        /// Gets or sets the column filter value aria label text.
        /// </summary>
        /// <value>The the column filter value aria label text.</value>
        [Parameter]
        public string FilterOperatorAriaLabel { get => filterOperatorAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_FilterOperatorAriaLabel)); set => filterOperatorAriaLabel = value; }

        private string? secondFilterOperatorAriaLabel;

        /// <summary>
        /// Gets or sets the column filter value aria label text.
        /// </summary>
        /// <value>The the column filter value aria label text.</value>
        [Parameter]
        public string SecondFilterOperatorAriaLabel { get => secondFilterOperatorAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_SecondFilterOperatorAriaLabel)); set => secondFilterOperatorAriaLabel = value; }

        private string? filterValueAriaLabel;

        /// <summary>
        /// Gets or sets the column filter value aria label text.
        /// </summary>
        /// <value>The the column filter value aria label text.</value>
        [Parameter]
        public string FilterValueAriaLabel { get => filterValueAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_FilterValueAriaLabel)); set => filterValueAriaLabel = value; }

        private string? secondFilterValueAriaLabel;

        /// <summary>
        /// Gets or sets the column filter value aria label text.
        /// </summary>
        /// <value>The the column filter value aria label text.</value>
        [Parameter]
        public string SecondFilterValueAriaLabel { get => secondFilterValueAriaLabel ?? Localize(nameof(RadzenStrings.DataGrid_SecondFilterValueAriaLabel)); set => secondFilterValueAriaLabel = value; }

        /// <summary>
        /// Gets or sets a value indicating whether user can pick all columns in column picker.
        /// </summary>
        /// <value><c>true</c> if pick of all columns is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowPickAllColumns { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether user can filter columns in column picker.
        /// </summary>
        /// <value><c>true</c> if user can filter columns in column picker; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ColumnsPickerAllowFiltering { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether grouping is allowed.
        /// </summary>
        /// <value><c>true</c> if grouping is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowGrouping { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether grouped column should be hidden.
        /// </summary>
        /// <value><c>true</c> if grouped columns should be hidden; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool HideGroupedColumn { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether group footers are visible even when the group is collapsed.
        /// </summary>
        /// <value><c>true</c> if group footers are visible when the group is collapsed otherwise, <c>false</c>.</value>
        [Parameter]
        public bool GroupFootersAlwaysVisible { get; set; }

        /// <summary>
        /// Gets or sets the group header template.
        /// </summary>
        /// <value>The group header template.</value>
        [Parameter]
        public RenderFragment<Group>? GroupHeaderTemplate { get; set; }

        /// <summary>
        /// Gets or sets the group header with option to add custom toggle visibility button template.
        /// </summary>
        /// <value>The group header template with option to add custom toggle visibility.</value>
        [Parameter]
        public RenderFragment<(Group Group, RadzenDataGridGroupRow<TItem> GroupHeader)>? GroupHeaderToggleTemplate { get; set; }

        private string? groupPanelText;

        /// <summary>
        /// Gets or sets the group panel text.
        /// </summary>
        /// <value>The group panel text.</value>
        [Parameter]
        public string GroupPanelText { get => groupPanelText ?? Localize(nameof(RadzenStrings.DataGrid_GroupPanelText)); set => groupPanelText = value; }

        internal string getColumnUniqueId(int columnIndex)
        {
            return string.Join("", $"{UniqueID}".Split('.')) + columnIndex;
        }

        internal async Task StartColumnResize(MouseEventArgs args, int columnIndex)
        {
            await StartColumnResize(args.ClientX, columnIndex);
        }

        internal async Task StartColumnResize(double clientX, int columnIndex)
        {
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.startColumnResize", getColumnUniqueId(columnIndex), Reference, columnIndex, clientX);
            }
        }

        internal async Task StopColumnResize(MouseEventArgs args, int columnIndex)
        {
            await StopColumnResize(columnIndex);
        }

        internal async Task StopColumnResize(int columnIndex)
        {
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.stopColumnResize", getColumnUniqueId(columnIndex), Reference, columnIndex);
            }
        }

        int? indexOfColumnToReoder;
        string? uniqueIDOfColumnToReoder;

        internal async Task StartColumnReorder(MouseEventArgs args, int columnIndex, string uniqueID)
        {
            indexOfColumnToReoder = columnIndex;
            uniqueIDOfColumnToReoder = uniqueID;
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.startColumnReorder", getColumnUniqueId(columnIndex), GetId(), Reference);
            }
        }

        internal async Task StartColumnReorder(TouchEventArgs args, int columnIndex, string uniqueID)
        {
            indexOfColumnToReoder = columnIndex;
            uniqueIDOfColumnToReoder = uniqueID;
            if (JSRuntime != null)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.startColumnReorder", getColumnUniqueId(columnIndex), GetId(), Reference);
            }
        }

        internal async Task EndColumnReorder(MouseEventArgs args, int columnIndex)
        {
            if (indexOfColumnToReoder != null && AllowColumnReorder)
            {
                var visibleColumns = columns.Where(c => c.GetVisible()).ToList();
                var columnToReorder = visibleColumns.ElementAtOrDefault(indexOfColumnToReoder.Value);
                var columnToReorderTo = visibleColumns.ElementAtOrDefault(columnIndex);

                if (columnToReorder != null && columnToReorderTo != null)
                {
                    var actualColumnIndexFrom = columns.IndexOf(columnToReorder);
                    var actualColumnIndexTo = columns.IndexOf(columnToReorderTo);

                    var reorderingArgs = new DataGridColumnReorderingEventArgs<TItem>
                    {
                        Column = columnToReorder,
                        ToColumn = columnToReorderTo
                    };

                    await ColumnReordering.InvokeAsync(reorderingArgs);

                    if(reorderingArgs.Cancel)
                    {
                        indexOfColumnToReoder = null;
                        return;
                    }

                    columns.Remove(columnToReorder);
                    columns.Insert(actualColumnIndexTo, columnToReorder);

                    columns.ForEach(c => c.SetOrderIndex(columns.IndexOf(c)));

                    UpdateColumnsOrder();

                    await ColumnReordered.InvokeAsync(new DataGridColumnReorderedEventArgs<TItem>
                    {
                        Column = columnToReorder,
                        OldIndex = actualColumnIndexFrom,
                        NewIndex = actualColumnIndexTo
                    });

                    SaveSettings();

                    StateHasChanged();
                }

                indexOfColumnToReoder = null;
            }
        }

        internal async Task EndColumnReorder(TouchEventArgs args, int columnIndex)
        {
            await EndColumnReorder((MouseEventArgs)null!, columnIndex);
        }

        /// <summary>
        /// Called from JS when a touch-initiated column reorder drop lands on a target column.
        /// </summary>
        /// <param name="columnIndex">Index of the destination column.</param>
        [JSInvokable("RadzenGrid.OnColumnReorderEnded")]
        public async Task OnColumnReorderEnded(int columnIndex)
        {
            await EndColumnReorder((MouseEventArgs)null!, columnIndex);
        }

        /// <summary>
        /// Called from JS when a touch-initiated column reorder drop lands on the group panel.
        /// </summary>
        [JSInvokable("RadzenGrid.OnColumnDropToGroup")]
        public async Task OnColumnDropToGroup()
        {
            await EndColumnDropToGroup();
        }

        /// <summary>
        /// Called when column is resized.
        /// </summary>
        /// <param name="columnIndex">Index of the column.</param>
        /// <param name="value">The value.</param>
        [JSInvokable("RadzenGrid.OnColumnResized")]
        public async Task OnColumnResized(int columnIndex, double value)
        {
            await OnColumnsResized(columnIndex, value, null);
        }

        private static string ToPixels(double width) => $"{width.ToString("0.####", CultureInfo.InvariantCulture)}px";

        /// <summary>
        /// Called when a column is resized and the widths of all visible columns are known.
        /// </summary>
        /// <param name="columnIndex">Index of the resized column.</param>
        /// <param name="value">The resized column width.</param>
        /// <param name="values">The widths of all visible columns.</param>
        [JSInvokable("RadzenGrid.OnColumnsResized")]
        public async Task OnColumnsResized(int columnIndex, double value, double[]? values)
        {
            var visibleColumns = columns.Where(c => c.GetVisible()).ToList();
            var column = visibleColumns.ElementAtOrDefault(columnIndex);

            if (column == null)
            {
                return;
            }

            var widths = new Dictionary<RadzenDataGridColumn<TItem>, double>();

            if (values?.Length == visibleColumns.Count)
            {
                for (var index = 0; index < visibleColumns.Count; index++)
                {
                    var width = values[index];

                    if (width < 1)
                    {
                        visibleColumns[index].SetWidth(null);
                        continue;
                    }

                    visibleColumns[index].SetWidth(ToPixels(width));
                    widths.Add(visibleColumns[index], width);
                }
            }
            else
            {
                column.SetWidth(ToPixels(value));
                widths.Add(column, value);
            }

            await ColumnResized.InvokeAsync(new DataGridColumnResizedEventArgs<TItem>
            {
                Column = column,
                Width = value,
                Widths = widths,
            });
            SaveSettings();
            StateHasChanged();
        }

        internal string GetOrderBy()
        {
            return string.Join(",", sorts.Select(d => GetSortOrderAsString(d, IsOData())));
        }

        internal static string GetSortOrderAsString(SortDescriptor d, bool isOData)
        {
            var property = d.Property;
            if (string.IsNullOrEmpty(property))
            {
                return "";
            }

            var p = isOData ? property.Replace('.', '/') : PropertyAccess.GetProperty(property);
            return $"{p} {(d.SortOrder == Radzen.SortOrder.Ascending ? "asc" : "desc")}";
        }

        /// <summary>
        /// Gets or sets the column resized callback.
        /// </summary>
        /// <value>The column resized callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnResizedEventArgs<TItem>> ColumnResized { get; set; }

        /// <summary>
        /// Gets or sets the column reordering callback.
        /// </summary>
        /// <value>The column reordering callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnReorderingEventArgs<TItem>> ColumnReordering { get; set; }

        /// <summary>
        /// Gets or sets the column reordered callback.
        /// </summary>
        /// <value>The column reordered callback.</value>
        [Parameter]
        public EventCallback<DataGridColumnReorderedEventArgs<TItem>> ColumnReordered { get; set; }

        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        internal IQueryable<TItem> GetSelfRefView(IQueryable<TItem> view, string orderBy)
        {
            if (!string.IsNullOrEmpty(orderBy))
            {
                if (typeof(TItem) == typeof(object))
                {
                    var firstItem = view.FirstOrDefault();
                    if (firstItem != null)
                    {
                        view = QueryableExtension.Cast(view, firstItem.GetType()).AsQueryable().OrderBy(orderBy).Cast<TItem>();
                    }
                }
                else
                {
                    view = view.OrderBy<TItem>(orderBy);
                }
            }

            var viewList = view.ToList();
            var countWithChildren = viewList.Count + childData.SelectMany(d => d.Value.Data ?? Array.Empty<TItem>()).Count();

            for (int i = 0; i < countWithChildren; i++)
            {
                var item = viewList.ElementAtOrDefault(i);

                if (item != null && TryGetChildData(item, out var childDataValue))
                {
                    var level = 1;
                    var parentChildData = childDataValue.ParentChildData;
                    while (parentChildData != null)
                    {
                        parentChildData = parentChildData.ParentChildData;
                        level++;
                    }

                    childData[item].Level = level;

                    var childItems = childData[item].Data ?? Enumerable.Empty<TItem>();
                    var cd = childItems.AsQueryable();
                    if (!string.IsNullOrEmpty(orderBy))
                    {
                        cd = cd.OrderBy<TItem>(orderBy);
                    }

                    viewList.InsertRange(viewList.IndexOf(item) + 1, cd);
                }
            }

            var viewListQueryable = viewList.AsQueryable();

            if (LoadData.HasDelegate)
            {
                return viewListQueryable;
            }

            var filteredItems = new HashSet<TItem>(viewListQueryable.Where<TItem>(allColumns));

            var parentsWithMatchingChildren = new HashSet<TItem>(childData
                .Where(c => (c.Value.Data ?? Enumerable.Empty<TItem>()).AsQueryable().Where<TItem>(allColumns).Any())
                .Select(c => c.Key));

            view = viewListQueryable
                .Where(i => parentsWithMatchingChildren.Contains(i) || filteredItems.Contains(i));

            return view;
        }

        /// <summary>
        /// Gets the view - Data with sorting, filtering and paging applied.
        /// </summary>
        /// <value>The view.</value>
        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        public override IQueryable<TItem> View
        {
            get
            {
                var orderBy = GetOrderBy();
                Query.OrderBy = orderBy;

                if (LoadData.HasDelegate)
                {
                    if (childData.Count > 0)
                    {
                        return GetSelfRefView(base.View, orderBy);

                    }
                    else
                    {
                        return base.View;
                    }
                }

                IQueryable<TItem> view;

                if (childData.Count > 0)
                {
                    view = GetSelfRefView(base.View, orderBy);
                }
                else
                {
                    view = base.View.Where<TItem>(allColumns);

                    if (!string.IsNullOrEmpty(orderBy))
                    {
                        if (HasSortComparer())
                        {
                            view = OrderByComparers(view);
                        }
                        else if (typeof(TItem) == typeof(object))
                        {
                            var firstItem = view.FirstOrDefault();
                            if (firstItem != null)
                            {
                                view = QueryableExtension.Cast(view, firstItem.GetType());
                                view = view.OrderBy(orderBy).Cast<TItem>();
                            }
                        }
                        else
                        {
                            view = view.OrderBy(orderBy);
                        }
                    }
                }

                if (!IsVirtualizationAllowed() || AllowPaging)
                {
                    var count = view.Count();
                    if (count != Count)
                    {
                        Count = count;

                        if (skip >= Count && Count > PageSize)
                        {
                            skip = Count - PageSize;
                        }

                        if (Count <= PageSize)
                        {
                            skip = 0;
                            CurrentPage = 0;
                        }

                        CalculatePager();

                        StateHasChanged();
                    }
                }

                return QueryOnlyVisibleColumns ? view
                    .Select(allColumns.Where(c => c.GetVisible() && !string.IsNullOrEmpty(c.Property)).Select(c => c.Property)) : view;
            }
        }

        RadzenDataGridColumn<TItem>? SortColumn(SortDescriptor descriptor) =>
            allColumns.FirstOrDefault(c => c.GetSortProperty() == descriptor.Property);

        bool HasSortComparer() => sorts.Any(d => SortColumn(d)?.SortComparer != null);

        static IComparer<object?> ToObjectComparer(IComparer? comparer) =>
            comparer == null ? Comparer<object?>.Default : Comparer<object?>.Create((a, b) => comparer.Compare(a, b));

        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        IQueryable<TItem> OrderByComparers(IQueryable<TItem> source)
        {
            IOrderedEnumerable<TItem>? ordered = null;

            foreach (var descriptor in sorts)
            {
                var column = SortColumn(descriptor);
                var comparer = ToObjectComparer(column?.SortComparer);
                Func<TItem, object?> keySelector = item => column != null ? column.GetSortValue(item) : null;
                var ascending = descriptor.SortOrder != SortOrder.Descending;

                if (ordered == null)
                {
                    ordered = ascending
                        ? source.OrderBy(keySelector, comparer)
                        : source.OrderByDescending(keySelector, comparer);
                }
                else
                {
                    ordered = ascending
                        ? ordered.ThenBy(keySelector, comparer)
                        : ordered.ThenByDescending(keySelector, comparer);
                }
            }

            return (ordered ?? source.AsEnumerable()).AsQueryable();
        }

        internal bool IsVirtualizationAllowed()
        {
            return AllowVirtualization;
        }

        // Existence probe used by the empty-state guard. Calling Data.Any() directly
        // would bind to Enumerable.Any() because Data is typed IEnumerable<TItem>, and
        // for an EF Core IQueryable that opens a DbDataReader on the full, untranslated
        // SELECT (no EXISTS / LIMIT) just to check MoveNext() once. Detect IQueryable
        // so Queryable.Any() is used instead, which the provider can translate to a
        // cheap EXISTS query.
        internal bool HasAnyData()
        {
            if (Data == null)
            {
                return false;
            }

            if (Data is IQueryable<TItem> queryable)
            {
                return queryable.Any();
            }

            return Data.Any();
        }

        IList<TItem>? _value;

        /// <summary>
        /// Gets or sets the selected item.
        /// </summary>
        /// <value>The selected item.</value>
        [Parameter]
        public IList<TItem>? Value
        {
            get
            {
                return _value;
            }
            set
            {
                _value = value;
            }
        }

        /// <summary>
        /// Gets or sets the value changed callback.
        /// </summary>
        /// <value>The value changed callback.</value>
        [Parameter]
        public EventCallback<IList<TItem>> ValueChanged { get; set; }

        /// <summary>
        /// Gets or sets the row select callback.
        /// </summary>
        /// <value>The row select callback.</value>
        [Parameter]
        public EventCallback<TItem> RowSelect { get; set; }

        /// <summary>
        /// Gets or sets the row deselect callback.
        /// </summary>
        /// <value>The row deselect callback.</value>
        [Parameter]
        public EventCallback<TItem> RowDeselect { get; set; }

        /// <summary>
        /// Gets or sets the row click callback.
        /// </summary>
        /// <value>The row click callback.</value>
        [Parameter]
        public EventCallback<DataGridRowMouseEventArgs<TItem>> RowClick { get; set; }

        /// <summary>
        /// Gets or sets the row double click callback.
        /// </summary>
        /// <value>The row double click callback.</value>
        [Parameter]
        public EventCallback<DataGridRowMouseEventArgs<TItem>> RowDoubleClick { get; set; }

        /// <summary>
        /// Gets or sets the cell click callback.
        /// </summary>
        /// <value>The cell click callback.</value>
        [Parameter]
        public EventCallback<DataGridCellMouseEventArgs<TItem>> CellClick { get; set; }

        /// <summary>
        /// Gets or sets the cell double click callback.
        /// </summary>
        /// <value>The cell double click callback.</value>
        [Parameter]
        public EventCallback<DataGridCellMouseEventArgs<TItem>> CellDoubleClick { get; set; }

        /// <summary>
        /// Gets or sets the row click callback.
        /// </summary>
        /// <value>The row click callback.</value>
        [Parameter]
        public EventCallback<DataGridCellMouseEventArgs<TItem>> CellContextMenu { get; set; }

        /// <summary>
        /// Gets or sets the row expand callback.
        /// </summary>
        /// <value>The row expand callback.</value>
        [Parameter]
        public EventCallback<TItem> RowExpand { get; set; }

        /// <summary>
        /// Gets or sets the group row expand callback.
        /// </summary>
        /// <value>The group row expand callback.</value>
        [Parameter]
        public EventCallback<Group> GroupRowExpand { get; set; }

        /// <summary>
        /// Gets or sets the row collapse callback.
        /// </summary>
        /// <value>The row collapse callback.</value>
        [Parameter]
        public EventCallback<TItem> RowCollapse { get; set; }

        /// <summary>
        /// Gets or sets the group row collapse callback.
        /// </summary>
        /// <value>The group row collapse callback.</value>
        [Parameter]
        public EventCallback<Group> GroupRowCollapse { get; set; }

        /// <summary>
        /// Gets or sets the row render callback. Use it to set row attributes.
        /// </summary>
        /// <value>The row render callback.</value>
        [Parameter]
        public Action<RowRenderEventArgs<TItem>>? RowRender { get; set; }

        /// <summary>
        /// Gets or sets the group row render callback. Use it to set group row attributes.
        /// </summary>
        /// <value>The group row render callback.</value>
        [Parameter]
        public Action<GroupRowRenderEventArgs>? GroupRowRender { get; set; }

        /// <summary>
        /// Gets or sets the cell render callback. Use it to set cell attributes.
        /// </summary>
        /// <value>The cell render callback.</value>
        [Parameter]
        public Action<DataGridCellRenderEventArgs<TItem>>? CellRender { get; set; }

        /// <summary>
        /// Gets or sets the header cell render callback. Use it to set header cell attributes.
        /// </summary>
        /// <value>The cell render callback.</value>
        [Parameter]
        public Action<DataGridCellRenderEventArgs<TItem>>? HeaderCellRender { get; set; }

        /// <summary>
        /// Gets or sets the footer cell render callback. Use it to set footer cell attributes.
        /// </summary>
        /// <value>The cell render callback.</value>
        [Parameter]
        public Action<DataGridCellRenderEventArgs<TItem>>? FooterCellRender { get; set; }

        /// <summary>
        /// Gets or sets the render callback.
        /// </summary>
        /// <value>The render callback.</value>
        [Parameter]
        public Action<DataGridRenderEventArgs<TItem>>? Render { get; set; }

        /// <summary>
        /// Gets or sets the render async callback.
        /// </summary>
        /// <value>The render async callback.</value>
        [Parameter]
        public Func<DataGridRenderEventArgs<TItem>, Task>? RenderAsync { get; set; }

        /// <summary>
        /// Gets or sets the load settings callback.
        /// </summary>
        /// <value>The load settings callback.</value>
        [Parameter]
        public Action<DataGridLoadSettingsEventArgs>? LoadSettings { get; set; }

        /// <summary>
        /// Called when data is changed.
        /// </summary>
        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        protected override void OnDataChanged()
        {
            if (exporting)
            {
                _view = null;
                _groupedPagedView = null;
                return;
            }

            EnsureKeyPropertyGetter();

            Reset(!IsOData() && !LoadData.HasDelegate && !AllowColumnPicking && !AllowColumnReorder && !AllowColumnResize);

            if (!IsOData() && !LoadData.HasDelegate && !Page.HasDelegate)
            {
                skip = 0;
                CurrentPage = 0;
                CalculatePager();
            }
        }

        /// <inheritdoc />
        protected override void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            InvokeAsync(Reload);
        }

        /// <summary>
        /// Resets the DataGrid instance to initial state with no sorting, grouping and/or filtering, column visibility.
        /// </summary>
        /// <param name="resetColumnState">if set to <c>true</c> [reset column state].</param>
        /// <param name="resetRowState">if set to <c>true</c> [reset row state].</param>
        public void Reset(bool resetColumnState = true, bool resetRowState = false)
        {
            _groupedPagedView = null;
            _view = null;

            if (resetRowState)
            {
                _value = new List<TItem>();
                selectedItems.Clear();
                expandedItems.Clear();
                collapsedGroupItems.Clear();
                childData.Clear();
                editedItems.Clear();
                editContexts.Clear();
                allRowsExpanded = false;
            }

            if (resetColumnState)
            {
                allColumns.ToList().ForEach(c =>
                {
                    c.ClearFilters();
                    c.ResetSortOrder();
                    c.SetOrderIndex(null);
                    c.SetWidth(null);
                    c.SetVisible(null);
                    c.SetCustomFilterExpression(null);
                });
                selectedColumns = allColumns.Where(c => c.Pickable && c.GetVisible()).ToList();
                sorts.Clear();
                columns = allColumns.Where(c => c.Parent == null).ToList();
                ApplyGroupedColumnVisibility();
           }
        }

        /// <summary>
        /// Reloads this instance.
        /// </summary>
        public async override Task Reload()
        {
            ResetLoadData();
            await ReloadInternal();
        }

        internal void ResetToFirstPage()
        {
            skip = 0;
            CurrentPage = 0;
        }

        internal async Task ReloadInternal()
        {
            if (disposed)
            {
                return;
            }

            var version = ++reloadVersion;
            _groupedPagedView = null;
            _view = null;

            if (Data != null && !LoadData.HasDelegate)
            {
                Count = IsVirtualizationAllowed() && !HasAnyData() ? 0 : 1;
            }

            if (AllowVirtualization)
            {
                if (!LoadData.HasDelegate)
                {
                    if (virtualize != null)
                    {
                        await virtualize.RefreshDataAsync();
                    }

                    if (groupVirtualize != null)
                    {
                        await groupVirtualize.RefreshDataAsync();
                    }
                }
                else
                {
                    Data = null;
                }
            }

            if (!IsVirtualizationAllowed() && !await InvokeLoadData(skip, PageSize))
            {
                return;
            }

            CalculatePager();

            if (!LoadData.HasDelegate)
            {
                StateHasChanged();
            }
            else
            {
                if (AllowVirtualization)
                {
                    if (virtualize != null)
                    {
                        await virtualize.RefreshDataAsync();
                    }

                    if (groupVirtualize != null)
                    {
                        await groupVirtualize.RefreshDataAsync();
                    }
                }
            }

            if (disposed || exporting || (AllowVirtualization && (version != reloadVersion || !lastLoadDataTask.IsCompletedSuccessfully || !lastLoadDataTask.Result)))
            {
                return;
            }

            if (LoadData.HasDelegate && View.Count() == 0 && Count > 0)
            {
                if (CurrentPage > 1)
                {
                    await GoToPage(CurrentPage - 1);
                }
                else
                {
                    await FirstPage();
                }
            }
        }

        IEnumerable<FilterDescriptor> filters = Enumerable.Empty<FilterDescriptor>();

        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        internal async Task<bool> InvokeLoadData(int start, int top, bool fromExport = false, CancellationToken cancellationToken = default, string? loadDataArgs = null)
        {
            if (disposed)
            {
                return false;
            }

            if (exporting && !fromExport)
            {
                return false;
            }

            if (!exporting)
            {
                lastLoadDataStart = start;
                lastLoadDataTop = top;
            }

            var orderBy = GetOrderBy();

            Query.Skip = skip;
            Query.Top = PageSize;
            Query.OrderBy = orderBy;

            Query.GetFilter = () => allColumns.ToList().ToFilterString<TItem>();

            filters = allColumns.ToList()
                .Where(c => c.Filterable && (c.GetFilterValue() != null
                    || c.GetFilterOperator() == FilterOperator.IsNotNull || c.GetFilterOperator() == FilterOperator.IsNull
                    || c.GetFilterOperator() == FilterOperator.IsEmpty | c.GetFilterOperator() == FilterOperator.IsNotEmpty))
                .Select(c => new FilterDescriptor()
                {
                    Property = !string.IsNullOrEmpty(c.FilterProperty) && c.FilterProperty != c.Property ? c.Property : c.GetFilterProperty(),
                    FilterProperty = !string.IsNullOrEmpty(c.FilterProperty) && c.FilterProperty != c.Property ? c.FilterProperty : null,
                    FilterValue = c.GetFilterValue(),
                    FilterOperator = c.GetFilterOperator(),
                    SecondFilterValue = c.GetSecondFilterValue(),
                    SecondFilterOperator = c.GetSecondFilterOperator(),
                    LogicalFilterOperator = c.GetLogicalFilterOperator(),
                    Type = c.Type
                })
                .ToList();

            Query.Filters = filters;
            Query.Sorts = sorts;
            if (LoadData.HasDelegate)
            {
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var previous = Interlocked.Exchange(ref loadDataCancellation, cancellation);
                pendingLoadDataArgs = loadDataArgs;
                var token = cancellation.Token;

                try
                {
                    CancelLoadData(previous);

                    if (disposed)
                    {
                        return false;
                    }

                    await LoadData.InvokeAsync(new Radzen.LoadDataArgs()
                    {
                        Skip = start,
                        Top = top,
                        OrderBy = orderBy,
                        GetFilter = () => IsOData() ? allColumns.ToList().ToODataFilterString<TItem>() : allColumns.ToList().ToFilterString<TItem>(),
                        Filters = filters,
                        Sorts = sorts,
                        CancellationToken = token
                    });
                }
                catch (OperationCanceledException ex) when (token.IsCancellationRequested)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        if (ex.CancellationToken == cancellationToken)
                        {
                            throw;
                        }

                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    return false;
                }
                finally
                {
                    if (Interlocked.CompareExchange(ref loadDataCancellation, null, cancellation) == cancellation)
                    {
                        pendingLoadDataArgs = null;
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();

                return !token.IsCancellationRequested && !disposed;
            }

            return !disposed;
        }

        static void CancelLoadData(CancellationTokenSource? cancellation)
        {
            try
            {
                cancellation?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        internal async Task ChangeState()
        {
            await InvokeAsync(StateHasChanged);
        }

        /// <summary>
        /// Called when parameters set asynchronous.
        /// </summary>
        /// <returns>Task.</returns>
        protected override async Task OnParametersSetAsync()
        {
            if (Visible && !LoadData.HasDelegate && _view == null)
            {
                await InvokeAsync(Reload);
            }
            else
            {
                CalculatePager();
            }

            await Task.CompletedTask;
        }

        internal Dictionary<RadzenDataGridGroupRow<TItem>, bool> collapsedGroupItems = new Dictionary<RadzenDataGridGroupRow<TItem>, bool>();

        internal string ExpandedGroupItemStyle(RadzenDataGridGroupRow<TItem> item, bool? expandedOnLoad)
        {
            return collapsedGroupItems.ContainsKey(item) || expandedOnLoad == false ? "notranslate rz-row-toggler rzi-grid-sort rzi-chevron-circle-right" : "rz-row-toggler rzi-grid-sort rzi-chevron-circle-down";
        }

        internal bool IsGroupItemExpanded(RadzenDataGridGroupRow<TItem> item)
        {
            return !collapsedGroupItems.ContainsKey(item);
        }

        /// <summary>
        /// Gets or sets a value indicating whether all groups should be expanded when DataGrid is grouped.
        /// </summary>
        /// <value><c>true</c> if groups are expanded; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool? AllGroupsExpanded { get; set; }

        /// <summary>
        /// Gets or sets the AllGroupsExpanded changed callback.
        /// </summary>
        /// <value>The AllGroupsExpanded changed callback.</value>
        [Parameter]
        public EventCallback<bool?> AllGroupsExpandedChanged { get; set; }

        /// <summary>
        /// Gets or sets the key property.
        /// </summary>
        /// <value>The key property.</value>
        [Parameter]
        public string? KeyProperty { get; set; }

        internal Func<TItem, object>? keyPropertyGetter;

        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        void EnsureKeyPropertyGetter()
        {
            if (!string.IsNullOrEmpty(KeyProperty) && keyPropertyGetter == null)
            {
                keyPropertyGetter = PropertyAccess.Getter<TItem, object>(KeyProperty);
            }
        }
        /// <summary>
        /// Compares two items for equality. When <see cref="KeyProperty"/> is set the comparison uses the key value
        /// (null-safe — both-null keys are equal, one-null is not), otherwise falls back to <see cref="object.Equals(object)"/>.
        /// </summary>
        /// <param name="item">The first item</param>
        /// <param name="otherItem">The second item</param>
        /// <returns>Are items equal</returns>
        protected bool ItemEquals(TItem item, TItem otherItem)
        {
            if (item == null && otherItem == null)
            {
                return true;
            }

            if (item == null || otherItem == null)
            {
                return false;
            }

            return keyPropertyGetter != null ? Equals(keyPropertyGetter(item), keyPropertyGetter(otherItem)) : item.Equals(otherItem);
        }

        // Membership test equivalent to items.Keys.Any(i => ItemEquals(i, item)), but O(1) when no
        // KeyProperty is set, avoiding an O(selected) scan per row on every render.
        bool ContainsItemKey(Dictionary<TItem, bool> items, TItem item)
        {
            if (items.Count == 0)
            {
                return false;
            }

            if (keyPropertyGetter == null)
            {
                if (item == null)
                {
                    return false;
                }

                if (items.ContainsKey(item))
                {
                    return true;
                }

                if (!ItemTypeOverridesGetHashCode(item))
                {
                    return false;
                }
            }

            foreach (var i in items.Keys)
            {
                if (ItemEquals(i, item))
                {
                    return true;
                }
            }

            return false;
        }

        Type? hashCodeCheckType;
        bool hashCodeCheckResult;

        bool ItemTypeOverridesGetHashCode(TItem item)
        {
            var type = item!.GetType();
            if (type != hashCodeCheckType)
            {
                hashCodeCheckType = type;
                hashCodeCheckResult = type.GetMethod(nameof(GetHashCode), Type.EmptyTypes)?.DeclaringType != typeof(object);
            }

            return hashCodeCheckResult;
        }

        internal bool? allGroupsExpanded;

        /// <summary>
        /// Expand group item.
        /// </summary>
        public async System.Threading.Tasks.Task ExpandGroupItem(RadzenDataGridGroupRow<TItem> item, bool? expandedOnLoad)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (expandedOnLoad == true)
            {
                return;
            }

            allGroupsExpanded = null;
            await AllGroupsExpandedChanged.InvokeAsync(allGroupsExpanded);

            if (collapsedGroupItems.TryAdd(item, true))
            {
                await GroupRowCollapse.InvokeAsync(item.Group);
            }
            else
            {
                await GroupRowExpand.InvokeAsync(item.Group);
                collapsedGroupItems.Remove(item);
            }

            await InvokeAsync(StateHasChanged);
        }

        internal Dictionary<TItem, bool> expandedItems = new Dictionary<TItem, bool>();

        internal string ExpandedItemStyle(TItem item)
        {
            return ContainsItemKey(expandedItems, item) ? "notranslate rz-row-toggler rzi-chevron-circle-down" : "rz-row-toggler rzi-chevron-circle-right";
        }

        internal Dictionary<TItem, bool> selectedItems = new Dictionary<TItem, bool>();

        // RowStyle only ever produces one of these four constants; returning them avoids allocating an
        // identical string per row on every render.
        const string RowClass = "rz-data-row  ";
        const string RowClassEditing = "rz-data-row rz-datatable-edit ";
        const string RowClassSelected = "rz-state-highlight rz-data-row  ";
        const string RowClassSelectedEditing = "rz-state-highlight rz-data-row rz-datatable-edit ";

        internal string RowStyle(TItem item, int index)
        {
            var editing = IsRowInEditMode(item);
            var selected = (RowSelect.HasDelegate || ValueChanged.HasDelegate || SelectionMode == DataGridSelectionMode.Multiple)
                && ContainsItemKey(selectedItems, item);

            return selected
                ? (editing ? RowClassSelectedEditing : RowClassSelected)
                : (editing ? RowClassEditing : RowClass);
        }

        internal string? RowAriaSelected(TItem item, int index)
        {
            if (!(RowSelect.HasDelegate || ValueChanged.HasDelegate || SelectionMode == DataGridSelectionMode.Multiple))
            {
                return null;
            }

            return ContainsItemKey(selectedItems, item) ? "true" : "false";
        }

        int HeaderRowCount()
        {
            return (ShowHeader ? deepestChildColumnLevel + 1 : 0) + (FilterRowActive ? 1 : 0);
        }

        internal string? GridAriaRowCount()
        {
            return IsVirtualizationAllowed() && Groups.Count == 0 ? (Count + HeaderRowCount()).ToString(CultureInfo.InvariantCulture) : null;
        }

        internal string? RowAriaRowIndex(int index)
        {
            return IsVirtualizationAllowed() && Groups.Count == 0 ? (virtualItemsStartIndex + index + HeaderRowCount() + 1).ToString(CultureInfo.InvariantCulture) : null;
        }

        internal string? RowAriaLevel(TItem item)
        {
            if (!LoadChildData.HasDelegate)
            {
                return null;
            }

            var child = childData.Count > 0 ? childData.Where(c => c.Value?.Data?.Contains(item) == true).FirstOrDefault() :
                default(KeyValuePair<TItem, DataGridChildData<TItem>>);

            var level = !object.Equals(child, default(KeyValuePair<TItem, DataGridChildData<TItem>>)) ? child.Value.Level : 0;

            return (level + 1).ToString(CultureInfo.InvariantCulture);
        }

        private static bool IsChainableClickHandler(object value) => value is
            EventCallback<MouseEventArgs> or EventCallback or Func<MouseEventArgs, Task> or Func<Task> or Action<MouseEventArgs> or Action;

        // Runs the built-in row click (and selection) first, then a consumer-supplied onclick from RowRender,
        // so a consumer onclick that reads selection state observes it after the click.
        private EventCallback<MouseEventArgs> CombineRowClick(object existing, TItem item)
        {
            return EventCallback.Factory.Create<MouseEventArgs>(this, async e =>
            {
                await OnRowClickHandler(item, e);
                switch (existing)
                {
                    case EventCallback<MouseEventArgs> ec: await ec.InvokeAsync(e); break;
                    case EventCallback ec: await ec.InvokeAsync(e); break;
                    case Func<MouseEventArgs, Task> f: await f(e); break;
                    case Func<Task> f: await f(); break;
                    case Action<MouseEventArgs> a: a(e); break;
                    case Action a: a(); break;
                }
            });
        }

        Radzen.RowRenderEventArgs<TItem> CreateRowRenderArgs(TItem item, int index)
        {
            var args = new Radzen.RowRenderEventArgs<TItem>() { Data = item, Index = index, Expandable = Template != null || LoadChildData.HasDelegate };

            if (RowRender != null)
            {
                RowRender(args);
            }

            return args;
        }

        bool IsItemExpandable(TItem item, int index)
        {
            return RowRender == null || CreateRowRenderArgs(item, index).Expandable;
        }

        internal Tuple<Radzen.RowRenderEventArgs<TItem>, IReadOnlyDictionary<string, object>> RowAttributes(TItem item, int index)
        {
            var args = CreateRowRenderArgs(item, index);

            IReadOnlyDictionary<string, object> attributes;
            Dictionary<string, object>? dict = null;

            if (args.HasAttributes && args.Attributes.TryGetValue("class", out var rowClass))
            {
                dict = new Dictionary<string, object>(args.Attributes);
                dict["class"] = string.Concat(RowStyle(item, index), " ", rowClass);
            }

            if (RowClickActive)
            {
                dict ??= args.HasAttributes ? new Dictionary<string, object>(args.Attributes) : new Dictionary<string, object>();
                // A chainable consumer onclick runs after the built-in row click; anything else (e.g. a string
                // HTML handler) is kept as-is rather than wrapped and dropped.
                dict["onclick"] = dict.TryGetValue("onclick", out var existing) && existing != null
                    ? IsChainableClickHandler(existing) ? CombineRowClick(existing, item) : existing
                    : EventCallback.Factory.Create<MouseEventArgs>(this, e => OnRowClickHandler(item, e));
                attributes = dict;
            }
            else
            {
                attributes = dict ?? (args.HasAttributes
                    ? new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(args.Attributes)
                    : EmptyAttributes);
            }

            return new Tuple<Radzen.RowRenderEventArgs<TItem>, IReadOnlyDictionary<string, object>>(args, attributes);
        }

        internal Tuple<GroupRowRenderEventArgs, IReadOnlyDictionary<string, object>> GroupRowAttributes(RadzenDataGridGroupRow<TItem> item)
        {
            var args = new Radzen.GroupRowRenderEventArgs() { Group = item.Group, FirstRender = firstRender, Expandable = item.GroupResult.Count > 0 };

            if (GroupRowRender != null)
            {
                GroupRowRender(args);
            }

            var attributes = args.HasAttributes
                ? new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(args.Attributes)
                : EmptyAttributes;

            return new Tuple<GroupRowRenderEventArgs, IReadOnlyDictionary<string, object>>(args, attributes);
        }

        bool settingsChanged;
        bool visibleChanged;
        IJSObjectReference? _jsRef;
        int _jsRefVersion;
        internal bool firstRender = true;

        /// <inheritdoc />
        public override async Task SetParametersAsync(ParameterView parameters)
        {
            bool emptyTextChanged = false, allowColumnPickingChanged = false, valueChanged = false, allGroupsExpandedChanged = false,
                groupsChanged = false, hideGroupedColumnChanged = false;

            foreach (var parameter in parameters) {
                switch (parameter.Name) {
                    case nameof(EmptyText):
                        emptyTextChanged = HasChanged(parameter.Value, EmptyText); break;

                    case nameof(AllowColumnPicking):
                        allowColumnPickingChanged = HasChanged(parameter.Value, AllowColumnPicking); break;

                    case nameof(Visible):
                        visibleChanged = HasChanged(parameter.Value, Visible); break;

                    case nameof(Settings):
                        settingsChanged = HasChanged(parameter.Value, Settings); break;

                    case nameof(Groups):
                        groupsChanged = !ReferenceEquals(parameter.Value, groups); break;

                    case nameof(HideGroupedColumn):
                        hideGroupedColumnChanged = HasChanged(parameter.Value, HideGroupedColumn); break;

                    case nameof(AllGroupsExpanded):
                        allGroupsExpandedChanged = HasChanged(parameter.Value, AllGroupsExpanded);
                        if (allGroupsExpandedChanged)
                        {
                            allGroupsExpanded = (bool?)parameter.Value;
                        }
                        break;

                    case nameof(Value):
                        valueChanged = HasChanged(parameter.Value, Value); break;
                    case nameof(KeyProperty):
                        if (HasChanged(parameter.Value, KeyProperty))
                        {
                            keyPropertyGetter = null;
                        }
                        break;
                }
            }

            await base.SetParametersAsync(parameters);

            EnsureKeyPropertyGetter();

            if (groupsChanged || hideGroupedColumnChanged)
            {
                SynchronizeGroupedColumnVisibility();

                if (groupsChanged && !firstRender)
                {
                    await InvokeAsync(Reload);
                }
            }

            if (valueChanged)
            {
                selectedItems.Clear();

                if (Value != null)
                {
                    Value.Where(v => v != null).ToList().ForEach(v => selectedItems.Add(v, true));
                }
            }

            if (allowColumnPickingChanged || emptyTextChanged || allGroupsExpandedChanged && Groups.Count > 0)
            {
                if (allGroupsExpandedChanged && Groups.Count > 0 && allGroupsExpanded == true)
                {
                    collapsedGroupItems.Clear();
                }

                if (allowColumnPickingChanged)
                {
                    selectedColumns = allColumns.Where(c => c.Pickable && c.GetVisible()).ToList();
                    allPickableColumns = allColumns.Where(c => c.Pickable).ToList();
                }

                await ChangeState();
            }

            if (visibleChanged && !firstRender)
            {
                if (Visible && LoadData.HasDelegate)
                {
                    await InvokeAsync(Reload);
                }
            }

        }
        private static bool HasChanged<T>(object newValue, T oldValue) => !EqualityComparer<T>.Default.Equals((T)newValue, oldValue);

        internal override async Task ReloadOnFirstRender()
        {
            if (firstRender && Visible && (LoadData.HasDelegate && Data == null) && IsVirtualizationAllowed())
            {
                await Task.Yield();
                Data = Enumerable.Empty<TItem>().Append(default(TItem)!);
            }
            else if(settings == null)
            {
                await base.ReloadOnFirstRender();
            }
        }

        /// <summary>
        /// Force load of the DataGrid Settings.
        /// This method triggers a reload of the DataGrid settings, optionally forcing a reload even if the settings are already loaded.
        /// </summary>
        /// <param name="forceReload">If true, forces a reload of the settings regardless of their current state. Default is false.</param>
        public async Task ReloadSettings(bool forceReload = false)
        {
            if (settings != null)
            {
                await LoadSettingsInternal(settings, forceReload);
            }
        }

        /// <inheritdoc />
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (LoadSettings != null)
            {
                var args = new Radzen.DataGridLoadSettingsEventArgs() { Settings = settings };

                LoadSettings(args);

                if (args.Settings != settings)
                {
                    settings = args.Settings;
                    settingsChanged = true;
                }
            }

            await base.OnAfterRenderAsync(firstRender);

            if (Visible)
            {
                if (settings != null && settingsChanged)
                {
                    settingsChanged = false;
                    await LoadSettingsInternal(settings);
                }

                if (Render != null)
                {
                    Render(new Radzen.DataGridRenderEventArgs<TItem>() { Grid = this, FirstRender = firstRender });
                }

                if (RenderAsync != null)
                {
                    await RenderAsync(new Radzen.DataGridRenderEventArgs<TItem>() { Grid = this, FirstRender = firstRender });
                }
            }

            this.firstRender = firstRender;

            await ApplyPendingVirtualCellFocus();

            if (firstRender || visibleChanged || columnVirtualizationAttached != IsColumnVirtualizationAllowed())
            {
                visibleChanged = false;
                columnVirtualizationAttached = IsColumnVirtualizationAllowed();

                if (Visible && JSRuntime != null)
                {
                    var version = ++_jsRefVersion;
                    var jsRef = _jsRef;
                    _jsRef = null;

                    if (jsRef != null)
                    {
                        await jsRef.InvokeVoidAsync("dispose");
                        await jsRef.DisposeAsync();
                    }

                    if (version != _jsRefVersion)
                    {
                        return;
                    }

                    var created = await JSRuntime.InvokeAsync<IJSObjectReference>(
                        "Radzen.createDataGrid", Element, columnVirtualizationAttached ? Reference : null);

                    if (version == _jsRefVersion)
                    {
                        _jsRef = created;
                    }
                    else if (created != null)
                    {
                        await created.InvokeVoidAsync("dispose");
                        await created.DisposeAsync();
                    }
                }
            }
        }

        /// <summary>
        /// Expands the row to show the content defined in Template property.
        /// </summary>
        /// <param name="item">The item.</param>
        public async System.Threading.Tasks.Task ExpandRow(TItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            await ExpandItem(item);
        }

        /// <summary>
        /// Gets boolean value indicating if the row is expanded or not.
        /// </summary>
        /// <param name="item">The item.</param>
        public bool IsRowExpanded(TItem item)
        {
            return ContainsItemKey(expandedItems, item);
        }

        /// <summary>
        /// Expands a range of rows.
        /// </summary>
        /// <param name="items">The range of rows.</param>
        public async System.Threading.Tasks.Task ExpandRows(IEnumerable<TItem> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            // Only allow the functionality when multiple row expand is allowed
            if (this.ExpandMode != DataGridExpandMode.Multiple)
            {
                return;
            }

            var hasFocusedItem = TryGetFocusedRowItem(out var focusedItem);

            foreach (TItem item in items)
            {
                if (!ContainsItemKey(expandedItems, item))
                {
                    expandedItems.Add(item, true);
                    await RowExpand.InvokeAsync(item);

                    var args = new DataGridLoadChildDataEventArgs<TItem>() { Item = item };
                    await LoadChildData.InvokeAsync(args);

                    if (args.Data != null && !childData.ContainsKey(item))
                    {
                        childData.Add(item, new DataGridChildData<TItem>() { Data = args.Data, ParentChildData = childData.Where(c => c.Value.Data?.Contains(item) == true).Select(c => c.Value).FirstOrDefault() });
                        _view = null;
                    }
                }
            }

            if (hasFocusedItem)
            {
                SyncFocusedIndex(focusedItem!);
            }

            await InvokeAsync(StateHasChanged);
        }

        /// <summary>
        /// Collapse all rows that are expanded
        /// </summary>
        /// <returns></returns>
        public async System.Threading.Tasks.Task CollapseAll()
        {
            foreach(var item in expandedItems.Keys.ToList())
            {
                await CollapseItem(item);
            }
        }


        /// <summary>
        /// Collapse a range of rows.
        /// </summary>
        /// <param name="items">The range of rows.</param>
        public async System.Threading.Tasks.Task CollapseRows(IEnumerable<TItem> items)
        {
            // Only allow the functionality when multiple row expand is allowed
            if (this.ExpandMode != DataGridExpandMode.Multiple)
            {
                return;
            }

            foreach (TItem item in items.Where(x=> expandedItems.Keys.Any(i => ItemEquals(i, x))))
            {
                await CollapseItem(item);
            }
            await InvokeAsync(StateHasChanged);
        }

        private async Task CollapseItem(TItem item)
        {
            var hasFocusedItem = TryGetFocusedRowItem(out var focusedItem);

            expandedItems.Remove(FindItemKey(expandedItems.Keys, item));
            await RowCollapse.InvokeAsync(item);

            if (childData.Remove(FindItemKey(childData.Keys, item)))
            {
                _view = null;
            }

            if (hasFocusedItem)
            {
                SyncFocusedIndex(focusedItem!);
            }
        }

        bool TryGetChildData(TItem item, [NotNullWhen(true)] out DataGridChildData<TItem>? value)
        {
            if (childData.TryGetValue(item, out value))
            {
                return true;
            }

            if (keyPropertyGetter == null)
            {
                return false;
            }

            var key = FindItemKey(childData.Keys, item);

            if (!childData.TryGetValue(key, out value))
            {
                return false;
            }

            childData.Remove(key);
            childData[item] = value;

            return true;
        }

        TItem FindItemKey(IEnumerable<TItem> keys, TItem item)
        {
            if (keyPropertyGetter == null)
            {
                return item;
            }

            foreach (var key in keys)
            {
                if (ItemEquals(key, item))
                {
                    return key;
                }
            }

            return item;
        }

        internal async System.Threading.Tasks.Task ExpandItem(TItem item)
        {
            var hasFocusedItem = TryGetFocusedRowItem(out var focusedItem);

            try
            {
                await ToggleExpandedItem(item);
            }
            finally
            {
                if (hasFocusedItem)
                {
                    SyncFocusedIndex(focusedItem!);
                }
            }
        }

        async System.Threading.Tasks.Task ToggleExpandedItem(TItem item)
        {
            if (ExpandMode == DataGridExpandMode.Single && expandedItems.Keys.Count > 0 && !LoadChildData.HasDelegate)
            {
                var itemToCollapse = expandedItems.Keys.FirstOrDefault();
                if (itemToCollapse != null)
                {
                    expandedItems.Remove(itemToCollapse);
                    await RowCollapse.InvokeAsync(itemToCollapse);

                    if (ItemEquals(item, itemToCollapse))
                    {
                        return;
                    }

                }
            }

            if (!ContainsItemKey(expandedItems, item))
            {
                expandedItems.Add(item, true);
                await RowExpand.InvokeAsync(item);

                var args = new DataGridLoadChildDataEventArgs<TItem>() { Item = item };
                await LoadChildData.InvokeAsync(args);

                if (args.Data != null && !childData.ContainsKey(item))
                {
                    childData.Add(item, new DataGridChildData<TItem>() { Data = args.Data, ParentChildData = childData.Where(c => c.Value!.Data!.Contains(item)).Select(c => c.Value).FirstOrDefault() });
                    _view = null;
                }
            }
            else
            {
                await CollapseItem(item);
            }

            await InvokeAsync(StateHasChanged);
        }

        internal Dictionary<TItem, DataGridChildData<TItem>> childData = new Dictionary<TItem, DataGridChildData<TItem>>();

        /// <summary>
        /// Gets or sets a value indicating whether DataGrid row can be selected on row click.
        /// </summary>
        /// <value><c>true</c> if DataGrid row can be selected on row click; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowRowSelectOnRowClick { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether DataGrid should use alternating row styles.
        /// </summary>
        /// <value><c>true</c> if DataGrid is using alternating row styles; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowAlternatingRows { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether to show group visibility column
        /// </summary>
        /// <value><c>true</c> if want to show left column with group visibility toggle, otherwise <c>false</c>.</value>
        [Parameter]
        public bool ShowGroupExpandColumn { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether all groups can be expanded or collapsed at once from the header of the group expand column.
        /// The button is rendered only when the DataGrid is grouped and <see cref="ShowGroupExpandColumn"/> is <c>true</c>.
        /// </summary>
        /// <value><c>true</c> to render the expand all groups button in the header; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ShowGroupExpandAll { get; set; }

        private string? expandAllGroupsTitle;

        /// <summary>
        /// Gets or sets the title attribute of the expand all groups button.
        /// </summary>
        /// <value>The title attribute value of the expand all groups button.</value>
        [Parameter]
        public string ExpandAllGroupsTitle { get => expandAllGroupsTitle ?? Localize(nameof(RadzenStrings.DataGrid_ExpandAllGroupsTitle)); set => expandAllGroupsTitle = value; }

        private string? collapseAllGroupsTitle;

        /// <summary>
        /// Gets or sets the title attribute of the collapse all groups button.
        /// </summary>
        /// <value>The title attribute value of the collapse all groups button.</value>
        [Parameter]
        public string CollapseAllGroupsTitle { get => collapseAllGroupsTitle ?? Localize(nameof(RadzenStrings.DataGrid_CollapseAllGroupsTitle)); set => collapseAllGroupsTitle = value; }

        internal bool AreAllGroupsExpanded => allGroupsExpanded == true || allGroupsExpanded == null && collapsedGroupItems.Count == 0;

        /// <summary>
        /// Expands all groups when any group is collapsed; collapses all groups when every group is expanded.
        /// Updates <see cref="AllGroupsExpanded"/> and raises <see cref="AllGroupsExpandedChanged"/>.
        /// </summary>
        public async Task ToggleAllGroupsExpand()
        {
            allGroupsExpanded = !AreAllGroupsExpanded;

            if (allGroupsExpanded == true)
            {
                collapsedGroupItems.Clear();
            }

            await AllGroupsExpandedChanged.InvokeAsync(allGroupsExpanded);
            await ChangeState();
        }

        private string GroupTitleAttribute()
        {
            return AreAllGroupsExpanded ? CollapseAllGroupsTitle : ExpandAllGroupsTitle;
        }

        private string? expandAllTitle;

        /// <summary>
        /// Gets or sets the title attribute of the expand all button.
        /// </summary>
        /// <value>The title attribute value of the expand all button.</value>
        [Parameter]
        public string ExpandAllTitle { get => expandAllTitle ?? Localize(nameof(RadzenStrings.DataGrid_ExpandAllTitle)); set => expandAllTitle = value; }

        private string? collapseAllTitle;

        /// <summary>
        /// Gets or sets the title attribute of the collapse all button.
        /// </summary>
        /// <value>The title attribute value of the collapse all button.</value>
        [Parameter]
        public string CollapseAllTitle { get => collapseAllTitle ?? Localize(nameof(RadzenStrings.DataGrid_CollapseAllTitle)); set => collapseAllTitle = value; }

        private bool allRowsExpanded;
        private async Task ToggleAllRowsExpand()
        {
            await (allRowsExpanded ? CollapseRows(PagedView) : ExpandRows(PagedView));
            allRowsExpanded = !allRowsExpanded;
        }

        private string TitleAttribute()
        {
            return allRowsExpanded ? CollapseAllTitle : ExpandAllTitle;
        }

        /// <summary>
        /// Gets or sets the grid lines.
        /// </summary>
        /// <value>The grid lines.</value>
        [Parameter]
        public DataGridGridLines GridLines { get; set; } = DataGridGridLines.Default;

        internal static bool ShowGridLines(RadzenDataGridColumn<TItem> column)
        {
            return column.Columns != null || column.Parent != null;
        }

        /// <summary>
        /// Gets or sets the ability to automatically goto the first page when sorting is changed.
        /// </summary>
        [Parameter]
        public bool GotoFirstPageOnSort { get; set; } = false;

        internal string getCompositeCellCSSClass(RadzenDataGridColumn<TItem> column)
        {
            return column.Columns != null || column.Parent != null ? "rz-composite-cell" : "";
        }

        internal string getGridLinesCSSClass()
        {
            if (GridLines == DataGridGridLines.Default)
            {
                return "";
            }

            var enumName = Enum.GetName<DataGridGridLines>(GridLines);
            return $"rz-grid-gridlines-{(enumName ?? GridLines.ToString()).ToLower(CultureInfo.InvariantCulture)}";
        }

        /// <summary>
        /// Gets or sets the selection mode.
        /// </summary>
        /// <value>The selection mode.</value>
        [Parameter]
        public DataGridSelectionMode SelectionMode { get; set; } = DataGridSelectionMode.Single;

        /// <summary>
        /// Raises <see cref="ContextMenu" />.
        /// </summary>
        /// <param name="args">The <see cref="Microsoft.AspNetCore.Components.Web.MouseEventArgs"/> instance containing the event data.</param>
        public override async Task OnContextMenu(Microsoft.AspNetCore.Components.Web.MouseEventArgs args)
        {
            await ContextMenu.InvokeAsync(args);
        }

        /// <summary>
        /// Adds context menu for this component.
        /// </summary>
        protected override async System.Threading.Tasks.Task AddContextMenu()
        {
            await Task.CompletedTask;
        }

        internal async Task OnCellContextMenu(DataGridCellMouseEventArgs<TItem> args)
        {
            await CellContextMenu.InvokeAsync(args);
        }

        internal async Task OnCellClick(DataGridCellMouseEventArgs<TItem> args)
        {
            await CellClick.InvokeAsync(args);
        }

        internal async Task OnCellDblClick(DataGridCellMouseEventArgs<TItem> args)
        {
            await CellDoubleClick.InvokeAsync(args);
        }

        internal async Task OnRowClick(DataGridRowMouseEventArgs<TItem> args)
        {
            await RowClick.InvokeAsync(args);
            if (AllowRowSelectOnRowClick && args.Data != null)
            {
                await OnRowSelect(args.Data);
            }
        }

        internal async System.Threading.Tasks.Task OnRowSelect(TItem item, bool raiseChange = true)
        {
            var pagedItems = PagedView.ToList();
            var focusedIndexResult = pagedItems
                .Select((x, i) => new { Item = x, Index = i })
                .Where(itemWithIndex => ItemEquals(itemWithIndex.Item, item))
                .FirstOrDefault();

            if (focusedIndexResult != null)
            {
                focusedIndex = focusedIndexResult.Index + DetailRowsAbove(pagedItems, focusedIndexResult.Index) + 1;
            }

            if (IsVirtualizationAllowed() && Groups.Count == 0)
            {
                var virtualIndex = virtualDataItems.FindIndex(x => ItemEquals(x, item));
                focusedVirtualRowIndex = virtualIndex >= 0 ? virtualItemsStartIndex + virtualIndex + HeaderRowCount() + 1 : -1;
            }

            if (SelectionMode == DataGridSelectionMode.Single && item != null && ContainsItemKey(selectedItems, item))
            {
                // Legacy RowSelect raise
                if (raiseChange)
                {
                    await RowSelect.InvokeAsync(item);
                }
                return;
            }

            if (SelectionMode == DataGridSelectionMode.Single && selectedItems.Keys.Count > 0)
            {
                var itemToDeselect = selectedItems.Keys.FirstOrDefault();
                if (itemToDeselect != null)
                {
                    selectedItems.Remove(itemToDeselect);
                    await RowDeselect.InvokeAsync(itemToDeselect);
                }
            }

            if (item != null)
            {
                if (!ContainsItemKey(selectedItems, item))
                {
                    selectedItems.Add(item, true);
                    if (raiseChange)
                    {
                        await RowSelect.InvokeAsync(item);
                    }
                }
                else
                {
                    var itemToRemove = selectedItems.Keys.FirstOrDefault(i => ItemEquals(i, item));
                    if (itemToRemove != null)
                    {
                        selectedItems.Remove(itemToRemove);
                    }
                    await RowDeselect.InvokeAsync(item);
                }
            }
            else
            {
                if (raiseChange)
                {
                    await RowSelect.InvokeAsync(item);
                }
            }

            _value = selectedItems.Keys.ToList();

            await ValueChanged.InvokeAsync(_value);

            StateHasChanged();
        }

        /// <summary>
        /// Selects the row.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <param name="raiseEvent">Should raise RowSelect event.</param>
        public async System.Threading.Tasks.Task SelectRow(TItem item, bool raiseEvent = true)
        {
            await OnRowSelect(item, raiseEvent);
        }

        internal async System.Threading.Tasks.Task OnRowDblClick(DataGridRowMouseEventArgs<TItem> args)
        {
            await RowDoubleClick.InvokeAsync(args);
        }

        /// <summary>
        /// Gets or sets the row edit callback.
        /// </summary>
        /// <value>The row edit callback.</value>
        [Parameter]
        public EventCallback<TItem> RowEdit { get; set; }

        /// <summary>
        /// Gets or sets the row update callback.
        /// </summary>
        /// <value>The row update callback.</value>
        [Parameter]
        public EventCallback<TItem> RowUpdate { get; set; }

        /// <summary>
        /// Gets or sets the row create callback.
        /// </summary>
        /// <value>The row create callback.</value>
        [Parameter]
        public EventCallback<TItem> RowCreate { get; set; }


        internal Dictionary<TItem, bool> editedItems = new Dictionary<TItem, bool>();

        internal Dictionary<TItem, EditContext> editContexts = new Dictionary<TItem, EditContext>();

        /// <summary>
        /// Edits the row.
        /// </summary>
        /// <param name="item">The item.</param>
        public async System.Threading.Tasks.Task EditRow(TItem item)
        {
            CancelPendingInsertsInSingleEditMode();

            await EditRowInternal(item);
        }

        void CancelPendingInsertsInSingleEditMode()
        {
            if (itemsToInsert.Count > 0 && EditMode == DataGridEditMode.Single)
            {
                foreach (var itemToCancel in itemsToInsert.ToList())
                {
                    CancelEditRow(itemToCancel);
                }
            }
        }

        async System.Threading.Tasks.Task EditRowInternal(TItem item)
        {
            if (EditMode == DataGridEditMode.Single && editedItems.Keys.Count > 0)
            {
                var itemToCancel = editedItems.Keys.FirstOrDefault();
                if (itemToCancel != null)
                {
                    editedItems.Remove(itemToCancel);
                    editContexts.Remove(itemToCancel);
                }
            }

            if (!ContainsItemKey(editedItems, item))
            {
                editedItems.Add(item, true);

                var editContext = new EditContext(item);
                editContexts.Add(item, editContext);

                await RowEdit.InvokeAsync(item);

                StateHasChanged();
            }
        }

        /// <summary>
        /// Edits a range of rows.
        /// </summary>
        /// <param name="items">The range of rows.</param>
        public async System.Threading.Tasks.Task EditRows(IEnumerable<TItem> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            // Only allow the functionality when multiple row edits is allowed
            if (this.EditMode != DataGridEditMode.Multiple)
            {
                return;
            }

            foreach (TItem item in items)
            {
                if (!ContainsItemKey(editedItems, item))
                {
                    editedItems.Add(item, true);

                    var editContext = new EditContext(item);
                    editContexts.Add(item, editContext);

                    await RowEdit.InvokeAsync(item);
                }
            }
            StateHasChanged();
        }

        /// <summary>
        /// Updates the row.
        /// </summary>
        /// <param name="item">The item.</param>
        public async System.Threading.Tasks.Task UpdateRow(TItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (ContainsItemKey(editedItems, item))
            {
                var editContext = editContexts.FirstOrDefault(i => ItemEquals(i.Key, item)).Value;

#if NET11_0_OR_GREATER
                var valid = editContext != null && await editContext.ValidateAsync();
#else
                var valid = editContext?.Validate() == true;
#endif
                if (valid)
                {
                    editedItems = editedItems.Where(i => !ItemEquals(i.Key, item)).ToDictionary(i => i.Key, i => i.Value);
                    editContexts = editContexts.Where(i => !ItemEquals(i.Key, item)).ToDictionary(i => i.Key, i => i.Value);

                    if (itemsToInsert.Contains(item))
                    {
                        await RowCreate.InvokeAsync(item);
                        itemsToInsert.Remove(item);
                    }
                    else
                    {
                        await RowUpdate.InvokeAsync(item);
                    }
                }

                StateHasChanged();
            }
        }

        /// <summary>
        /// Cancels the edited row.
        /// </summary>
        /// <param name="item">The item.</param>
        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        public void CancelEditRow(TItem item)
        {
            if (itemsToInsert.Contains(item))
            {
                editedItems.Remove(item);
                editContexts.Remove(item);

                if(!IsVirtualizationAllowed())
                {
                    var list = this.PagedView.ToList();
                    list.Remove(item);
                    this._view = list.AsQueryable();
                    this.Count--;
                    itemsToInsert.Remove(item);
                    StateHasChanged();
                }
                else
                {
                    itemsToInsert.Remove(item);
                    if(virtualize != null)
                    {
                        virtualize.RefreshDataAsync();
                    }

                    if(groupVirtualize != null)
                    {
                        groupVirtualize.RefreshDataAsync();
                    }
                }
            }
            else
            {
                if (ContainsItemKey(editedItems, item))
                {
                    editedItems.Remove(item);
                    editContexts.Remove(item);

                    StateHasChanged();
                }
            }
        }

        /// <summary>
        /// Cancels the edit of a range of rows.
        /// </summary>
        /// <param name="items">The range of rows.</param>
        public void CancelEditRows(IEnumerable<TItem> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            foreach (TItem item in items)
            {
                if (ContainsItemKey(editedItems, item))
                {
                    editedItems.Remove(item);
                    editContexts.Remove(item);
                }
            }
            StateHasChanged();
        }

        /// <summary>
        /// Determines whether row in edit mode.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns><c>true</c> if row in edit mode; otherwise, <c>false</c>.</returns>
        public bool IsRowInEditMode(TItem item)
        {
            return ContainsItemKey(editedItems, item);
        }

        List<TItem> itemsToInsert = new List<TItem>();

        /// <summary>
        /// Inserts new row.
        /// </summary>
        /// <param name="item">The item.</param>
        public async System.Threading.Tasks.Task InsertRow(TItem item)
        {
            await InsertRowAtIndex(item);
        }

        /// <summary>
        /// Inserts new row after specific row item.
        /// </summary>
        /// <param name="itemToInsert">The item.</param>
        /// <param name="rowItem">Row item to insert after</param>
        public async System.Threading.Tasks.Task InsertAfterRow(TItem itemToInsert, TItem rowItem)
        {
            ArgumentNullException.ThrowIfNull(itemToInsert);
            ArgumentNullException.ThrowIfNull(rowItem);
            CancelPendingInsertsInSingleEditMode();
            var list = this.PagedView.ToList();
            var index = list.IndexOf(rowItem);
            await InsertRowAtIndex(itemToInsert, index + 1);
        }

        [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        private async System.Threading.Tasks.Task InsertRowAtIndex(TItem item, int insertIndex = 0)
        {
            CancelPendingInsertsInSingleEditMode();
            itemsToInsert.Add(item);
            if (!IsVirtualizationAllowed())
            {
                var list = this.PagedView.ToList();
                list.Insert(insertIndex, item);
                this._view = list.AsQueryable();
                this.Count++;
            }
            else
            {
                if (virtualize != null)
                {
                    await virtualize.RefreshDataAsync();
                }

                if (groupVirtualize != null)
                {
                    await groupVirtualize.RefreshDataAsync();
                }
            }

            await EditRowInternal(item);
        }


        bool? isOData;

        internal bool IsOData()
        {
            if(isOData == null && Data != null)
            {
                isOData = typeof(ODataEnumerable<TItem>).IsAssignableFrom(Data.GetType());
            }

            return isOData != null ? isOData.Value : false;
        }

        internal List<SortDescriptor> sorts = new List<SortDescriptor>();

        internal void SetNextColumnSortOrder(RadzenDataGridColumn<TItem> column)
        {
            var sequence = column.SortOrderSequence;

            var pos = Array.IndexOf(sequence, column.GetSortOrder());

            var nextSortOrder = pos == -1 || pos + 1 >= sequence.Length
                ? sequence.FirstOrDefault()
                : sequence[pos + 1];

            SetColumnSortOrder(column, nextSortOrder);
        }

        private void SetColumnSortOrder(RadzenDataGridColumn<TItem> column, SortOrder? sortOrder)
        {
            if (!AllowMultiColumnSorting)
            {
                foreach (var c in allColumns.ToList().Where(c => c != column))
                {
                    c.SetSortOrderInternal(null);
                }
                sorts.Clear();
            }

            var descriptor = sorts.Where(d => d.Property == column?.GetSortProperty()).FirstOrDefault();

            column.SetSortOrderInternal(sortOrder);

            if (!sortOrder.HasValue)
            {
                if (descriptor != null)
                {
                    sorts.Remove(descriptor);
                }

                return;
            }

            if (descriptor == null)
            {
                descriptor = new SortDescriptor()
                {
                    Property = column.GetSortProperty(),
                    SortOrder = sortOrder,
                };

                sorts.Add(descriptor);

                return;
            }

            descriptor.SortOrder = sortOrder;
        }

        void RestoreGroupedColumnVisibility()
        {
            foreach (var entry in groupedColumns)
            {
                entry.Key.SetVisible(entry.Value);
            }

            groupedColumns.Clear();
        }

        void ApplyGroupedColumnVisibility(RadzenDataGridColumn<TItem> column)
        {
            if (HideGroupedColumn && groups != null && groups.Any(g => g.Property == column.GetGroupProperty()))
            {
                if (!groupedColumns.ContainsKey(column))
                {
                    groupedColumns.Add(column, column.GetVisible());
                }

                column.SetVisible(false);
            }
        }

        void ApplyGroupedColumnVisibility()
        {
            foreach (var column in allColumns)
            {
                ApplyGroupedColumnVisibility(column);
            }
        }

        void SynchronizeGroupedColumnVisibility()
        {
            RestoreGroupedColumnVisibility();
            ApplyGroupedColumnVisibility();
        }

        void SetGroupsCollection(ObservableCollection<GroupDescriptor>? value)
        {
            if (ReferenceEquals(groups, value))
            {
                return;
            }

            if (groups != null)
            {
                groups.CollectionChanged -= GroupsCollectionChanged;
            }

            groups = value;

            if (groups != null)
            {
                groups.CollectionChanged += GroupsCollectionChanged;
            }

            _groupedPagedView = null;
            SynchronizeGroupedColumnVisibility();
        }

        bool suppressGroupsCollectionChanged;

        void GroupsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            _groupedPagedView = null;

            if (suppressGroupsCollectionChanged)
            {
                return;
            }

            SynchronizeGroupedColumnVisibility();
            SaveSettings();
            InvokeAsync(StateHasChanged);
        }

        Dictionary<RadzenDataGridColumn<TItem>, bool> groupedColumns = new Dictionary<RadzenDataGridColumn<TItem>, bool>();
        /// <summary>
        /// Gets or sets the group descriptors.
        /// </summary>
        /// <value>The groups. Use a stable collection instance when grouping can be changed interactively.</value>
        [Parameter]
        public ObservableCollection<GroupDescriptor> Groups
        {
            get
            {
                if (groups == null)
                {
                    SetGroupsCollection(new ObservableCollection<GroupDescriptor>());
                }

                return groups!;
            }
            set
            {
                SetGroupsCollection(value);
            }
        }

        ObservableCollection<GroupDescriptor>? groups;

        internal async Task EndColumnDropToGroup()
        {
            if(indexOfColumnToReoder != null && uniqueIDOfColumnToReoder != null && AllowGrouping && JSRuntime != null)
            {
                var callbackKey = $"{getColumnUniqueId(indexOfColumnToReoder.Value)}end";
                await JSRuntime.InvokeVoidAsync("Radzen.invokeRadzenCallback", callbackKey);

                var column = allColumns.Where(c => (!string.IsNullOrEmpty(c.UniqueID) ? c.UniqueID : c.Property) == uniqueIDOfColumnToReoder).FirstOrDefault();

                if (column != null && column.Groupable && !string.IsNullOrEmpty(column.GetGroupProperty()))
                {
                    var descriptor = Groups.Where(d => d.Property == column.GetGroupProperty()).FirstOrDefault();
                    if (descriptor == null)
                    {
                        descriptor = new GroupDescriptor() { Property = column.GetGroupProperty(), Title = column.GetTitle(), SortOrder = column.GetSortOrder() ?? SortOrder.Ascending, FormatString = column.FormatString  };
                        Groups.Add(descriptor);
                        _groupedPagedView = null;

                        await Group.InvokeAsync(new DataGridColumnGroupEventArgs<TItem>() { Column = column, GroupDescriptor = descriptor });

                        if (IsVirtualizationAllowed())
                        {
                            await Reload();
                        }
                    }
                }

                indexOfColumnToReoder = null;
                uniqueIDOfColumnToReoder = null;
            }
        }

        /// <summary>
        /// Gets or sets the sort descriptors.
        /// </summary>
        /// <value>The sort.</value>
        public ObservableCollection<SortDescriptor> Sorts
        {
            get
            {
                if (sortDescriptors == null)
                {
                    sortDescriptors = new ObservableCollection<SortDescriptor>();
                    sortDescriptors.CollectionChanged -= SortsCollectionChanged;
                    sortDescriptors.CollectionChanged += SortsCollectionChanged;
                }

                return sortDescriptors;
            }
            set
            {
                sortDescriptors = value;
            }
        }

        ObservableCollection<SortDescriptor>? sortDescriptors;

        void SortsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (args.Action == NotifyCollectionChangedAction.Add && args.NewItems is { Count: > 0 } newItems && newItems[0] is SortDescriptor newDescriptor)
            {
                var column = columns.FirstOrDefault(c => c.GetSortProperty() == newDescriptor.Property);

                if (column != null)
                {
                    column.SetSortOrder(newDescriptor.SortOrder);
                }
            }
            else if (args.Action == NotifyCollectionChangedAction.Remove && args.OldItems is { Count: > 0 } oldItems && oldItems[0] is SortDescriptor oldDescriptor)
            {
                var column = columns.FirstOrDefault(c => c.GetSortProperty() == oldDescriptor.Property);

                if (column != null)
                {
                    column.ResetSortOrder();
                }

                var existing = sorts.FirstOrDefault(d => d.Property == oldDescriptor.Property);
                if (existing != null)
                {
                    sorts.Remove(existing);
                }
            }
            else if (args.Action == NotifyCollectionChangedAction.Reset)
            {
                allColumns.ToList().ForEach(c =>
                {
                    c.ResetSortOrder();
                });

                sorts.Clear();
            }

            SaveSettings();
            InvokeAsync(ReloadInternal);
        }

        /// <summary>
        /// Orders the DataGrid by property name.
        /// </summary>
        /// <param name="property">The property name.</param>
        public void OrderBy(string property)
        {
            ArgumentNullException.ThrowIfNull(property);
            var p = IsOData() ? property.Replace('.', '/') : PropertyAccess.GetProperty(property);

            var column = allColumns.ToList().Where(c => c.GetSortProperty() == property).FirstOrDefault();

            if (column != null)
            {
                SetColumnSortOrder(column, SortOrder.Ascending);
                Sort.InvokeAsync(new DataGridColumnSortEventArgs<TItem>() { Column = column, SortOrder = column.GetSortOrder() });
                SaveSettings();
            }

            if (LoadData.HasDelegate && IsVirtualizationAllowed())
            {
                Data = null;
                ResetLoadData();
            }

            InvokeAsync(ReloadInternal);
        }

        /// <summary>
        /// Orders descending the DataGrid by property name.
        /// </summary>
        /// <param name="property">The property name.</param>
        public void OrderByDescending(string property)
        {
            ArgumentNullException.ThrowIfNull(property);
            var p = IsOData() ? property.Replace('.', '/') : PropertyAccess.GetProperty(property);

            var column = allColumns.ToList().Where(c => c.GetSortProperty() == p).FirstOrDefault();

            if (column != null)
            {
                SetColumnSortOrder(column, SortOrder.Descending);
                Sort.InvokeAsync(new DataGridColumnSortEventArgs<TItem>() { Column = column, SortOrder = column.GetSortOrder() });
                SaveSettings();
            }

            if (LoadData.HasDelegate && IsVirtualizationAllowed())
            {
                Data = null;
                ResetLoadData();
            }

            InvokeAsync(ReloadInternal);
        }

        /// <inheritdoc />
        protected override string GetComponentCssClass() => ClassList.Create("rz-has-pager rz-datatable rz-datatable-scrollable")
            .Add("rz-has-height", CurrentStyle.ContainsKey("height"))
            .Add("rz-datatable-reflow", Responsive)
            .Add("rz-density-compact", Density == Density.Compact)
            .Add("rz-selectable", RowSelect.HasDelegate || ValueChanged.HasDelegate || SelectionMode == DataGridSelectionMode.Multiple)
            .ToString();

        internal string getHeaderStyle()
        {
            var additionalStyle = Style != null && Style.Contains("height:", StringComparison.Ordinal) ? "padding-right: 17px;" : "";
            return $"margin-left:0px;{additionalStyle}";
        }

        /// <summary>
        /// Gets the query.
        /// </summary>
        /// <value>The query.</value>
        public Query Query { get; private set; } = new Query();

        internal string PopupID
        {
            get
            {
                return $"popup{UniqueID}";
            }
        }

        /// <inheritdoc />
        protected override void OnBecameInvisible()
        {
            base.OnBecameInvisible();

            if (IsJSRuntimeAvailable && JSRuntime != null)
            {
                foreach (var column in allColumns.ToList().Where(c => c.GetVisible()))
                {
                    JSRuntime.InvokeVoid("Radzen.destroyPopup", $"{PopupID}{column.GetFilterProperty()}");
                }
            }
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            base.Dispose();

            _jsRefVersion++;
            var jsRef = _jsRef;
            _jsRef = null;
            jsRef?.InvokeVoid("dispose");
            jsRef?.DisposeFireAndForget();

            if (groups != null)
            {
                groups.CollectionChanged -= GroupsCollectionChanged;
            }

            if (sortDescriptors != null)
            {
                sortDescriptors.CollectionChanged -= SortsCollectionChanged;
            }

            if (IsJSRuntimeAvailable && JSRuntime != null)
            {
                foreach (var column in allColumns.ToList().Where(c => c.GetVisible()))
                {
                    JSRuntime.InvokeVoid("Radzen.destroyPopup", $"{PopupID}{column.GetFilterProperty()}");
                }
            }

            if (expandedItems != null)
            {
                expandedItems.Clear();
            }

            if (editedItems != null)
            {
                editedItems.Clear();
            }

            if (editContexts != null)
            {
                editContexts.Clear();
            }

            if (childData != null)
            {
                childData.Clear();
            }

            if (selectedItems != null)
            {
                selectedItems.Clear();
            }

            if (rowSpans != null)
            {
                rowSpans.Clear();
            }

            if (columns != null)
            {
                columns.Clear();
            }

            if (allPickableColumns != null)
            {
                allPickableColumns.Clear();
            }

            if (allColumns != null)
            {
                allColumns.Clear();
            }

            if (childColumns != null)
            {
                childColumns.Clear();
            }

            _value = null;
            Data = null;
            _view = null;
            _groupedPagedView = null;

            if (Query != null)
            {
                Query.GetFilter = null;
                Query.Filters = null;
                Query.Sorts = null;
            }

            GC.SuppressFinalize(this);

            CancelLoadData(Interlocked.Exchange(ref loadDataCancellation, null));
        }

        internal int deepestChildColumnLevel;

        /// <inheritdoc />
        protected override async Task OnPageSizeChanged(int value)
        {
            await base.OnPageSizeChanged(value);
            await PageSizeChanged.InvokeAsync(value);
            SaveSettings();
        }

        /// <summary>
        /// Gets or sets the page size changed callback.
        /// </summary>
        /// <value>The page size changed callback.</value>
        [Parameter]
        public EventCallback<int> PageSizeChanged { get; set; }

        /// <summary>
        /// Saves DataGrid settings as JSON string.
        /// </summary>
        public void SaveSettings()
        {
            if (SettingsChanged.HasDelegate && canSaveSettings)
            {
                var allColumns = ColumnsCollection.Concat(ColumnsCollection.SelectManyRecursive(c => c.ColumnsCollection))
                    .Where(c => !string.IsNullOrEmpty(c.Property) || !string.IsNullOrEmpty(c.UniqueID)).ToList();

                settings = new DataGridSettings()
                {
                    Columns = allColumns.Select(c => new DataGridColumnSettings()
                    {
                        UniqueID = c.UniqueID,
                        Property = c.Property,
                        Width = c.GetWidth(),
                        Visible = groupedColumns.TryGetValue(c, out var visibleBeforeGrouping) ? visibleBeforeGrouping : c.GetVisible(),
                        OrderIndex = c.GetOrderIndex(),
                        SortOrder = c.GetSortOrder(),
                        SortIndex = c.GetSortIndex(),
                        FilterValue = c.GetFilterValue(),
                        FilterOperator = c.GetFilterOperator(),
                        SecondFilterValue = c.GetSecondFilterValue(),
                        SecondFilterOperator = c.GetSecondFilterOperator(),
                        LogicalFilterOperator = c.GetLogicalFilterOperator(),
                        CustomFilterExpression = c.GetCustomFilterExpression(),
                        CollectionFilterMode = c.GetCollectionFilterMode()
                    }).ToList(),
                    CurrentPage = CurrentPage,
                    PageSize = PageSize,
                    Groups = Groups
                };

                SettingsChanged.InvokeAsync(settings);
            }
        }

        /// <summary>
        /// Override this method to customize how filter values are serialized back typed from the settings.
        /// </summary>
        /// <param name="gridColumn">Grid colum to set.</param>
        /// <param name="columnSettings">Setting of the column.</param>
        /// <param name="isFirst">Handle first or second filter value.</param>
        /// <returns>Returns true if state should update.</returns>
        public virtual bool SetColumnFilterValueFromSettings(RadzenDataGridColumn<TItem> gridColumn, DataGridColumnSettings columnSettings, bool isFirst)
        {
            ArgumentNullException.ThrowIfNull(gridColumn);
            ArgumentNullException.ThrowIfNull(columnSettings);

            var filterPropertyType = gridColumn.FilterPropertyType;

            // Fix nested property settings load issue
            // GetFilterValue reads settings as list only if the filterProperty type is IEnumerable and the settings value is JsonElement array.
            if ( columnSettings.FilterValue is JsonElement jsonElement && jsonElement.ValueKind != JsonValueKind.Array
                && !typeof(string).IsAssignableFrom(gridColumn.FilterPropertyType) && (typeof(IEnumerable<>).IsAssignableFrom(gridColumn.FilterPropertyType) || typeof(IEnumerable).IsAssignableFrom(gridColumn.FilterPropertyType)))
            {
                filterPropertyType = PropertyAccess.GetElementType(gridColumn.FilterPropertyType);
            }

            var firstValue = isFirst ? gridColumn.GetFilterValue() : gridColumn.GetSecondFilterValue();
            var secondValue = GetFilterValue(isFirst ? columnSettings.FilterValue : columnSettings.SecondFilterValue, filterPropertyType);
            if (filterPropertyType != null && !AreObjectsEqual(firstValue, secondValue))
            {
                gridColumn.SetFilterValueFromSettings(GetFilterValue(isFirst ? columnSettings.FilterValue : columnSettings.SecondFilterValue, filterPropertyType), isFirst);
                return true;
            }

            return false;
        }

        List<GroupDescriptor> GetGroupsWithExistingProperties(IEnumerable<GroupDescriptor> groups)
        {
            var parameter = System.Linq.Expressions.Expression.Parameter(typeof(TItem));

            return groups.Where(g => IsExistingProperty(parameter, g.Property)).ToList();
        }

        [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
        static bool IsExistingProperty(System.Linq.Expressions.ParameterExpression parameter, string? property)
        {
            if (string.IsNullOrEmpty(property))
            {
                return false;
            }

            try
            {
                QueryableExtension.GetNestedPropertyExpression(parameter, property);

                return true;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.AmbiguousMatchException or IndexOutOfRangeException)
            {
                return false;
            }
        }

        /// <summary>
        /// Load DataGrid settings saved from the GetSettings() method.
        /// This internal method handles the actual loading or updating of the DataGrid settings.
        /// </summary>
        /// <param name="settings">The DataGridSettings object containing the settings to be loaded.</param>
        /// <param name="forceUpdate">If true, forces an update of the settings even if they haven't changed. Default is false.</param>
        internal async Task LoadSettingsInternal(DataGridSettings settings, bool forceUpdate = false)
        {
            if (SettingsChanged.HasDelegate)
            {
                var shouldUpdateState = forceUpdate;
                var hasFilter = settings.Columns != null && settings.Columns.Any(c =>
                    c.FilterValue != null || c.SecondFilterValue != null ||
                    c.FilterOperator == FilterOperator.IsNull || c.FilterOperator == FilterOperator.IsNotNull ||
                    c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty ||
                    c.SecondFilterOperator == FilterOperator.IsNull || c.SecondFilterOperator == FilterOperator.IsNotNull ||
                    c.SecondFilterOperator == FilterOperator.IsEmpty || c.SecondFilterOperator == FilterOperator.IsNotEmpty);

                RestoreGroupedColumnVisibility();

                if (settings.Columns != null)
                {
                    var allColumns = ColumnsCollection.Concat(ColumnsCollection.SelectManyRecursive(c => c.ColumnsCollection));

                    foreach (var column in settings.Columns.OrderBy(c => c.SortIndex))
                    {
                        var gridColumn = allColumns.Where(c => !string.IsNullOrEmpty(column.UniqueID) && c.UniqueID == column.UniqueID).FirstOrDefault() ?? 
                            allColumns.Where(c => !string.IsNullOrEmpty(column.Property) && c.Property == column.Property).FirstOrDefault();
                        if (gridColumn != null)
                        {
                            // Sorting
                            if (gridColumn.GetSortOrder() != column.SortOrder)
                            {
                                gridColumn.SetSortOrder(column.SortOrder);
                                shouldUpdateState = true;
                            }
                        }
                    }

                    foreach (var column in settings.Columns)
                    {
                        var gridColumn = allColumns.Where(c => !string.IsNullOrEmpty(column.UniqueID) && c.UniqueID == column.UniqueID).FirstOrDefault() ?? 
                            allColumns.Where(c => !string.IsNullOrEmpty(column.Property) && c.Property == column.Property).FirstOrDefault();
                        if (gridColumn != null)
                        {
                            // Visibility
                            if (gridColumn.GetVisible() != column.Visible)
                            {
                                gridColumn.SetVisible(column.Visible);
                                shouldUpdateState = true;
                            }

                            // Width
                            if (gridColumn.GetWidth() != column.Width && !string.IsNullOrEmpty(column.Width))
                            {
                                gridColumn.SetWidth(column.Width);
                                shouldUpdateState = true;
                            }

                            // OrderIndex
                            if (gridColumn.GetOrderIndex() != column.OrderIndex)
                            {
                                gridColumn.SetOrderIndex(column.OrderIndex);
                                shouldUpdateState = true;
                            }

                            // Filtering
                            if( SetColumnFilterValueFromSettings(gridColumn, column, true))
                            {
                                shouldUpdateState = true;
                            }

                            if (gridColumn.GetFilterOperator() != column.FilterOperator)
                            {
                                gridColumn.SetFilterOperator(column.FilterOperator);
                                shouldUpdateState = true;
                            }

                            // 2nd filter value
                            if( SetColumnFilterValueFromSettings(gridColumn, column, false))
                            {
                                shouldUpdateState = true;
                            }

                            if (gridColumn.GetSecondFilterOperator() != column.SecondFilterOperator)
                            {
                                gridColumn.SetSecondFilterOperator(column.SecondFilterOperator);
                                shouldUpdateState = true;
                            }

                            if (gridColumn.GetLogicalFilterOperator() != column.LogicalFilterOperator)
                            {
                                gridColumn.SetLogicalFilterOperator(column.LogicalFilterOperator);
                                shouldUpdateState = true;
                            }

                            if (gridColumn.GetCollectionFilterMode() != column.CollectionFilterMode)
                            {
                                gridColumn.SetCollectionFilterMode(column.CollectionFilterMode);
                                shouldUpdateState = true;
                            }

                            if (gridColumn.GetCustomFilterExpression() != column.CustomFilterExpression &&
                                !string.IsNullOrEmpty(column.CustomFilterExpression) &&
                                gridColumn.FilterOperator == FilterOperator.Custom)
                            {
                                gridColumn.SetCustomFilterExpression(column.CustomFilterExpression);
                                shouldUpdateState = true;
                            }
                        }
                    }
                }

                var settingsGroups = settings.Groups != null ? GetGroupsWithExistingProperties(settings.Groups) : null;

                if (settingsGroups != null && !settingsGroups.SequenceEqual(Groups))
                {
                    suppressGroupsCollectionChanged = true;

                    try
                    {
                        Groups.Clear();
                        settingsGroups.ForEach(Groups.Add);
                    }
                    finally
                    {
                        suppressGroupsCollectionChanged = false;
                    }

                    shouldUpdateState = true;
                }

                ApplyGroupedColumnVisibility();

                if (settings.CurrentPage != null && settings.CurrentPage != CurrentPage)
                {
                    CurrentPage = settings.CurrentPage.Value;
                    shouldUpdateState = true;
                }

                if (settings.PageSize != null && settings.PageSize != GetPageSize())
                {
                    SetPageSize(settings.PageSize.Value);
                    shouldUpdateState = true;
                }

                if (!IsVirtualizationAllowed() && !View.Any() && Query.Top == null)
                {
                    shouldUpdateState = true;
                }

                if (shouldUpdateState)
                {
                    skip = CurrentPage * GetPageSize();

                    if (hasFilter && View.Any() ? skip <= View.Count() : true)
                    {
                        CalculatePager();
                        UpdateColumnsOrder();
                        await Reload();
                    }
                }
            }
        }

        /// <summary>
        /// Compares two objects for equality.
        /// </summary>
        /// <param name="object1">The first object to compare.</param>
        /// <param name="object2">The second object to compare.</param>
        /// <returns>True if the objects are equal, false otherwise.</returns>
        private static bool AreObjectsEqual(object? object1, object? object2)
        {
            // If both objects are null, they are considered equal
            if (object1 == null && object2 == null)
            {
                return true;
            }

            // If only one of the objects is null, they are considered not equal
            if (object1 == null || object2 == null)
            {
                return false;
            }

            // If both objects are enumerable, compare their elements
            if (object1 is IEnumerable list1 && object2 is IEnumerable list2)
            {
                // Create hash sets from the enumerable objects
                var set1 = new HashSet<object>(list1.Cast<object>());
                var set2 = new HashSet<object>(list2.Cast<object>());

                // Check if the hash sets are equal
                return set1.SetEquals(set2);
            }

            // If the objects are not enumerable, compare them using the Equals method
            return object1.Equals(object2);
        }

        private static object? GetFilterValue(object? value, Type? type)
        {
            if (value != null && value is JsonElement)
            {
                var element = (JsonElement)value;
                if (type == typeof(Int16) || type == typeof(Int16?))
                {
                    return element.GetInt16();
                }
                else if (type == typeof(Int32) || type == typeof(Int32?))
                {
                    return element.GetInt32();
                }
                else if (type == typeof(Int64) || type == typeof(Int64?))
                {
                    return element.GetInt64();
                }
                else if (type == typeof(UInt16) || type == typeof(UInt16?))
                {
                    return element.GetUInt16();
                }
                else if (type == typeof(UInt32) || type == typeof(UInt32?))
                {
                    return element.GetUInt32();
                }
                else if (type == typeof(UInt64) || type == typeof(UInt64?))
                {
                    return element.GetUInt64();
                }
                else if (type == typeof(double) || type == typeof(double?))
                {
                    return element.GetDouble();
                }
                else if (type == typeof(float) || type == typeof(float?))
                {
                    return element.GetSingle();
                }
                else if (type == typeof(decimal) || type == typeof(decimal?))
                {
                    return element.GetDecimal();
                }
                else if (type == typeof(bool) || type == typeof(bool?))
                {
                    return element.GetBoolean();
                }
                else if (type == typeof(DateTime) || type == typeof(DateTime?))
                {
                    return element.GetDateTime();
                }
                else if (type == typeof(DateOnly) || type == typeof(DateOnly?))
                {
                    return DateOnly.FromDateTime(element.GetDateTime());
                }
                else if (type == typeof(TimeOnly) || type == typeof(TimeOnly?))
                {
                    return TimeOnly.FromDateTime(element.GetDateTime());
                }
                else if (type == typeof(DateTimeOffset) || type == typeof(DateTimeOffset?))
                {
                    return element.GetDateTimeOffset();
                }
                else if (type?.IsEnum == true || type != null && Nullable.GetUnderlyingType(type)?.IsEnum == true)
                {
                    return element.GetInt32();
                }
                else if (!typeof(string).IsAssignableFrom(type) && (typeof(IEnumerable<>).IsAssignableFrom(type) || typeof(IEnumerable).IsAssignableFrom(type)))
                {
                    var genericArgs = type.GetGenericArguments();
                    var valueType = genericArgs.Length > 0 ? genericArgs[0] : typeof(object);
                    var list = (IList?)Activator.CreateInstance(typeof(List<>).MakeGenericType(valueType));

                    if (element.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var v in element.EnumerateArray())
                        {
                            list?.Add(GetFilterValue(v, valueType));
                        }
                    }

                    return list;
                }
                else
                {
                    if (element.ValueKind == JsonValueKind.Number)
                    {
                        return element.GetDouble();
                    }
                    else if (element.ValueKind == JsonValueKind.True || element.ValueKind == JsonValueKind.False)
                    {
                        return element.GetBoolean();
                    }
                    else
                    {
                        return element.GetString();
                    }
                }
            }
            else
            {
                return value;
            }
        }

        bool canSaveSettings = true;

        DataGridSettings? settings;

        /// <summary>
        /// Gets or sets DataGrid settings.
        /// </summary>
        [Parameter]
        public DataGridSettings? Settings
        {
            get
            {
                return settings;
            }
            set
            {
                if (settings != value)
                {
                    settings = value;

                    if (settings == null)
                    {
                        canSaveSettings = false;

                        Groups.Clear();
                        CurrentPage = 0;
                        skip = 0;
                        Reset(true);
                        UpdateColumnsOrder();
                        InvokeAsync(Reload);

                        canSaveSettings = true;
                    }
                }
            }
        }

        /// <summary>
        /// Gets or sets the settings changed callback.
        /// </summary>
        /// <value>The settings callback.</value>
        [Parameter]
        public EventCallback<DataGridSettings> SettingsChanged { get; set; }

        async Task ChangePage(PagerEventArgs args)
        {
            CurrentPage = args.PageIndex;
            SaveSettings();

            await OnPageChanged(args);
        }

        /// <inheritdoc />
        protected override void OnInitialized()
        {
            focusedIndex = focusedIndex == -1 ? 0 : focusedIndex;

            base.OnInitialized();
        }
    }
}
