using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

using System;
using Xunit;

public class FormulaLexerTests
{
    [Fact]
    public void FormulaLexer_ShouldParseCellIdentifier()
    {
        var tokens = FormulaLexer.Scan("=A1");
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Equal(0, tokens[0].Start);
        Assert.Equal(1, tokens[0].End);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[1].Type);
        Assert.Equal("A1", tokens[1].Address.ToString());
        Assert.Equal(1, tokens[1].Start);
        Assert.Equal(3, tokens[1].End);
    }

    [Fact]
    public void FormulaLexer_ShouldParseSimpleFormula()
    {
        var tokens = FormulaLexer.Scan("=A1+b2");
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Equal(0, tokens[0].Start);
        Assert.Equal(1, tokens[0].End);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[1].Type);
        Assert.Equal("A1", tokens[1].Value);
        Assert.Equal(1, tokens[1].Start);
        Assert.Equal(3, tokens[1].End);
        Assert.Equal(FormulaTokenType.Plus, tokens[2].Type);
        Assert.Equal(3, tokens[2].Start);
        Assert.Equal(4, tokens[2].End);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[3].Type);
        Assert.Equal("b2", tokens[3].Value);
        Assert.Equal(4, tokens[3].Start);
        Assert.Equal(6, tokens[3].End);
    }

    [Fact]
    public void FormulaLexer_ShouldPreserveWhitespaceAsTrivia()
    {
        var tokens = FormulaLexer.Scan("= A1 + b2 ");

        // Check that whitespace is preserved as trivia
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Empty(tokens[0].LeadingTrivia);
        Assert.Single(tokens[0].TrailingTrivia);
        Assert.Equal(FormulaTokenTriviaKind.Whitespace, tokens[0].TrailingTrivia[0].Kind);
        Assert.Equal(" ", tokens[0].TrailingTrivia[0].Text);
        Assert.Equal(0, tokens[0].Start);
        Assert.Equal(2, tokens[0].End);

        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[1].Type);
        Assert.Empty(tokens[1].LeadingTrivia);
        Assert.Single(tokens[1].TrailingTrivia);
        Assert.Equal(FormulaTokenTriviaKind.Whitespace, tokens[1].TrailingTrivia[0].Kind);
        Assert.Equal(" ", tokens[1].TrailingTrivia[0].Text);
        Assert.Equal(2, tokens[1].Start);
        Assert.Equal(5, tokens[1].End);

        Assert.Equal(FormulaTokenType.Plus, tokens[2].Type);
        Assert.Empty(tokens[2].LeadingTrivia);
        Assert.Single(tokens[2].TrailingTrivia);
        Assert.Equal(FormulaTokenTriviaKind.Whitespace, tokens[2].TrailingTrivia[0].Kind);
        Assert.Equal(" ", tokens[2].TrailingTrivia[0].Text);
        Assert.Equal(5, tokens[2].Start);
        Assert.Equal(7, tokens[2].End);

        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[3].Type);
        Assert.Empty(tokens[3].LeadingTrivia);
        Assert.Single(tokens[3].TrailingTrivia);
        Assert.Equal(FormulaTokenTriviaKind.Whitespace, tokens[3].TrailingTrivia[0].Kind);
        Assert.Equal(" ", tokens[3].TrailingTrivia[0].Text);
        Assert.Equal(7, tokens[3].Start);
        Assert.Equal(10, tokens[3].End);
    }

    [Fact]
    public void FormulaLexer_ShouldPreserveMultipleWhitespaceAsTrivia()
    {
        var tokens = FormulaLexer.Scan("=  A1  +  b2  ");

        // Check that multiple whitespace characters are preserved
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Single(tokens[0].TrailingTrivia);
        Assert.Equal("  ", tokens[0].TrailingTrivia[0].Text);
        Assert.Equal(0, tokens[0].Start);
        Assert.Equal(3, tokens[0].End);

        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[1].Type);
        Assert.Single(tokens[1].TrailingTrivia);
        Assert.Equal("  ", tokens[1].TrailingTrivia[0].Text);
        Assert.Equal(3, tokens[1].Start);
        Assert.Equal(7, tokens[1].End);

        Assert.Equal(FormulaTokenType.Plus, tokens[2].Type);
        Assert.Single(tokens[2].TrailingTrivia);
        Assert.Equal("  ", tokens[2].TrailingTrivia[0].Text);
        Assert.Equal(7, tokens[2].Start);
        Assert.Equal(10, tokens[2].End);

        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[3].Type);
        Assert.Single(tokens[3].TrailingTrivia);
        Assert.Equal("  ", tokens[3].TrailingTrivia[0].Text);
        Assert.Equal(10, tokens[3].Start);
        Assert.Equal(14, tokens[3].End);
    }

    [Fact]
    public void FormulaLexer_ShouldPreserveLineEndingsAsTrivia()
    {
        var tokens = FormulaLexer.Scan("=A1\n+b2");

        // Check that line endings are preserved as trivia
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Empty(tokens[0].LeadingTrivia);
        Assert.Empty(tokens[0].TrailingTrivia);
        Assert.Equal(0, tokens[0].Start);
        Assert.Equal(1, tokens[0].End);

        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[1].Type);
        Assert.Empty(tokens[1].LeadingTrivia);
        Assert.Single(tokens[1].TrailingTrivia);
        Assert.Equal(FormulaTokenTriviaKind.EndOfLine, tokens[1].TrailingTrivia[0].Kind);
        Assert.Equal("\n", tokens[1].TrailingTrivia[0].Text);
        Assert.Equal(1, tokens[1].Start);
        Assert.Equal(4, tokens[1].End);

        Assert.Equal(FormulaTokenType.Plus, tokens[2].Type);
        Assert.Empty(tokens[2].LeadingTrivia);
        Assert.Empty(tokens[2].TrailingTrivia);
        Assert.Equal(4, tokens[2].Start);
        Assert.Equal(5, tokens[2].End);

        Assert.Equal(expected: FormulaTokenType.CellIdentifier, tokens[3].Type);
        Assert.Empty(tokens[3].LeadingTrivia);
        Assert.Empty(tokens[3].TrailingTrivia);
        Assert.Equal(5, tokens[3].Start);
        Assert.Equal(7, tokens[3].End);
    }

    [Fact]
    public void FormulaLexer_ShouldParseQuotedSheetReference()
    {
        var tokens = FormulaLexer.Scan("='Q1 Sales'!A1");
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[1].Type);
        Assert.Equal("Q1 Sales", tokens[1].Address.Worksheet);
        Assert.Equal("A1", tokens[1].Address.ToString());
    }

    [Fact]
    public void FormulaLexer_ShouldParseQuotedSheetRangeReference()
    {
        var tokens = FormulaLexer.Scan("=SUM('Q1 Sales'!B1:D1)");
        Assert.Equal(FormulaTokenType.Equals, tokens[0].Type);
        Assert.Equal(FormulaTokenType.Identifier, tokens[1].Type); // SUM
        Assert.Equal(FormulaTokenType.OpenParen, tokens[2].Type);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[3].Type);
        Assert.Equal("Q1 Sales", tokens[3].Address.Worksheet);
        Assert.Equal("B1", tokens[3].Address.ToString());
        Assert.Equal(FormulaTokenType.Colon, tokens[4].Type);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[5].Type);
        Assert.Equal("D1", tokens[5].Address.ToString());
    }

    [Theory]
    [InlineData("入荷実績")]
    [InlineData("Übersicht")]
    [InlineData("𠀋表")]
    public void FormulaLexer_ShouldParseUnquotedSheetReferenceOutsideAscii(string sheetName)
    {
        var tokens = FormulaLexer.Scan($"=SUM({sheetName}!$F$3:$F$524)");

        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[3].Type);
        Assert.Equal(sheetName, tokens[3].Address.Worksheet);
        Assert.Equal("$F$3", tokens[3].Address.ToString());
        Assert.Equal(FormulaTokenType.Colon, tokens[4].Type);
        Assert.Equal(FormulaTokenType.CellIdentifier, tokens[5].Type);
        Assert.Equal("$F$524", tokens[5].Address.ToString());
    }

    [Fact]
    public void FormulaLexer_ShouldParseDefinedNameOutsideAsciiAsIdentifier()
    {
        var tokens = FormulaLexer.Scan("=Größe*2");

        Assert.Equal(FormulaTokenType.Identifier, tokens[1].Type);
        Assert.Equal("Größe", tokens[1].Value);
        Assert.Equal(FormulaTokenType.Star, tokens[2].Type);
    }

    [Theory]
    [InlineData("Item #")]
    [InlineData("=A #")]
    [InlineData("#")]
    public void FormulaLexer_ShouldEmitEndToken_WhenScanStopsAtUnsupportedCharacter(string expression)
    {
        var tokens = FormulaLexer.Scan(expression, strict: false);

        Assert.Equal(FormulaTokenType.None, tokens[^1].Type);
    }

    [Theory]
    [InlineData("=A1\u00a0")]
    [InlineData("=A1#")]
    [InlineData("=A1@")]
    [InlineData("=1e")]
    [InlineData("=1.2.")]
    [InlineData("=0x")]
    [InlineData("=99999999999999999999")]
    public void FormulaLexer_ShouldScanToTheEnd_WhileTheFormulaIsTyped(string expression)
    {
        var tokens = FormulaLexer.Scan(expression, strict: false);

        Assert.Equal(FormulaTokenType.None, tokens[^1].Type);
        Assert.Equal(expression.Length, tokens[^1].End);
    }

    [Theory]
    [InlineData("=A1\u00a0+1", 1d)]
    [InlineData("=A1#", CellError.Name)]
    [InlineData("=1e", CellError.Name)]
    public void Formula_ShouldAcceptANonBreakingSpace_AndRejectIncompleteInput(string formula, object expected)
    {
        var sheet = new Workbook().AddSheet("Sheet1", 5, 5);
        sheet.Cells["B1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }
}