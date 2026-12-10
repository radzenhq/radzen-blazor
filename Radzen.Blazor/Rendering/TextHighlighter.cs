using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Radzen.Blazor.Rendering;

readonly record struct HighlightFragment(int Start, int Length, bool IsMatch);

sealed class HighlightOptions
{
    public bool CaseSensitive { get; init; }
    public bool IgnoreDiacritics { get; init; }
    public bool WholeWord { get; init; }
    public bool UntilNextBoundary { get; init; }
    public StringFilterOperator FilterOperator { get; init; }
    public int? MaxMatches { get; init; }
}

static class TextHighlighter
{
    public static IReadOnlyList<HighlightFragment> Split(string? text, IEnumerable<string> terms, HighlightOptions options)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<HighlightFragment>();
        }

        var ranges = FindRanges(text, terms, options);

        if (ranges.Count == 0)
        {
            return new[] { new HighlightFragment(0, text.Length, false) };
        }

        var fragments = new List<HighlightFragment>(ranges.Count * 2 + 1);
        var position = 0;

        foreach (var (start, end) in ranges)
        {
            if (start > position)
            {
                fragments.Add(new HighlightFragment(position, start - position, false));
            }

            fragments.Add(new HighlightFragment(start, end - start, true));
            position = end;
        }

        if (position < text.Length)
        {
            fragments.Add(new HighlightFragment(position, text.Length - position, false));
        }

        return fragments;
    }

    static List<(int Start, int End)> FindRanges(string text, IEnumerable<string> terms, HighlightOptions options)
    {
        var ranges = new List<(int Start, int End)>();
        var comparison = options.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var source = text;
        int[]? offsets = null;

        if (options.IgnoreDiacritics)
        {
            source = Fold(text, out var map);
            offsets = map;
        }

        var seen = new HashSet<string>(options.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

        foreach (var value in terms)
        {
            var term = options.IgnoreDiacritics ? Fold(value, out _) : value;

            if (string.IsNullOrEmpty(term) || !seen.Add(term))
            {
                continue;
            }

            var index = 0;

            while (index <= source.Length - term.Length)
            {
                var found = source.IndexOf(term, index, comparison);

                if (found < 0)
                {
                    break;
                }

                var start = offsets != null ? offsets[found] : found;
                var end = offsets != null ? offsets[found + term.Length] : found + term.Length;

                if (IsAllowed(text, start, end, options))
                {
                    if (options.UntilNextBoundary)
                    {
                        while (end < text.Length && IsWordCharacter(text, end))
                        {
                            end++;
                        }
                    }

                    ranges.Add((start, end));
                }

                index = found + 1;
            }
        }

        if (ranges.Count < 2)
        {
            return ranges;
        }

        ranges.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : b.End.CompareTo(a.End));

        var merged = new List<(int Start, int End)>(ranges.Count) { ranges[0] };

        for (var i = 1; i < ranges.Count; i++)
        {
            var last = merged[^1];
            var current = ranges[i];

            if (current.Start < last.End)
            {
                if (current.End > last.End)
                {
                    merged[^1] = (last.Start, current.End);
                }
            }
            else
            {
                merged.Add(current);
            }
        }

        if (options.MaxMatches is int max && max >= 0 && merged.Count > max)
        {
            merged.RemoveRange(max, merged.Count - max);
        }

        return merged;
    }

    static bool IsAllowed(string text, int start, int end, HighlightOptions options)
    {
        if (end <= start)
        {
            return false;
        }

        if (options.FilterOperator == StringFilterOperator.StartsWith && start != 0)
        {
            return false;
        }

        if (options.FilterOperator == StringFilterOperator.EndsWith && end != text.Length)
        {
            return false;
        }

        if (options.WholeWord)
        {
            if (start > 0 && IsWordCharacter(text, start - 1) && IsWordCharacter(text, start))
            {
                return false;
            }

            if (end < text.Length && IsWordCharacter(text, end) && IsWordCharacter(text, end - 1))
            {
                return false;
            }
        }

        return true;
    }

    static bool IsWordCharacter(string text, int index)
    {
        var category = char.GetUnicodeCategory(text, index);

        return char.IsLetterOrDigit(text, index)
            || category == UnicodeCategory.NonSpacingMark
            || category == UnicodeCategory.SpacingCombiningMark
            || category == UnicodeCategory.Surrogate && IsSurrogateLetter(text, index);
    }

    static bool IsSurrogateLetter(string text, int index)
    {
        if (char.IsLowSurrogate(text[index]) && index > 0 && char.IsHighSurrogate(text[index - 1]))
        {
            return char.IsLetterOrDigit(text, index - 1);
        }

        return false;
    }

    internal static string Fold(string text, out int[] map)
    {
        var builder = new StringBuilder(text.Length);
        var offsets = new List<int>(text.Length + 1);

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (c < 0x80)
            {
                builder.Append(c);
                offsets.Add(i);
                continue;
            }

            if (IsMark(c))
            {
                continue;
            }

            if (char.IsSurrogate(c))
            {
                builder.Append(c);
                offsets.Add(i);
                continue;
            }

            var appended = false;

            foreach (var d in Decompose(c))
            {
                if (!IsMark(d))
                {
                    builder.Append(d);
                    offsets.Add(i);
                    appended = true;
                }
            }

            if (!appended)
            {
                builder.Append(c);
                offsets.Add(i);
            }
        }

        offsets.Add(text.Length);

        map = offsets.ToArray();

        return builder.ToString();
    }

    static bool IsMark(char c)
    {
        var category = char.GetUnicodeCategory(c);

        return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.EnclosingMark;
    }

    static string Decompose(char c)
    {
        try
        {
            return c.ToString().Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            return c.ToString();
        }
        catch (PlatformNotSupportedException)
        {
            return c.ToString();
        }
    }
}
