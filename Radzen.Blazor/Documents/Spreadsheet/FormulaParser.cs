using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Radzen.Documents.Spreadsheet;
#nullable enable

internal interface IFormulaSyntaxNodeVisitor
{
    void VisitNumberLiteral(NumberLiteralSyntaxNode numberLiteralSyntaxNode);
    void VisitStringLiteral(StringLiteralSyntaxNode stringLiteralSyntaxNode);
    void VisitBooleanLiteral(BooleanLiteralSyntaxNode booleanLiteralSyntaxNode);
    void VisitErrorLiteral(ErrorLiteralSyntaxNode errorLiteralSyntaxNode);
    void VisitBinaryExpression(BinaryExpressionSyntaxNode binaryExpressionSyntaxNode);
    void VisitUnaryExpression(UnaryExpressionSyntaxNode unaryExpressionSyntaxNode);
    void VisitCell(CellSyntaxNode cellSyntaxNode);
    void VisitFunction(FunctionSyntaxNode functionSyntaxNode);
    void VisitRange(RangeSyntaxNode rangeSyntaxNode);
    void VisitName(NameSyntaxNode nameSyntaxNode);
    void VisitEmptyArgument(EmptyArgumentSyntaxNode emptyArgumentSyntaxNode);
    void VisitStructuredReference(StructuredReferenceSyntaxNode structuredReferenceSyntaxNode);
}

internal class FormulaSyntaxTree(FormulaSyntaxNode root, List<string> errors)
{
    public FormulaSyntaxNode Root { get; } = root;

    public List<FormulaSyntaxNode> Find(Func<FormulaSyntaxNode, bool> predicate)
    {
        return Root.Find(predicate);
    }

    public IReadOnlyList<string> Errors => errors;
}

internal abstract class FormulaSyntaxNode(FormulaToken token)
{
    public FormulaToken Token { get; } = token;

    public abstract void Accept(IFormulaSyntaxNodeVisitor visitor);

    public List<FormulaSyntaxNode> Find(Func<FormulaSyntaxNode, bool> predicate)
    {
        var results = new List<FormulaSyntaxNode>();

        if (predicate(this))
        {
            results.Add(this);
        }

        var visitor = new FindVisitor(predicate, results);

        Accept(visitor);

        return results;
    }
}

abstract class FormulaSyntaxNodeVisitorBase : IFormulaSyntaxNodeVisitor
{
    public virtual void VisitNumberLiteral(NumberLiteralSyntaxNode numberLiteralSyntaxNode)
    {
        Visit(numberLiteralSyntaxNode);
    }

    public virtual void VisitStringLiteral(StringLiteralSyntaxNode stringLiteralSyntaxNode)
    {
        Visit(stringLiteralSyntaxNode);
    }

    public virtual void VisitBooleanLiteral(BooleanLiteralSyntaxNode booleanLiteralSyntaxNode)
    {
        Visit(booleanLiteralSyntaxNode);
    }

    public virtual void VisitErrorLiteral(ErrorLiteralSyntaxNode errorLiteralSyntaxNode)
    {
        Visit(errorLiteralSyntaxNode);
    }

    public virtual void VisitBinaryExpression(BinaryExpressionSyntaxNode binaryExpressionSyntaxNode)
    {
        binaryExpressionSyntaxNode.Left.Accept(this);
        binaryExpressionSyntaxNode.Right.Accept(this);

        Visit(binaryExpressionSyntaxNode);
    }

    public virtual void VisitUnaryExpression(UnaryExpressionSyntaxNode unaryExpressionSyntaxNode)
    {
        unaryExpressionSyntaxNode.Operand.Accept(this);
        Visit(unaryExpressionSyntaxNode);
    }

    public virtual void VisitCell(CellSyntaxNode cellSyntaxNode)
    {
        Visit(cellSyntaxNode);
    }

    public virtual void VisitFunction(FunctionSyntaxNode functionSyntaxNode)
    {
        foreach (var argument in functionSyntaxNode.Arguments)
        {
            argument.Accept(this);
        }

        Visit(functionSyntaxNode);
    }

