using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Radzen.Blazor.Rendering;
using System;
using System.Globalization;
using System.Threading.Tasks;

namespace Radzen.Blazor
{
    /// <summary>
    /// An avatar component that represents a person or an entity with an image, initials or an icon.
    /// RadzenAvatar displays the <see cref="Image"/> when one is set and falls back to the <see cref="Text"/>, to the initials
    /// generated from the <see cref="Name"/> and finally to the <see cref="Icon"/> when there is no image or the image fails to load.
    /// Supports semantic styles, variants and shades, five predefined sizes, circle, rounded and square shapes,
    /// a <see cref="Badge"/> slot for status indicators or counts and a <see cref="Click"/> event that makes the avatar a button.
    /// Use <see cref="RadzenAvatarGroup"/> to stack several avatars and limit how many of them are displayed.
    /// </summary>
    /// <example>
    /// Avatar with an image that falls back to initials:
    /// <code>
    /// &lt;RadzenAvatar Image="images/jane.jpg" Name="Jane Doe" /&gt;
    /// </code>
    /// Avatar with initials generated from a name:
    /// <code>
    /// &lt;RadzenAvatar Name="Jane Doe" AvatarStyle="BadgeStyle.Primary" Size="AvatarSize.Large" /&gt;
    /// </code>
    /// Avatar with an icon and a status badge:
    /// <code>
    /// &lt;RadzenAvatar Icon="support_agent" Shape="AvatarShape.Rounded"&gt;
    ///     &lt;Badge&gt;
    ///         &lt;RadzenBadge BadgeStyle="BadgeStyle.Danger" IsPill="true" Text="3" /&gt;
    ///     &lt;/Badge&gt;
    /// &lt;/RadzenAvatar&gt;
    /// </code>
    /// </example>
    public partial class RadzenAvatar : RadzenComponent
    {
        private string? failedImage;

        /// <inheritdoc />
        protected override string GetComponentCssClass()
        {
            var size = Group?.Size ?? Size;
            var shape = Group?.Shape ?? Shape;

            return ClassList.Create("rz-avatar")
                            .Add($"rz-avatar-{EffectiveStyle.ToString().ToLowerInvariant()}")
                            .AddVariant(Variant)
                            .AddShade(EffectiveShade)
                            .Add("rz-avatar-xs", size == AvatarSize.ExtraSmall)
                            .Add("rz-avatar-sm", size == AvatarSize.Small)
                            .Add("rz-avatar-lg", size == AvatarSize.Large)
                            .Add("rz-avatar-xl", size == AvatarSize.ExtraLarge)
                            .Add("rz-avatar-rounded", shape == AvatarShape.Rounded)
                            .Add("rz-avatar-square", shape == AvatarShape.Square)
                            .Add("rz-avatar-clickable", Click.HasDelegate)
                            .ToString();
        }

        /// <summary>
        /// Gets or sets the custom content of the avatar. When set it is displayed instead of the image, the text and the icon.
        /// </summary>
        /// <value>The child content render fragment.</value>
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        /// <summary>
        /// Gets or sets the URL of the avatar image.
        /// If the image fails to load the avatar displays the <see cref="Text"/>, the initials generated from the <see cref="Name"/> or the <see cref="Icon"/>.
        /// </summary>
        /// <value>The image URL.</value>
        [Parameter]
        public string? Image { get; set; }

        /// <summary>
        /// Gets or sets the name of the person or the entity the avatar represents.
        /// The name is the accessible name of the avatar and the source of the initials displayed when there is no image and no <see cref="Text"/>.
        /// </summary>
        /// <value>The name.</value>
        [Parameter]
        public string? Name { get; set; }

        /// <summary>
        /// Gets or sets the text displayed when there is no image, for example initials. Overrides the initials generated from the <see cref="Name"/>.
        /// </summary>
        /// <value>The text.</value>
        [Parameter]
        public string? Text { get; set; }

        /// <summary>
        /// Gets or sets the material icon displayed when there is no image, no <see cref="Text"/> and no <see cref="Name"/>.
        /// </summary>
        /// <value>The icon name. A person icon is displayed when not set.</value>
        [Parameter]
        public string? Icon { get; set; }

        /// <summary>
        /// Gets or sets the semantic color style of the avatar.
        /// </summary>
        /// <value>The avatar style. Default is <see cref="BadgeStyle.Base"/>.</value>
        [Parameter]
        public BadgeStyle AvatarStyle { get; set; } = BadgeStyle.Base;

