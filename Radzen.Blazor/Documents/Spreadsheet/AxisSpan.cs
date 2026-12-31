using System;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

internal readonly record struct AxisSpan(int Start, int End)
{
    public static AxisSpan Columns(RangeRef range) => new(range.Start.Column, range.End.Column);

    public static AxisSpan Rows(RangeRef range) => new(range.Start.Row, range.End.Row);

    private bool IsEmpty => Start > End;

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

        var movesStart = source.Contains(Start);

        if (movesStart ? destination.Start > End : destination.End < Start)
        {
            return this;
        }

        var moved = new AxisSpan(Math.Max(Start, source.Start), Math.Min(End, source.End)).Offset(delta);
        var rest = Trim(source).Trim(destination);

        if (movesStart ? source.Start < Start : source.End > End)
        {
            if (rest.IsEmpty)
            {
                return destination.Trim(source).Union(moved);
            }

            if (movesStart && destination.End < End)
            {
                return new AxisSpan(moved.Start, End);
            }

            if (!movesStart && destination.Start > Start)
            {
                return new AxisSpan(Start, moved.End);
            }
        }

        return rest.IsEmpty ? moved : rest.Union(moved);
    }
}
