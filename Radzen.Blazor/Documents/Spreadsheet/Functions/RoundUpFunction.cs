#nullable enable

using System;

namespace Radzen.Documents.Spreadsheet;

class RoundUpFunction : RoundFunctionBase
{
    public override string Name => "ROUNDUP";

    protected override decimal Round(decimal value) => Math.Ceiling(value);
}