    public virtual void VisitRange(RangeSyntaxNode rangeSyntaxNode)
    {
        rangeSyntaxNode.Start.Accept(this);
        rangeSyntaxNode.End.Accept(this);

        Visit(rangeSyntaxNode);
    }

    public virtual void VisitStructuredReference(StructuredReferenceSyntaxNode structuredReferenceSyntaxNode)
    {
        Visit(structuredReferenceSyntaxNode);
    }

    public virtual void VisitName(NameSyntaxNode nameSyntaxNode)
    {
        Visit(nameSyntaxNode);
    }

    public virtual void VisitEmptyArgument(EmptyArgumentSyntaxNode emptyArgumentSyntaxNode)
    {
        Visit(emptyArgumentSyntaxNode);
    }

    protected virtual void Visit(FormulaSyntaxNode node)
    {
    }
}

internal class FindVisitor(Func<FormulaSyntaxNode, bool> predicate, List<FormulaSyntaxNode> results) : FormulaSyntaxNodeVisitorBase
{
    protected override void Visit(FormulaSyntaxNode node)
    {
        if (predicate(node))
        {
            results.Add(node);
        }
    }
}

internal enum BinaryOperator
{
    Plus,
    Minus,
    Multiply,
    Divide,
    Power,
    Concat,
    Equals,
    NotEquals,
    LessThan,
    LessThanOrEqual,
    GreaterThan,
    GreaterThanOrEqual,
}

internal enum UnaryOperator
{
    Negate,
    Plus,
    Percent,
}

static class FormulaTokenTypeExtensions
{
    public static BinaryOperator ToBinaryOperator(this FormulaTokenType tokenType)
    {
        return tokenType switch
        {
            FormulaTokenType.Plus => BinaryOperator.Plus,
            FormulaTokenType.Minus => BinaryOperator.Minus,
            FormulaTokenType.Star => BinaryOperator.Multiply,
            FormulaTokenType.Slash => BinaryOperator.Divide,
            FormulaTokenType.Caret => BinaryOperator.Power,
            FormulaTokenType.Ampersand => BinaryOperator.Concat,
            FormulaTokenType.Equals => BinaryOperator.Equals,
            FormulaTokenType.EqualsGreaterThan => BinaryOperator.GreaterThanOrEqual,
            FormulaTokenType.LessThanGreaterThan => BinaryOperator.NotEquals,
            FormulaTokenType.LessThan => BinaryOperator.LessThan,
            FormulaTokenType.LessThanOrEqual => BinaryOperator.LessThanOrEqual,
            FormulaTokenType.GreaterThan => BinaryOperator.GreaterThan,
            FormulaTokenType.GreaterThanOrEqual => BinaryOperator.GreaterThanOrEqual,
            _ => throw new ArgumentOutOfRangeException(nameof(tokenType), tokenType, null)
        };
    }
}

internal class BinaryExpressionSyntaxNode(FormulaToken token, FormulaSyntaxNode left, FormulaSyntaxNode right, BinaryOperator @operator) : FormulaSyntaxNode(token) 
{
    public FormulaSyntaxNode Left { get; } = left;
    public BinaryOperator Operator { get; } = @operator;
    public FormulaSyntaxNode Right { get; } = right;

    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitBinaryExpression(this);
    }
}

internal class NumberLiteralSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitNumberLiteral(this);
    }
}

internal class StringLiteralSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitStringLiteral(this);
    }
}

internal class BooleanLiteralSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitBooleanLiteral(this);
    }
}

internal class UnaryExpressionSyntaxNode(FormulaToken token, FormulaSyntaxNode operand, UnaryOperator @operator) : FormulaSyntaxNode(token)
{
    public FormulaSyntaxNode Operand { get; } = operand;
    public UnaryOperator Operator { get; } = @operator;

    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitUnaryExpression(this);
    }
}

internal class ErrorLiteralSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitErrorLiteral(this);
    }
}

