using System;
using System.IO;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class DateComparisonTests
{
    private readonly Worksheet sheet = new(5, 5);

    public DateComparisonTests()
    {
        sheet.Cells["A1"].Value = 46317d;
        sheet.Cells["A2"].Value = new DateTime(2026, 10, 22);
        sheet.Cells["A3"].Value = "text";
    }

    [Theory]
    [InlineData("=A1<A2", false)]
    [InlineData("=A1<=A2", true)]
    [InlineData("=A1>A2", false)]
    [InlineData("=A1>=A2", true)]
    [InlineData("=A1=A2", true)]
    [InlineData("=A1<>A2", false)]
    [InlineData("=A1-1<A2", true)]
    [InlineData("=A1+1>A2", true)]
    [InlineData("=A1+1=A2", false)]
    [InlineData("=A2>45000", true)]
    [InlineData("=45000>=A2", false)]
    [InlineData("=A1<=DATE(2026,10,21)", false)]
    [InlineData("=DATE(2026,10,23)>A1", true)]
    public void DatesCompareAsSerialNumbers(string formula, bool expected)
    {
        sheet.Cells["B1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Theory]
    [InlineData("=A5<A2", true)]
    [InlineData("=A5<=A2", true)]
    [InlineData("=A2>A5", true)]
    [InlineData("=A5>=A2", false)]
    [InlineData("=A5=A2", false)]
    [InlineData("=A2=A5", false)]
    [InlineData("=A5<>A2", true)]
    public void EmptyCellComparesWithDateAsZero(string formula, bool expected)
    {
        sheet.Cells["B1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Theory]
    [InlineData("=A1<A3", true)]
    [InlineData("=A2<A3", true)]
    [InlineData("=A3<=A2", false)]
    [InlineData("=A3>A2", true)]
    [InlineData("=A2>=A3", false)]
    [InlineData("=A2=A3", false)]
    [InlineData("=A1<>A3", true)]
    [InlineData("=A3>A1", true)]
    [InlineData("=A3<TRUE", true)]
    [InlineData("=A2>=FALSE", false)]
    [InlineData("=FALSE<TRUE", true)]
    public void NumbersAndDatesComeBeforeTextAndTextBeforeBooleans(string formula, bool expected)
    {
        sheet.Cells["B1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Theory]
    [InlineData("=A1+TIME(7,12,0)=A4", true)]
    [InlineData("=A4=A1+TIME(7,12,0)", true)]
    [InlineData("=A1+TIME(7,12,0)<>A4", false)]
    [InlineData("=A1+TIME(7,12,0)<A4", false)]
    [InlineData("=A1+TIME(7,12,0)>A4", false)]
    [InlineData("=A1+TIME(7,12,0)<=A4", true)]
    [InlineData("=A1+TIME(7,12,0)>=A4", true)]
    [InlineData("=A1+TIME(7,11,59)<A4", true)]
    [InlineData("=A1+TIME(7,12,1)>A4", true)]
    [InlineData("=A1=A4", false)]
    [InlineData("=A1<A4", true)]
    public void DateWithTimeComparesWithSerialNumber(string formula, bool expected)
    {
        sheet.Cells["A4"].Value = new DateTime(2026, 10, 22, 7, 12, 0);
        sheet.Cells["B1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Theory]
    [InlineData("=VLOOKUP(A2,A1:A2,1,FALSE)", 46317d)]
    [InlineData("=COUNTIF(A1:A3,A1)", 2d)]
    [InlineData("=COUNTIF(A1:A3,A2)", 2d)]
    [InlineData("=MATCH(A2,A1:A1,0)", 1d)]
    [InlineData("=MATCH(A1,A2:A3,0)", 1d)]
    [InlineData("=XMATCH(A2,A1:A1)", 1d)]
    [InlineData("=XMATCH(A1,A2:A3)", 1d)]
    [InlineData("=XLOOKUP(A2,A1:A1,A3:A3)", "text")]
    [InlineData("=XLOOKUP(A1,A2:A2,A3:A3)", "text")]
    [InlineData("=SWITCH(A2,A1,\"same\",\"other\")", "same")]
    [InlineData("=SWITCH(A1,A2,\"same\",\"other\")", "same")]
    public void FunctionsMatchDateWithSerialNumber(string formula, object expected)
    {
        sheet.Cells["B1"].Formula = formula;

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void WorkbookWithDateComparedToTodayLoads()
    {
        var workbook = new Workbook();
        var source = workbook.AddSheet("Sheet1", 5, 5);
        source.Cells["A1"].Value = new DateTime(2020, 1, 1);
        source.Cells["B1"].Formula = "=A1<=TODAY()";

        using var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;

        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.Equal(CellDataType.Number, loaded.Cells["A1"].Data.Type);
        Assert.Equal(true, loaded.Cells["B1"].Value);
    }
}
