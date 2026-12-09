using System;

namespace Radzen;

/// <summary>
/// Supplies information about a <see cref="Radzen.Blazor.RadzenShortcut.Action" /> event that is being raised.
/// </summary>
public class ShortcutEventArgs : EventArgs
{
    /// <summary>
    /// Gets the key combination or sequence that was pressed, in normalized form, for example <c>Ctrl+Shift+K</c> or <c>G I</c>.
    /// </summary>
    public string Keys { get; init; } = "";
}
