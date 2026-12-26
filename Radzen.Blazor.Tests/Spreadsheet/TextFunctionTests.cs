using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class TextFunctionTests
{
    [Fact]
    public void Text_Currency_Thousands_TwoDecimals()
    {
        var sheet = new Worksheet(10, 10);
        sheet.Cells["A1"].Value = 1234.567;
        sheet.Cells["B1"].Formula = "=TEXT(A1,\"$#,##0.00\")";
        Assert.Equal("$1,234.57", sheet.Cells["B1"].Data.Value);
    }

    [Fact]
    public void Text_Date_MMDDYY()
    {
        var sheet = new Worksheet(10, 10);
        var dt = new System.DateTime(2012, 3, 14);
        sheet.Cells["A1"].Value = dt;
        sheet.Cells["B1"].Formula = "=TEXT(A1,\"MM/DD/YY\")";
        Assert.Equal("03/14/12", sheet.Cells["B1"].Data.Value);
    }

    [Fact]
    public void Text_Time_12h_AMPM()
    {
        var sheet = new Worksheet(10, 10);
        var dt = new System.DateTime(2020, 1, 1, 13, 29, 0);
        sheet.Cells["A1"].Value = dt;
        sheet.Cells["B1"].Formula = "=TEXT(A1,\"H:MM AM/PM\")";
        Assert.Equal("1:29 PM", sheet.Cells["B1"].Data.Value);
    }

    [Theory]
    [InlineData("mmmm", "March")]
    [InlineData("mmm d, yyyy", "Mar 5, 2024")]
    [InlineData("d", "5")]
    [InlineData("yyyy-mm-dd hh:mm", "2024-03-05 14:30")]
    [InlineData("YYYY-MM-DD", "2024-03-05")]
    public void Text_DateFormats(string format, string expected)
    {
        var sheet = new Worksheet(10, 10);
        sheet.Cells["A1"].Value = new System.DateTime(2024, 3, 5, 14, 30, 15);
        sheet.Cells["B1"].Formula = $"=TEXT(A1,\"{format}\")";
        Assert.Equal(expected, sheet.Cells["B1"].Data.Value);
    }

    [Theory]
    [InlineData(-1d, "h:mm;\"neg\";\"zero\"", "neg")]
    [InlineData(0d, "h:mm;\"neg\";\"zero\"", "zero")]
    [InlineData(0.5, "0.00;d", "0.50")]
    [InlineData(0.25, "h:mm", "6:00")]
    [InlineData(1000000000d, "0.00;yyyy", "1000000000.00")]
    [InlineData(45356d, "\"Due_\"yyyy-mm-dd", "Due_2024-03-05")]
    [InlineData(45356d, "[$x_]yyyy-mm-dd", "x_2024-03-05")]
    [InlineData(45356d, "yyyy-mm-dd", "2024-03-05")]
    [InlineData("2024-03-05", "mmm", "Mar")]
    [InlineData("14:30", "h:mm", "14:30")]
    [InlineData(45356d, "[>=1000]yyyy-mm-dd", "2024-03-05")]
    [InlineData(5.25, "[>=1000]yyyy-mm-dd", "5.25")]
    [InlineData("2024-03-05", "[>=46000]yyyy-mm-dd", "45356")]
    public void Text_DateFormatOfOtherValues(object value, string format, string expected)
    {
        var sheet = new Worksheet(10, 10);
        sheet.Cells["A1"].Data = value is double number ? CellData.FromNumber(number) : CellData.FromString((string)value);
        sheet.Cells["A2"].Data = CellData.FromString(format);
        sheet.Cells["B1"].Formula = "=TEXT(A1,A2)";
        Assert.Equal(expected, sheet.Cells["B1"].Data.Value);
    }

    [Theory]
    [InlineData("0 min", CellError.Value)]
    [InlineData("0 days", CellError.Value)]
    [InlineData("0.00;0 d", CellError.Value)]
    [InlineData(".00 min", CellError.Value)]
    [InlineData("ss.0000", CellError.Value)]
    [InlineData("yyyy E+0", CellError.Value)]
    [InlineData("yyyy%", CellError.Value)]
    [InlineData("ss.00", "00.00")]
    [InlineData("d \"0\"", "5 0")]
    public void Text_DateFormatWithDigits(string format, object expected)
    {
        var sheet = new Worksheet(10, 10);
        sheet.Cells["A1"].Data = CellData.FromNumber(5);
        sheet.Cells["A2"].Data = CellData.FromString(format);
        sheet.Cells["B1"].Formula = "=TEXT(A1,A2)";
        Assert.Equal(expected, sheet.Cells["B1"].Data.Value);
    }

    [Fact]
    public void Text_Percent_OneDecimal()
    {
        var sheet = new Worksheet(10, 10);
        sheet.Cells["A1"].Value = 0.285;
        sheet.Cells["B1"].Formula = "=TEXT(A1,\"0.0%\")";
        Assert.Equal("28.5%", sheet.Cells["B1"].Data.Value);
    }

    [Fact]
    public void Text_LeadingZeros()
    {
        var sheet = new Worksheet(10, 10);
        sheet.Cells["A1"].Value = 1234;
        sheet.Cells["B1"].Formula = "=TEXT(A1,\"0000000\")";
        Assert.Equal("0001234", sheet.Cells["B1"].Data.Value);
    }
}