internal class EmptyArgumentSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitEmptyArgument(this);
    }
}

internal class FunctionSyntaxNode(FormulaToken token, FormulaToken openParenToken, FormulaToken closeParenToken, List<FormulaSyntaxNode> arguments) : FormulaSyntaxNode(token)
{
    public string Name { get; } = token.Value;

    public FormulaToken OpenParenToken => openParenToken;

    public FormulaToken CloseParenToken => closeParenToken;

    public List<FormulaSyntaxNode> Arguments { get; } = arguments;

    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitFunction(this);
    }

    public bool IsInside(int position)
    {
        return position > Token.Start && position <= CloseParenToken.Start;
    }

    public int GetArgumentIndexAtPosition(int position)
    {
        if (position > CloseParenToken.Start)
        {
            return -1;
        }

        if (position < OpenParenToken.Start)
        {
            return -1;
        }

        if (Arguments.Count == 0)
        {
            return -1;
        }

        if (position < Arguments[0].Token.Start)
        {
            return -1;
        }

        for (int i = Arguments.Count - 1; i >= 0; i--)
        {
            if (position >= Arguments[i].Token.Start)
            {
                return i;
            }
        }

        return -1;
    }
}

internal class NameSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public string Name { get; } = token.Value;

    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitName(this);
    }
}

internal class StructuredReferenceSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public StructuredReference Reference { get; } = token.StructuredReference!;

    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitStructuredReference(this);
    }
}

internal class CellSyntaxNode(FormulaToken token) : FormulaSyntaxNode(token)
{
    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitCell(this);
    }
}

internal enum RangeKind
{
    Cells,
    Columns,
    Rows,
}

internal class RangeSyntaxNode(FormulaToken token, CellSyntaxNode start, CellSyntaxNode end, RangeKind kind = RangeKind.Cells) : FormulaSyntaxNode(token)
{
    public CellSyntaxNode Start { get; } = start;
    public CellSyntaxNode End { get; } = end;
    public RangeKind Kind { get; } = kind;

    public override void Accept(IFormulaSyntaxNodeVisitor visitor)
    {
        visitor.VisitRange(this);
    }
}

internal class FormulaParser
{
    private int position;
    private readonly List<FormulaToken> tokens;
    private readonly List<string> errors = [];
    private bool isTooDeep;

    private FormulaParser(string expression) : this(FormulaLexer.Scan(expression, false))
    {
    }

    private FormulaParser(List<FormulaToken> tokens)
    {
        this.tokens = tokens;
    }

    public static FormulaSyntaxTree Parse(List<FormulaToken> tokens)
    {
        var parser = new FormulaParser(tokens);
        return parser.Parse();
    }

    public static FormulaSyntaxTree Parse(string expression)
    {
        var parser = new FormulaParser(expression);
        return parser.Parse();
    }

    private FormulaSyntaxTree Parse()
    {
        Expect(FormulaTokenType.Equals);

        var node = ParseExpression();
        
        Expect(FormulaTokenType.None);

        // Operator chains such as "=1+1+1+..." and repeated postfix "%" are built in loops, so
        // the stack guard in ParseUnary does not see them, yet they produce a tree as deep as
        // the chain is long. Everything that walks the tree (evaluation, dependencies, rewriting,
        // Find) recurses once per level, so a tree that is too deep is replaced with a single
        // placeholder node and reported as an error.
        if (isTooDeep || IsDeeperThan(node, MaxDepth))
        {
            if (!isTooDeep)
            {
                errors.Add(TooDeepError);
            }

            node = new ErrorLiteralSyntaxNode(new FormulaToken(FormulaTokenType.ErrorLiteral, string.Empty));
        }

        return new FormulaSyntaxTree(node, errors);
    }

    internal const int MaxDepth = 1024;

    private const string TooDeepError = "Formula nesting is too deep.";

