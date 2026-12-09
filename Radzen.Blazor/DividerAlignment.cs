namespace Radzen;

/// <summary>
/// Specifies where the content of a <see cref="Radzen.Blazor.RadzenDivider" /> is placed along the line.
/// </summary>
public enum DividerAlignment
{
    /// <summary>
    /// The content is at the start of the line - left in left-to-right layouts, right in right-to-left layouts, top in a vertical divider.
    /// </summary>
    Start,

    /// <summary>
    /// The content is in the middle of the line.
    /// </summary>
    Center,

    /// <summary>
    /// The content is at the end of the line - right in left-to-right layouts, left in right-to-left layouts, bottom in a vertical divider.
    /// </summary>
    End
}
