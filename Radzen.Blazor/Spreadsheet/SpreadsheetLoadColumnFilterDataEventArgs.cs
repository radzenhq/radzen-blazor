using System;
using System.Collections.Generic;
using Radzen.Documents.Spreadsheet;

namespace Radzen.Blazor.Spreadsheet;

#nullable enable

/// <summary>
/// Event arguments passed to <see cref="Radzen.Blazor.RadzenSpreadsheet"/>'s <c>LoadColumnFilterData</c> callback
/// when the user opens the filter menu of a column.
/// </summary>
public class SpreadsheetLoadColumnFilterDataEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of <see cref="SpreadsheetLoadColumnFilterDataEventArgs"/>.
    /// </summary>
    public SpreadsheetLoadColumnFilterDataEventArgs(Worksheet worksheet, int row, int column, RangeRef range)
    {
        Worksheet = worksheet;
        Row = row;
        Column = column;
        Range = range;
    }

    /// <summary>
    /// The worksheet that shows the menu.
    /// </summary>
    public Worksheet Worksheet { get; }

    /// <summary>
    /// The row index of the header cell.
    /// </summary>
    public int Row { get; }

    /// <summary>
    /// The column index of the header cell.
    /// </summary>
    public int Column { get; }

    /// <summary>
    /// The range of the table or auto filter the header cell belongs to, header row included.
    /// </summary>
    public RangeRef Range { get; }

    /// <summary>
    /// Gets or sets the values the menu lists, in the order to show them. Repeated values are listed once, and
    /// <c>null</c> or an empty string adds the blank option. Supply dates as <see cref="DateTime"/> values.
    /// Leave it <c>null</c> to list the values of the sheet's cells.
    /// </summary>
    public IEnumerable<object?>? Data { get; set; }
}