    // Iterative on purpose: it runs on trees that are too deep to walk recursively.
    private static bool IsDeeperThan(FormulaSyntaxNode root, int maxDepth)
    {
        var pending = new Stack<(FormulaSyntaxNode Node, int Depth)>();
        pending.Push((root, 1));

        while (pending.Count > 0)
        {
            var (node, depth) = pending.Pop();

            if (depth > maxDepth)
            {
                return true;
            }

            switch (node)
            {
                case BinaryExpressionSyntaxNode binary:
                    pending.Push((binary.Left, depth + 1));
                    pending.Push((binary.Right, depth + 1));
                    break;
                case UnaryExpressionSyntaxNode unary:
                    pending.Push((unary.Operand, depth + 1));
                    break;
                case FunctionSyntaxNode function:
                    foreach (var argument in function.Arguments)
                    {
                        pending.Push((argument, depth + 1));
                    }
                    break;
            }
        }

        return false;
    }

    private FormulaSyntaxNode ParseExpression()
    {
        var left = ParseComparison();

        return left;
    }

    private FormulaSyntaxNode ParseComparison()
    {
        var left = ParseConcatenation();

        while (Peek().Type is FormulaTokenType.Equals or FormulaTokenType.EqualsGreaterThan or
               FormulaTokenType.LessThanGreaterThan or
               FormulaTokenType.LessThan or FormulaTokenType.LessThanOrEqual or
               FormulaTokenType.GreaterThan or FormulaTokenType.GreaterThanOrEqual)
        {
            var token = tokens[position];
            Advance(1);
            left = new BinaryExpressionSyntaxNode(token, left, ParseConcatenation(), token.Type.ToBinaryOperator());
        }

        return left;
    }

    private FormulaSyntaxNode ParseConcatenation()
    {
        var left = ParseArithmetic();

        while (Peek().Type is FormulaTokenType.Ampersand)
        {
            var token = tokens[position];
            Advance(1);
            left = new BinaryExpressionSyntaxNode(token, left, ParseArithmetic(), token.Type.ToBinaryOperator());
        }

        return left;
    }

    private FormulaSyntaxNode ParseArithmetic()
    {
        var left = ParseTerm();

        while (Peek().Type is FormulaTokenType.Plus or FormulaTokenType.Minus)
        {
            var token = tokens[position];
            Advance(1);
            left = new BinaryExpressionSyntaxNode(token, left, ParseTerm(), token.Type.ToBinaryOperator());
        }

        return left;
    }

    private FormulaSyntaxNode ParseTerm()
    {
        var left = ParsePower();

        while (Peek().Type is FormulaTokenType.Star or FormulaTokenType.Slash)
        {
            var token = Peek();
            Advance(1);
            left = new BinaryExpressionSyntaxNode(token, left, ParsePower(), token.Type.ToBinaryOperator());
        }

        return left;
    }

    private FormulaSyntaxNode ParsePower()
    {
        var left = ParseUnary();

        while (Peek().Type is FormulaTokenType.Caret)
        {
            var token = Peek();
            Advance(1);
            left = new BinaryExpressionSyntaxNode(token, left, ParseUnary(), token.Type.ToBinaryOperator());
        }

        return left;
    }

    private FormulaSyntaxNode ParseUnary()
    {
        // The parser is recursive descent: parentheses, unary signs and function arguments all
        // recurse through ParseUnary, so deeply nested input such as "=((((...))))", "=----...1"
        // or "=SUM(SUM(...))" grows the call stack one frame per nesting level. Guarding here
        // bounds every recursion path against the remaining stack, so untrusted formulas (e.g. a
        // crafted cell in an imported CSV or XLSX) report an error instead of overflowing the
        // stack and terminating the process. Mirrors ExpressionParser's stack guard.
        if (isTooDeep || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            if (!isTooDeep)
            {
                isTooDeep = true;
                errors.Add(TooDeepError);
            }

            // Stop descending and consume the remaining tokens so enclosing frames unwind
            // without re-entering the recursion; the top-level Expect(None) then succeeds.
            position = tokens.Count;
            return new ErrorLiteralSyntaxNode(Peek());
        }

        var token = Peek();

        if (token.Type == FormulaTokenType.Minus)
        {
            Advance(1);
            var operand = ParseUnary();
            return new UnaryExpressionSyntaxNode(token, operand, UnaryOperator.Negate);
        }

        if (token.Type == FormulaTokenType.Plus)
        {
            Advance(1);
            var operand = ParseUnary();
            return new UnaryExpressionSyntaxNode(token, operand, UnaryOperator.Plus);
        }

        return ParsePercent();
    }

