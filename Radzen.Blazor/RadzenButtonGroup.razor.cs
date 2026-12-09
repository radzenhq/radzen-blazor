using System;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

[Flags]
enum ButtonGroupParameters
{
    None = 0,
    ButtonStyle = 1,
    Variant = 2,
    Shade = 4,
    Size = 8
}

/// <summary>
/// Joins related buttons into a single group with shared corners and no gaps between them.
/// RadzenButtonGroup works with <see cref="RadzenButton" />, <see cref="RadzenToggleButton" /> and <see cref="RadzenSplitButton" />.
/// Set <see cref="ButtonStyle" />, <see cref="Variant" />, <see cref="Shade" /> and <see cref="Size" /> on the group to apply them to all buttons in it. A button that sets one of these itself keeps its own value.
/// Set <see cref="Disabled" /> to disable all buttons at once, <see cref="Orientation" /> to stack them and <see cref="Stretch" /> to make the group fill the available width.
/// The group renders <c>role="group"</c>. Set <c>aria-label</c> to name it for assistive technologies.
/// </summary>
/// <example>
/// <code>
/// &lt;RadzenButtonGroup Variant="Variant.Outlined" ButtonStyle="ButtonStyle.Base" aria-label="Clipboard"&gt;
///     &lt;RadzenButton Icon="content_cut" Text="Cut" /&gt;
///     &lt;RadzenButton Icon="content_copy" Text="Copy" /&gt;
///     &lt;RadzenButton Icon="content_paste" Text="Paste" /&gt;
/// &lt;/RadzenButtonGroup&gt;
/// </code>
/// </example>
public partial class RadzenButtonGroup : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets the direction in which the buttons are laid out.
    /// </summary>
    /// <value>The orientation. Default is <see cref="Orientation.Horizontal"/>.</value>
    [Parameter]
    public Orientation Orientation { get; set; } = Orientation.Horizontal;

    /// <summary>
    /// Gets or sets the color style applied to the buttons in the group which do not set <c>ButtonStyle</c> themselves.
    /// </summary>
    /// <value>The button style. Default is <c>null</c> - every button uses its own value.</value>
    [Parameter]
    public ButtonStyle? ButtonStyle { get; set; }

    /// <summary>
    /// Gets or sets the design variant applied to the buttons in the group which do not set <c>Variant</c> themselves.
    /// </summary>
    /// <value>The variant. Default is <c>null</c> - every button uses its own value.</value>
    [Parameter]
    public Variant? Variant { get; set; }

    /// <summary>
    /// Gets or sets the color shade applied to the buttons in the group which do not set <c>Shade</c> themselves.
    /// </summary>
    /// <value>The shade. Default is <c>null</c> - every button uses its own value.</value>
    [Parameter]
    public Shade? Shade { get; set; }

    /// <summary>
    /// Gets or sets the size applied to the buttons in the group which do not set <c>Size</c> themselves.
    /// </summary>
    /// <value>The size. Default is <c>null</c> - every button uses its own value.</value>
    [Parameter]
    public ButtonSize? Size { get; set; }

    /// <summary>
    /// Gets or sets whether all buttons in the group are disabled.
    /// </summary>
    /// <value><c>true</c> if the buttons are disabled; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Gets or sets whether the group takes the full width of its container, with the buttons sharing the space equally.
    /// </summary>
    /// <value><c>true</c> to stretch the group; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool Stretch { get; set; }

    internal static ButtonGroupParameters GetOwnParameters(ParameterView parameters)
    {
        if (!parameters.TryGetValue<RadzenButtonGroup>(nameof(RadzenButton.ButtonGroup), out var group) || group == null)
        {
            return ButtonGroupParameters.None;
        }

        var result = ButtonGroupParameters.None;

        foreach (var parameter in parameters)
        {
            if (parameter.Cascading)
            {
                continue;
            }

            switch (parameter.Name)
            {
                case nameof(ButtonStyle):
                    result |= ButtonGroupParameters.ButtonStyle;
                    break;
                case nameof(Variant):
                    result |= ButtonGroupParameters.Variant;
                    break;
                case nameof(Shade):
                    result |= ButtonGroupParameters.Shade;
                    break;
                case nameof(Size):
                    result |= ButtonGroupParameters.Size;
                    break;
            }
        }

        return result;
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => ClassList.Create("rz-button-group")
                                                                 .Add("rz-button-group-horizontal", Orientation == Orientation.Horizontal)
                                                                 .Add("rz-button-group-vertical", Orientation == Orientation.Vertical)
                                                                 .Add("rz-button-group-stretch", Stretch)
                                                                 .ToString();
}
