using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

using System;
using Xunit;

public class FormulaParserTests
{
    [Fact]
    public void FormulaParser_ShouldRequireEqualsAtStart()
    {
        var formula = "A1";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.Contains("Unexpected token", syntaxTree.Errors[0]);
    }

    [Fact]
    public void FormulaParser_ShouldParseNumberLiteral()
    {
        var formula = "=123";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<NumberLiteralSyntaxNode>(syntaxTree.Root);
        var numberNode = (NumberLiteralSyntaxNode)syntaxTree.Root;
        Assert.Equal(123, numberNode.Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseAdditionOfTwoNumberLiterals()
    {
        var formula = "=123+456";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<BinaryExpressionSyntaxNode>(syntaxTree.Root);
        var binaryNode = (BinaryExpressionSyntaxNode)syntaxTree.Root;
        Assert.Equal(BinaryOperator.Plus, binaryNode.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Left);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Right);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)binaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseAdditionOfMultipleNumberLiterals()
    {
        var formula = "=123+456+789";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Plus, binaryNode.Operator);
        Assert.IsType<BinaryExpressionSyntaxNode>(binaryNode.Left);
        var leftBinaryNode = (BinaryExpressionSyntaxNode)binaryNode.Left;
        Assert.Equal(BinaryOperator.Plus, leftBinaryNode.Operator);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)leftBinaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)leftBinaryNode.Right).Token.IntValue);
        Assert.Equal(789, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseSubtractionOfTwoNumberLiterals()
    {
        var formula = "=123-456";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Minus, binaryNode.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Left);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Right);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)binaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseUnaryNegativeNumber()
    {
        var formula = "=-123";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<UnaryExpressionSyntaxNode>(syntaxTree.Root);
        var unary = (UnaryExpressionSyntaxNode)syntaxTree.Root;
        Assert.Equal(UnaryOperator.Negate, unary.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(unary.Operand);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)unary.Operand).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseUnaryPlusNumber()
    {
        var formula = "=+123";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<UnaryExpressionSyntaxNode>(syntaxTree.Root);
        var unary = (UnaryExpressionSyntaxNode)syntaxTree.Root;
        Assert.Equal(UnaryOperator.Plus, unary.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(unary.Operand);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)unary.Operand).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseUnaryPlusInFunctionArgument()
    {
        var formula = "=LEFT(A1,+1)";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<FunctionSyntaxNode>(syntaxTree.Root);
        var fn = (FunctionSyntaxNode)syntaxTree.Root;
        Assert.Equal("LEFT", fn.Name);
        Assert.IsType<UnaryExpressionSyntaxNode>(fn.Arguments[1]);
    }

    [Fact]
    public void FormulaParser_ShouldParseMultipleUnaryOperators()
    {
        var formula = "=-+-+3";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        // Expect nested unary nodes: - ( + ( - ( + 3 ) ) )
        var node = syntaxTree.Root;
        Assert.IsType<UnaryExpressionSyntaxNode>(node);
        var u1 = (UnaryExpressionSyntaxNode)node; // '-'
        Assert.Equal(UnaryOperator.Negate, u1.Operator);
        Assert.IsType<UnaryExpressionSyntaxNode>(u1.Operand);
        var u2 = (UnaryExpressionSyntaxNode)u1.Operand; // '+'
        Assert.Equal(UnaryOperator.Plus, u2.Operator);
        Assert.IsType<UnaryExpressionSyntaxNode>(u2.Operand);
        var u3 = (UnaryExpressionSyntaxNode)u2.Operand; // '-'
        Assert.Equal(UnaryOperator.Negate, u3.Operator);
        Assert.IsType<UnaryExpressionSyntaxNode>(u3.Operand);
        var u4 = (UnaryExpressionSyntaxNode)u3.Operand; // '+'
        Assert.Equal(UnaryOperator.Plus, u4.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(u4.Operand);
        Assert.Equal(3, ((NumberLiteralSyntaxNode)u4.Operand).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseUnaryNegativeInFunctionArgument()
    {
        var formula = "=LEFT(A1,-1)";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<FunctionSyntaxNode>(syntaxTree.Root);
        var fn = (FunctionSyntaxNode)syntaxTree.Root;
        Assert.Equal("LEFT", fn.Name);
        Assert.Equal(2, fn.Arguments.Count);
        Assert.IsType<CellSyntaxNode>(fn.Arguments[0]);
        Assert.IsType<UnaryExpressionSyntaxNode>(fn.Arguments[1]);
    }

    [Fact]
    public void FormulaParser_ShouldParseSubtractionOfMultipleNumberLiterals()
    {
        var formula = "=123-456-789";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Minus, binaryNode.Operator);
        Assert.IsType<BinaryExpressionSyntaxNode>(binaryNode.Left);
        var leftBinaryNode = (BinaryExpressionSyntaxNode)binaryNode.Left;
        Assert.Equal(BinaryOperator.Minus, leftBinaryNode.Operator);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)leftBinaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)leftBinaryNode.Right).Token.IntValue);
        Assert.Equal(789, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseMultiplicationOfTwoNumberLiterals()
    {
        var formula = "=123*456";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Multiply, binaryNode.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Left);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Right);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)binaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParse_MultiplicationPrecedence()
    {
        var formula = "=123+456*789";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Plus, binaryNode.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Left);
        Assert.IsType<BinaryExpressionSyntaxNode>(binaryNode.Right);
        var rightBinaryNode = (BinaryExpressionSyntaxNode)binaryNode.Right;
        Assert.Equal(BinaryOperator.Multiply, rightBinaryNode.Operator);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)rightBinaryNode.Left).Token.IntValue);
        Assert.Equal(789, ((NumberLiteralSyntaxNode)rightBinaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseDivisionOfTwoNumberLiterals()
    {
        var formula = "=123/456";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Divide, binaryNode.Operator);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Left);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Right);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)binaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseParentheses()
    {
        var formula = "=(123+456)*789";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Multiply, binaryNode.Operator);
        Assert.IsType<BinaryExpressionSyntaxNode>(binaryNode.Left);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Right);
        var leftBinaryNode = (BinaryExpressionSyntaxNode)binaryNode.Left;
        Assert.Equal(789, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
        Assert.Equal(BinaryOperator.Plus, leftBinaryNode.Operator);
        Assert.Equal(123, ((NumberLiteralSyntaxNode)leftBinaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)leftBinaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseNestedParentheses()
    {
        var formula = "=((123+456)*789)/101112";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
        var binaryNode = (BinaryExpressionSyntaxNode)node;
        Assert.Equal(BinaryOperator.Divide, binaryNode.Operator);
        Assert.IsType<BinaryExpressionSyntaxNode>(binaryNode.Left);
        Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Right);
        var leftBinaryNode = (BinaryExpressionSyntaxNode)binaryNode.Left;
        Assert.Equal(101112, ((NumberLiteralSyntaxNode)binaryNode.Right).Token.IntValue);
        Assert.Equal(BinaryOperator.Multiply, leftBinaryNode.Operator);
        Assert.IsType<BinaryExpressionSyntaxNode>(leftBinaryNode.Left);
        var leftLeftBinaryNode = (BinaryExpressionSyntaxNode)leftBinaryNode.Left;
        Assert.Equal(123, ((NumberLiteralSyntaxNode)leftLeftBinaryNode.Left).Token.IntValue);
        Assert.Equal(456, ((NumberLiteralSyntaxNode)leftLeftBinaryNode.Right).Token.IntValue);
        Assert.Equal(789, ((NumberLiteralSyntaxNode)leftBinaryNode.Right).Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseCellIndentifer()
    {
        var formula = "=A1";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<CellSyntaxNode>(node);
        var cellIdentifierNode = (CellSyntaxNode)node;
        Assert.Equal("A1", cellIdentifierNode.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldParseSheetQualifiedCellIdentifier()
    {
        var formula = "=Worksheet2!C1";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<CellSyntaxNode>(node);
        var cellIdentifierNode = (CellSyntaxNode)node;
        Assert.Equal("C1", cellIdentifierNode.Token.Address.ToString());
        Assert.Equal("Worksheet2", cellIdentifierNode.Token.Address.Worksheet);
    }

    [Fact]
    public void FormulaParser_ShouldParseFunction()
    {
        var formula = "=SUM(A1,1)";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<FunctionSyntaxNode>(node);
        var functionNode = (FunctionSyntaxNode)node;
        Assert.Equal("SUM", functionNode.Name);
        Assert.Equal(2, functionNode.Arguments.Count);
        Assert.IsType<CellSyntaxNode>(functionNode.Arguments[0]);
        Assert.IsType<NumberLiteralSyntaxNode>(functionNode.Arguments[1]);

        var cellIdentifierNode = (CellSyntaxNode)functionNode.Arguments[0];
        Assert.Equal("A1", cellIdentifierNode.Token.Address.ToString());
        var numberLiteralNode = (NumberLiteralSyntaxNode)functionNode.Arguments[1];
        Assert.Equal(1, numberLiteralNode.Token.IntValue);
    }

    [Fact]
    public void FormulaParser_ShouldParseNestedFunctions()
    {
        var formula = "=SUM(A1,MAX(B1,C1))";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<FunctionSyntaxNode>(node);
        var functionNode = (FunctionSyntaxNode)node;
        Assert.Equal("SUM", functionNode.Name);
        Assert.Equal(2, functionNode.Arguments.Count);
        Assert.IsType<CellSyntaxNode>(functionNode.Arguments[0]);
        Assert.IsType<FunctionSyntaxNode>(functionNode.Arguments[1]);

        var cellIdentifierNode = (CellSyntaxNode)functionNode.Arguments[0];
        Assert.Equal("A1", cellIdentifierNode.Token.Address.ToString());

        var nestedFunctionNode = (FunctionSyntaxNode)functionNode.Arguments[1];
        Assert.Equal("MAX", nestedFunctionNode.Name);
        Assert.Equal(2, nestedFunctionNode.Arguments.Count);
        Assert.IsType<CellSyntaxNode>(nestedFunctionNode.Arguments[0]);
        Assert.IsType<CellSyntaxNode>(nestedFunctionNode.Arguments[1]);

        var firstCellIdentifierNode = (CellSyntaxNode)nestedFunctionNode.Arguments[0];
        var secondCellIdentifierNode = (CellSyntaxNode)nestedFunctionNode.Arguments[1];
        Assert.Equal("B1", firstCellIdentifierNode.Token.Address.ToString());
        Assert.Equal("C1", secondCellIdentifierNode.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldParseFunctionWithNoArguments()
    {
        var formula = "=SUM()";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<FunctionSyntaxNode>(node);
        var functionNode = (FunctionSyntaxNode)node;
        Assert.Equal("SUM", functionNode.Name);
        Assert.Empty(functionNode.Arguments);
    }

    [Fact]
    public void FormulaParser_ShouldParseCellRange()
    {
        var formula = "=A1:A2";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("A2", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldParseSheetQualifiedRange()
    {
        var formula = "=Worksheet2!A1:Worksheet2!B2";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("B2", rangeNode.End.Token.Address.ToString());
        Assert.Equal("Worksheet2", rangeNode.Start.Token.Address.Worksheet);
        Assert.Equal("Worksheet2", rangeNode.End.Token.Address.Worksheet);
    }

    [Fact]
    public void FormulaParser_ShouldParseCellRangeInFunction()
    {
        var formula = "=SUM(A1:A2)";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<FunctionSyntaxNode>(node);
        var functionNode = (FunctionSyntaxNode)node;
        Assert.Equal("SUM", functionNode.Name);
        Assert.Single(functionNode.Arguments);
        Assert.IsType<RangeSyntaxNode>(functionNode.Arguments[0]);
        var rangeNode = (RangeSyntaxNode)functionNode.Arguments[0];
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("A2", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldPutRangeCornersInOrder()
    {
        var formula = "=A2:A1";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("A2", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldHandleSingleCellRange()
    {
        var formula = "=A1:A1";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("A1", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldHandleMultiColumnRange()
    {
        var formula = "=A1:B1";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("B1", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldHandleMultiRowRange()
    {
        var formula = "=A1:A2";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("A2", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldHandleMultiCellRange()
    {
        var formula = "=A1:B2";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.IsType<RangeSyntaxNode>(node);
        var rangeNode = (RangeSyntaxNode)node;
        Assert.Equal("A1", rangeNode.Start.Token.Address.ToString());
        Assert.Equal("B2", rangeNode.End.Token.Address.ToString());
    }

    [Fact]
    public void FormulaParser_ShouldAddErrorOnInvalidFormula()
    {
        var formula = "A1"; // Missing equals sign
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.Contains("Unexpected token", syntaxTree.Errors[0]);
    }

    [Fact]
    public void FormulaParser_ShouldReturnPartialExpressionOnIncompleteExpression()
    {
        var formula = "=123+"; // Incomplete expression
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.IsType<BinaryExpressionSyntaxNode>(syntaxTree.Root);
        if (syntaxTree.Root is BinaryExpressionSyntaxNode binaryNode)
        {
            Assert.Equal(BinaryOperator.Plus, binaryNode.Operator);
            Assert.IsType<NumberLiteralSyntaxNode>(binaryNode.Left);
            Assert.Equal(123, ((NumberLiteralSyntaxNode)binaryNode.Left).Token.IntValue);
        }
    }

    [Fact]
    public void FormulaParser_ShouldAddErrorOnIncompleteExpression()
    {
        var formula = "=123+"; // Incomplete expression
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
    }

    [Fact]
    public void FormulaParser_ShouldReturnPartialFunctionOnMissingCloseParen()
    {
        var formula = "=SUM(A1"; // Missing closing parenthesis
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.IsType<FunctionSyntaxNode>(syntaxTree.Root);
        var functionNode = (FunctionSyntaxNode)syntaxTree.Root;
        Assert.Equal("SUM", functionNode.Name);
        Assert.Single(functionNode.Arguments);
        Assert.IsType<CellSyntaxNode>(functionNode.Arguments[0]);
    }

    [Fact]
    public void FormulaParser_ShouldAddErrorOnInvalidFunctionSyntax()
    {
        var formula = "=SUM(A1"; // Missing closing parenthesis
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
    }

    [Fact]
    public void FormulaParser_ShouldParseGroupedExpression()
    {
        var formula = "=(A1)"; // Parentheses without function name should parse as grouped expression
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors); // This should actually succeed as it's a valid grouped expression
        Assert.IsType<CellSyntaxNode>(syntaxTree.Root);
    }

    [Fact]
    public void FormulaParser_ShouldReturnPartialRangeOnIncompleteRange()
    {
        var formula = "=A1:"; // Incomplete range
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.NotNull(syntaxTree.Root);
    }

    [Fact]
    public void FormulaParser_ShouldAddErrorOnInvalidRange()
    {
        var formula = "=A1:"; // Incomplete range
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
    }

    [Fact]
    public void FormulaParser_ShouldHandleUnterminatedString()
    {
        var formula = "=\"hello"; // Unterminated string literal
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors); // Should succeed as lexer handles unterminated strings
        Assert.IsType<StringLiteralSyntaxNode>(syntaxTree.Root);
        var stringNode = (StringLiteralSyntaxNode)syntaxTree.Root;
        Assert.Equal("hello", stringNode.Token.Value);
    }

    [Fact]
    public void FormulaParser_ShouldHandleMissingOperand()
    {
        var formula = "=*5"; // Missing left operand
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors); // Should have errors
        Assert.NotNull(syntaxTree.Root);
    }

    [Fact]
    public void FormulaParser_ShouldReturnPartialExpressionOnUnbalancedParentheses()
    {
        var formula = "=(A1+B1"; // Missing closing parenthesis
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.IsType<BinaryExpressionSyntaxNode>(syntaxTree.Root); // Should return the binary expression inside
        var binaryNode = (BinaryExpressionSyntaxNode)syntaxTree.Root;
        Assert.Equal(BinaryOperator.Plus, binaryNode.Operator);
        Assert.IsType<CellSyntaxNode>(binaryNode.Left);
        Assert.IsType<CellSyntaxNode>(binaryNode.Right);
    }

    [Fact]
    public void FormulaParser_ShouldAddErrorOnUnbalancedParentheses()
    {
        var formula = "=(A1+B1"; // Missing closing parenthesis
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
    }

    [Fact]
    public void FormulaParser_ShouldReturnPartialFunctionOnIncompleteArguments()
    {
        var formula = "=SUM(A1,"; // Incomplete function arguments
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
        Assert.IsType<FunctionSyntaxNode>(syntaxTree.Root);
        var functionNode = (FunctionSyntaxNode)syntaxTree.Root;
        Assert.Equal("SUM", functionNode.Name);
        Assert.True(functionNode.Arguments.Count >= 1); // Should have at least the first argument
        Assert.IsType<CellSyntaxNode>(functionNode.Arguments[0]);
    }

    [Fact]
    public void FormulaParser_DefaultBehavior_ShouldStillWork()
    {
        // Test that default behavior still works as before
        var formula = "=123+456";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var node = syntaxTree.Root;
        Assert.NotNull(node);
        Assert.IsType<BinaryExpressionSyntaxNode>(node);
    }

    [Fact]
    public void FormulaParser_ShouldParseBooleanTrue()
    {
        var formula = "=TRUE";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<BooleanLiteralSyntaxNode>(syntaxTree.Root);
        var boolNode = (BooleanLiteralSyntaxNode)syntaxTree.Root;
        Assert.Equal("TRUE", boolNode.Token.Value);
    }

    [Fact]
    public void FormulaParser_ShouldParseBooleanFalse_Lowercase()
    {
        var formula = "=false";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<BooleanLiteralSyntaxNode>(syntaxTree.Root);
        var boolNode = (BooleanLiteralSyntaxNode)syntaxTree.Root;
        Assert.Equal("false", boolNode.Token.Value);
    }

    [Fact]
    public void FormulaParser_ShouldParseBooleanInFunction()
    {
        var formula = "=TEXTJOIN(\", \", TRUE, A1:A2)";
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.Empty(syntaxTree.Errors);
        var fn = Assert.IsType<FunctionSyntaxNode>(syntaxTree.Root);
        Assert.Equal("TEXTJOIN", fn.Name);
        Assert.IsType<BooleanLiteralSyntaxNode>(fn.Arguments[1]);
    }

    [Fact]
    public void FormulaParser_ShouldParse_Percent()
    {
        var syntaxTree = FormulaParser.Parse("=A1%");

        Assert.Empty(syntaxTree.Errors);
        Assert.Equal(UnaryOperator.Percent, Assert.IsType<UnaryExpressionSyntaxNode>(syntaxTree.Root).Operator);
    }

    [Theory]
    [InlineData("Item #")]
    [InlineData("=A #")]
    [InlineData("=SUM #")]
    [InlineData("=SUM(A1 #")]
    [InlineData("#")]
    public void FormulaParser_ShouldReportErrors_ForUnsupportedErrorLiteral(string formula)
    {
        var syntaxTree = FormulaParser.Parse(formula);
        Assert.NotEmpty(syntaxTree.Errors);
    }

    [Fact]
    public void FunctionStore_CreateFunctionHint_ShouldNotCrash_ForUnsupportedErrorLiteral()
    {
        var store = new FunctionStore();

        Assert.Null(store.CreateFunctionHint("Item #", 3));
    }

    // A recursive-descent parser grows the call stack one frame per nesting level. Without a
    // guard, a deeply nested formula from an untrusted source (e.g. a crafted cell in an imported
    // CSV or XLSX) overflows the stack and terminates the whole process, which a try/catch cannot
    // prevent. The parser must instead report a "too deep" error. 20000 levels is far past any
    // real formula and past the depth that overflowed a ~1 MB thread stack in practice.

    [Theory]
    [InlineData(20000)]
    public void FormulaParser_ShouldNotOverflow_OnDeeplyNestedParentheses(int depth)
    {
        var formula = "=" + new string('(', depth) + "1" + new string(')', depth);

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.Contains("Formula nesting is too deep.", syntaxTree.Errors);
    }

    [Theory]
    [InlineData(20000)]
    public void FormulaParser_ShouldNotOverflow_OnDeeplyNestedUnarySigns(int depth)
    {
        var formula = "=" + new string('-', depth) + "1";

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.Contains("Formula nesting is too deep.", syntaxTree.Errors);
    }

    [Theory]
    [InlineData(20000)]
    public void FormulaParser_ShouldNotOverflow_OnDeeplyNestedFunctionCalls(int depth)
    {
        var formula = "=" + string.Concat(System.Linq.Enumerable.Repeat("SUM(", depth))
            + "1" + new string(')', depth);

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.Contains("Formula nesting is too deep.", syntaxTree.Errors);
    }

    [Fact]
    public void FormulaParser_ShouldReportTooDeepOnlyOnce()
    {
        var formula = "=" + new string('(', 20000) + "1" + new string(')', 20000);

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.Single(syntaxTree.Errors);
        Assert.Equal("Formula nesting is too deep.", syntaxTree.Errors[0]);
    }

    // Operator chains and repeated postfix percent are parsed in loops, not by recursion, but
    // still build a tree as deep as the chain. Such a tree is reported as too deep and replaced
    // with a single node, so nothing that walks it later recurses once per level.

    [Theory]
    [InlineData("+1")]
    [InlineData("&1")]
    [InlineData("=1")]
    [InlineData("*1")]
    [InlineData("^1")]
    [InlineData("%")]
    public void FormulaParser_ShouldRejectChainDeeperThanMaxDepth(string link)
    {
        var formula = "=1" + string.Concat(System.Linq.Enumerable.Repeat(link, FormulaParser.MaxDepth + 1));

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.Single(syntaxTree.Errors);
        Assert.Equal("Formula nesting is too deep.", syntaxTree.Errors[0]);
        Assert.IsType<ErrorLiteralSyntaxNode>(syntaxTree.Root);
    }

    [Fact]
    public void FormulaParser_ShouldReplaceRootWhenNestingIsTooDeep()
    {
        var formula = "=" + new string('(', 20000) + "1" + new string(')', 20000);

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.IsType<ErrorLiteralSyntaxNode>(syntaxTree.Root);
    }

    [Fact]
    public void FormulaParser_ShouldParseAndEvaluateLongChainWithinMaxDepth()
    {
        var formula = "=1" + string.Concat(System.Linq.Enumerable.Repeat("+1", 500));

        Assert.Empty(FormulaParser.Parse(formula).Errors);

        var sheet = new Workbook().AddSheet("Sheet1", 10, 10);
        sheet.Cells["A1"].Formula = formula;

        Assert.Equal(501d, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void Worksheet_ShouldNotOverflow_OnFormulaChainDeeperThanMaxDepth()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 10, 10);
        sheet.Cells["A1"].Value = 1;

        sheet.Cells["B1"].Formula = "=A1" + string.Concat(System.Linq.Enumerable.Repeat("+A1", 20000));
        sheet.InsertRow(0, 1);

        Assert.NotEqual(20001d, sheet.Cells["B2"].Value);
    }

    [Fact]
    public void FormulaParser_ShouldStillParseModeratelyNestedFormula()
    {
        // Ordinary nesting must keep parsing without the guard tripping.
        var formula = "=" + new string('(', 50) + "1+2" + new string(')', 50);

        var syntaxTree = FormulaParser.Parse(formula);

        Assert.Empty(syntaxTree.Errors);
        Assert.IsType<BinaryExpressionSyntaxNode>(syntaxTree.Root);
    }
}