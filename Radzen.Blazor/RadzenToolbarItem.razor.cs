using Microsoft.AspNetCore.Components;

namespace Radzen.Blazor;

/// <summary>
/// Wraps one or more controls in a <see cref="RadzenToolbar" /> and sets how they behave when the toolbar uses <see cref="ToolbarOverflowMode.Menu" />.
/// The wrapped controls move to the overflow menu together. Controls placed directly in the toolbar do not need the wrapper.
/// </summary>
/// <example>
/// <code>
/// &lt;RadzenToolbar OverflowMode="ToolbarOverflowMode.Menu"&gt;
///     &lt;RadzenToolbarItem Overflow="ToolbarItemOverflow.Never"&gt;
///         &lt;RadzenButton Text="Save" Icon="save" /&gt;
///     &lt;/RadzenToolbarItem&gt;
///     &lt;RadzenToolbarItem OverflowOrder="-1"&gt;
///         &lt;RadzenButton Text="Print" Icon="print" /&gt;
///     &lt;/RadzenToolbarItem&gt;
///     &lt;RadzenToolbarItem Overflow="ToolbarItemOverflow.Always"&gt;
///         &lt;RadzenButton Text="Settings" Icon="settings" /&gt;
///     &lt;/RadzenToolbarItem&gt;
/// &lt;/RadzenToolbar&gt;
/// </code>
/// </example>
public partial class RadzenToolbarItem : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets whether the item moves to the overflow menu when it does not fit, is always there or never moves.
    /// </summary>
    /// <value>The overflow behavior. Default is <see cref="ToolbarItemOverflow.Auto"/>.</value>
    [Parameter]
    public ToolbarItemOverflow Overflow { get; set; } = ToolbarItemOverflow.Auto;

    /// <summary>
    /// Gets or sets the order in which items move to the overflow menu. Items with a lower value move first.
    /// Items with the same value move starting from the end of the toolbar.
    /// </summary>
    /// <value>The overflow order. Default is <c>0</c>.</value>
    [Parameter]
    public int OverflowOrder { get; set; }

    /// <inheritdoc />
    protected override string GetComponentCssClass()
    {
        return "rz-toolbar-item";
    }
}
