using System;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

internal readonly record struct AxisSpan(int Start, int End)
{
    public static AxisSpan Columns(RangeRef range) => new(range.Start.Column, range.End.Column);

    public static AxisSpan Rows(RangeRef range) => new(range.Start.Row, range.End.Row);

    public bool Contains(AxisSpan other) => Start <= other.Start && End >= other.End;

    public bool Contains(int position) => position >= Start && position <= End;

    public AxisSpan Offset(int delta) => new(Start + delta, End + delta);

    public AxisSpan Union(AxisSpan other) => new(Math.Min(Start, other.Start), Math.Max(End, other.End));

    public AxisSpan Trim(AxisSpan cut) => new(
        cut.Contains(Start) ? cut.End + 1 : Start,
        cut.Contains(End) ? cut.Start - 1 : End);

    public AxisSpan MoveEdge(AxisSpan source, int delta)
    {
        var destination = source.Offset(delta);

        if (source.Contains(Start) ? destination.Start > End : destination.End < Start)
        {
            return this;
        }

        var moved = new AxisSpan(Math.Max(Start, source.Start), Math.Min(End, source.End)).Offset(delta);
        var rest = Trim(source).Trim(destination);

        return rest.Start > rest.End ? moved : rest.Union(moved);
    }
}
