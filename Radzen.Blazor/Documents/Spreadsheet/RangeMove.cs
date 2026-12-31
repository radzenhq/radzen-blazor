using System;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

internal readonly record struct RangeMove(RangeRef Source, int Rows, int Columns) : IReferenceShift
{
    private RangeRef Destination => Source.Offset(Rows, Columns);

    public CellRef AdjustCell(FormulaToken token)
    {
        var address = token.Address;

        if (Source.Contains(address))
        {
            return At(address, address.Row + Rows, address.Column + Columns);
        }

        return Destination.Contains(address) ? CellRef.Invalid with { Worksheet = address.Worksheet } : address;
    }

    public (CellRef Start, CellRef End)? AdjustRange(FormulaToken start, FormulaToken end, RangeKind kind)
    {
        var (first, last) = (start.Address, end.Address);

        var rows = kind == RangeKind.Columns ? new AxisSpan(0, Worksheet.MaxRows - 1) : new AxisSpan(Math.Min(first.Row, last.Row), Math.Max(first.Row, last.Row));
        var columns = kind == RangeKind.Rows ? new AxisSpan(0, Worksheet.MaxColumns - 1) : new AxisSpan(Math.Min(first.Column, last.Column), Math.Max(first.Column, last.Column));

        if (Adjust(rows, columns) is not { } adjusted)
        {
            return null;
        }

        var (newRows, newColumns) = adjusted;

        if (newRows == rows && newColumns == columns)
        {
            return (first, last);
        }

        return (At(first, first.Row <= last.Row ? newRows.Start : newRows.End, first.Column <= last.Column ? newColumns.Start : newColumns.End),
            At(last, first.Row <= last.Row ? newRows.End : newRows.Start, first.Column <= last.Column ? newColumns.End : newColumns.Start));
    }

    private (AxisSpan Rows, AxisSpan Columns)? Adjust(AxisSpan rows, AxisSpan columns)
    {
        var sourceRows = AxisSpan.Rows(Source);
        var sourceColumns = AxisSpan.Columns(Source);

        if (sourceRows.Contains(rows) && sourceColumns.Contains(columns))
        {
            return (rows.Offset(Rows), columns.Offset(Columns));
        }

        if (Rows == 0 && sourceRows.Contains(rows) && MovesEdge(columns, sourceColumns))
        {
            return (rows, columns.MoveEdge(sourceColumns, Columns));
        }

        if (Columns == 0 && sourceColumns.Contains(columns) && MovesEdge(rows, sourceRows))
        {
            return (rows.MoveEdge(sourceRows, Rows), columns);
        }

        var destinationRows = sourceRows.Offset(Rows);
        var destinationColumns = sourceColumns.Offset(Columns);

        if (destinationRows.Contains(rows) && destinationColumns.Contains(columns))
        {
            return null;
        }

        if (destinationRows.Contains(rows))
        {
            return (rows, Overwrite(columns, destinationColumns));
        }

        return (destinationColumns.Contains(columns) ? Overwrite(rows, destinationRows) : rows, columns);
    }

    private static bool MovesEdge(AxisSpan range, AxisSpan source) => source.Contains(range.Start) || source.Contains(range.End);

    private static AxisSpan Overwrite(AxisSpan range, AxisSpan destination) => range.Contains(destination) ? range : range.Trim(destination);

    private static CellRef At(CellRef address, int row, int column) => new(row, column) { Worksheet = address.Worksheet };
}