        /// <summary>
        /// Gets or sets the design variant of the avatar.
        /// </summary>
        /// <value>The avatar variant. Default is <see cref="Variant.Filled"/>.</value>
        [Parameter]
        public Variant Variant { get; set; } = Variant.Filled;

        /// <summary>
        /// Gets or sets the color shade of the avatar.
        /// </summary>
        /// <value>The color shade. Default is <see cref="Shade.Default"/>.</value>
        [Parameter]
        public Shade Shade { get; set; } = Shade.Default;

        /// <summary>
        /// Gets or sets a value indicating whether the color of the avatar is derived from the <see cref="Name"/>.
        /// The same name always gets the same combination of style and shade, which then replaces <see cref="AvatarStyle"/> and <see cref="Shade"/>.
        /// </summary>
        /// <value><c>true</c> to derive the color from the name; otherwise, <c>false</c>. Default is <c>false</c>.</value>
        [Parameter]
        public bool ColorFromName { get; set; }

        /// <summary>
        /// Gets or sets the presence status displayed over the bottom end corner of the avatar. The <see cref="Badge"/> takes precedence when it is set.
        /// </summary>
        /// <value>The status. Default is <see cref="AvatarStatus.None"/>.</value>
        [Parameter]
        public AvatarStatus Status { get; set; } = AvatarStatus.None;

        private string? onlineText;

        /// <summary>
        /// Gets or sets the text that describes the <see cref="AvatarStatus.Online"/> status to assistive technologies.
        /// </summary>
        /// <value>The text. Default is "Online".</value>
        [Parameter]
        public string OnlineText { get => onlineText ?? Localize(nameof(RadzenStrings.Avatar_OnlineText)); set => onlineText = value; }

        private string? awayText;

        /// <summary>
        /// Gets or sets the text that describes the <see cref="AvatarStatus.Away"/> status to assistive technologies.
        /// </summary>
        /// <value>The text. Default is "Away".</value>
        [Parameter]
        public string AwayText { get => awayText ?? Localize(nameof(RadzenStrings.Avatar_AwayText)); set => awayText = value; }

        private string? busyText;

        /// <summary>
        /// Gets or sets the text that describes the <see cref="AvatarStatus.Busy"/> status to assistive technologies.
        /// </summary>
        /// <value>The text. Default is "Busy".</value>
        [Parameter]
        public string BusyText { get => busyText ?? Localize(nameof(RadzenStrings.Avatar_BusyText)); set => busyText = value; }

        private string? offlineText;

        /// <summary>
        /// Gets or sets the text that describes the <see cref="AvatarStatus.Offline"/> status to assistive technologies.
        /// </summary>
        /// <value>The text. Default is "Offline".</value>
        [Parameter]
        public string OfflineText { get => offlineText ?? Localize(nameof(RadzenStrings.Avatar_OfflineText)); set => offlineText = value; }

        /// <summary>
        /// Gets or sets the size of the avatar. Set the <c>--rz-avatar-size</c> CSS variable via <see cref="RadzenComponent.Style"/> for a custom size.
        /// The size of the parent <see cref="RadzenAvatarGroup"/> takes precedence when it is set.
        /// </summary>
        /// <value>The avatar size. Default is <see cref="AvatarSize.Medium"/>.</value>
        [Parameter]
        public AvatarSize Size { get; set; } = AvatarSize.Medium;

        /// <summary>
        /// Gets or sets the shape of the avatar.
        /// The shape of the parent <see cref="RadzenAvatarGroup"/> takes precedence when it is set.
        /// </summary>
        /// <value>The avatar shape. Default is <see cref="AvatarShape.Circle"/>.</value>
        [Parameter]
        public AvatarShape Shape { get; set; } = AvatarShape.Circle;

        /// <summary>
        /// Gets or sets the content displayed over the bottom end corner of the avatar, for example a <see cref="RadzenBadge"/> with a status or a count.
        /// </summary>
        /// <value>The badge render fragment.</value>
        [Parameter]
        public RenderFragment? Badge { get; set; }

