#nullable enable

using System.Collections.Generic;

namespace Radzen.Documents.Spreadsheet;

class ProductFunction : StatisticalAggregateFunctionBase
{
    public override string Name => "PRODUCT";

    public override FunctionParameter[] Parameters =>
    [
        new("number", ParameterType.Sequence, isRequired: true)
    ];

    protected override CellData Compute(List<double> numbers) => AggregationMethods.Product(numbers);
}
