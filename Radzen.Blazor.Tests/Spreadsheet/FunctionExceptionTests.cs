using System;
using System.IO;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class FunctionExceptionTests
{
    private readonly Worksheet sheet = new(10, 10);

    public FunctionExceptionTests()
    {
        sheet.FunctionRegistry.Add<ThrowingFunction>();
    }

    private sealed class ThrowingFunction : FormulaFunction
    {
        public override string Name => "THROWS";

        public override FunctionParameter[] Parameters => [new("value", ParameterType.Single, isRequired: false)];

        public override CellData Evaluate(FunctionArguments arguments) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("=THROWS()")]
    [InlineData("=1+THROWS()")]
    [InlineData("=UPPER(THROWS())")]
    public void ThrowingFunctionGivesValueError(string formula)
    {
        sheet.Cells["A1"].Formula = formula;

        Assert.Equal(CellError.Value, sheet.Cells["A1"].Value);
    }

    [Theory]
    [InlineData("=ISERROR(THROWS())", true)]
    [InlineData("=ISNA(THROWS())", false)]
    [InlineData("=IFERROR(THROWS(),5)", 5d)]
    public void ErrorFunctionsSeeThrowingFunctionAsValueError(string formula, object expected)
    {
        sheet.Cells["A1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ThrowingFunctionOverRangeGivesValueErrorPerElement()
    {
        sheet.Cells["A5"].Value = 1d;
        sheet.Cells["A6"].Value = 2d;
        sheet.Cells["A1"].Formula = "=SUMPRODUCT(--ISERROR(THROWS(A5:A6)))";

        Assert.Equal(2d, sheet.Cells["A1"].Value);
    }

    [Fact]
    public void DependentOfThrowingFunctionGetsValueError()
    {
        sheet.Cells["A1"].Formula = "=THROWS()";
        sheet.Cells["B1"].Formula = "=A1";

        Assert.Equal(CellError.Value, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ChangingValueWithThrowingDependentUpdatesOtherDependents()
    {
        sheet.Cells["A1"].Value = 1d;
        sheet.Cells["B1"].Formula = "=IF(A1>0,THROWS(),0)";
        sheet.Cells["C1"].Formula = "=A1*2";

        sheet.Cells["A1"].Value = 2d;

        Assert.Equal(CellError.Value, sheet.Cells["B1"].Value);
        Assert.Equal(4d, sheet.Cells["C1"].Value);
    }

    [Fact]
    public void EndUpdateEvaluatesOtherFormulasWhenOneThrows()
    {
        sheet.BeginUpdate();
        sheet.Cells["A1"].Formula = "=1+1";
        sheet.Cells["A2"].Formula = "=THROWS()";
        sheet.Cells["A3"].Formula = "=A1*3";
        sheet.EndUpdate();

        Assert.Equal(2d, sheet.Cells["A1"].Value);
        Assert.Equal(CellError.Value, sheet.Cells["A2"].Value);
        Assert.Equal(6d, sheet.Cells["A3"].Value);
    }

    [Fact]
    public void FormulaEngineReturnsValueErrorForThrowingFunction()
    {
        var engine = new FormulaEngine();
        engine.Functions.Add<ThrowingFunction>();

        Assert.Equal(CellError.Value, engine.Evaluate("=THROWS()"));
    }

    [Fact]
    public void WorkbookWithThrowingBuiltInFunctionLoads()
    {
        var workbook = new Workbook();
        var source = workbook.AddSheet("Sheet1", 5, 5);
        source.Cells["A1"].Formula = "=TEXT(1E20,\"yyyy-mm-dd\")";
        source.Cells["B1"].Formula = "=1+1";

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.True(loaded.Cells["A1"].Data.IsError);
        Assert.Equal(2d, loaded.Cells["B1"].Value);
    }

    [Theory]
    [InlineData("=A0")]
    [InlineData("=$A$0")]
    [InlineData("=Sheet1!A0")]
    [InlineData("=SUM(A0:A1)")]
    public void ReferenceToRowZeroGivesRefError(string formula)
    {
        var workbook = new Workbook();
        var target = workbook.AddSheet("Sheet1", 5, 5);

        target.Cells["B1"].Formula = formula;

        Assert.Equal(CellError.Ref, target.Cells["B1"].Value);
    }
}
