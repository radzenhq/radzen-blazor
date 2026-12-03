using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

/// <summary>
/// Represents errors that can occur during formula evaluation in a spreadsheet.
/// </summary>
public enum CellError
{
    /// <summary>
    /// Indicates a value error, such as type mismatch or invalid argument.
    /// </summary>
    Value,  // #VALUE! - Type mismatch or invalid argument
    /// <summary>
    /// Indicates a division by zero error.
    /// </summary>
    Div0,   // #DIV/0! - Division by zero
    /// <summary>
    /// Indicates an invalid cell reference error, such as referencing a cell that does not exist.
    /// </summary>
    Ref,    // #REF! - Invalid cell reference
    /// <summary>
    /// Indicates an invalid name error, such as using an undefined function or variable name.
    /// </summary>
    Name,   // #NAME? - Invalid function name
    /// <summary>
    /// Indicates an invalid number error, such as using a number that is too large or too small for the context.
    /// </summary>
    Num,    // #NUM! - Invalid number
    /// <summary>
    /// Indicates that a value is not available, such as when a formula cannot return a result.
    /// </summary>
    NA,      // #N/A - Value not available
    /// <summary>
    /// Indicates a circular reference error, which occurs when a formula refers back to its own cell either directly or indirectly.
    /// </summary>
    Circular // #CIRCULAR - Circular reference
}

class FormulaEvaluator(Worksheet sheet, Cell currentCell, Recalculation? recalculation = null) : IFormulaSyntaxNodeVisitor
{
    private object? value;
    private readonly HashSet<string> nameStack = new(StringComparer.OrdinalIgnoreCase);
    private readonly Cell formulaCell = currentCell;
    private readonly List<Cell> missing = [];
    private bool deferred;
    private bool scanning;
    private bool readerSpecific;
    private bool arrayContext;

    public IReadOnlyList<Cell> Missing => missing;

    public void VisitNumberLiteral(NumberLiteralSyntaxNode numberLiteralSyntaxNode)
    {
        var token = numberLiteralSyntaxNode.Token;

        value = token.ValueKind switch
        {
            ValueKind.Int => CellData.FromNumber(token.IntValue),
            ValueKind.UInt => CellData.FromNumber(token.UintValue),
            ValueKind.Long => CellData.FromNumber(token.LongValue),
            ValueKind.ULong => CellData.FromNumber(token.UlongValue),
            ValueKind.Float => CellData.FromNumber(token.FloatValue),
            ValueKind.Double => CellData.FromNumber(token.DoubleValue),
            ValueKind.Decimal => CellData.FromNumber((double)token.DecimalValue),
            _ => throw new InvalidOperationException($"Unsupported value kind: {token.ValueKind}")
        };
    }

    public void VisitStringLiteral(StringLiteralSyntaxNode stringLiteralSyntaxNode)
    {
        if (stringLiteralSyntaxNode.Token.Value is not null)
        {
            value = CellData.FromString(stringLiteralSyntaxNode.Token.Value);
        }
    }

    public void VisitBooleanLiteral(BooleanLiteralSyntaxNode booleanLiteralSyntaxNode)
    {
        value = CellData.FromBoolean(booleanLiteralSyntaxNode.Token.ValueKind == ValueKind.True);
    }

    public void VisitErrorLiteral(ErrorLiteralSyntaxNode errorLiteralSyntaxNode)
    {
        value = CellData.FromError(errorLiteralSyntaxNode.Token.ErrorValue);
    }

    public void VisitEmptyArgument(EmptyArgumentSyntaxNode emptyArgumentSyntaxNode)
    {
        value = CellData.Empty;
    }

    public void VisitBinaryExpression(BinaryExpressionSyntaxNode binaryExpressionSyntaxNode)
    {
        binaryExpressionSyntaxNode.Left.Accept(this);
        var left = Dereference(value);
        binaryExpressionSyntaxNode.Right.Accept(this);
        var right = Dereference(value);
        var op = binaryExpressionSyntaxNode.Operator;

        if (arrayContext && (left is RangeList || right is RangeList))
        {
            value = Broadcast([left, right], operands => ApplyBinary(op, operands[0], operands[1]));
            return;
        }

        value = ApplyBinary(op, Intersect(left, formulaCell), Intersect(right, formulaCell));
    }

