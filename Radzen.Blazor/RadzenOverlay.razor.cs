using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

/// <summary>
/// Covers content with a backdrop and a busy indicator and blocks interaction with it, for example while data is loading.
/// Wrap the content to block in RadzenOverlay and set <see cref="IsBusy" />. While the overlay is active the content is inert: it cannot be clicked, focused or reached with the Tab key,
/// and it is reported as busy to assistive technologies. Keyboard focus returns to the element that had it when the overlay is deactivated.
/// Without child content the overlay covers its closest positioned ancestor. Set <see cref="FullScreen" /> to cover the whole page.
/// <see cref="Delay" /> postpones showing the backdrop so that short operations do not flash, and <see cref="MinimumDuration" /> keeps a displayed overlay long enough to be noticed.
/// The overlay displays a circular progress bar and <see cref="Text" /> by default. Use <see cref="Template" /> for custom content.
/// </summary>
/// <example>
/// <code>
/// &lt;RadzenOverlay IsBusy="@loading" Text="Loading orders..." Delay="200"&gt;
///     &lt;RadzenDataGrid Data="@orders" TItem="Order" /&gt;
/// &lt;/RadzenOverlay&gt;
/// </code>
/// </example>
public partial class RadzenOverlay : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets whether the overlay is displayed and the content is blocked.
    /// </summary>
    /// <value><c>true</c> if the overlay is active; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool IsBusy { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the overlay deactivates itself, which happens on click when <see cref="CloseOnClick" /> is set. Enables <c>@bind-IsBusy</c>.
    /// </summary>
    [Parameter]
    public EventCallback<bool> IsBusyChanged { get; set; }

    /// <summary>
    /// Gets or sets the text displayed under the busy indicator.
    /// </summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// Gets or sets the content of the overlay. Replaces the busy indicator and <see cref="Text" />.
    /// </summary>
    [Parameter]
    public RenderFragment? Template { get; set; }

    /// <summary>
    /// Gets or sets whether the overlay displays a circular progress bar.
    /// </summary>
    /// <value><c>true</c> to display the busy indicator; otherwise <c>false</c>. Default is <c>true</c>.</value>
    [Parameter]
    public bool ShowBusyIndicator { get; set; } = true;

    /// <summary>
    /// Gets or sets the size of the busy indicator.
    /// </summary>
    /// <value>The size. Default is <see cref="ProgressBarCircularSize.Medium"/>.</value>
    [Parameter]
    public ProgressBarCircularSize BusyIndicatorSize { get; set; } = ProgressBarCircularSize.Medium;

    /// <summary>
    /// Gets or sets the color style of the busy indicator.
    /// </summary>
    /// <value>The style. Default is <see cref="ProgressBarStyle.Primary"/>.</value>
    [Parameter]
    public ProgressBarStyle BusyIndicatorStyle { get; set; } = ProgressBarStyle.Primary;

    /// <summary>
    /// Gets or sets whether the overlay covers the whole page instead of its content or its closest positioned ancestor.
    /// A full screen overlay is displayed as a modal dialog above everything else: the whole page is inert, cannot be scrolled and cannot be reached with the keyboard while the overlay is active.
    /// </summary>
    /// <value><c>true</c> for a full screen overlay; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool FullScreen { get; set; }

    /// <summary>
    /// Gets or sets whether the backdrop is displayed. When set to <c>false</c> only the busy indicator, text or template is displayed over the content.
    /// </summary>
    /// <value><c>true</c> to display the backdrop; otherwise <c>false</c>. Default is <c>true</c>.</value>
    [Parameter]
    public bool ShowBackdrop { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the content behind the overlay is blurred.
    /// </summary>
    /// <value><c>true</c> to blur the content; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool Blur { get; set; }

    /// <summary>
    /// Gets or sets the time in milliseconds to wait before the overlay becomes visible. The content is blocked immediately.
    /// An operation that completes before the delay elapses does not display the overlay at all.
    /// </summary>
    /// <value>The delay in milliseconds. Default is <c>0</c>.</value>
    [Parameter]
    public int Delay { get; set; }

    /// <summary>
    /// Gets or sets the minimum time in milliseconds a visible overlay stays displayed. Prevents an overlay that has just appeared from disappearing right away.
    /// </summary>
    /// <value>The minimum duration in milliseconds. Default is <c>0</c>.</value>
    [Parameter]
    public int MinimumDuration { get; set; }

    /// <summary>
    /// Gets or sets whether clicking the backdrop deactivates the overlay. Use with <c>@bind-IsBusy</c>. Clicks inside <see cref="Template" /> do not deactivate it.
    /// A full screen overlay is also deactivated by the Escape key.
    /// </summary>
    /// <value><c>true</c> to deactivate on click; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool CloseOnClick { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the backdrop is clicked.
    /// </summary>
    [Parameter]
    public EventCallback<MouseEventArgs> Click { get; set; }

    /// <summary>
    /// Gets or sets the z-index of the overlay. When not set, the theme value is used.
    /// Has no effect when <see cref="FullScreen"/> is true: the full screen overlay is shown in the browser top layer, above all other content.
    /// </summary>
    [Parameter]
    public int? ZIndex { get; set; }

    bool active;
    bool holding;
    bool created;
    long activatedAt;
    CancellationTokenSource? holdCancellation;

    bool IsBlocking => active || holding;

    string OverlayCssClass => ClassList.Create("rz-overlay")
                                       .Add("rz-overlay-fullscreen", FullScreen)
                                       .Add("rz-overlay-transparent", !ShowBackdrop)
                                       .Add("rz-overlay-blur", Blur)
                                       .Add("rz-overlay-closable", CloseOnClick)
                                       .ToString();

    string? OverlayStyle
    {
        get
        {
            var delay = Delay > 0 ? $"animation-delay:{Delay.ToString(CultureInfo.InvariantCulture)}ms;" : null;
            var zIndex = ZIndex.HasValue && !FullScreen ? $"z-index:{ZIndex.Value.ToString(CultureInfo.InvariantCulture)};" : null;

            return delay == null && zIndex == null ? null : $"{delay}{zIndex}";
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (IsBusy == active)
        {
            return;
        }

        active = IsBusy;

        CancelHold();

        if (active)
        {
            activatedAt = Environment.TickCount64;
            return;
        }

        var remaining = MinimumDuration > 0 ? RemainingVisibleTime() : 0;

        if (remaining > 0)
        {
            holding = true;
            holdCancellation = new CancellationTokenSource();
            _ = ReleaseAsync(remaining, holdCancellation.Token);
        }
    }

    long RemainingVisibleTime()
    {
        var visibleFor = Environment.TickCount64 - activatedAt - Math.Max(Delay, 0);

        return visibleFor < 0 ? 0 : MinimumDuration - visibleFor;
    }

    async Task ReleaseAsync(long milliseconds, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(milliseconds), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!disposed && !cancellationToken.IsCancellationRequested)
        {
            holding = false;
            await InvokeAsync(StateHasChanged);
        }
    }

    void CancelHold()
    {
        holding = false;
        holdCancellation?.Cancel();
        holdCancellation?.Dispose();
        holdCancellation = null;
    }

    async Task OnClick(MouseEventArgs args)
    {
        await Click.InvokeAsync(args);

        if (CloseOnClick && active)
        {
            CancelHold();
            active = false;
            IsBusy = false;

            await IsBusyChanged.InvokeAsync(false);
        }
    }

    string? OverlayId => ChildContent != null ? $"{GetId()}-overlay" : GetId();

    RenderFragment RenderOverlay(bool root) => builder =>
    {
        builder.OpenElement(0, FullScreen ? "dialog" : "div");

        if (root)
        {
            builder.AddMultipleAttributes(1, Attributes);
        }

        builder.AddAttribute(2, "class", root ? GetCssClass() : OverlayCssClass);
        builder.AddAttribute(3, "style", root ? $"{OverlayStyle}{Style}" : OverlayStyle);
        builder.AddAttribute(4, "id", OverlayId);

        if (FullScreen)
        {
            builder.AddAttribute(5, "open", true);
            builder.AddAttribute(6, "aria-label", GetFullScreenAriaLabel());
        }
        else
        {
            builder.AddAttribute(7, "role", "status");
            builder.AddAttribute(8, "aria-live", "polite");
        }

        builder.AddAttribute(9, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, OnClick));

        if (root)
        {
            builder.AddElementReferenceCapture(10, reference => Element = reference);
        }

        builder.AddContent(11, Body);
        builder.CloseElement();
    };

    string GetFullScreenAriaLabel()
    {
        if (Attributes != null && Attributes.TryGetValue("aria-label", out var label) && ChildContent == null)
        {
            return Convert.ToString(label, Culture) ?? "";
        }

        return string.IsNullOrEmpty(Text) ? Localize(nameof(RadzenStrings.Overlay_BusyAriaLabel)) : Text;
    }

    IJSObjectReference? focusKeeper;
    int focusKeeperVersion;
    IJSObjectReference? modal;
    int modalVersion;
    string? modalId;
    bool modalClosable;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (JSRuntime == null)
        {
            return;
        }

        if (!Visible || ChildContent == null)
        {
            if (created)
            {
                created = false;

                await DisposeFocusKeeperAsync();
            }
        }
        else if (!created)
        {
            created = true;

            var version = ++focusKeeperVersion;
            var keeper = await JSRuntime.InvokeAsync<IJSObjectReference>("Radzen.createOverlay", Element);

            if (version == focusKeeperVersion && !disposed)
            {
                focusKeeper = keeper;
            }
            else
            {
                await DisposeReferenceAsync(keeper);
            }
        }

        var id = Visible && FullScreen && IsBlocking ? OverlayId : null;

        if (modalId != null && modalId != id)
        {
            modalId = null;

            await DisposeModalAsync();
        }

        if (id != null && modalId != id)
        {
            modalId = id;
            modalClosable = CloseOnClick;

            var version = ++modalVersion;
            var instance = await JSRuntime.InvokeAsync<IJSObjectReference>("Radzen.createFullScreenOverlay", id, CloseOnClick);

            if (version == modalVersion && !disposed)
            {
                modal = instance;
            }
            else
            {
                await DisposeReferenceAsync(instance);
            }
        }
        else if (id != null && modalClosable != CloseOnClick)
        {
            modalClosable = CloseOnClick;

            if (modal != null)
            {
                await modal.InvokeVoidAsync("update", CloseOnClick);
            }
        }
    }

    Task DisposeFocusKeeperAsync()
    {
        focusKeeperVersion++;

        var keeper = focusKeeper;

        focusKeeper = null;

        return DisposeReferenceAsync(keeper);
    }

    Task DisposeModalAsync()
    {
        modalVersion++;

        var instance = modal;

        modal = null;

        return DisposeReferenceAsync(instance);
    }

    static async Task DisposeReferenceAsync(IJSObjectReference? reference)
    {
        if (reference == null)
        {
            return;
        }

        try
        {
            await reference.InvokeVoidAsync("dispose");
            await reference.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (TaskCanceledException)
        {
        }
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        CancelHold();

        focusKeeperVersion++;
        modalVersion++;

        var keeper = focusKeeper;
        var instance = modal;

        focusKeeper = null;
        modal = null;
        modalId = null;

        if (IsJSRuntimeAvailable)
        {
            if (keeper != null)
            {
                keeper.InvokeVoid("dispose");
                keeper.DisposeFireAndForget();
            }

            if (instance != null)
            {
                instance.InvokeVoid("dispose");
                instance.DisposeFireAndForget();
            }
        }

        base.Dispose();

        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => ChildContent != null
        ? ClassList.Create("rz-overlay-container").Add("rz-overlay-active", IsBlocking).ToString()
        : OverlayCssClass;
}
