using System.Collections.Generic;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

internal readonly record struct ColumnMove(int From, int To) : IReferenceShift
{
    private int InsertAt => To > From ? To + 1 : To;

    public ColumnMove Inverse => new(To, From);

    public int Map(int column)
    {
        if (column == From)
        {
            return To;
        }

        if (column > From && column <= To)
        {
            return column - 1;
        }

        return column < From && column >= To ? column + 1 : column;
    }

    public bool Splits(RangeRef range)
    {
        var columns = AxisSpan.Columns(range);

        return columns.Contains(From) ? !columns.Contains(To) : InsertAt > columns.Start && InsertAt <= columns.End;
    }

    public List<RangeRef> MapRange(RangeRef range)
    {
        var columns = AxisSpan.Columns(range);
        var hasFrom = columns.Contains(From);
        var first = columns.Start == From ? columns.Start + 1 : columns.Start;
        var last = columns.End == From ? columns.End - 1 : columns.End;

        if (first > last)
        {
            return [WithColumns(range, new AxisSpan(To, To))];
        }

        var rest = new AxisSpan(Map(first), Map(last));

        if (!hasFrom || rest.Contains(To))
        {
            return [WithColumns(range, rest)];
        }

        if (To == rest.Start - 1 || To == rest.End + 1)
        {
            return [WithColumns(range, rest.Union(new AxisSpan(To, To)))];
        }

        return [WithColumns(range, rest), WithColumns(range, new AxisSpan(To, To))];
    }

    public List<RangeRef> MapRuleRange(RangeRef range)
    {
        var ranges = MapRange(range);
        var columns = AxisSpan.Columns(ranges[0]);

        return !AxisSpan.Columns(range).Contains(From) && To == columns.End + 1
            ? [WithColumns(range, new AxisSpan(columns.Start, To))]
            : ranges;
    }

    public CellRef AdjustCell(FormulaToken token) => At(token.Address, Map(token.Address.Column));

    public (CellRef Start, CellRef End)? AdjustRange(FormulaToken start, FormulaToken end, RangeKind kind)
    {
        var (first, last) = (start.Address, end.Address);

        if (kind == RangeKind.Rows)
        {
            return (first, last);
        }

        var isReversed = first.Column > last.Column;
        var columns = Adjust(isReversed ? new AxisSpan(last.Column, first.Column) : new AxisSpan(first.Column, last.Column));

        return isReversed ? (At(first, columns.End), At(last, columns.Start)) : (At(first, columns.Start), At(last, columns.End));
    }

    private AxisSpan Adjust(AxisSpan columns)
    {
        var insertAt = InsertAt;
        var source = From >= insertAt ? From + 1 : From;

        columns = new AxisSpan(columns.Start >= insertAt ? columns.Start + 1 : columns.Start, columns.End >= insertAt ? columns.End + 1 : columns.End);

        if (columns == new AxisSpan(source, source))
        {
            return new AxisSpan(To, To);
        }

        if (columns.Start == source || columns.End == source)
        {
            columns = columns.MoveEdge(new AxisSpan(source, source), insertAt - source);
        }

        return new AxisSpan(columns.Start > source ? columns.Start - 1 : columns.Start, columns.End >= source ? columns.End - 1 : columns.End);
    }

    private static CellRef At(CellRef address, int column) => new(address.Row, column) { Worksheet = address.Worksheet };

    private static RangeRef WithColumns(RangeRef range, AxisSpan columns) =>
        new(new CellRef(range.Start.Row, columns.Start), new CellRef(range.End.Row, columns.End));
}
