namespace Radzen.Blazor;

/// <summary>
/// Takes the remaining free space in a <see cref="RadzenToolbar" /> and pushes the controls after it to the end of the toolbar.
/// </summary>
public partial class RadzenToolbarSpacer : RadzenComponent
{
    /// <inheritdoc />
    protected override string GetComponentCssClass()
    {
        return "rz-toolbar-spacer";
    }
}