        /// <summary>
        /// Gets or sets the tab index of the avatar. Applies only when <see cref="Click"/> is handled.
        /// </summary>
        /// <value>The tab index. Default is <c>0</c>.</value>
        [Parameter]
        public int TabIndex { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked when the avatar is clicked or activated with Enter or Space.
        /// Setting it renders the avatar as a focusable button.
        /// </summary>
        [Parameter]
        public EventCallback<MouseEventArgs> Click { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked when the image fails to load. The argument is the URL of the image.
        /// </summary>
        [Parameter]
        public EventCallback<string> ImageError { get; set; }

        /// <summary>
        /// Gets or sets the avatar group that contains the avatar. <see cref="RadzenAvatarGroup"/> supplies it as a cascading value.
        /// </summary>
        [CascadingParameter]
        public RadzenAvatarGroup? Group { get; set; }

        private bool HasImage => !string.IsNullOrEmpty(Image) && !string.Equals(Image, failedImage, StringComparison.Ordinal);

        private string? DisplayText => !string.IsNullOrEmpty(Text) ? Text : GetInitials(Name);

        private bool HasRootLabel => Attributes != null && (HasAttribute("aria-label") || HasAttribute("aria-labelledby"));

        private string? RootRole => Click.HasDelegate ? "button" : HasRootLabel ? "img" : null;

        private bool HasFaceLabel => !HasRootLabel && ChildContent == null && !string.IsNullOrWhiteSpace(Name);

        private string? FaceRole => HasFaceLabel ? "img" : null;

        private string? FaceLabel => !HasFaceLabel ? null : StatusText != null ? $"{Name}, {StatusText}" : Name;

        private bool ShowStatus => Status != AvatarStatus.None && Badge == null;

        private string? StatusText => !ShowStatus ? null : Status switch
        {
            AvatarStatus.Online => OnlineText,
            AvatarStatus.Away => AwayText,
            AvatarStatus.Busy => BusyText,
            _ => OfflineText
        };

        private static readonly BadgeStyle[] nameStyles = { BadgeStyle.Primary, BadgeStyle.Secondary, BadgeStyle.Success, BadgeStyle.Info, BadgeStyle.Warning, BadgeStyle.Danger };

        private static readonly Shade[] nameShades = { Shade.Default, Shade.Dark, Shade.Darker, Shade.Light };

        private bool UseNameColor => ColorFromName && !string.IsNullOrWhiteSpace(Name);

        private BadgeStyle EffectiveStyle => UseNameColor ? nameStyles[GetNameHash(Name!) % (uint)nameStyles.Length] : AvatarStyle;

        private Shade EffectiveShade => UseNameColor ? nameShades[GetNameHash(Name!) / (uint)nameStyles.Length % (uint)nameShades.Length] : Shade;

        private static uint GetNameHash(string name)
        {
            var hash = 2166136261;

            foreach (var character in name.Trim())
            {
                hash = (hash ^ char.ToUpperInvariant(character)) * 16777619;
            }

            return hash;
        }

        private bool HasAttribute(string name)
        {
            return Attributes!.TryGetValue(name, out var value) && !string.IsNullOrEmpty(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Gets the initials of the specified name: the first letter of the first word and the first letter of the last word.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The initials in upper case or <c>null</c> if the name is empty.</returns>
        public static string? GetInitials(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var initials = StringInfo.GetNextTextElement(words[0]);

            if (words.Length > 1)
            {
                initials += StringInfo.GetNextTextElement(words[^1]);
            }

            return initials.ToUpper(CultureInfo.CurrentCulture);
        }

        /// <inheritdoc />
        protected override void OnInitialized()
        {
            base.OnInitialized();

            Group?.AddAvatar(this);
        }

        /// <inheritdoc />
        public override void Dispose()
        {
            Group?.RemoveAvatar(this);

            base.Dispose();

            GC.SuppressFinalize(this);
        }

        private async Task OnImageError()
        {
            var image = Image;

            if (string.IsNullOrEmpty(image) || string.Equals(image, failedImage, StringComparison.Ordinal))
            {
                return;
            }

            failedImage = image;

            await ImageError.InvokeAsync(image);
        }

        private async Task OnClick(MouseEventArgs args)
        {
            await Click.InvokeAsync(args);
        }

        private async Task OnKeyDown(KeyboardEventArgs args)
        {
            if (!Click.HasDelegate)
            {
                return;
            }

            var key = args.Code ?? args.Key;

            if (key == "Enter" || key == "NumpadEnter" || key == "Space")
            {
                await Click.InvokeAsync(new MouseEventArgs());
            }
        }
    }
}