    private FormulaSyntaxNode ParsePercent()
    {
        var node = ParseFactor();

        while (Peek().Type is FormulaTokenType.Percent)
        {
            var token = Peek();
            Advance(1);
            node = new UnaryExpressionSyntaxNode(token, node, UnaryOperator.Percent);
        }

        return node;
    }

    private FormulaSyntaxNode ParseFactor()
    {
        var token = Peek();

        if (token.Type == FormulaTokenType.OpenParen)
        {
            Advance(1);
            var expr = ParseExpression();
            Expect(FormulaTokenType.CloseParen);
            return expr;
        }

        if (token.Type == FormulaTokenType.Identifier)
        {
            return ParseFunctionCallOrName();
        }

        if (token.Type == FormulaTokenType.StructuredReference)
        {
            Advance(1);
            return new StructuredReferenceSyntaxNode(token);
        }

        if (token.Type == FormulaTokenType.BooleanLiteral)
        {
            Advance(1);
            return new BooleanLiteralSyntaxNode(token);
        }

        if (token.Type == FormulaTokenType.CellIdentifier)
        {
            Advance(1);
            var start = new CellSyntaxNode(token);

            if (Peek().Type == FormulaTokenType.Colon)
            {
                Advance(1);
                var endToken = Expect(FormulaTokenType.CellIdentifier);
                var first = token.Address;
                var second = endToken.Address;
                var (top, bottom) = first.Row <= second.Row ? (first, second) : (second, first);
                var (left, right) = first.Column <= second.Column ? (first, second) : (second, first);

                static CellRef Corner(CellRef row, CellRef column, string? worksheet) =>
                    new(row.Row, column.Column) { IsRowAbsolute = row.IsRowAbsolute, IsColumnAbsolute = column.IsColumnAbsolute, Worksheet = worksheet };

                return new RangeSyntaxNode(token,
                    new CellSyntaxNode(WithAddress(token, Corner(top, left, first.Worksheet ?? second.Worksheet))),
                    new CellSyntaxNode(WithAddress(endToken, Corner(bottom, right, second.Worksheet ?? first.Worksheet))));
            }

            return start;
        }

        if (token.Type is FormulaTokenType.ColumnIdentifier or FormulaTokenType.RowIdentifier)
        {
            return ParseColumnOrRowRange();
        }

        if (token.Type == FormulaTokenType.StringLiteral)
        {
            Advance(1);
            return new StringLiteralSyntaxNode(token);
        }

        if (token.Type == FormulaTokenType.ErrorLiteral)
        {
            Advance(1);
            return new ErrorLiteralSyntaxNode(token);
        }

        return ParseNumberLiteral();
    }

    private RangeSyntaxNode ParseColumnOrRowRange()
    {
        var startToken = Peek();
        Advance(1);
        Expect(FormulaTokenType.Colon);
        var endToken = Expect(startToken.Type);

        var start = startToken.Address;
        var end = endToken.Address;
        var startWorksheet = start.Worksheet ?? end.Worksheet;
        var endWorksheet = end.Worksheet ?? start.Worksheet;

        if (startToken.Type == FormulaTokenType.ColumnIdentifier)
        {
            if (start.Column > end.Column)
            {
                (start, end, startWorksheet, endWorksheet) = (end, start, endWorksheet, startWorksheet);
            }

            return new RangeSyntaxNode(startToken,
                new CellSyntaxNode(WithAddress(startToken, new CellRef(0, start.Column) { IsColumnAbsolute = start.IsColumnAbsolute, Worksheet = startWorksheet })),
                new CellSyntaxNode(WithAddress(endToken, new CellRef(Worksheet.MaxRows - 1, end.Column) { IsColumnAbsolute = end.IsColumnAbsolute, Worksheet = endWorksheet })),
                RangeKind.Columns);
        }

        if (start.Row > end.Row)
        {
            (start, end, startWorksheet, endWorksheet) = (end, start, endWorksheet, startWorksheet);
        }

        return new RangeSyntaxNode(startToken,
            new CellSyntaxNode(WithAddress(startToken, new CellRef(start.Row, 0) { IsRowAbsolute = start.IsRowAbsolute, Worksheet = startWorksheet })),
            new CellSyntaxNode(WithAddress(endToken, new CellRef(end.Row, Worksheet.MaxColumns - 1) { IsRowAbsolute = end.IsRowAbsolute, Worksheet = endWorksheet })),
            RangeKind.Rows);
    }

