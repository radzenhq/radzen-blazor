#nullable enable

using System.Collections.Generic;

namespace Radzen.Documents.Spreadsheet;

class SubtotalFunction : FormulaFunction
{
    public override string Name => "SUBTOTAL";

    internal override bool IgnoresHiddenRows => true;

    public override FunctionParameter[] Parameters =>
    [
        new("function_num", ParameterType.Single, isRequired: true),
        new("ref", ParameterType.Collection, isRequired: true)
    ];

    public override CellData Evaluate(FunctionArguments arguments)
    {
        var funcArg = arguments.GetSingle("function_num");
        var values = arguments.GetRange("ref");

        if (funcArg is null || values is null)
        {
            return CellData.FromError(CellError.Value);
        }

        if (funcArg.IsError)
        {
            return funcArg;
        }

        var funcCode = funcArg.GetValueOrDefault<int?>();
        if (funcCode is null)
        {
            return CellData.FromError(CellError.Value);
        }

        // Function codes 101-111 mean "ignore hidden rows"; normalize them to the 1-11 base codes.
        var code = funcCode.Value > 100 ? funcCode.Value - 100 : funcCode.Value;
        var excludeHidden = funcCode.Value >= 100;

        var numeric = new List<double>();
        var nonEmptyCount = 0;

        RangeList? rangeList = values as RangeList;

        for (int i = 0; i < values.Count; i++)
        {
            if (excludeHidden && rangeList is not null && rangeList.IsRowHiddenAt(i))
            {
                continue;
            }

            var cell = values[i];

            if (cell.IsError)
            {
                return cell;
            }

            if (!cell.IsEmpty)
            {
                nonEmptyCount++;
            }

            if (cell.Type == CellDataType.Number)
            {
                numeric.Add(cell.GetValueOrDefault<double>());
            }
        }

        return code switch
        {
            1 => AggregationMethods.Average(numeric),
            2 => CellData.FromNumber(numeric.Count),
            3 => CellData.FromNumber(nonEmptyCount),
            4 => AggregationMethods.Max(numeric),
            5 => AggregationMethods.Min(numeric),
            6 => AggregationMethods.Product(numeric),
            7 => AggregationMethods.StdevS(numeric),
            8 => AggregationMethods.StdevP(numeric),
            9 => AggregationMethods.Sum(numeric),
            10 => AggregationMethods.VarS(numeric),
            11 => AggregationMethods.VarP(numeric),
            _ => CellData.FromError(CellError.Value)
        };
    }
}