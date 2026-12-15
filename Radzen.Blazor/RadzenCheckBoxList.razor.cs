using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Radzen.Blazor.Rendering;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// A checkbox group component that allows users to select multiple options from a list of choices.
    /// RadzenCheckBoxList displays multiple checkboxes with configurable layout, orientation, and data binding, binding to a collection of selected values.
    /// Allows multiple selections, unlike radio button lists. The bound value is a collection of all checked items.
    /// Supports multiple selection where users can check/uncheck any number of items, data binding via Data property or static item declaration,
    /// configurable layout including orientation (Horizontal/Vertical), gap spacing, wrapping, alignment, and justification,
    /// custom item templates for complex checkbox content, disabled/read-only items individually or for the entire list, and keyboard navigation (Arrow keys, Space, Enter) for accessibility.
    /// The Value property is IEnumerable&lt;TValue&gt; containing all selected item values. Common uses include multi-select filters, preference selections, or feature toggles.
    /// </summary>
    /// <typeparam name="TValue">The type of individual item values. The bound Value is IEnumerable&lt;TValue&gt; containing all selected items.</typeparam>
    /// <example>
    /// Static checkbox list:
    /// <code>
    /// &lt;RadzenCheckBoxList @bind-Value=@selectedOptions TValue="string"&gt;
    ///     &lt;Items&gt;
    ///         &lt;RadzenCheckBoxListItem Text="Email notifications" Value="email" /&gt;
    ///         &lt;RadzenCheckBoxListItem Text="SMS notifications" Value="sms" /&gt;
    ///         &lt;RadzenCheckBoxListItem Text="Push notifications" Value="push" /&gt;
    ///     &lt;/Items&gt;
    /// &lt;/RadzenCheckBoxList&gt;
    /// @code {
    ///     IEnumerable&lt;string&gt; selectedOptions = new[] { "email" };
    /// }
    /// </code>
    /// Data-bound checkbox list:
    /// <code>
    /// &lt;RadzenCheckBoxList @bind-Value=@selectedIds TValue="int" Data=@categories 
    ///                      TextProperty="Name" ValueProperty="Id" Orientation="Orientation.Horizontal" /&gt;
    /// </code>
    /// </example>
    [UnconditionalSuppressMessage(TrimMessages.Trimming, TrimMessages.IL2026, Justification = TrimMessages.DataTypePreserved)]
    public partial class RadzenCheckBoxList<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] TValue> : FormComponent<IEnumerable<TValue>>, IRadzenCheckBoxList
    {
        string ItemClass(IRadzenCheckBoxListItem item) => ClassList.Create("rz-chkbox-box")
                                                                          .Add("rz-state-active", IsSelected(item))
                                                                          .Add("rz-state-focused", IsFocused(item) && focused)
                                                                          .AddDisabled(Disabled || item.Disabled)
                                                                          .ToString();

        string IconClass(IRadzenCheckBoxListItem item) => ClassList.Create("rz-chkbox-icon")
                                                                          .Add("notranslate rzi rzi-check", IsSelected(item))
                                                                          .ToString();

        /// <summary>
        /// Gets or sets the value property.
        /// </summary>
        /// <value>The value property.</value>
        [Parameter]
        public string? ValueProperty { get; set; }

        /// <summary>
        /// Gets or sets the text property.
        /// </summary>
        /// <value>The text property.</value>
        [Parameter]
        public string? TextProperty { get; set; }

        /// <summary>
        /// Gets or sets the content justify.
        /// </summary>
        /// <value>The content justify.</value>
        [Parameter]
        public JustifyContent JustifyContent { get; set; } = JustifyContent.Start;

        /// <summary>
        /// Gets or sets the items alignment.
        /// </summary>
        /// <value>The items alignment.</value>
        [Parameter]
        public AlignItems AlignItems { get; set; } = AlignItems.Start;

        /// <summary>
        /// Gets or sets the spacing between items
        /// </summary>
        /// <value>The spacing between items.</value>
        [Parameter]
        public string? Gap { get; set; }

        /// <summary>
        /// Gets or sets the wrap.
        /// </summary>
        /// <value>The wrap.</value>
        [Parameter]
        public FlexWrap Wrap { get; set; } = FlexWrap.Wrap;

        /// <summary>
        /// Gets or sets the disabled property.
        /// </summary>
        /// <value>The disabled property.</value>
        [Parameter]
        public string? DisabledProperty { get; set; }

        /// <summary>
        /// Gets or sets the read-only property.
        /// </summary>
        /// <value>The read-only property.</value>
        [Parameter]
        public string? ReadOnlyProperty { get; set; }

        void UpdateAllItems()
        {
            allItems = items.Concat((Data != null ? Data.Cast<object>() : Enumerable.Empty<object>()).Select((i, index) =>
            {
                // Items created from Data are not rendered as components, so they need an id for aria-activedescendant.
                var item = new RadzenCheckBoxListItem<TValue>() { UniqueID = $"{GetId()}-{index}" };
                item.SetText((string?)PropertyAccess.GetItemProperty(i, TextProperty) ?? string.Empty);
                item.SetValue((TValue)PropertyAccess.GetItemProperty(i, ValueProperty)!);

                if (DisabledProperty != null && PropertyAccess.TryGetItemOrValueFromProperty<bool>(i, DisabledProperty, out var disabledResult))
                {
                    item.SetDisabled(disabledResult);
                }

                if (ReadOnlyProperty != null && PropertyAccess.TryGetItemOrValueFromProperty<bool>(i, ReadOnlyProperty, out var readOnlyResult))
                {
                    item.SetReadOnly(readOnlyResult);
                }

                return (IRadzenCheckBoxListItem)item;
            })).ToList();
        }

        /// <inheritdoc />
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            // ShouldRender is skipped for the first render.
            selection.Invalidate();

            UpdateAllItems();
        }

        /// <inheritdoc />
        protected override bool ShouldRender()
        {
            // Bound collections may mutate in place between renders.
            selection.Invalidate();
            return base.ShouldRender();
        }

        List<IRadzenCheckBoxListItem> allItems = new();
        /// <summary>
        /// Gets or sets a value indicating whether the user can select all values. Set to <c>false</c> by default.
        /// </summary>
        /// <value><c>true</c> if select all values is allowed; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool AllowSelectAll { get; set; } = false;

        /// <summary>
        /// Gets or sets the select all text.
        /// </summary>
        /// <value>The select all text.</value>
        [Parameter]
        public string? SelectAllText { get; set; }

        async Task SelectAll(bool? value)
        {
            if (Disabled || ReadOnly)
            {
                return;
            }

            if (value == true)
            {
                Value = allItems.Where(i => !i.Disabled).Select(i => i.Value is TValue typedValue ? typedValue : default!).ToList();
            }
            else if (value == false)
            {
                Value = Enumerable.Empty<TValue>();
            }

            await ValueChanged.InvokeAsync(Value);
            if (FieldIdentifier.FieldName != null) { EditContext?.NotifyFieldChanged(FieldIdentifier); }
            await Change.InvokeAsync(Value);
        }

        bool? IsAllSelected()
        {
            // Determine both states in one pass.
            var all = true;
            var any = false;
            foreach (var item in allItems)
            {
                if (IsSelected(item))
                {
                    any = true;
                }
                else
                {
                    all = false;
                }
            }

            return all ? true : (any ? (bool?)null : false);
        }

        private IEnumerable? data;

        /// <summary>
        /// Gets or sets the data used to generate items.
        /// </summary>
        /// <value>The data.</value>
        [Parameter]
        public virtual IEnumerable? Data
        {
            get
            {
                return data;
            }
            set
            {
                if (data != value)
                {
                    data = value;
                    StateHasChanged();
                }
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether is read only.
        /// </summary>
        /// <value><c>true</c> if is read only; otherwise, <c>false</c>.</value>
        [Parameter]
        public bool ReadOnly { get; set; }

        /// <inheritdoc />
        protected override string GetComponentCssClass()
        {
            return GetClassList("rz-checkbox-list").Add(Orientation == Orientation.Horizontal ? "rz-checkbox-list-horizontal" : "rz-checkbox-list-vertical").ToString();
        }

        /// <summary>
        /// Gets a value indicating whether this instance has value.
        /// </summary>
        /// <value><c>true</c> if this instance has value; otherwise, <c>false</c>.</value>
        public override bool HasValue
        {
            get
            {
                return Value != null && Value.Any();
            }
        }

        /// <summary>
        /// Gets or sets the orientation.
        /// </summary>
        /// <value>The orientation.</value>
        [Parameter]
        public Orientation Orientation { get; set; } = Orientation.Horizontal;

        /// <summary>
        /// Gets or sets the items that will be concatenated with generated items from Data.
        /// </summary>
        /// <value>The items.</value>
        [Parameter]
        public RenderFragment? Items { get; set; }

        List<IRadzenCheckBoxListItem> items = new List<IRadzenCheckBoxListItem>();

        /// <summary>
        /// Adds the item.
        /// </summary>
        /// <param name="item">The item.</param>
        public void AddItem(RadzenCheckBoxListItem<TValue> item)
        {
            AddItem((IRadzenCheckBoxListItem)item);
        }

        /// <summary>
        /// Adds the item.
        /// </summary>
        /// <param name="item">The item.</param>
        public void AddItem(IRadzenCheckBoxListItem item)
        {
            if (items.IndexOf(item) == -1)
            {
                items.Add(item);
                UpdateAllItems();
                StateHasChanged();
            }
        }

        /// <summary>
        /// Removes the item.
        /// </summary>
        /// <param name="item">The item.</param>
        public void RemoveItem(RadzenCheckBoxListItem<TValue> item)
        {
            RemoveItem((IRadzenCheckBoxListItem)item);
        }

        /// <summary>
        /// Removes the item.
        /// </summary>
        /// <param name="item">The item.</param>
        public void RemoveItem(IRadzenCheckBoxListItem item)
        {
            if (items.Remove(item))
            {
                UpdateAllItems();
                if (!disposed)
                {
                    try { InvokeAsync(StateHasChanged); } catch { }
                }
            }
        }

        readonly SelectionMembership selection = new();

        /// <summary>
        /// Determines whether the specified item is selected.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns><c>true</c> if the specified item is selected; otherwise, <c>false</c>.</returns>
        protected bool IsSelected(IRadzenCheckBoxListItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            if (Value == null)
            {
                return false;
            }

            return selection.Contains(Value, item.Value);
        }

        /// <summary>
        /// Selects the item.
        /// </summary>
        /// <param name="item">The item.</param>
        protected async System.Threading.Tasks.Task SelectItem(IRadzenCheckBoxListItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (Disabled || item.Disabled || ReadOnly || item.ReadOnly)
            {
                return;
            }

            focusedIndex = allItems.IndexOf(item);

            List<TValue> selectedValues = new List<TValue>(Value != null ? Value : Enumerable.Empty<TValue>());

            if (item.Value is TValue typedValue)
            {
                if (!selectedValues.Remove(typedValue))
                {
                    selectedValues.Add(typedValue);
                }
            }

            Value = selectedValues;

            await ValueChanged.InvokeAsync(Value);
            if (FieldIdentifier.FieldName != null) { EditContext?.NotifyFieldChanged(FieldIdentifier); }
            await Change.InvokeAsync(Value);

            StateHasChanged();
        }

        async Task OnItemKeyDown(KeyboardEventArgs args, IRadzenCheckBoxListItem item)
        {
            var key = args.Code != null ? args.Code : args.Key;
            if (key == "Enter" || key == "Space")
            {
                await SelectItem(item);
            }
        }

        bool focused;
        int focusedIndex = -1;
        bool stopKeydownPropagation;

        async Task OnKeyPress(KeyboardEventArgs args)
        {
            var key = await GetLogicalArrowKeyAsync(args.Code != null ? args.Code : args.Key);

            var item = allItems.ElementAtOrDefault(focusedIndex) ?? allItems.FirstOrDefault();

            if (item == null)
            {
                return;
            }

            if ((Orientation == Orientation.Horizontal && (key == "ArrowLeft" || key == "ArrowRight")) ||
                (Orientation == Orientation.Vertical && (key == "ArrowUp" || key == "ArrowDown")))
            {
                stopKeydownPropagation = true;
                var direction = key == "ArrowLeft" || key == "ArrowUp" ? -1 : 1;

                focusedIndex = Math.Clamp(focusedIndex + direction, 0, allItems.FindLastIndex(t => t.Visible && !t.Disabled));

                while (allItems.ElementAtOrDefault(focusedIndex)?.Disabled == true)
                {
                    focusedIndex = focusedIndex + direction;
                }
            }
            else if (key == "Home" || key == "End")
            {
                stopKeydownPropagation = true;

                focusedIndex = key == "Home" ? 0 : allItems.Where(t => HasInvisibleBefore(item) ? true : t.Visible).Count() - 1;
            }
            else if (key == "Space" || key == "Enter")
            {
                stopKeydownPropagation = true;

                if (focusedIndex >= 0 && focusedIndex < allItems.Where(t => HasInvisibleBefore(item) ? true : t.Visible).Count())
                {
                    await SelectItem(allItems.Where(t => HasInvisibleBefore(item) ? true : t.Visible).ToList()[focusedIndex]);
                }
            }
            else
            {
                stopKeydownPropagation = false;
            }
        }

        bool HasInvisibleBefore(IRadzenCheckBoxListItem item)
        {
            return allItems.Take(allItems.IndexOf(item)).Any(t => !t.Visible && !t.Disabled);
        }

        bool IsFocused(IRadzenCheckBoxListItem item)
        {
            return allItems.IndexOf(item) == focusedIndex;
        }

        string? GetAriaAttribute(string name) => Attributes != null && Attributes.TryGetValue(name, out var value) ? Convert.ToString(value, Culture) : null;

        string? GroupAriaLabelledBy => GetAriaAttribute("aria-labelledby") ?? FormFieldLabelledBy;

        string? GroupAriaLabel => Attributes != null && Attributes.ContainsKey("aria-label")
            ? GetAriaAttribute("aria-label")
            : !string.IsNullOrEmpty(GroupAriaLabelledBy) ? null : Name;

        string? GetActiveDescendantId()
        {
            if (!focused)
            {
                return null;
            }

            return allItems.ElementAtOrDefault(focusedIndex)?.GetItemId();
        }
        void OnFocus()
        {
            focusedIndex = focusedIndex == -1 ? 0 : focusedIndex;
            focused = true;
        }
        void OnBlur()
        {
            focused = false;
        }
    }
}
