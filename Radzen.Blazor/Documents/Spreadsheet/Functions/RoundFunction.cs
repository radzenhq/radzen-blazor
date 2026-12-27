#nullable enable

using System;

namespace Radzen.Documents.Spreadsheet;

class RoundFunction : RoundFunctionBase
{
    public override string Name => "ROUND";

    protected override decimal Round(decimal value)
    {
        return Math.Round(value, MidpointRounding.AwayFromZero);
    }
}