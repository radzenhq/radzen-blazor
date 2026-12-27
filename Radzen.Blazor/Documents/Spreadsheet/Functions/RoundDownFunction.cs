#nullable enable

using System;

namespace Radzen.Documents.Spreadsheet;

class RoundDownFunction : RoundFunctionBase
{
    public override string Name => "ROUNDDOWN";

    protected override decimal Round(decimal value) => Math.Floor(value);
}