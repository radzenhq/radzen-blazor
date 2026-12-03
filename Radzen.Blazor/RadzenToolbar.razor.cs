using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

/// <summary>
/// A container that groups buttons, toggle buttons, dropdowns and other controls in a single toolbar.
/// RadzenToolbar renders <c>role="toolbar"</c> and is a single tab stop: Tab moves focus in and out of the toolbar,
/// the arrow keys move focus between the controls inside it, Home and End move to the first and last control.
/// Any content can be placed inside. Use <see cref="RadzenToolbarSeparator" /> to split the controls into groups and <see cref="RadzenToolbarSpacer" /> to push controls to the end.
/// Set <see cref="Variant" /> to change how the toolbar container looks.
/// Set <see cref="OverflowMode" /> to <see cref="ToolbarOverflowMode.Menu" /> to move the controls that do not fit behind a "more" button.
/// </summary>
/// <example>
/// <code>
/// &lt;RadzenToolbar aria-label="Formatting"&gt;
///     &lt;RadzenButton Icon="undo" Variant="Variant.Text" ButtonStyle="ButtonStyle.Base" aria-label="Undo" /&gt;
///     &lt;RadzenButton Icon="redo" Variant="Variant.Text" ButtonStyle="ButtonStyle.Base" aria-label="Redo" /&gt;
///     &lt;RadzenToolbarSeparator /&gt;
///     &lt;RadzenToggleButton Icon="format_bold" Variant="Variant.Text" ButtonStyle="ButtonStyle.Base" aria-label="Bold" /&gt;
/// &lt;/RadzenToolbar&gt;
/// </code>
/// </example>
public partial class RadzenToolbar : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets the toolbar direction. Horizontal toolbars are navigated with the Left and Right arrow keys, vertical ones with Up and Down.
    /// </summary>
    /// <value>The orientation. Default is <see cref="Orientation.Horizontal"/>.</value>
    [Parameter]
    public Orientation Orientation { get; set; } = Orientation.Horizontal;

    /// <summary>
    /// Gets or sets the visual design variant of the toolbar.
    /// Controls the appearance of the toolbar container: Filled (solid background with elevation), Flat (subtle background),
    /// Outlined (border only), or Text (no visible container).
    /// </summary>
    /// <value>The toolbar variant. Default is <see cref="Variant.Filled"/>.</value>
    [Parameter]
    public Variant Variant { get; set; } = Variant.Filled;

    /// <summary>
    /// Gets or sets what happens with the controls that do not fit in a single row of a horizontal toolbar.
    /// </summary>
    /// <value>The overflow mode. Default is <see cref="ToolbarOverflowMode.Wrap"/>.</value>
    [Parameter]
    public ToolbarOverflowMode OverflowMode { get; set; } = ToolbarOverflowMode.Wrap;

    /// <summary>
    /// Gets or sets the accessible name of the button that shows the controls which do not fit. When not set, the localized "More" text is used.
    /// </summary>
    [Parameter]
    public string? OverflowButtonAriaLabel { get; set; }

    bool HasOverflowMenu => OverflowMode == ToolbarOverflowMode.Menu && Orientation == Orientation.Horizontal;

    bool visibleChanged;
    bool overflowChanged;

    /// <inheritdoc />
    public override async Task SetParametersAsync(ParameterView parameters)
    {
        if (parameters.DidParameterChange(nameof(Visible), Visible))
        {
            visibleChanged = true;
        }

        var hadOverflowMenu = HasOverflowMenu;

        await base.SetParametersAsync(parameters);

        if (hadOverflowMenu != HasOverflowMenu)
        {
            overflowChanged = true;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        var create = firstRender || visibleChanged;
        var createOverflow = (create || overflowChanged) && HasOverflowMenu;

        visibleChanged = false;
        overflowChanged = false;

        if (Visible && JSRuntime != null)
        {
            if (create)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.createToolbar", Element);
            }

            if (createOverflow)
            {
                await JSRuntime.InvokeVoidAsync("Radzen.createToolbarOverflow", Element);
            }
        }
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => ClassList.Create("rz-toolbar")
                                                                 .Add("rz-toolbar-root")
                                                                 .AddVariant(Variant)
                                                                 .Add("rz-toolbar-vertical", Orientation == Orientation.Vertical)
                                                                 .Add("rz-toolbar-overflow-menu", HasOverflowMenu)
                                                                 .ToString();
}
