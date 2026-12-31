using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class SubtotalFunctionTests
{
    readonly Worksheet sheet = new(10, 10);

    [Fact]
    public void ShouldSumWithCode9()
    {
        sheet.Cells["A2"].Value = 120;
        sheet.Cells["A3"].Value = 10;
        sheet.Cells["A4"].Value = 150;
        sheet.Cells["A5"].Value = 23;

        sheet.Cells["B1"].Formula = "=SUBTOTAL(9,A2:A5)";

        Assert.Equal(303d, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldAverageWithCode1()
    {
        sheet.Cells["A2"].Value = 120;
        sheet.Cells["A3"].Value = 10;
        sheet.Cells["A4"].Value = 150;
        sheet.Cells["A5"].Value = 23;

        sheet.Cells["B1"].Formula = "=SUBTOTAL(1,A2:A5)";

        Assert.Equal(75.75, sheet.Cells["B1"].Value);
    }
    [Fact]
    public void ShouldCountWithCode2()
    {
        sheet.Cells["A2"].Value = 120;
        sheet.Cells["A3"].Value = "x"; // non-numeric, ignored by COUNT
        sheet.Cells["A4"].Value = 150;
        sheet.Cells["A5"].Value = null;

        sheet.Cells["B1"].Formula = "=SUBTOTAL(2,A2:A5)";
        Assert.Equal(2d, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldCountAWithCode3()
    {
        sheet.Cells["A2"].Value = 120;
        sheet.Cells["A3"].Value = "x";
        sheet.Cells["A4"].Value = null;
        sheet.Cells["A5"].Value = 23;

        sheet.Cells["B1"].Formula = "=SUBTOTAL(3,A2:A5)";
        Assert.Equal(3d, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldMaxWithCode4()
    {
        sheet.Cells["A2"].Value = 10;
        sheet.Cells["A3"].Value = 40;
        sheet.Cells["A4"].Value = 30;
        sheet.Cells["A5"].Value = 20;

        sheet.Cells["B1"].Formula = "=SUBTOTAL(4,A2:A5)";
        Assert.Equal(40d, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldMinWithCode5()
    {
        sheet.Cells["A2"].Value = 10;
        sheet.Cells["A3"].Value = 40;
        sheet.Cells["A4"].Value = 30;
        sheet.Cells["A5"].Value = 20;

        sheet.Cells["B1"].Formula = "=SUBTOTAL(5,A2:A5)";
        Assert.Equal(10d, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldRespectHiddenRowsWith109()
    {
        sheet.Cells["A2"].Value = 120;
        sheet.Cells["A3"].Value = 10;
        sheet.Cells["A4"].Value = 150;
        sheet.Cells["A5"].Value = 20;
        sheet.Rows.Hide(2); // hide row 3 (A3)

        sheet.Cells["B1"].Formula = "=SUBTOTAL(109,A2:A5)";
        Assert.Equal(290d, sheet.Cells["B1"].Value); // 120 + 150 + 20 (excludes hidden 10)
    }

    [Theory]
    [InlineData(6, 20250)]
    [InlineData(7, 15)]
    [InlineData(8, 12.24744871391589)]
    [InlineData(10, 225)]
    [InlineData(11, 150)]
    public void ShouldSupportProductAndDeviationCodes(int code, double expected)
    {
        sheet.Cells["A2"].Value = 15;
        sheet.Cells["A3"].Value = 30;
        sheet.Cells["A4"].Value = "x";
        sheet.Cells["A5"].Value = 45;

        sheet.Cells["B1"].Formula = $"=SUBTOTAL({code},A2:A5)";
        sheet.Cells["B2"].Formula = $"=SUBTOTAL({code + 100},A2:A5)";

        Assert.Equal(expected, (double)sheet.Cells["B1"].Value!, 10);
        Assert.Equal(sheet.Cells["B1"].Value, sheet.Cells["B2"].Value);
    }

    [Theory]
    [InlineData(103, 2)]
    [InlineData(3, 3)]
    public void ShouldCountHiddenRowsOnlyBelow100(int code, double expected)
    {
        sheet.Cells["A2"].Value = "Ann";
        sheet.Cells["A3"].Value = "Ben";
        sheet.Cells["A4"].Value = "Cid";
        sheet.Rows.Hide(2);

        sheet.Cells["B1"].Formula = $"=SUBTOTAL({code},A2:A5)";

        Assert.Equal(expected, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldIgnoreErrorsInHiddenRowsWith109()
    {
        sheet.Cells["A2"].Value = 120;
        sheet.Cells["A3"].Formula = "=1/0";
        sheet.Cells["A4"].Value = 150;
        sheet.Rows.Hide(2);

        sheet.Cells["B1"].Formula = "=SUBTOTAL(109,A2:A4)";
        sheet.Cells["B2"].Formula = "=SUBTOTAL(9,A2:A4)";

        Assert.Equal(270d, sheet.Cells["B1"].Value);
        Assert.Equal(CellError.Div0, sheet.Cells["B2"].Value);
    }

    [Fact]
    public void ShouldUpdateWhenAFilterIsAddedOrRemoved()
    {
        sheet.Cells["A2"].Value = 1;
        sheet.Cells["A3"].Value = 2;
        sheet.Cells["B1"].Formula = "=SUBTOTAL(109,A2:A3)";
        var filter = new SheetFilter(new EqualToCriterion { Column = 0, Value = 1d }, RangeRef.Parse("A1:A3"));

        sheet.AddFilter(filter);
        Assert.Equal(1d, sheet.Cells["B1"].Value);

        sheet.RemoveFilter(filter);
        Assert.Equal(3d, sheet.Cells["B1"].Value);

        sheet.AddFilter(filter);
        sheet.ClearFilters();
        Assert.Equal(3d, sheet.Cells["B1"].Value);
    }

    [Fact]
    public void ShouldUpdateWhenAFilterChangesWhileAnotherSheetIsUpdated()
    {
        var other = sheet.Workbook.AddSheet("Other", 5, 5);
        sheet.Cells["A2"].Value = 1;
        sheet.Cells["A3"].Value = 2;
        sheet.Cells["B1"].Formula = "=SUBTOTAL(109,A2:A3)";
        sheet.AddFilter(new SheetFilter(new EqualToCriterion { Column = 0, Value = 1d }, RangeRef.Parse("A1:A3")));

        other.Batch(sheet.ClearFilters);

        Assert.Equal(3d, sheet.Cells["B1"].Value);
    }
}
