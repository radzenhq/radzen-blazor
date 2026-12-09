using System;
using System.Collections.Generic;
using Radzen.Blazor;

namespace Radzen;

/// <summary>
/// Keeps track of the <see cref="RadzenShortcut" /> components that are currently rendered. Use it to display the available keyboard shortcuts, for example in a help dialog.
/// The service is registered by <c>AddRadzenComponents</c>.
/// </summary>
public class ShortcutService
{
    readonly List<RadzenShortcut> shortcuts = new();

    /// <summary>
    /// Gets the shortcuts that are currently rendered, in the order they were added.
    /// </summary>
    public IReadOnlyList<RadzenShortcut> Shortcuts => shortcuts;

    /// <summary>
    /// Raised when a shortcut is added, removed or changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets or sets whether the user is on an Apple device, where <c>Mod</c> is the Command key and <see cref="RadzenShortcutLabel" /> displays modifiers as symbols.
    /// It is detected in the browser when the first <see cref="RadzenShortcutLabel" /> is rendered. Set it earlier, for example from the User-Agent header, to display the right keys during prerendering.
    /// </summary>
    public bool? IsApplePlatform { get; set; }

    internal void Add(RadzenShortcut shortcut)
    {
        if (!shortcuts.Contains(shortcut))
        {
            shortcuts.Add(shortcut);
            Changed?.Invoke();
        }
    }

    internal void Remove(RadzenShortcut shortcut)
    {
        if (shortcuts.Remove(shortcut))
        {
            Changed?.Invoke();
        }
    }

    internal void NotifyChanged() => Changed?.Invoke();
}
