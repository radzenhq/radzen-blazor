#nullable enable

namespace Radzen.Documents.Spreadsheet;

class SumFunction : FormulaFunction
{
    public override string Name => "SUM";
    public override bool CoerceLiteralBooleans => true;
    public override FunctionParameter[] Parameters =>
    [
        new ("number", ParameterType.Sequence, isRequired: true) { EmptyArgument = EmptyArgument.Zero }
    ];

    public override CellData Evaluate(FunctionArguments arguments)
    {
        var numbers = arguments.GetSequence("number");

        if (numbers is null || numbers.Count == 0)
        {
            return CellData.FromError(CellError.Value);
        }

        var sum = 0d;

        foreach (var argument in numbers)
        {
            if (argument.IsError)
            {
                return argument;
            }

            if (argument.IsEmpty || argument.Type != CellDataType.Number)
            {
                continue;
            }

            var value = argument.GetValueOrDefault<double>();

            sum += value;
        }

        return CellData.FromNumber(sum);
    }
}