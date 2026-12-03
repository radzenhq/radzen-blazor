using System;
using System.IO;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class ExcelArgumentTests
{
    [Theory]
    [InlineData("=CONCATENATE(\"a\",\"b\",)", "ab")]
    [InlineData("=CONCATENATE(,\"a\")", "a")]
    [InlineData("=CONCAT(\"a\",,\"b\")", "ab")]
    [InlineData("=TEXTJOIN(\"-\",FALSE,\"a\",,\"b\")", "a--b")]
    [InlineData("=TEXTJOIN(\"-\",TRUE,\"a\",,\"b\")", "a-b")]
    [InlineData("=TEXTJOIN(,TRUE,\"a\",\"b\")", "ab")]
    [InlineData("=SUM(1,,2)", 3d)]
    [InlineData("=AVERAGE(4,)", 2d)]
    [InlineData("=COUNT(1,)", 2d)]
    [InlineData("=COUNTA(1,)", 2d)]
    [InlineData("=MAX(-5,)", 0d)]
    [InlineData("=MIN(5,)", 0d)]
    [InlineData("=PRODUCT(5,)", 5d)]
    [InlineData("=AND(TRUE,)", false)]
    [InlineData("=OR(FALSE,)", false)]
    [InlineData("=IF(FALSE,1,)", 0d)]
    [InlineData("=IF(FALSE,1)", false)]
    [InlineData("=IF(TRUE,,1)", 0d)]
    [InlineData("=IF(,1,2)", 2d)]
    [InlineData("=ISNUMBER(IF(TRUE,))", false)]
    [InlineData("=LEN(IF(TRUE,))", 0d)]
    [InlineData("=ISNUMBER(CHOOSE(2,1,,3))", false)]
    [InlineData("=CHOOSE(2,1,,3)", 0d)]
    [InlineData("=IFERROR(1/0,)", 0d)]
    [InlineData("=ISNUMBER(IFERROR(1/0,))", false)]
    [InlineData("=LEFT(\"abc\",)", "")]
    [InlineData("=LEFT(\"abc\")", "a")]
    [InlineData("=RIGHT(\"abc\",)", "")]
    [InlineData("=MID(\"abc\",2,)", "")]
    [InlineData("=FIND(\"b\",\"abc\",)", CellError.Value)]
    [InlineData("=FIND(\"b\",\"abc\")", 2d)]
    [InlineData("=SEARCH(\"b\",\"abc\",)", CellError.Value)]
    [InlineData("=SUBSTITUTE(\"aaa\",\"a\",\"b\",)", CellError.Value)]
    [InlineData("=SUBSTITUTE(\"aaa\",\"a\",\"b\")", "bbb")]
    [InlineData("=TEXT(,\"0.00\")", "0.00")]
    [InlineData("=REPT(\"a\",)", "")]
    [InlineData("=ROUND(1.5,)", 2d)]
    [InlineData("=TRUNC(1.7,)", 1d)]
    [InlineData("=TRUNC(1.7)", 1d)]
    [InlineData("=ROUNDUP(1.2,)", 2d)]
    [InlineData("=POWER(2,)", 1d)]
    [InlineData("=MOD(5,)", CellError.Div0)]
    [InlineData("=DATE(2026,,1)", 45992d)]
    [InlineData("=WEEKDAY(46317,)", CellError.Num)]
    [InlineData("=WEEKDAY(46317)", 5d)]
    [InlineData("=WEEKNUM(46317,)", 43d)]
    [InlineData("=WEEKNUM(46317)", 43d)]
    [InlineData("=EOMONTH(46317,)", CellError.NA)]
    [InlineData("=VLOOKUP(2.5,E1:F3,2,)", CellError.NA)]
    [InlineData("=VLOOKUP(2,E1:F3,)", CellError.Value)]
    [InlineData("=MATCH(2.5,E1:E3,)", CellError.NA)]
    [InlineData("=MATCH(2.5,E1:E3)", 2d)]
    [InlineData("=XLOOKUP(9,E1:E3,F1:F3,,0)", CellError.NA)]
    [InlineData("=XLOOKUP(9,E1:E3,F1:F3)", CellError.NA)]
    [InlineData("=XLOOKUP(9,E1:E3,F1:F3,)", CellError.NA)]
    [InlineData("=XLOOKUP(2.5,E1:E3,F1:F3,\"nf\",)", "nf")]
    [InlineData("=XLOOKUP(2.5,E1:E3,F1:F3,\"nf\")", "nf")]
    [InlineData("=XLOOKUP(2,E1:E3,F1:F3,,,)", "b")]
    [InlineData("=XMATCH(2.5,E1:E3,)", CellError.NA)]
    [InlineData("=XMATCH(2.5,E1:E3)", CellError.NA)]
    [InlineData("=INDEX(E1:E3,2,)", 2d)]
    [InlineData("=INDEX(E1:E3,2)", 2d)]
    [InlineData("=SUM(INDEX(E1:F3,2,))", 2d)]
    [InlineData("=COUNTIF(E1:E4,)", 0d)]
    [InlineData("=COUNTIF(E1:E4,\"\")", 1d)]
    [InlineData("=SUMIF(E1:E3,\">1\")", 5d)]
    [InlineData("=RANK(2,E1:E3,)", 2d)]
    [InlineData("=RANK(2,E1:E3)", 2d)]
    [InlineData("=INDIRECT(\"E1\",)", CellError.Ref)]
    [InlineData("=NETWORKDAYS(46317,46324,)", 6d)]
    [InlineData("=NETWORKDAYS(46317,46324)", 6d)]
    [InlineData("=WORKDAY(46317,1,)", 46318d)]
    [InlineData("=SWITCH(1,1,,2)", 0d)]
    [InlineData("=ISNUMBER(SWITCH(1,1,,2))", true)]
    [InlineData("=IFS(TRUE,)", 0d)]
    [InlineData("=1+IF(TRUE,)", 1d)]
    [InlineData("=IF(TRUE,)&\"x\"", "x")]
    [InlineData("=ISBLANK(IF(TRUE,))", true)]
    [InlineData("=CONCATENATE(\"a\",\"b\",G10)", "ab")]
    [InlineData("=TEXTJOIN(\"-\",FALSE,\"a\",G10,\"b\")", "a--b")]
    [InlineData("=TEXTJOIN(\"-\",TRUE,\"a\",G10,\"b\")", "a-b")]
    [InlineData("=SUM(1,G10,2)", 3d)]
    [InlineData("=AVERAGE(4,G10)", 4d)]
    [InlineData("=COUNT(1,G10)", 1d)]
    [InlineData("=COUNTA(1,G10)", 1d)]
    [InlineData("=MAX(-5,G10)", -5d)]
    [InlineData("=MIN(5,G10)", 5d)]
    [InlineData("=PRODUCT(5,G10)", 5d)]
    [InlineData("=PRODUCT(5,0)", 0d)]
    [InlineData("=AND(TRUE,G10)", true)]
    [InlineData("=OR(FALSE,G10)", false)]
    [InlineData("=AVERAGE(E1:E3,)", 1.5d)]
    [InlineData("=AVERAGE(E1:E4)", 2d)]
    [InlineData("=COUNT(E1:E3,)", 4d)]
    [InlineData("=IF(FALSE,1,G10)", 0d)]
    [InlineData("=ISBLANK(IF(TRUE,G10))", true)]
    [InlineData("=ISNUMBER(CHOOSE(2,1,G10,3))", false)]
    [InlineData("=ISBLANK(IFERROR(1/0,G10))", true)]
    [InlineData("=ISBLANK(IFERROR(1/0,))", true)]
    [InlineData("=ISNUMBER(SWITCH(1,1,G10,2))", false)]
    [InlineData("=ISBLANK(SWITCH(1,1,,2))", false)]
    [InlineData("=IFS(TRUE,G10)", 0d)]
    [InlineData("=ISBLANK(IFS(TRUE,))", false)]
    [InlineData("=1+G10", 1d)]
    [InlineData("=IF(TRUE,G10)&\"x\"", "x")]
    [InlineData("=LEFT(\"abc\",G10)", "")]
    [InlineData("=RIGHT(\"abc\",G10)", "")]
    [InlineData("=MID(\"abc\",2,G10)", "")]
    [InlineData("=FIND(\"b\",\"abc\",G10)", CellError.Value)]
    [InlineData("=SUBSTITUTE(\"aaa\",\"a\",\"b\",G10)", CellError.Value)]
    [InlineData("=TEXT(G10,\"0.00\")", "0.00")]
    [InlineData("=REPT(\"a\",G10)", "")]
    [InlineData("=ROUND(1.5,G10)", 2d)]
    [InlineData("=TRUNC(1.7,G10)", 1d)]
    [InlineData("=POWER(2,G10)", 1d)]
    [InlineData("=MOD(5,G10)", CellError.Div0)]
    [InlineData("=DATE(2026,G10,1)", 45992d)]
    [InlineData("=WEEKDAY(46317,G10)", CellError.Num)]
    [InlineData("=WEEKDAY(46317,0)", CellError.Num)]
    [InlineData("=WEEKNUM(46317,G10)", CellError.Num)]
    [InlineData("=WEEKNUM(46317,0)", CellError.Num)]
    [InlineData("=EOMONTH(46317,G10)", 46326d)]
    [InlineData("=EOMONTH(46317,0)", 46326d)]
    [InlineData("=VLOOKUP(2.5,E1:F3,2,G10)", CellError.NA)]
    [InlineData("=MATCH(2.5,E1:E3,G10)", CellError.NA)]
    [InlineData("=XLOOKUP(9,E1:E3,F1:F3,G10)", 0d)]
    [InlineData("=XLOOKUP(9,E1:E3,F1:F3,\"\")", "")]
    [InlineData("=XLOOKUP(2.5,E1:E3,F1:F3,\"nf\",G10)", "nf")]
    [InlineData("=XLOOKUP(2,E1:E3,F1:F3,,,G10)", CellError.Value)]
    [InlineData("=XLOOKUP(2,E1:E3,F1:F3,,,0)", CellError.Value)]
    [InlineData("=XMATCH(2,E1:E3,,)", 2d)]
    [InlineData("=XMATCH(2,E1:E3,,0)", CellError.Value)]
    [InlineData("=XMATCH(2,E1:E3,,G10)", CellError.Value)]
    [InlineData("=INDIRECT(\"E1\",G10)", CellError.Ref)]
    [InlineData("=INDIRECT(\"E1\",FALSE)", CellError.Ref)]
    [InlineData("=COUNTIF(E1:E4,G10)", 0d)]
    [InlineData("=NETWORKDAYS(46317,46324,G10)", 6d)]
    [InlineData("=WORKDAY(46317,1,G10)", 46318d)]
    [InlineData("=INDEX(E1:E3,2,G10)", 2d)]
    [InlineData("=COUNTA(INDEX(E1:F3,2))", 1d)]
    [InlineData("=RANK(2,E1:E3,G10)", 2d)]
    [InlineData("=CHOOSE(2,1,G10,3)", 0d)]
    [InlineData("=COUNTIF(J1:J3,G10)", 1d)]
    [InlineData("=COUNTIF(J1:J3,)", 1d)]
    [InlineData("=COUNTIFS(J1:J3,G10)", 1d)]
    [InlineData("=SUMIF(J1:J3,G10,K1:K3)", 10d)]
    [InlineData("=ISBLANK(IFERROR(G10,1))", true)]
    [InlineData("=LEN(IFERROR(G10,1))", 0d)]
    [InlineData("=IFERROR(G10,1)", 0d)]
    [InlineData("=ISBLANK(IFERROR(,1))", true)]
    [InlineData("=ISBLANK(IFNA(NA(),G10))", true)]
    [InlineData("=ISBLANK(IFNA(G10,1))", true)]
    [InlineData("=SUM(,)", 0d)]
    [InlineData("=CONCATENATE(,)", "")]
    [InlineData("=COUNT(,)", 2d)]
    [InlineData("=EDATE(46317,)", CellError.NA)]
    [InlineData("=MEDIAN(1,3,)", 1d)]
    [InlineData("=MEDIAN(1,3,G10)", 2d)]
    [InlineData("=MEDIAN(1,3,0)", 1d)]
    [InlineData("=STDEV(2,4,)", 2d)]
    [InlineData("=STDEV(2,4,G10)", 1.4142135623730951d)]
    [InlineData("=STDEVP(2,4,)", 1.6329931618554521d)]
    [InlineData("=STDEVP(2,4,G10)", 1d)]
    [InlineData("=VAR(2,4,)", 4d)]
    [InlineData("=VAR(2,4,G10)", 2d)]
    [InlineData("=VARP(2,4,)", 2.6666666666666665d)]
    [InlineData("=VARP(2,4,G10)", 1d)]
    [InlineData("=MAXA(-5,)", 0d)]
    [InlineData("=MAXA(-5,G10)", -5d)]
    [InlineData("=MINA(5,)", 0d)]
    [InlineData("=MINA(5,G10)", 5d)]
    [InlineData("=CONCAT(\"a\",G10)", "a")]
    [InlineData("=ABS(G10)", 0d)]
    [InlineData("=SQRT(G10)", 0d)]
    [InlineData("=INT(G10)", 0d)]
    [InlineData("=CEILING(G10,1)", 0d)]
    [InlineData("=CEILING(1.5,G10)", 0d)]
    [InlineData("=FLOOR(G10,1)", 0d)]
    [InlineData("=FLOOR(1.5,G10)", CellError.Div0)]
    [InlineData("=CHAR(G10)", CellError.Value)]
    [InlineData("=CHOOSE(G10,1,2)", CellError.Value)]
    [InlineData("=REPLACE(\"abc\",G10,1,\"x\")", CellError.Value)]
    [InlineData("=REPLACE(\"abc\",1,G10,\"x\")", "xabc")]
    [InlineData("=ROUNDDOWN(1.5,G10)", 1d)]
    [InlineData("=ROUNDUP(1.2,G10)", 2d)]
    [InlineData("=TIME(G10,G10,G10)", 0d)]
    [InlineData("=TIME(1,,)", 0.041666666666666664d)]
    [InlineData("=RANDBETWEEN(G10,G10)", 0d)]
    [InlineData("=TEXTJOIN(\"-\",G10,\"a\",G10,\"b\")", "a--b")]
    [InlineData("=EDATE(46317,G10)", 46317d)]
    [InlineData("=XMATCH(2,E1:E3,G10)", 2d)]
    [InlineData("=XLOOKUP(2,E1:E3,F1:F3,,G10)", "b")]
    [InlineData("=SEARCH(\"b\",\"abc\",G10)", CellError.Value)]
    [InlineData("=MID(\"abc\",G10,1)", CellError.Value)]
    [InlineData("=SUM(1, ,2)", 3d)]
    [InlineData("=CONCATENATE(\"a\",\"b\", )", "ab")]
    [InlineData("=CONCATENATE(IF(TRUE,\"x\"),IF(FALSE,\"y\"),)", "xFALSE")]
    [InlineData("=AVERAGEIF(J1:J3,G10,K1:K3)", 10d)]
    [InlineData("=COUNTIFS(J1:J3,)", 1d)]
    public void EmptyAndBlankArgumentsMatchExcel(string formula, object expected)
    {
        var sheet = new Worksheet(20, 12);
        sheet.Cells["E1"].Value = 1d;
        sheet.Cells["E2"].Value = 2d;
        sheet.Cells["E3"].Value = 3d;
        sheet.Cells["F1"].Value = "a";
        sheet.Cells["F2"].Value = "b";
        sheet.Cells["F3"].Value = "c";
        sheet.Cells["J1"].Value = 0d;
        sheet.Cells["J2"].Value = 1d;
        sheet.Cells["K1"].Value = 10d;
        sheet.Cells["K2"].Value = 20d;
        sheet.Cells["K3"].Value = 30d;

        sheet.Cells["H1"].Formula = formula;

        var actual = sheet.Cells["H1"].Value is DateTime date ? date.ToNumber() : sheet.Cells["H1"].Value;

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("=SUM(1,)", 2)]
    [InlineData("=SUM(,1)", 2)]
    [InlineData("=SUM(,)", 2)]
    [InlineData("=SUM(1,,2)", 3)]
    [InlineData("=SUM()", 0)]
    public void EmptyArgumentsAreCounted(string formula, int count)
    {
        var tree = FormulaParser.Parse(formula);

        Assert.Empty(tree.Errors);
        var function = Assert.IsType<FunctionSyntaxNode>(tree.Root);
        Assert.Equal(count, function.Arguments.Count);
    }

    [Theory]
    [InlineData("=(,)")]
    [InlineData("=1,")]
    [InlineData("=SUM(1+,2)")]
    public void EmptyOperandIsStillAnError(string formula)
    {
        Assert.NotEmpty(FormulaParser.Parse(formula).Errors);
    }

    [Fact]
    public void InsertingRowShiftsReferencesAroundEmptyArgument()
    {
        var sheet = new Worksheet(20, 5);
        sheet.Cells["A6"].Value = 1d;
        sheet.Cells["A7"].Value = 2d;
        sheet.Cells["B1"].Formula = "=SUM(A6,,A7)";

        sheet.InsertRow(0);

        Assert.Equal("=SUM(A7,,A8)", sheet.Cells["B2"].Formula);
        Assert.Equal(3d, sheet.Cells["B2"].Value);
    }

    [Fact]
    public void FormulaWithEmptyArgumentSurvivesSaveAndLoad()
    {
        var workbook = new Workbook();
        var source = workbook.AddSheet("Sheet1", 10, 5);
        source.Cells["A1"].Formula = "=CONCATENATE(\"a\",A5,)";

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.Equal("=CONCATENATE(\"a\",A5,)", loaded.Cells["A1"].Formula);
        Assert.Equal("a", loaded.Cells["A1"].Value);
    }

    [Theory]
    [InlineData("=CONCATENATE(\"a\",\"b\",)", "=CONCATENATE(\"a\";\"b\";)")]
    [InlineData("=SUM(1,,2.5)", "=SUM(1;;2,5)")]
    public void EmptyArgumentSurvivesLocalization(string invariant, string german)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

        Assert.Equal(german, FormulaLocalizer.ToLocalized(invariant, culture));
        Assert.Equal(invariant, FormulaLocalizer.ToInvariant(german, culture));
    }

    [Theory]
    [InlineData("=IF(A1,,", 7, 1)]
    [InlineData("=IF(A1,,", 8, 2)]
    [InlineData("=IF(,", 4, 0)]
    [InlineData("=IF(,", 5, 1)]
    public void FunctionHintCountsEmptyArguments(string formula, int position, int argumentIndex)
    {
        var hint = new FunctionStore().CreateFunctionHint(formula, position);

        Assert.NotNull(hint);
        Assert.Equal(argumentIndex, hint.ArgumentIndex);
    }
}
