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

    [Fact]
    public void LookupFindsDateStoredAsSerialNumber()
    {
        sheet.Cells["B1"].Formula = "=VLOOKUP(A2,A1:A2,1,FALSE)";

        Assert.Equal(46317d, sheet.Cells["B1"].Value);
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
