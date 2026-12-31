using System;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor.Rendering;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Renders the line that shows where a dragged column will land.
/// </summary>
public partial class ColumnDropIndicator : IDisposable
{
    /// <summary>
    /// Gets or sets the worksheet.
    /// </summary>
    [Parameter]
    public Worksheet Worksheet { get; set; } = default!;

    /// <summary>
    /// Gets or sets the context for the virtual grid.
    /// </summary>
    [Parameter]
    public IVirtualGridContext Context { get; set; } = default!;

    private readonly EventBinding<Worksheet> worksheetBinding;

    /// <summary>
    /// Initializes a new instance of the <see cref="ColumnDropIndicator"/> class.
    /// </summary>
    public ColumnDropIndicator()
    {
        worksheetBinding = new EventBinding<Worksheet>(
            w => w.ColumnDropIndexChanged += StateHasChanged,
            w => w.ColumnDropIndexChanged -= StateHasChanged);
    }

    /// <inheritdoc/>
    protected override void OnParametersSet() => worksheetBinding.Bind(Worksheet);

    private static string Class(bool frozenRow, bool frozenColumn) =>
        ClassList.Create("rz-spreadsheet-column-drop-indicator")
            .Add("rz-spreadsheet-frozen-row", frozenRow)
            .Add("rz-spreadsheet-frozen-column", frozenColumn)
            .ToString();

    void IDisposable.Dispose() => worksheetBinding.Dispose();
}
