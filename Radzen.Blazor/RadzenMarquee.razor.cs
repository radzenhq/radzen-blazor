using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

/// <summary>
/// Text or custom content that scrolls horizontally across its container, for example a news ticker or an announcement bar.
/// Set <see cref="Text" /> or the child content to specify what scrolls, <see cref="Direction" /> to choose where it moves and <see cref="Duration" /> to change how long one cycle takes.
/// The marquee renders <c>role="marquee"</c>, is focusable and pauses while it is hovered or focused. When the user prefers reduced motion the content is displayed without animation.
/// </summary>
/// <example>
/// A marquee with text:
/// <code>
/// &lt;RadzenMarquee Text="Welcome" /&gt;
/// </code>
/// A marquee that scrolls to the right in 10 seconds:
/// <code>
/// &lt;RadzenMarquee Text="Welcome" Direction="MarqueeDirection.Right" Duration="10000" /&gt;
/// </code>
/// A marquee with custom content:
/// <code>
/// &lt;RadzenMarquee&gt;
///     &lt;RadzenBadge Text="New" /&gt; RadzenMarquee is now available.
/// &lt;/RadzenMarquee&gt;
/// </code>
/// </example>
public partial class RadzenMarquee : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets the text that scrolls. Ignored when child content is set.
    /// </summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the direction in which the content scrolls.
    /// </summary>
    /// <value>The direction. Default is <see cref="MarqueeDirection.Left"/>.</value>
    [Parameter]
    public MarqueeDirection Direction { get; set; } = MarqueeDirection.Left;

    /// <summary>
    /// Gets or sets the duration of one scrolling cycle in milliseconds. When not set, or when the value is not a finite number greater than zero, the theme value is used (15 seconds in the built-in themes).
    /// </summary>
    [Parameter]
    public double? Duration { get; set; }

    string? GetStyle()
    {
        if (Duration is not double duration || !double.IsFinite(duration) || duration <= 0)
        {
            return Style;
        }

        return $"--rz-marquee-duration:{duration.ToInvariantString()}ms;{Style}";
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => ClassList.Create("rz-marquee")
                                                                 .Add("rz-marquee-left", Direction == MarqueeDirection.Left)
                                                                 .Add("rz-marquee-right", Direction == MarqueeDirection.Right)
                                                                 .ToString();
}
