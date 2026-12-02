namespace Radzen;

/// <summary>
/// Specifies what a <see cref="Radzen.Blazor.RadzenToolbar" /> does with the controls that do not fit in a single row.
/// </summary>
public enum ToolbarOverflowMode
{
    /// <summary>
    /// The controls wrap to the next row.
    /// </summary>
    Wrap,

    /// <summary>
    /// The controls that do not fit are hidden and a "more" button shows them in a popup, one per row.
    /// </summary>
    Menu
}
