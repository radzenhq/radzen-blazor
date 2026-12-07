using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Radzen.Blazor.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// A container that stacks <see cref="RadzenAvatar"/> components so that they overlap.
    /// Set <see cref="Max"/> to limit the number of displayed avatars; the rest are replaced by a surplus avatar that shows their count
    /// and opens a list of the hidden avatars when clicked.
    /// </summary>
    /// <example>
    /// <code>
    /// &lt;RadzenAvatarGroup Max="3"&gt;
    ///     &lt;RadzenAvatar Name="Jane Doe" /&gt;
    ///     &lt;RadzenAvatar Name="John Smith" /&gt;
    ///     &lt;RadzenAvatar Name="Maria Anders" /&gt;
    ///     &lt;RadzenAvatar Name="Thomas Hardy" /&gt;
    /// &lt;/RadzenAvatarGroup&gt;
    /// </code>
    /// </example>
    public partial class RadzenAvatarGroup : RadzenComponent
    {
        private readonly List<RadzenAvatar> avatars = new();
        private RadzenAvatar? surplus;
        private RadzenPopup? popup;

        private string PopupId => $"{GetId()}-popup";

        private async Task ToggleHidden()
        {
            if (popup != null && surplus != null)
            {
                await popup.ToggleAsync(surplus.Element);
            }
        }

        /// <inheritdoc />
        protected override string GetComponentCssClass() => "rz-avatar-group";

        /// <summary>
        /// Gets or sets the avatars of the group.
        /// </summary>
        /// <value>The child content render fragment.</value>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of displayed avatars. The remaining avatars are replaced by a surplus avatar that shows their count.
        /// </summary>
        /// <value>The maximum number of displayed avatars. All avatars are displayed when not set.</value>
        [Parameter]
        public int? Max { get; set; }

        /// <summary>
        /// Gets or sets the size of all avatars in the group. Takes precedence over the size of the individual avatars.
        /// </summary>
        /// <value>The avatar size. The avatars use their own size when not set.</value>
        [Parameter]
        public AvatarSize? Size { get; set; }

        /// <summary>
        /// Gets or sets the shape of all avatars in the group. Takes precedence over the shape of the individual avatars.
        /// </summary>
        /// <value>The avatar shape. The avatars use their own shape when not set.</value>
        [Parameter]
        public AvatarShape? Shape { get; set; }

        /// <summary>
        /// Gets or sets the template of the surplus displayed when the group has more avatars than <see cref="Max"/>.
        /// The context is the number of avatars that are not displayed.
        /// </summary>
        /// <value>The surplus template.</value>
        [Parameter]
        public RenderFragment<int>? SurplusTemplate { get; set; }

        private IEnumerable<RadzenAvatar> Hidden => Max is int max ? avatars.Where(a => a.Visible).Skip(Math.Max(max, 0)) : Enumerable.Empty<RadzenAvatar>();

        private int HiddenCount => Hidden.Count();

        private string? HiddenNames
        {
            get
            {
                var names = string.Join(", ", Hidden.Select(a => a.Name).Where(name => !string.IsNullOrWhiteSpace(name)));

                return names.Length > 0 ? names : null;
            }
        }

        private async Task OnKeyDown(KeyboardEventArgs args)
        {
            if (popup != null && (args.Code ?? args.Key) == "Escape")
            {
                await popup.CloseAsync();
            }
        }

        internal void AddAvatar(RadzenAvatar avatar)
        {
            if (!avatars.Contains(avatar))
            {
                avatars.Add(avatar);
                StateHasChanged();
            }
        }

        internal void RemoveAvatar(RadzenAvatar avatar)
        {
            if (avatars.Remove(avatar) && !disposed)
            {
                StateHasChanged();
            }
        }

        internal bool IsHidden(RadzenAvatar avatar)
        {
            return Hidden.Contains(avatar);
        }
    }
}
