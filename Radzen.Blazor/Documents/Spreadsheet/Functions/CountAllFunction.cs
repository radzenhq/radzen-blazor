#nullable enable

namespace Radzen.Documents.Spreadsheet;

class CountAllFunction : FormulaFunction
{
    public override string Name => "COUNTA";

    public override FunctionParameter[] Parameters => 
    [
        new ("value", ParameterType.Sequence, isRequired: true) { EmptyArgument = EmptyArgument.Zero }
    ];

    public override CellData Evaluate(FunctionArguments arguments)
    {
        var values = arguments.GetSequence("value");

        if (values is null || values.Count == 0)
        {
            return CellData.FromNumber(0d);
        }

        var count = 0d;

        foreach (var v in values)
        {
            if (v.IsEmpty)
            {
                continue;
            }

            count++;
        }

        return CellData.FromNumber(count);
    }
}