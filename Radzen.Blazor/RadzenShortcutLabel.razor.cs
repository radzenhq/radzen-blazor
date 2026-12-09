using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;

namespace Radzen.Blazor;

/// <summary>
/// Displays a keyboard shortcut as key caps, the way the keys are printed on the keyboard of the user.
/// On Apple devices modifiers are displayed as symbols and <c>Mod</c> as the Command key; elsewhere <c>Mod</c> is displayed as Ctrl.
/// RadzenShortcutLabel uses the same syntax as <see cref="RadzenShortcut.Keys" />, so the same string can register a shortcut and display it in a button, menu item or tooltip.
/// </summary>
/// <example>
/// <code>
/// &lt;RadzenButton Click="@Save"&gt;
///     Save &lt;RadzenShortcutLabel Keys="Mod+S" /&gt;
/// &lt;/RadzenButton&gt;
/// </code>
/// </example>
public partial class RadzenShortcutLabel : RadzenComponent
{
    /// <summary>
    /// Gets or sets the keyboard shortcut to display, for example <c>Mod+Shift+K</c> or <c>G I</c>. When several alternatives are specified, the first one is displayed.
    /// </summary>
    [Parameter]
    public string? Keys { get; set; }

    /// <summary>
    /// Gets or sets the text displayed between the keys of a sequence. Empty by default - the keys are separated by space only.
    /// </summary>
    [Parameter]
    public string? Then { get; set; }

    /// <summary>
    /// Gets or sets whether the keys are displayed as on an Apple keyboard. When not set, the platform of the user is detected in the browser.
    /// </summary>
    [Parameter]
    public bool? ApplePlatform { get; set; }

    /// <summary>
    /// Gets or sets the size of the key caps.
    /// </summary>
    /// <value>The size. Default is <see cref="ButtonSize.Medium"/>.</value>
    [Parameter]
    public ButtonSize Size { get; set; } = ButtonSize.Medium;

    [Inject]
    IServiceProvider ServiceProvider { get; set; } = default!;

    ShortcutService? service;
    bool? detected;

    bool IsApple => ApplePlatform ?? service?.IsApplePlatform ?? detected ?? false;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();

        service = ServiceProvider.GetService<ShortcutService>();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && JSRuntime != null && ApplePlatform == null && service?.IsApplePlatform == null)
        {
            detected = await JSRuntime.InvokeAsync<bool>("Radzen.isApplePlatform");

            if (service != null)
            {
                service.IsApplePlatform ??= detected;
            }

            if (detected == true)
            {
                StateHasChanged();
            }
        }
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => ClassList.Create("rz-shortcut-label")
                                                                 .Add("rz-shortcut-label-sm", Size == ButtonSize.Small || Size == ButtonSize.ExtraSmall)
                                                                 .Add("rz-shortcut-label-lg", Size == ButtonSize.Large)
                                                                 .ToString();
}
