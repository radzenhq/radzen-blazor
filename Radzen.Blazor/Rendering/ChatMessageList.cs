using Microsoft.AspNetCore.Components;
using System.Threading.Tasks;

namespace Radzen.Blazor.Rendering
{
    /// <summary>
    /// Renders its content only when <see cref="Version"/> changes, so that the owner can render again without rendering the content.
    /// </summary>
    internal sealed class ChatMessageList : IComponent
    {
        private RenderHandle renderHandle;
        private int? renderedVersion;

        /// <summary>
        /// Gets or sets the version of the content. The content is rendered again when it changes.
        /// </summary>
        [Parameter]
        public int Version { get; set; }

        /// <summary>
        /// Gets or sets the content.
        /// </summary>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        /// <inheritdoc />
        public void Attach(RenderHandle renderHandle)
        {
            this.renderHandle = renderHandle;
        }

        /// <inheritdoc />
        public Task SetParametersAsync(ParameterView parameters)
        {
            parameters.SetParameterProperties(this);

            if (renderedVersion != Version)
            {
                renderedVersion = Version;
                renderHandle.Render(ChildContent ?? (static _ => { }));
            }

            return Task.CompletedTask;
        }
    }
}
