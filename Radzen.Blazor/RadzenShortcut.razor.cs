using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Radzen.Blazor;

/// <summary>
/// Runs an action when the user presses a keyboard shortcut.
/// Set <see cref="Keys" /> to a key with optional modifiers such as <c>Ctrl+S</c>, to a sequence of keys pressed one after another such as <c>G I</c>, or to several alternatives separated by commas.
/// Use <c>Mod</c> for the Command key on Apple devices and Ctrl elsewhere.
/// A shortcut without child content works on the whole page. A shortcut with child content works only while keyboard focus is inside that content.
/// A page shortcut is ignored when a component has already handled the key, for example an open popup that closes on Escape. A shortcut with child content is invoked in that case too.
/// Shortcuts are matched in the browser, so the default browser action is prevented only for the registered keys and without a round trip to the server.
/// Single keys are ignored while the user is typing in an input, shortcuts declared outside an open modal dialog are ignored while the dialog is open,
/// and letters are matched by the physical key when the keyboard layout is not Latin.
/// </summary>
/// <example>
/// A page-wide shortcut:
/// <code>
/// &lt;RadzenShortcut Keys="Mod+S" Description="Save" Action="@Save" /&gt;
/// </code>
/// A shortcut that works only inside its content:
/// <code>
/// &lt;RadzenShortcut Keys="Delete" Action="@DeleteSelected"&gt;
///     &lt;RadzenDataGrid Data="@orders" TItem="Order" /&gt;
/// &lt;/RadzenShortcut&gt;
/// </code>
/// </example>
public partial class RadzenShortcut : RadzenComponentWithChildren
{
    /// <summary>
    /// Gets or sets the keyboard shortcut. A key with optional modifiers joined by <c>+</c> (<c>Ctrl+Shift+K</c>), keys separated by spaces for a sequence (<c>G I</c>) and commas for alternatives (<c>Ctrl+Y, Ctrl+Shift+Z</c>).
    /// Supported modifiers are <c>Ctrl</c>, <c>Alt</c>, <c>Shift</c>, <c>Meta</c> and <c>Mod</c>, which is Command on Apple devices and Ctrl elsewhere.
    /// </summary>
    [Parameter]
    public string? Keys { get; set; }

    /// <summary>
    /// Gets or sets the callback invoked when the shortcut is pressed.
    /// </summary>
    [Parameter]
    public EventCallback<ShortcutEventArgs> Action { get; set; }

    /// <summary>
    /// Gets or sets a short description of what the shortcut does. It is not displayed by the shortcut itself; use it with <see cref="ShortcutService.Shortcuts" /> to list the available shortcuts.
    /// </summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets whether the shortcut is disabled.
    /// </summary>
    /// <value><c>true</c> if the shortcut is disabled; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Gets or sets whether the default browser action of the keys is prevented, for example the Save Page dialog for <c>Ctrl+S</c>.
    /// </summary>
    /// <value><c>true</c> to prevent the default action; otherwise <c>false</c>. Default is <c>true</c>.</value>
    [Parameter]
    public bool PreventDefault { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the key event stops propagating after the shortcut is matched.
    /// </summary>
    /// <value><c>true</c> to stop the propagation; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool StopPropagation { get; set; }

    /// <summary>
    /// Gets or sets whether the action is invoked repeatedly while the keys are held down.
    /// </summary>
    /// <value><c>true</c> to repeat; otherwise <c>false</c>. Default is <c>false</c>.</value>
    [Parameter]
    public bool AllowRepeat { get; set; }

    /// <summary>
    /// Gets or sets whether the shortcut works while the user is typing in an input, text area, select or editable content.
    /// By default shortcuts that use Ctrl, Alt or Meta, the Escape key and the function keys work in inputs, and the other keys do not because they are used for typing.
    /// </summary>
    /// <value><c>true</c> to always work in inputs, <c>false</c> to never work in inputs. Default is <c>null</c>.</value>
    [Parameter]
    public bool? AllowInInputs { get; set; }

    [Inject]
    IServiceProvider ServiceProvider { get; set; } = default!;

    ShortcutService? service;
    string? registered;
    string? parsedKeys;
    IReadOnlyList<string> bindings = Array.Empty<string>();

    /// <summary>
    /// Gets the shortcuts specified by <see cref="Keys" /> in normalized form, one item per alternative.
    /// </summary>
    public IReadOnlyList<string> Bindings => bindings;

    bool IsScoped => ChildContent != null;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();

        service = ServiceProvider.GetService<ShortcutService>();
        service?.Add(this);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (!string.Equals(parsedKeys, Keys, StringComparison.Ordinal))
        {
            parsedKeys = Keys;
            bindings = string.IsNullOrWhiteSpace(Keys) ? Array.Empty<string>() : ShortcutKeys.Parse(Keys);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (JSRuntime == null)
        {
            return;
        }

        var enabled = Visible && !Disabled && bindings.Count > 0;
        var allowInInputs = AllowInInputs.HasValue ? AllowInInputs.Value ? 1 : 0 : -1;
        var signature = enabled ? $"{string.Join(',', bindings)}|{PreventDefault}|{StopPropagation}|{AllowRepeat}|{allowInInputs}|{IsScoped}" : null;

        if (string.Equals(signature, registered, StringComparison.Ordinal))
        {
            return;
        }

        var changed = registered != null || signature != null;

        registered = signature;

        var version = ++jsRefVersion;
        var previous = jsRef;

        jsRef = null;

        await DisposeReferenceAsync(previous);

        if (enabled && version == jsRefVersion)
        {
            var created = await JSRuntime.InvokeAsync<IJSObjectReference>("Radzen.createShortcut", Element, Reference, bindings.ToArray(), PreventDefault, StopPropagation, AllowRepeat, allowInInputs, IsScoped);

            if (version == jsRefVersion && !disposed)
            {
                jsRef = created;
            }
            else
            {
                await DisposeReferenceAsync(created);
            }
        }

        if (changed)
        {
            service?.NotifyChanged();
        }
    }

    /// <summary>
    /// Invoked by the browser when the shortcut is pressed. Used internally by RadzenShortcut.
    /// </summary>
    /// <param name="keys">The shortcut that was pressed.</param>
    [JSInvokable("RadzenShortcut.Invoke")]
    public async Task InvokeShortcut(string keys)
    {
        if (!disposed && !Disabled && Visible)
        {
            await Action.InvokeAsync(new ShortcutEventArgs { Keys = keys });
        }
    }

    IJSObjectReference? jsRef;
    int jsRefVersion;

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
        service?.Remove(this);

        jsRefVersion++;

        var reference = jsRef;

        jsRef = null;

        if (reference != null && IsJSRuntimeAvailable)
        {
            reference.InvokeVoid("dispose");
            reference.DisposeFireAndForget();
        }

        base.Dispose();

        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override string GetComponentCssClass() => "rz-shortcut-scope";
}