    private static CellData ApplyBinary(BinaryOperator op, CellData left, CellData right)
    {
        if (left.IsError)
        {
            return left;
        }

        if (right.IsError)
        {
            return right;
        }

        if (op == BinaryOperator.Concat)
        {
            return CellData.FromString(ToText(left) + ToText(right));
        }

        // For comparison operators, we don't need both sides to be numeric
        var isComparisonOperator = op is
            BinaryOperator.Equals or BinaryOperator.NotEquals or
            BinaryOperator.LessThan or BinaryOperator.LessThanOrEqual or
            BinaryOperator.GreaterThan or BinaryOperator.GreaterThanOrEqual;

        if (left.IsEmpty)
        {
            left = isComparisonOperator ? EmptyAs(right) : CellData.FromNumber(0d);
        }

        if (right.IsEmpty)
        {
            right = isComparisonOperator ? EmptyAs(left) : CellData.FromNumber(0d);
        }

        // Coerce Date and Boolean to Number for arithmetic operations (Excel semantics)
        if (!isComparisonOperator)
        {
            if (left.Type == CellDataType.Date)
            {
                var ln = left.GetValueOrDefault<DateTime>().ToNumber();
                left = CellData.FromNumber(ln);
            }
            if (right.Type == CellDataType.Date)
            {
                var rn = right.GetValueOrDefault<DateTime>().ToNumber();
                right = CellData.FromNumber(rn);
            }
            if (left.Type == CellDataType.Boolean)
            {
                left = CellData.FromNumber(left.GetValueOrDefault<bool>() ? 1d : 0d);
            }
            if (right.Type == CellDataType.Boolean)
            {
                right = CellData.FromNumber(right.GetValueOrDefault<bool>() ? 1d : 0d);
            }
        }

        if (!isComparisonOperator)
        {
            if (!TryCoerceOperand(ref left) || !TryCoerceOperand(ref right))
            {
                return CellData.FromError(CellError.Value);
            }
        }

        if (op == BinaryOperator.Divide)
        {
            var rnum = right.GetValueOrDefault<double>();

            if (Math.Abs(rnum) == 0d)
            {
                return CellData.FromError(CellError.Div0);
            }
        }

        if (isComparisonOperator)
        {
            switch (op)
            {
                case BinaryOperator.Equals:
                    return CellData.FromBoolean(left.IsEqualTo(right));
                case BinaryOperator.NotEquals:
                    return CellData.FromBoolean(!left.IsEqualTo(right));
                case BinaryOperator.LessThan:
                    return CellData.FromBoolean(left.IsLessThan(right));
                case BinaryOperator.LessThanOrEqual:
                    return CellData.FromBoolean(left.IsLessThanOrEqualTo(right));
                case BinaryOperator.GreaterThan:
                    return CellData.FromBoolean(left.IsGreaterThan(right));
                case BinaryOperator.GreaterThanOrEqual:
                    return CellData.FromBoolean(left.IsGreaterThanOrEqualTo(right));
            }
        }
        else
        {
            var l = left.GetValueOrDefault<double>();
            var r = right.GetValueOrDefault<double>();
            double res = 0d;
            switch (op)
            {
                case BinaryOperator.Plus:
                    res = l + r;
                    break;
                case BinaryOperator.Minus:
                    res = l - r;
                    break;
                case BinaryOperator.Multiply:
                    res = l * r;
                    break;
                case BinaryOperator.Divide:
                    res = l / r;
                    break;
                case BinaryOperator.Power:
                    return PowerFunction.Calculate(l, r);
            }
            return double.IsInfinity(res) ? CellData.FromError(CellError.Num) : CellData.FromNumber(res);
        }

        return CellData.FromError(CellError.Value);
    }

    public void VisitUnaryExpression(UnaryExpressionSyntaxNode unaryExpressionSyntaxNode)
    {
        unaryExpressionSyntaxNode.Operand.Accept(this);
        var operand = Dereference(value);
        var op = unaryExpressionSyntaxNode.Operator;

        if (arrayContext && operand is RangeList)
        {
            value = Broadcast([operand], operands => ApplyUnary(op, operands[0]));
            return;
        }

        value = ApplyUnary(op, Intersect(operand, formulaCell));
    }

