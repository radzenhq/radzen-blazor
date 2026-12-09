using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Radzen;

/// <summary>
/// Parses and formats the keyboard shortcut syntax used by <see cref="Radzen.Blazor.RadzenShortcut" /> and <see cref="Radzen.Blazor.RadzenShortcutLabel" />.
/// A shortcut is a key with optional modifiers joined by <c>+</c>, for example <c>Ctrl+Shift+K</c>. <c>Mod</c> stands for Command on Apple devices and Ctrl elsewhere.
/// Keys separated by a space form a sequence pressed one after another, for example <c>G I</c>. A comma separates alternative shortcuts, for example <c>Ctrl+Y, Ctrl+Shift+Z</c>.
/// </summary>
public static class ShortcutKeys
{
    static readonly string[] modifierOrder = { "Mod", "Ctrl", "Alt", "Shift", "Meta" };

    static readonly Dictionary<string, string> modifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mod"] = "Mod", ["CmdOrCtrl"] = "Mod", ["CommandOrControl"] = "Mod",
        ["Ctrl"] = "Ctrl", ["Control"] = "Ctrl",
        ["Alt"] = "Alt", ["Option"] = "Alt", ["Opt"] = "Alt",
        ["Shift"] = "Shift",
        ["Meta"] = "Meta", ["Cmd"] = "Meta", ["Command"] = "Meta", ["Win"] = "Meta", ["Windows"] = "Meta", ["Super"] = "Meta"
    };

    static readonly Dictionary<string, string> keys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Esc"] = "Escape", ["Escape"] = "Escape",
        ["Enter"] = "Enter", ["Return"] = "Enter",
        ["Space"] = "Space", ["Spacebar"] = "Space",
        ["Tab"] = "Tab",
        ["Backspace"] = "Backspace",
        ["Del"] = "Delete", ["Delete"] = "Delete",
        ["Ins"] = "Insert", ["Insert"] = "Insert",
        ["Up"] = "ArrowUp", ["ArrowUp"] = "ArrowUp",
        ["Down"] = "ArrowDown", ["ArrowDown"] = "ArrowDown",
        ["Left"] = "ArrowLeft", ["ArrowLeft"] = "ArrowLeft",
        ["Right"] = "ArrowRight", ["ArrowRight"] = "ArrowRight",
        ["Home"] = "Home", ["End"] = "End",
        ["PageUp"] = "PageUp", ["PgUp"] = "PageUp",
        ["PageDown"] = "PageDown", ["PgDn"] = "PageDown",
        ["Plus"] = "+", ["Comma"] = ",", ["Minus"] = "-", ["Period"] = ".", ["Slash"] = "/"
    };

    /// <summary>
    /// Parses shortcuts and returns them in normalized form, one item per alternative. Modifiers are ordered as Mod, Ctrl, Alt, Shift, Meta and the steps of a sequence are separated by a single space.
    /// </summary>
    /// <param name="value">The shortcuts to parse, for example <c>Ctrl+S</c>, <c>G I</c> or <c>Ctrl+Y, Ctrl+Shift+Z</c>.</param>
    /// <returns>The normalized shortcuts.</returns>
    /// <exception cref="FormatException">The value is not a valid shortcut.</exception>
    public static IReadOnlyList<string> Parse(string? value)
    {
        if (!TryParse(value, out var result))
        {
            throw new FormatException($"'{value}' is not a valid keyboard shortcut. Use a key with optional modifiers such as 'Ctrl+S', a sequence such as 'G I' or alternatives such as 'Ctrl+Y, Ctrl+Shift+Z'.");
        }

        return result;
    }

    /// <summary>
    /// Parses shortcuts and returns them in normalized form, one item per alternative.
    /// </summary>
    /// <param name="value">The shortcuts to parse.</param>
    /// <param name="result">The normalized shortcuts when parsing succeeds; otherwise an empty list.</param>
    /// <returns><c>true</c> if the value is a valid shortcut; otherwise <c>false</c>.</returns>
    public static bool TryParse(string? value, out IReadOnlyList<string> result)
    {
        result = Array.Empty<string>();

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var shortcuts = new List<string>();

        foreach (var alternative in SplitAlternatives(value))
        {
            var steps = new List<string>();

            foreach (var step in alternative.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var normalized = ParseStep(step);

                if (normalized == null)
                {
                    return false;
                }

                steps.Add(normalized);
            }

            if (steps.Count == 0)
            {
                return false;
            }

            var shortcut = string.Join(' ', steps);

            if (!shortcuts.Contains(shortcut, StringComparer.Ordinal))
            {
                shortcuts.Add(shortcut);
            }
        }

        result = shortcuts;

        return shortcuts.Count > 0;
    }

    /// <summary>
    /// Returns the labels of the keys of a shortcut as they are printed on the keyboard of the platform. The outer list has one item per step of a sequence, the inner list one label per key.
    /// On Apple devices modifiers are displayed as symbols and <c>Mod</c> as Command; elsewhere <c>Mod</c> is displayed as Ctrl.
    /// </summary>
    /// <param name="shortcut">A single shortcut, for example <c>Mod+Shift+K</c> or <c>G I</c>. When alternatives are specified the first one is used.</param>
    /// <param name="apple"><c>true</c> to format for Apple devices; otherwise <c>false</c>.</param>
    /// <returns>The key labels.</returns>
    public static IReadOnlyList<IReadOnlyList<string>> Format(string? shortcut, bool apple = false)
    {
        if (!TryParse(shortcut, out var parsed))
        {
            return Array.Empty<IReadOnlyList<string>>();
        }

        var result = new List<IReadOnlyList<string>>();

        foreach (var step in parsed[0].Split(' '))
        {
            var parts = SplitStep(step);
            var labels = new List<string>(parts.Count);

            for (var i = 0; i < parts.Count; i++)
            {
                labels.Add(i < parts.Count - 1 ? FormatModifier(parts[i], apple) : FormatKey(parts[i]));
            }

            result.Add(labels);
        }

        return result;
    }

    /// <summary>
    /// Returns the name of a key label produced by <see cref="Format" /> that is a symbol, for example <c>Command</c> for the Apple Command symbol. Returns <c>null</c> for labels that are already text.
    /// </summary>
    /// <param name="label">The key label.</param>
    /// <returns>The name of the key or <c>null</c>.</returns>
    public static string? GetSymbolName(string? label) => label switch
    {
        "⌘" => "Command",
        "⌃" => "Control",
        "⌥" => "Option",
        "⇧" => "Shift",
        "↑" => "Up",
        "↓" => "Down",
        "←" => "Left",
        "→" => "Right",
        _ => null
    };

    static string FormatModifier(string modifier, bool apple) => modifier switch
    {
        "Mod" => apple ? "⌘" : "Ctrl",
        "Meta" => apple ? "⌘" : "Win",
        "Ctrl" => apple ? "⌃" : "Ctrl",
        "Alt" => apple ? "⌥" : "Alt",
        "Shift" => apple ? "⇧" : "Shift",
        _ => modifier
    };

    static string FormatKey(string key) => key switch
    {
        "Escape" => "Esc",
        "Delete" => "Del",
        "Insert" => "Ins",
        "ArrowUp" => "↑",
        "ArrowDown" => "↓",
        "ArrowLeft" => "←",
        "ArrowRight" => "→",
        "PageUp" => "PgUp",
        "PageDown" => "PgDn",
        _ => key
    };

    static List<string> SplitStep(string step)
    {
        var parts = new List<string>();
        var start = 0;

        while (start < step.Length)
        {
            var plus = start + 1 < step.Length ? step.AsSpan(start + 1).IndexOf('+') : -1;

            if (plus >= 0)
            {
                plus += start + 1;
            }

            if (plus < 0 || plus == step.Length - 1 && step[plus - 1] == '+')
            {
                parts.Add(step.Substring(start));
                break;
            }

            parts.Add(step.Substring(start, plus - start));
            start = plus + 1;
        }

        return parts;
    }

    static IEnumerable<string> SplitAlternatives(string value)
    {
        var current = new StringBuilder();

        foreach (var c in value)
        {
            if (c == ',')
            {
                var text = current.ToString().TrimEnd();

                if (text.Length > 0 && text[^1] != '+')
                {
                    yield return text;
                    current.Clear();
                    continue;
                }
            }

            current.Append(c);
        }

        if (current.ToString().Trim().Length > 0)
        {
            yield return current.ToString();
        }
    }

    static string? ParseStep(string step)
    {
        var parts = SplitStep(step);

        if (parts.Count == 0)
        {
            return null;
        }

        var found = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < parts.Count - 1; i++)
        {
            if (!modifiers.TryGetValue(parts[i], out var modifier) || !found.Add(modifier))
            {
                return null;
            }
        }

        var key = parts[^1];

        if (key.Length == 0 || modifiers.ContainsKey(key))
        {
            return null;
        }

        if (keys.TryGetValue(key, out var name))
        {
            key = name;
        }
        else if (key.Length == 1)
        {
            key = key.ToUpperInvariant();
        }
        else if (IsFunctionKey(key))
        {
            key = key.ToUpperInvariant();
        }

        var builder = new StringBuilder();

        foreach (var modifier in modifierOrder)
        {
            if (found.Contains(modifier))
            {
                builder.Append(modifier).Append('+');
            }
        }

        return builder.Append(key).ToString();
    }

    static bool IsFunctionKey(string key)
    {
        return key.Length is 2 or 3 && (key[0] == 'f' || key[0] == 'F') && int.TryParse(key.AsSpan(1), out var number) && number is >= 1 and <= 24;
    }
}