    private static FormulaToken WithAddress(FormulaToken token, CellRef address) =>
        new(token.Type, token.Value) { Address = address, Start = token.Start, End = token.End };

    private FormulaSyntaxNode ParseFunctionCallOrName()
    {
        var token = Expect(FormulaTokenType.Identifier);

        // Support dotted function names (STDEV.S, MODE.SNGL, RANK.EQ): the lexer splits them into
        // Identifier '.' Identifier, so re-join into one name token spanning both so the registry resolves them.
        while (Peek().Type == FormulaTokenType.Dot && Peek(1).Type == FormulaTokenType.Identifier)
        {
            Advance(1);
            var suffix = Expect(FormulaTokenType.Identifier);
            token = new FormulaToken(FormulaTokenType.Identifier, $"{token.Value}.{suffix.Value}")
            {
                Start = token.Start,
                End = suffix.End
            };
        }

        if (Peek().Type != FormulaTokenType.OpenParen)
        {
            return new NameSyntaxNode(token);
        }

        var openParenToken = Expect(FormulaTokenType.OpenParen);

        var arguments = new List<FormulaSyntaxNode>();

        if (Peek().Type != FormulaTokenType.CloseParen)
        {
            arguments.Add(ParseArgument());

            while (Peek().Type == FormulaTokenType.Comma)
            {
                Advance(1);
                arguments.Add(ParseArgument());
            }
        }

        var closeParenToken = Expect(FormulaTokenType.CloseParen);

        return new FunctionSyntaxNode(token, openParenToken, closeParenToken, arguments);
    }

    private FormulaSyntaxNode ParseArgument()
    {
        var next = Peek();

        if (next.Type is FormulaTokenType.Comma or FormulaTokenType.CloseParen)
        {
            return new EmptyArgumentSyntaxNode(new FormulaToken(FormulaTokenType.None, string.Empty) { Start = next.Start, End = next.Start });
        }

        return ParseExpression();
    }

    private FormulaSyntaxNode ParseNumberLiteral()
    {
        var token = Expect(FormulaTokenType.NumericLiteral);

        return new NumberLiteralSyntaxNode(token);
    }

    FormulaToken Expect(FormulaTokenType type)
    {
        var token = Peek();

        if (token.Type == type)
        {
            Advance(1);
            return token;
        }

        // Once nesting was capped the remaining tokens are left unconsumed, so every enclosing
        // frame that expects a closing token would add a spurious error as it unwinds. Keep the
        // single "too deep" error instead of flooding the list.
        if (!isTooDeep)
        {
            errors.Add($"Unexpected token: {token.Type}. Expected: {type}");
        }

        return new FormulaToken(type, string.Empty) { Start = token.Start, End = token.End };
    }

    private void Advance(int count)
    {
        position += count;
    }

    private FormulaToken Peek(int offset = 0)
    {
        if (position + offset >= tokens.Count)
        {
            var last = tokens[^1];

            return last.Type == FormulaTokenType.None
                ? last
                : new FormulaToken(FormulaTokenType.None, string.Empty) { Start = last.End, End = last.End };
        }

        return tokens[position + offset];
    }
}