    private static CellData ApplyUnary(UnaryOperator op, CellData operand)
    {
        if (operand.IsError)
        {
            return operand;
        }

        if (op == UnaryOperator.Plus)
        {
            return operand;
        }

        if (operand.IsEmpty)
        {
            operand = CellData.FromNumber(0d);
        }

        if (operand.Type == CellDataType.Date)
        {
            operand = CellData.FromNumber(operand.GetValueOrDefault<DateTime>().ToNumber());
        }

        if (!TryCoerceOperand(ref operand))
        {
            return CellData.FromError(CellError.Value);
        }

        var number = operand.GetValueOrDefault<double>();

        return CellData.FromNumber(op == UnaryOperator.Percent ? number / 100d : -number);
    }

    private static RangeList Broadcast(IReadOnlyList<object?> operands, Func<CellData[], CellData> apply)
    {
        var arrays = operands.OfType<RangeList>().ToList();
        var rows = arrays.Aggregate(1, (size, array) => BroadcastSize(size, array.Rows));
        var columns = arrays.Aggregate(1, (size, array) => BroadcastSize(size, array.Columns));
        var rowSource = arrays.First(array => array.Rows == rows);
        var columnSource = arrays.First(array => array.Columns == columns);
        var result = new RangeList(rows, columns, rowSource.StartRow, columnSource.StartColumn, rowSource.Worksheet);
        var elements = new CellData[operands.Count];

        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                for (var i = 0; i < operands.Count; i++)
                {
                    elements[i] = ElementAt(operands[i], row, column);
                }

                result.Add(apply(elements));
            }
        }

        return result;
    }

    private static int BroadcastSize(int size, int other) => size == 1 ? other : other == 1 ? size : Math.Max(size, other);

    private static CellData ElementAt(object? operand, int row, int column)
    {
        if (operand is not RangeList array)
        {
            return (CellData)operand!;
        }

        var arrayRow = array.Rows == 1 ? 0 : row;
        var arrayColumn = array.Columns == 1 ? 0 : column;

        if (arrayRow >= array.Rows || arrayColumn >= array.Columns)
        {
            return CellData.FromError(CellError.NA);
        }

        return array[arrayRow * array.Columns + arrayColumn];
    }

    private static CellData Intersect(object? operand, Cell cell)
    {
        if (operand is not RangeList range)
        {
            return (CellData)operand!;
        }

        if (range.LogicalRows == 1 && range.LogicalColumns == 1 && range.Count == 1)
        {
            return range[0];
        }

        var row = cell.Address.Row;
        var column = cell.Address.Column;

        if (range.LogicalColumns == 1 && row >= range.StartRow && row < range.StartRow + range.LogicalRows)
        {
            return row - range.StartRow < range.Rows ? range[row - range.StartRow] : CellData.Empty;
        }

        if (range.LogicalRows == 1 && column >= range.StartColumn && column < range.StartColumn + range.LogicalColumns)
        {
            return column - range.StartColumn < range.Columns ? range[column - range.StartColumn] : CellData.Empty;
        }

        return CellData.FromError(CellError.Value);
    }

    private static CellData EmptyAs(CellData other)
    {
        return other.Type switch
        {
            CellDataType.String => CellData.FromString(string.Empty),
            CellDataType.Boolean => CellData.FromBoolean(false),
            _ => CellData.FromNumber(0d)
        };
    }

    private static bool TryCoerceOperand(ref CellData operand)
    {
        if (operand.Type == CellDataType.Number)
        {
            return true;
        }

        if (operand.TryCoerceToNumber(out var number, allowBooleans: true, nonNumericTextAsZero: false))
        {
            operand = CellData.FromNumber(number);
            return true;
        }

        return false;
    }

    private static string ToText(CellData data)
    {
        return data.Type switch
        {
            CellDataType.Empty => string.Empty,
            CellDataType.Number => data.GetValueOrDefault<double>().ToString(CultureInfo.InvariantCulture),
            CellDataType.Date => data.GetValueOrDefault<DateTime>().ToNumber().ToString(CultureInfo.InvariantCulture),
            _ => data.ToString()
        };
    }

    internal CellData ReadCell(Cell cell)
    {
        if (deferred && !scanning)
        {
            return CellData.FromError(CellError.NA);
        }

        if (recalculation is null || cell.FormulaSyntaxTree is null || !recalculation.IsPending(cell))
        {
            return cell.Data;
        }

        if (cell == formulaCell || recalculation.IsCircular(formulaCell, cell))
        {
            readerSpecific = true;
            return CellData.FromError(CellError.Circular);
        }

        missing.Add(cell);

        if (!scanning)
        {
            deferred = true;
        }

        return CellData.FromError(CellError.NA);
    }

    private object? Dereference(object? operand)
    {
        if (operand is not RangeReference reference)
        {
            return operand;
        }

        if (reference.IsCell)
        {
            return reference[0, 0];
        }

        if (deferred)
        {
            return CellData.FromError(CellError.NA);
        }

        var cells = new RangeList(reference.Rows, reference.Columns, reference.StartRow, reference.StartColumn, reference.Worksheet, reference.LogicalRows, reference.LogicalColumns)
        {
            Capacity = reference.Rows * reference.Columns
        };

        if (recalculation is not null && recalculation.TryGetRangeValues(reference.Key, out var cached))
        {
            cells.AddRange(cached);
            return cells;
        }

        scanning = true;
        readerSpecific = false;

        for (var row = 0; row < reference.Rows; row++)
        {
            for (var column = 0; column < reference.Columns; column++)
            {
                cells.Add(reference[row, column]);
            }
        }

        scanning = false;
        deferred = missing.Count > 0;

        if (recalculation is not null && !deferred && !readerSpecific)
        {
            recalculation.SetRangeValues(reference.Key, [.. cells]);
        }

        return cells;
    }

    public void VisitCell(CellSyntaxNode cellSyntaxNode)
    {
        var address = cellSyntaxNode.Token.Address;
        var targetSheet = sheet;
        if (!string.IsNullOrEmpty(address.Worksheet))
        {
            var wb = sheet.Workbook;
            targetSheet = wb.GetSheet(address.Worksheet) ?? targetSheet;
            if (!string.Equals(targetSheet.Name, address.Worksheet, StringComparison.OrdinalIgnoreCase))
            {
                value = CellData.FromError(CellError.Ref);
                return;
            }
        }

        if (address.Row < 0 || address.Column < 0)
        {
            value = CellData.FromError(CellError.Ref);
            return;
        }

        if (address.Row >= Worksheet.MaxRows || address.Column >= Worksheet.MaxColumns)
        {
            value = CellData.FromError(CellError.Name);
            return;
        }

        value = new RangeReference(this, targetSheet, address.Row, address.Column, 1, 1, 1, 1, isCell: true);
    }

    public void VisitName(NameSyntaxNode nameSyntaxNode)
    {
        var tree = sheet.Workbook.ResolveDefinedName(nameSyntaxNode.Name, sheet);

        if (tree is null && sheet.Workbook.FindTable(nameSyntaxNode.Name, sheet) is not null)
        {
            StructuredReference.ForTable(nameSyntaxNode.Name).Resolve(formulaCell).Accept(this);
            return;
        }

        if (tree is null || tree.Errors.Count > 0)
        {
            value = CellData.FromError(CellError.Name);
            return;
        }

        if (!nameStack.Add(nameSyntaxNode.Name))
        {
            value = CellData.FromError(CellError.Circular);
            return;
        }

        tree.Root.Accept(this);
        nameStack.Remove(nameSyntaxNode.Name);
    }

    public void VisitStructuredReference(StructuredReferenceSyntaxNode structuredReferenceSyntaxNode)
    {
        structuredReferenceSyntaxNode.Reference.Resolve(formulaCell).Accept(this);
    }

    public CellData Evaluate(FormulaSyntaxNode node)
    {
        node.Accept(this);

        return Intersect(Dereference(value), formulaCell);
    }


    public void VisitFunction(FunctionSyntaxNode functionSyntaxNode)
    {
        var function = sheet.FunctionRegistry.Get(functionSyntaxNode.Name);

        var functionArguments = ProcessArguments(function, functionSyntaxNode.Arguments, out var arrayArguments);
        
        if (functionArguments is null)
        {
            return; // Error already set in ProcessArguments
        }

        if (function is ReferenceFunction referenceFunction && arrayArguments is null)
        {
            EvaluateReferenceText(referenceFunction.GetReferenceText(functionArguments, out var error), error);
            return;
        }

        if (arrayArguments is null)
        {
            value = Invoke(function, functionArguments);
            return;
        }

        value = Broadcast([.. arrayArguments.Select(argument => argument.Values)], elements => EvaluateElement(function, functionArguments, arrayArguments, elements));
    }

    private void EvaluateReferenceText(string? text, CellData? error)
    {
        if (error is not null)
        {
            value = error;
            return;
        }

        var tree = text is null ? null : FormulaParser.Parse("=" + text);

        if (tree is null || tree.Errors.Count > 0 || tree.Root is not (CellSyntaxNode or RangeSyntaxNode or NameSyntaxNode))
        {
            value = CellData.FromError(CellError.Ref);
            return;
        }

        tree.Root.Accept(this);

        if (value is not RangeReference)
        {
            value = CellData.FromError(CellError.Ref);
        }
    }

    private static CellData EvaluateElement(FormulaFunction function, FunctionArguments functionArguments, List<(string Name, RangeList Values)> arrayArguments, CellData[] elements)
    {
        for (var i = 0; i < arrayArguments.Count; i++)
        {
            if (elements[i].IsError && !function.CanHandleErrors)
            {
                return elements[i];
            }

            functionArguments.Set(arrayArguments[i].Name, elements[i]);
        }

        return Invoke(function, functionArguments);
    }

    private static CellData Invoke(FormulaFunction function, FunctionArguments arguments)
    {
        try
        {
            return function.Evaluate(arguments);
        }
        catch (Exception)
        {
            return CellData.FromError(CellError.Value);
        }
    }

    private FunctionArguments? ProcessArguments(FormulaFunction function, List<FormulaSyntaxNode> argumentNodes, out List<(string Name, RangeList Values)>? arrayArguments)
    {
        arrayArguments = null;
        var parameterDefinitions = function.Parameters;
        var functionArguments = new FunctionArguments(formulaCell);
        var argumentIndex = 0;
        var lazy = !arrayContext;

        for (int paramIndex = 0; paramIndex < parameterDefinitions.Length; paramIndex++)
        {
            var paramDef = parameterDefinitions[paramIndex];
            
            // Check if we have enough arguments for required parameters
            // But only if this is not a repeating parameter (repeating parameters can handle empty lists)
            if (paramDef.IsRequired &&
                paramDef.Type != ParameterType.Sequence &&
                paramDef.Type != ParameterType.Group &&
                argumentIndex >= argumentNodes.Count)
            {
                value = CellData.FromError(CellError.Value);
                return null;
            }

            if (paramDef.Type == ParameterType.Sequence)
            {
                var allArguments = new List<CellData>();
                while (argumentIndex < argumentNodes.Count)
                {
                    var argumentNode = argumentNodes[argumentIndex];
                    var argument = ProcessArgument(argumentNode, function, paramDef);
                    if (argument is null)
                    {
                        return null; // Error already set
                    }

                    // Excel coerces literal boolean constants to numbers in aggregate functions
                    // (e.g. SUM(TRUE,1)→2) but skips booleans from cell references.
                    if (function.CoerceLiteralBooleans && argumentNode is BooleanLiteralSyntaxNode)
                    {
                        for (int i = 0; i < argument.Count; i++)
                        {
                            if (argument[i].Type == CellDataType.Boolean)
                            {
                                argument[i] = CellData.FromNumber(argument[i].GetValueOrDefault<bool>() ? 1d : 0d);
                            }
                        }
                    }

                    allArguments.AddRange(argument);
                    argumentIndex++;
                }
                functionArguments.Set(paramDef.Name, allArguments);
            }
            else if (paramDef.Type == ParameterType.Group)
            {
                if (paramDef.IsLazy)
                {
                    var lazyGroups = new List<LazyArgument>();
                    while (argumentIndex < argumentNodes.Count)
                    {
                        var argumentNode = argumentNodes[argumentIndex];

                        if (lazy)
                        {
                            lazyGroups.Add(new LazyArgument(() => EvaluateLazyArgument(argumentNode, function, paramDef)));
                        }
                        else
                        {
                            var argument = ProcessArgument(argumentNode, function, paramDef);
                            if (argument is null)
                            {
                                return null;
                            }

                            lazyGroups.Add(new LazyArgument(argument));
                        }

                        argumentIndex++;
                    }
                    functionArguments.Set(paramDef.Name, lazyGroups);
                    continue;
                }

                // Collect all remaining arguments WITHOUT flattening - each stays its own group so
                // (range, criteria) pairs and array shapes survive. A single cell is a one-element list
                // (not a RangeList); consumers use the `as RangeList` / default-1xN convention.
                var groups = new List<List<CellData>>();
                while (argumentIndex < argumentNodes.Count)
                {
                    var argument = ProcessArgument(argumentNodes[argumentIndex], function, paramDef);
                    if (argument is null)
                    {
                        return null; // Error already set
                    }

                    groups.Add(argument);
                    argumentIndex++;
                }
                functionArguments.Set(paramDef.Name, groups);
            }
            else
            {
                if (argumentIndex < argumentNodes.Count)
                {
                    var argumentNode = argumentNodes[argumentIndex];

                    if (argumentNode is EmptyArgumentSyntaxNode && paramDef.EmptyArgument == EmptyArgument.Omitted)
                    {
                        argumentIndex++;
                        continue;
                    }

                    if (paramDef.IsLazy && lazy)
                    {
                        functionArguments.Set(paramDef.Name, new LazyArgument(() => EvaluateLazyArgument(argumentNode, function, paramDef)));
                        argumentIndex++;
                        continue;
                    }

                    List<CellData>? argument;

                    if (paramDef.IsReference)
                    {
                        if (EvaluateReference(argumentNode) is { } reference)
                        {
                            functionArguments.Set(paramDef.Name, reference);
                            argumentIndex++;
                            continue;
                        }

                        argument = ProcessValue(function, paramDef);
                    }
                    else
                    {
                        argument = ProcessArgument(argumentNode, function, paramDef);
                    }

                    if (argument is null)
                    {
                        return null; // Error already set
                    }
                    
                    if (paramDef.Type == ParameterType.Collection)
                    {
                        if (AsCellNode(argumentNodes[argumentIndex]) is { } cellNode)
                        {
                            var address = cellNode.Token.Address;
                            var cellSheet = address.Worksheet is { } sheetName && sheet.Workbook.GetSheet(sheetName) is { } target ? target : sheet;
                            argument = new RangeList(1, 1, address.Row, address.Column, cellSheet) { argument[0] };
                        }
                        functionArguments.Set(paramDef.Name, argument);
                    }
                    else
                    {
                        if (argument is RangeList { Count: > 1 } values)
                        {
                            (arrayArguments ??= []).Add((paramDef.Name, values));
                        }

                        functionArguments.Set(paramDef.Name, argument[0]);
                    }
                    argumentIndex++;
                }
                else if (!paramDef.IsRequired)
                {
                    continue;
                }
            }
        }

        // Check if we have too many arguments
        // But only if this is not an ErrorFunction (ErrorFunction can handle any number of arguments)
        if (argumentIndex < argumentNodes.Count && function is not ErrorFunction)
        {
            value = CellData.FromError(CellError.Value);
            return null;
        }

        return functionArguments;
    }

    private CellSyntaxNode? AsCellNode(FormulaSyntaxNode node) => node switch
    {
        CellSyntaxNode cell => cell,
        StructuredReferenceSyntaxNode reference => reference.Reference.Resolve(formulaCell) as CellSyntaxNode,
        _ => null
    };

    private RangeReference? EvaluateReference(FormulaSyntaxNode argumentNode)
    {
        var outerArrayContext = arrayContext;
        arrayContext = true;
        argumentNode.Accept(this);
        arrayContext = outerArrayContext;

        return value as RangeReference;
    }

    private List<CellData> EvaluateLazyArgument(FormulaSyntaxNode argumentNode, FormulaFunction function, FunctionParameter parameter)
    {
        return ProcessArgument(argumentNode, function, parameter) ?? [(CellData)value!];
    }

    private List<CellData>? ProcessArgument(FormulaSyntaxNode argumentNode, FormulaFunction function, FunctionParameter parameter)
    {
        if (argumentNode is EmptyArgumentSyntaxNode)
        {
            switch (parameter.EmptyArgument)
            {
                case EmptyArgument.Zero:
                    return [CellData.FromNumber(0d)];
                case EmptyArgument.False:
                    return [CellData.FromBoolean(false)];
                case EmptyArgument.NotAvailable:
                    return [CellData.FromError(CellError.NA)];
            }
        }

        var outerArrayContext = arrayContext;
        arrayContext = outerArrayContext || parameter.Type != ParameterType.Single;
        argumentNode.Accept(this);
        arrayContext = outerArrayContext;

        return ProcessValue(function, parameter);
    }

    private List<CellData>? ProcessValue(FormulaFunction function, FunctionParameter parameter)
    {
        value = Dereference(value);

        if (!arrayContext && parameter.Type == ParameterType.Single && value is RangeList)
        {
            value = Intersect(value, formulaCell);
        }

        var hasError = value is CellData cellData && cellData.IsError;

        // Only short-circuit on errors if the function cannot handle them
        if (hasError && !function.CanHandleErrors && !parameter.AcceptsErrors)
        {
            return null;
        }

        if (value is List<CellData> list)
        {
            return list;
        }
        else
        {
            return [(CellData)value!];
        }
    }

    public void VisitRange(RangeSyntaxNode rangeSyntaxNode)
    {
        var start = rangeSyntaxNode.Start.Token.Address;
        var end = rangeSyntaxNode.End.Token.Address;

        var startSheet = sheet;
        if (!string.IsNullOrEmpty(start.Worksheet))
        {
            var wb = sheet.Workbook;
            startSheet = wb.GetSheet(start.Worksheet) ?? startSheet;
            if (!string.Equals(startSheet.Name, start.Worksheet, StringComparison.OrdinalIgnoreCase))
            {
                value = CellData.FromError(CellError.Ref);
                return;
            }
        }

        // If end has no sheet specified, assume same as start; otherwise they must match
        var endSheet = startSheet;
        if (!string.IsNullOrEmpty(end.Worksheet))
        {
            endSheet = sheet.Workbook.GetSheet(end.Worksheet) ?? endSheet;
            if (!string.Equals(endSheet.Name, end.Worksheet, StringComparison.OrdinalIgnoreCase) || endSheet != startSheet)
            {
                value = CellData.FromError(CellError.Ref);
                return;
            }
        }

        if (start.Row > end.Row || (start.Row == end.Row && start.Column > end.Column))
        {
            value = CellData.FromError(CellError.Value);
            return;
        }

        if (start.Row >= Worksheet.MaxRows || end.Row >= Worksheet.MaxRows || start.Column >= Worksheet.MaxColumns || end.Column >= Worksheet.MaxColumns)
        {
            value = CellData.FromError(CellError.Name);
            return;
        }

        var kind = rangeSyntaxNode.Kind;
        var logicalRows = end.Row - start.Row + 1;
        var logicalColumns = end.Column - start.Column + 1;
        var rows = logicalRows;
        var columns = logicalColumns;

        if (kind != RangeKind.Cells || (long)rows * columns > Worksheet.MaxRows)
        {
            rows = Math.Clamp(startSheet.RowCount - start.Row, 1, rows);
            columns = Math.Clamp(startSheet.ColumnCount - start.Column, 1, columns);
        }

        if (start.Row < 0 || start.Column < 0)
        {
            value = CellData.FromError(CellError.Ref);
            return;
        }

        value = new RangeReference(this, startSheet, start.Row, start.Column, rows, columns, logicalRows, logicalColumns, isCell: false);
    }
}