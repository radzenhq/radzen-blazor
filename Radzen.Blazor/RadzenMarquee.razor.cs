using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor
{
    /// <summary>
    /// Displays text scrolling horizontally across its container. The animation pauses on hover or focus,
    /// and text is displayed without motion when reduced motion is preferred.
    /// </summary>
    /// <example>
    /// <code>
    /// &lt;RadzenMarquee Text="Welcome" Direction="MarqueeDirection.Left" Style="width: 20rem" /&gt;
    /// </code>
    /// </example>
    public partial class RadzenMarquee : RadzenComponent
    {
        /// <summary>
        /// Gets or sets the plain text to display.
        /// </summary>
        [Parameter]
        public string? Text { get; set; }

        /// <summary>
        /// Gets or sets the direction in which the text scrolls. Defaults to left.
        /// </summary>
        [Parameter]
        public MarqueeDirection Direction { get; set; } = MarqueeDirection.Left;

        /// <summary>
        /// Gets or sets the duration of one scrolling cycle in milliseconds. Values that are not finite or greater than zero use the default.
        /// The default is 15000 milliseconds. A --rz-marquee-duration declaration in Style takes precedence.
        /// </summary>
        [Parameter]
        public double Duration { get; set; } = 15000;

        private string GetStyle() => $"--rz-marquee-duration: {(double.IsFinite(Duration) && Duration > 0 ? Duration : 15000).ToInvariantString()}ms;{Style}";

        /// <inheritdoc />
        protected override string GetComponentCssClass() => $"rz-marquee rz-marquee-{Direction.ToString().ToLowerInvariant()}";
    }
}
