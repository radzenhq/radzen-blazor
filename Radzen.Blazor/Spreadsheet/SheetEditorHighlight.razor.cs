using System;
using Microsoft.AspNetCore.Components;
using System.Collections.Generic;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable
/// <summary>
/// Represents a syntax highlighting component for spreadsheet formulas.
/// </summary>
public partial class SheetEditorHighlight : ComponentBase
{
    /// <summary>
    /// Gets or sets the value to be syntax highlighted.
    /// </summary>
    [Parameter]
    public string? Value { get; set; }

    private List<HighlightToken> GetHighlightTokens()
    {
        if (string.IsNullOrEmpty(Value) || !Value.StartsWith('=', StringComparison.Ordinal))
        {
            return [new() { Text = Value, Class = "rz-default-highlight" }];
        }

        var tokens = FormulaLexer.Scan(Value, strict: false);
        var highlightTokens = new List<HighlightToken>();
        int refCount = 0;

        foreach (var token in tokens)
        {
            foreach (var trivia in token.LeadingTrivia)
            {
                highlightTokens.Add(new (){ Text = trivia.Text, Class = "rz-default-highlight" });
            }

            if (token.Type != FormulaTokenType.Whitespace)
            {
                var highlightToken = new HighlightToken
                {
                    // Use the raw lexed text so the highlight overlay aligns with the input and
                    // keeps a cross-sheet reference's worksheet prefix (Address.ToString() drops it).
                    Text = FormulaLexer.GetText(Value, token),
                    Class = GetTokenClassName(token.Type),
                    Style = GetTokenStyle(token.Type, refCount)
                };

                if (IsReference(token.Type))
                {
                    refCount++;
                }

                highlightTokens.Add(highlightToken);
            }

            foreach (var trivia in token.TrailingTrivia)
            {
                highlightTokens.Add(new () { Text = trivia.Text, Class = "rz-default-highlight" });
            }
        }

        return highlightTokens;
    }

    private static string GetTokenClassName(FormulaTokenType tokenType)
    {
        return tokenType switch
        {
            FormulaTokenType.NumericLiteral => "rz-number-highlight",
            FormulaTokenType.StringLiteral => "rz-string-highlight",
            FormulaTokenType.CellIdentifier or FormulaTokenType.ColumnIdentifier or FormulaTokenType.RowIdentifier => "rz-cell-highlight",
            FormulaTokenType.Identifier => "rz-function-highlight",
            FormulaTokenType.Plus or FormulaTokenType.Minus or FormulaTokenType.Star or FormulaTokenType.Slash or FormulaTokenType.Caret or FormulaTokenType.Percent or FormulaTokenType.Ampersand
                or FormulaTokenType.Equals or FormulaTokenType.EqualsGreaterThan or FormulaTokenType.LessThanGreaterThan
                or FormulaTokenType.LessThan or FormulaTokenType.LessThanOrEqual or FormulaTokenType.GreaterThan or FormulaTokenType.GreaterThanOrEqual
                or FormulaTokenType.OpenParen or FormulaTokenType.CloseParen or FormulaTokenType.Comma or FormulaTokenType.Colon => "rz-operator-highlight",
            _ => "rz-default-highlight"
        };
    }

    private static string? GetTokenStyle(FormulaTokenType tokenType, int refCount)
    {
        if (IsReference(tokenType))
        {
            var colorIndex = (refCount % 5) + 1;
            return $"color:var(--rz-series-{colorIndex})";
        }

        return null;
    }

    private static bool IsReference(FormulaTokenType tokenType) =>
        tokenType is FormulaTokenType.CellIdentifier or FormulaTokenType.ColumnIdentifier or FormulaTokenType.RowIdentifier;

    class HighlightToken
    {
        public string? Text { get; set; }
        public string? Class { get; set; }
        public string? Style { get; set; }
    }
}
