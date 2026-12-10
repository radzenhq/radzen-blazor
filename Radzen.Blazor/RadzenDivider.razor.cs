using System;
using System.Text;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

/// <summary>
/// A line that separates content into groups, with optional text, icon or custom content placed on the line.
/// RadzenDivider is horizontal by default and takes the full width of its container. A vertical divider stretches to the height of the flex or grid row it is in,
/// so it needs no extra settings inside <see cref="RadzenStack" />, <see cref="RadzenToolbar" /> or any other flex container.
/// Set <see cref="Text" />, <see cref="Icon" /> or the child content to label the line and <see cref="Alignment" /> to place the label at the start, center or end.
/// <see cref="LineType" />, <see cref="Thickness" /> and <see cref="Color" /> change how the line is drawn. <see cref="Inset" /> shortens it and <see cref="Gap" /> adds space around it.
/// The divider renders <c>role="separator"</c>. Set <see cref="Decorative" /> when it is only a visual decoration.
/// </summary>
/// <example>
/// A plain divider:
/// <code>
/// &lt;RadzenDivider /&gt;
/// </code>
/// A divider with text:
/// <code>
/// &lt;RadzenDivider Text="OR" /&gt;
/// </code>
/// A dashed vertical divider between buttons:
/// <code>
/// &lt;RadzenStack Orientation="Orientation.Horizontal"&gt;
///     &lt;RadzenButton Text="Save" /&gt;
///     &lt;RadzenDivider Orientation="Orientation.Vertical" LineType="LineType.Dashed" /&gt;
///     &lt;RadzenButton Text="Delete" /&gt;
/// &lt;/RadzenStack&gt;
/// </code>
/// </example>
public partial class RadzenDivider : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets the direction of the line. A vertical divider separates content placed side by side.
    /// </summary>
    /// <value>The orientation. Default is <see cref="Orientation.Horizontal"/>.</value>
    [Parameter]
    public Orientation Orientation { get; set; } = Orientation.Horizontal;

    /// <summary>
    /// Gets or sets the text displayed on the line. Ignored when child content is set.
    /// </summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the Material icon displayed on the line, before <see cref="Text" />. Ignored when child content is set.
    /// </summary>
    [Parameter]
    public string? Icon { get; set; }

    /// <summary>
    /// Gets or sets where the text, icon or child content is placed along the line.
    /// </summary>
    /// <value>The alignment. Default is <see cref="DividerAlignment.Center"/>.</value>
    [Parameter]
    public DividerAlignment Alignment { get; set; } = DividerAlignment.Center;

    /// <summary>
    /// Gets or sets how the line is drawn - solid, dashed or dotted.
    /// </summary>
    /// <value>The line type. Default is <c>null</c>, which uses the theme's line style (solid in the built-in themes).</value>
    [Parameter]
    public LineType? LineType { get; set; }

    /// <summary>
    /// Gets or sets the thickness of the line as a CSS length, for example <c>2px</c>. When not set, the theme value is used.
    /// </summary>
    [Parameter]
    public string? Thickness { get; set; }

    /// <summary>
    /// Gets or sets the color of the line as a CSS color, for example <c>var(--rz-primary)</c> or one of the <see cref="Colors" /> constants. When not set, the theme value is used.
    /// </summary>
    [Parameter]
    public string? Color { get; set; }

    /// <summary>
    /// Gets or sets the space at both ends of the line as a CSS length, for example <c>1rem</c>. Use it to make the line shorter than its container.
    /// </summary>
    [Parameter]
    public string? Inset { get; set; }

    /// <summary>
    /// Gets or sets the space before and after the divider as a CSS length, for example <c>1rem</c>. When not set, the theme value is used.
    /// </summary>
    [Parameter]
    public string? Gap { get; set; }

    /// <summary>
    /// Gets or sets whether the divider is only a visual decoration. A decorative divider renders <c>role="presentation"</c> and is not announced by assistive technologies.
    /// </summary>
    /// <value><c>true</c> for a decorative divider; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool Decorative { get; set; }

    bool HasContent => ChildContent != null || !string.IsNullOrEmpty(Text) || !string.IsNullOrEmpty(Icon);

    string? AriaOrientation => Decorative ? null : Orientation == Orientation.Vertical ? "vertical" : "horizontal";

    string? AriaLabel
    {
        get
        {
            if (Attributes != null && Attributes.ContainsKey("aria-label"))
            {
                return Convert.ToString(Attributes["aria-label"], Culture);
            }

            return !Decorative && ChildContent == null && !string.IsNullOrEmpty(Text) ? Text : null;
        }
    }

    string? GetStyle()
    {
        if (string.IsNullOrEmpty(Thickness) && string.IsNullOrEmpty(Color) && string.IsNullOrEmpty(Inset) && string.IsNullOrEmpty(Gap))
        {
            return Style;
        }

        var style = new StringBuilder();

        Append(style, "--rz-divider-thickness", Thickness);
        Append(style, "--rz-divider-color", Color);
        Append(style, "--rz-divider-inset", Inset);
        Append(style, "--rz-divider-gap", Gap);

        if (!string.IsNullOrEmpty(Style))
        {
            style.Append(Style);
        }

        return style.ToString();
    }

    static void Append(StringBuilder style, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            style.Append(name).Append(':').Append(value).Append(';');
        }
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => ClassList.Create("rz-divider")
                                                                 .Add("rz-divider-horizontal", Orientation == Orientation.Horizontal)
                                                                 .Add("rz-divider-vertical", Orientation == Orientation.Vertical)
                                                                 .Add("rz-divider-solid", LineType == Radzen.Blazor.LineType.Solid)
                                                                 .Add("rz-divider-dashed", LineType == Radzen.Blazor.LineType.Dashed)
                                                                 .Add("rz-divider-dotted", LineType == Radzen.Blazor.LineType.Dotted)
                                                                 .Add("rz-divider-with-content", HasContent)
                                                                 .Add("rz-divider-align-start", HasContent && Alignment == DividerAlignment.Start)
                                                                 .Add("rz-divider-align-end", HasContent && Alignment == DividerAlignment.End)
                                                                 .ToString();
}
