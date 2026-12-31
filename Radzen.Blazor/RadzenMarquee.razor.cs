using System;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor
{
    /// <summary>
    /// Displays text scrolling horizontally across its container.
    /// For themes that do not include marquee styles, load _content/Radzen.Blazor/css/marquee.css.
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
        /// Gets or sets the duration of one scrolling cycle in milliseconds. Must be finite and greater than zero.
        /// The default is 15000 milliseconds. A --rz-marquee-duration declaration in Style takes precedence.
        /// </summary>
        [Parameter]
        public double Duration { get; set; } = 15000;

        /// <inheritdoc />
        protected override void OnParametersSet()
        {
            if (!double.IsFinite(Duration) || Duration <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Duration), Duration, "Duration must be finite and greater than zero.");
            }

            base.OnParametersSet();
        }

        private string GetStyle() => $"--rz-marquee-duration: {Duration.ToInvariantString()}ms;{Style}";

        /// <inheritdoc />
        protected override string GetComponentCssClass() => $"rz-marquee rz-marquee-{Direction.ToString().ToLowerInvariant()}";
    }
}
