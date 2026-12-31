using System;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

internal readonly record struct RangeMove(RangeRef Source, int Rows, int Columns) : IReferenceShift
{
    private readonly record struct Span(int Start, int End)
    {
        public bool Contains(Span other) => Start <= other.Start && End >= other.End;

        public bool Contains(int position) => position >= Start && position <= End;

        public Span Offset(int delta) => new(Start + delta, End + delta);

        public Span Trim(Span cut) => new(
            cut.Contains(Start) ? cut.End + 1 : Start,
            cut.Contains(End) ? cut.Start - 1 : End);
    }

    public RangeRef Destination => Source.Offset(Rows, Columns);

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

        var rows = kind == RangeKind.Columns ? new Span(0, Worksheet.MaxRows - 1) : new Span(Math.Min(first.Row, last.Row), Math.Max(first.Row, last.Row));
        var columns = kind == RangeKind.Rows ? new Span(0, Worksheet.MaxColumns - 1) : new Span(Math.Min(first.Column, last.Column), Math.Max(first.Column, last.Column));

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

    private (Span Rows, Span Columns)? Adjust(Span rows, Span columns)
    {
        var sourceRows = new Span(Source.Start.Row, Source.End.Row);
        var sourceColumns = new Span(Source.Start.Column, Source.End.Column);

        if (sourceRows.Contains(rows) && sourceColumns.Contains(columns))
        {
            return (rows.Offset(Rows), columns.Offset(Columns));
        }

        if (Rows == 0 && sourceRows.Contains(rows) && MovesEdge(columns, sourceColumns))
        {
            return (rows, MoveEdge(columns, sourceColumns, Columns));
        }

        if (Columns == 0 && sourceColumns.Contains(columns) && MovesEdge(rows, sourceRows))
        {
            return (MoveEdge(rows, sourceRows, Rows), columns);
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

    private static bool MovesEdge(Span range, Span source) => source.Contains(range.Start) || source.Contains(range.End);

    private static Span MoveEdge(Span range, Span source, int delta)
    {
        var destination = source.Offset(delta);

        if (source.Contains(range.Start) ? destination.Start > range.End : destination.End < range.Start)
        {
            return range;
        }

        var moved = new Span(Math.Max(range.Start, source.Start), Math.Min(range.End, source.End)).Offset(delta);
        var rest = range.Trim(source).Trim(destination);

        return rest.Start > rest.End ? moved : new Span(Math.Min(rest.Start, moved.Start), Math.Max(rest.End, moved.End));
    }

    private static Span Overwrite(Span range, Span destination) => range.Contains(destination) ? range : range.Trim(destination);

    private static CellRef At(CellRef address, int row, int column) => new(row, column) { Worksheet = address.Worksheet };
}
