using Microsoft.AspNetCore.Components;

namespace Radzen.Blazor;

/// <summary>
/// A visual separator between groups of controls in a <see cref="RadzenToolbar" />.
/// </summary>
public partial class RadzenToolbarSeparator : RadzenComponent
{
    /// <summary>
    /// Gets or sets the toolbar that contains the separator.
    /// </summary>
    [CascadingParameter]
    public RadzenToolbar? Toolbar { get; set; }

    /// <inheritdoc />
    protected override string GetComponentCssClass()
    {
        return "rz-toolbar-separator";
    }
}
