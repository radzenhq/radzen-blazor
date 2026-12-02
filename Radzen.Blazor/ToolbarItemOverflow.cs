namespace Radzen;

/// <summary>
/// Specifies how a <see cref="Radzen.Blazor.RadzenToolbarItem" /> behaves when the toolbar uses <see cref="ToolbarOverflowMode.Menu" />.
/// </summary>
public enum ToolbarItemOverflow
{
    /// <summary>
    /// The item moves to the overflow menu when it does not fit.
    /// </summary>
    Auto,

    /// <summary>
    /// The item is always in the overflow menu.
    /// </summary>
    Always,

    /// <summary>
    /// The item never moves to the overflow menu.
    /// </summary>
    Never
}
