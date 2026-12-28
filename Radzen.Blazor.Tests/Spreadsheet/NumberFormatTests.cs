using System;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class NumberFormatTests
{
    // Number formatting tests

    [Fact]
    public void Format_General_ReturnsNull()
    {
        Assert.Null(NumberFormat.Apply("General", 1234.56, CellDataType.Number));
    }

    [Fact]
    public void Format_Null_ReturnsNull()
    {
        Assert.Null(NumberFormat.Apply(null, 1234.56, CellDataType.Number));
    }

    [Fact]
    public void Format_Zero_Integer()
    {
        Assert.Equal("1235", NumberFormat.Apply("0", 1234.56, CellDataType.Number));
    }

    [Fact]
    public void Format_ZeroPointZeroZero()
    {
        Assert.Equal("1234.50", NumberFormat.Apply("0.00", 1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_ThousandsSeparator()
    {
        Assert.Equal("1,234,567", NumberFormat.Apply("#,##0", 1234567.0, CellDataType.Number));
    }

    [Fact]
    public void Format_ThousandsSeparatorWithDecimals()
    {
        Assert.Equal("1,234.50", NumberFormat.Apply("#,##0.00", 1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_Currency()
    {
        Assert.Equal("$1,234.50", NumberFormat.Apply("$#,##0.00", 1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_CurrencyNoDecimals()
    {
        Assert.Equal("$1,235", NumberFormat.Apply("$#,##0", 1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_Percentage()
    {
        Assert.Equal("12%", NumberFormat.Apply("0%", 0.1234, CellDataType.Number));
    }

    [Fact]
    public void Format_PercentageWithDecimals()
    {
        Assert.Equal("12.34%", NumberFormat.Apply("0.00%", 0.1234, CellDataType.Number));
    }

    [Fact]
    public void Format_NegativeNumber()
    {
        Assert.Equal("-1,234.50", NumberFormat.Apply("#,##0.00", -1234.5, CellDataType.Number));
    }

    [Theory]
    [InlineData("$#,##0.00", -125.7, "-$125.70")]
    [InlineData("\"€\"#,##0.00", -125.7, "-€125.70")]
    [InlineData("$0.00E+00", -12345.0, "-$1.23E+04")]
    [InlineData("(0.00)", -5.0, "-(5.00)")]
    [InlineData("0.00;(0.00)", -5.0, "(5.00)")]
    [InlineData("(0.00E+00)", -12345.0, "-(1.23E+04)")]
    [InlineData("0.00E+00;(0.00E+00)", -12345.0, "(1.23E+04)")]
    [InlineData("[>=1000]0.00E+00;0.00E+00", -5.0, "-5.00E+00")]
    [InlineData("[>=1000]0.00E+00;(0.00E+00)", -5.0, "-(5.00E+00)")]
    [InlineData("$0.00E+00;-$0.00E+00", -5.0, "-$5.00E+00")]
    [InlineData("0.00E+00;0.00E+00", -5.0, "5.00E+00")]
    [InlineData("#,##0.00 €", -125.7, "-125.70 €")]
    [InlineData("$#,##0.00", 125.7, "$125.70")]
    [InlineData("$#,##0.00;-$#,##0.00", -125.7, "-$125.70")]
    public void Format_NegativeNumber_PutsSignBeforePrefix(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Theory]
    [InlineData("0.0,\"K\"", 1500, "1.5K")]
    [InlineData("$#,##0.0,,\"M\"", -1234567890, "-$1,234.6M")]
    [InlineData("#,##0,", 1234567890, "1,234,568")]
    [InlineData("0,.0", 1500, "1.5")]
    [InlineData("0.0,", -5, "0.0")]
    [InlineData("0.0\"K,\"", 1500, "1500.0K,")]
    [InlineData("[>=1000000]0.0,,\"M\";[>=1000]0.0,\"K\";0", 2500000, "2.5M")]
    public void Format_CommasAfterLastDigit_ScaleByThousands(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Theory]
    [InlineData("[>=1000]\"A\"0;\"B\"0", 1000, "A1000")]
    [InlineData("[>=1000]\"A\"0;\"B\"0", 5, "B5")]
    [InlineData("[>=1000]\"A\"0;\"B\"0;\"C\"0", 5, "C5")]
    [InlineData("[<0]\"A\"0;[=0]\"B\"0;\"C\"0", 0, "B0")]
    [InlineData("\"A\"0;[<=-10]\"B\"0;\"C\"0", 0, "C0")]
    [InlineData("[<>5]\"A\"0;\"B\"0", 5, "B5")]
    [InlineData("[Red][<=1.5]\"A\"0.0;\"B\"0.0", 1.5, "A1.5")]
    [InlineData("[<45000]yyyy;0", 45000, "45000")]
    public void Format_Condition_SelectsSection(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Theory]
    [InlineData("[>=1000]0.00;0.00", -5, "-5.00")]
    [InlineData("[>0]0.00;0.00", -5, "5.00")]
    [InlineData("[=5]0.00;0.00", -5, "-5.00")]
    [InlineData("[<-10]0.00;0.00", -5, "5.00")]
    [InlineData("[<100]0.00;0.00", -5, "-5.00")]
    [InlineData("[<0]0.00;0.00", -5, "5.00")]
    [InlineData("[<0]0.00E+00;0.00E+00", -5, "5.00E+00")]
    [InlineData("[>0]0.00;[<=-10]0.00;0.00", -5, "-5.00")]
    public void Format_Condition_DeterminesNegativeSign(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Theory]
    [InlineData("[>=1000]0.00")]
    [InlineData("[>=1000]0.00;[<0]0.00")]
    public void Format_NoMatchingCondition_FallsBackToGeneral(string format)
    {
        Assert.Null(NumberFormat.Apply(format, 5, CellDataType.Number));
    }

    [Theory]
    [InlineData("[$€-407]#,##0.00", 125.7, "€125.70")]
    [InlineData("[$€-407]#,##0.00", -125.7, "-€125.70")]
    [InlineData("#,##0.00 [$€-407]", -125.7, "-125.70 €")]
    [InlineData("[$$-409]#,##0.00;[Red]-[$$-409]#,##0.00", -5.0, "-$5.00")]
    [InlineData("[$USD] 0.00", -5.0, "-USD 5.00")]
    [InlineData("[$£-en-GB]#,##0.00", 5.0, "£5.00")]
    [InlineData("[$-409]0.00", 5.0, "5.00")]
    [InlineData("[$-en-US]0.00", -5.0, "-5.00")]
    public void Format_BracketedCurrency_ShowsSymbol(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Theory]
    [InlineData("0.00", -0.001, "0.00")]
    [InlineData("0", -0.4, "0")]
    [InlineData("0", -0.5, "-1")]
    [InlineData("$#,##0.00", -0.001, "$0.00")]
    [InlineData("0%", -0.001, "0%")]
    [InlineData("0.00%", -0.001, "-0.10%")]
    [InlineData("0.00;-0.00", -0.001, "-0.00")]
    [InlineData("0.00E+00", -0.001, "-1.00E-03")]
    public void Format_NegativeNumberRoundedToZero_ShowsNoSign(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Fact]
    public void Format_Zero()
    {
        Assert.Equal("0.00", NumberFormat.Apply("#,##0.00", 0.0, CellDataType.Number));
    }

    [Fact]
    public void Format_HashHidesLeadingZeros()
    {
        Assert.Equal(".5", NumberFormat.Apply("#.##", 0.5, CellDataType.Number));
    }

    [Fact]
    public void Format_TextFormat()
    {
        Assert.Equal("hello", NumberFormat.Apply("@", "hello", CellDataType.String));
    }

    [Fact]
    public void Format_TextFormat_Number()
    {
        Assert.Equal("123", NumberFormat.Apply("@", 123, CellDataType.Number));
    }

    [Fact]
    public void Format_StringValue_Passthrough()
    {
        Assert.Equal("hello", NumberFormat.Apply("#,##0.00", "hello", CellDataType.String));
    }

    // Date formatting tests

    [Fact]
    public void Format_DateShort()
    {
        // 03/19/2026 as serial date
        var serial = new DateTime(2026, 3, 19).ToNumber();
        Assert.Equal("03/19/2026", NumberFormat.Apply("mm/dd/yyyy", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_DateISO()
    {
        var serial = new DateTime(2026, 3, 19).ToNumber();
        Assert.Equal("2026-03-19", NumberFormat.Apply("yyyy-mm-dd", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_DateMedium()
    {
        var serial = new DateTime(2026, 3, 19).ToNumber();
        Assert.Equal("19-Mar-26", NumberFormat.Apply("d-mmm-yy", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_DateDayMonth()
    {
        var serial = new DateTime(2026, 3, 19).ToNumber();
        Assert.Equal("19-Mar", NumberFormat.Apply("d-mmm", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_DateMonthYear()
    {
        var serial = new DateTime(2026, 3, 19).ToNumber();
        Assert.Equal("Mar-26", NumberFormat.Apply("mmm-yy", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_DateFromDateTime()
    {
        var dt = new DateTime(2026, 3, 19);
        Assert.Equal("2026-03-19", NumberFormat.Apply("yyyy-mm-dd", dt, CellDataType.Date));
    }

    [Fact]
    public void Format_Time12h()
    {
        // Serial date with time: 0.65625 = 15:45 (15.75 hours / 24)
        var serial = new DateTime(2026, 3, 19).ToNumber() + (15.0 + 45.0 / 60.0) / 24.0;
        Assert.Equal("3:45 PM", NumberFormat.Apply("h:mm AM/PM", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_Time24h()
    {
        var serial = new DateTime(2026, 3, 19).ToNumber() + (15.0 + 45.0 / 60.0 + 30.0 / 3600.0) / 24.0;
        Assert.Equal("15:45:30", NumberFormat.Apply("h:mm:ss", serial, CellDataType.Number));
    }

    [Fact]
    public void Format_NumberWithQuotedText()
    {
        Assert.Equal("1235 days", NumberFormat.Apply("0 \"days\"", 1234.5, CellDataType.Number));
    }

    [Theory]
    [InlineData(45356.5208333333, "hh:mm:ss", "12:30:00")]
    [InlineData(45356.5208333333, "hh:mm", "12:30")]
    [InlineData(45356.99999, "hh:mm:ss", "23:59:59")]
    [InlineData(45356.999995, "yyyy-mm-dd hh:mm", "2024-03-06 00:00")]
    [InlineData(45356.999995, "mm:ss.0", "59:59.6")]
    public void Format_TimeRoundsToSeconds(double serial, string format, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, serial, CellDataType.Number));
    }

    [Theory]
    [InlineData("dd.mm.yyyy", "19.03.2026")]
    [InlineData("dddd, mmmm d, yyyy", "Thursday, March 19, 2026")]
    [InlineData("yyyy (mmm)", "2026 (Mar)")]
    [InlineData("yyyy-mm-ddThh:mm:ss", "2026-03-19T15:05:30")]
    [InlineData("hh:mm AM/PM", "03:05 PM")]
    [InlineData("h:mm AM/PM", "3:05 PM")]
    [InlineData("mm:ss.000", "05:30.260")]
    [InlineData("mm:ss.0", "05:30.3")]
    [InlineData("ss.000 ss.0", "30.260 30.2")]
    [InlineData("yyyy年mm月dd日", "2026年03月19日")]
    public void Format_DateKeepsSeparatorsAndLeadingZeros(string format, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, new DateTime(2026, 3, 19, 15, 5, 30, 260), CellDataType.Date));
    }

    [Fact]
    public void Format_SecondFractionUsesDecimalSeparatorOfCulture()
    {
        var value = new DateTime(2026, 3, 19, 15, 5, 30, 260);

        Assert.Equal("19.03.2026 05:30,260", NumberFormat.Apply("dd.mm.yyyy mm:ss.000", value, CellDataType.Date, System.Globalization.CultureInfo.GetCultureInfo("de-DE")));
    }

    // Section handling tests

    [Fact]
    public void Format_PositiveSection()
    {
        Assert.Equal("1,235", NumberFormat.Apply("#,##0;(#,##0)", 1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_NegativeSection()
    {
        Assert.Equal("(1,235)", NumberFormat.Apply("#,##0;(#,##0)", -1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_ZeroSection()
    {
        Assert.Equal("-", NumberFormat.Apply("#,##0;(#,##0);-", 0.0, CellDataType.Number));
    }

    // IsDateFormat tests

    [Fact]
    public void IsDateFormat_True_ForDateCodes()
    {
        Assert.True(NumberFormat.IsDateFormat("yyyy-mm-dd"));
        Assert.True(NumberFormat.IsDateFormat("mm/dd/yyyy"));
        Assert.True(NumberFormat.IsDateFormat("d-mmm-yy"));
        Assert.True(NumberFormat.IsDateFormat("h:mm:ss"));
        Assert.True(NumberFormat.IsDateFormat("h:mm AM/PM"));
    }

    [Fact]
    public void IsDateFormat_False_ForNumberCodes()
    {
        Assert.False(NumberFormat.IsDateFormat("#,##0.00"));
        Assert.False(NumberFormat.IsDateFormat("0%"));
        Assert.False(NumberFormat.IsDateFormat("$#,##0"));
        Assert.False(NumberFormat.IsDateFormat("0"));
        Assert.False(NumberFormat.IsDateFormat("@"));
    }

    [Fact]
    public void IsDateFormat_False_ForMinuteAfterH()
    {
        // h:mm has m as minute, but the overall format IS date/time
        Assert.True(NumberFormat.IsDateFormat("h:mm"));
    }

    // AdjustDecimals tests

    [Fact]
    public void AdjustDecimals_IncreasesFromZero()
    {
        Assert.Equal("0.0", NumberFormat.AdjustDecimals("0", 1));
    }

    [Fact]
    public void AdjustDecimals_IncreasesExisting()
    {
        Assert.Equal("0.000", NumberFormat.AdjustDecimals("0.00", 1));
    }

    [Fact]
    public void AdjustDecimals_DecreasesExisting()
    {
        Assert.Equal("0.0", NumberFormat.AdjustDecimals("0.00", -1));
    }

    [Fact]
    public void AdjustDecimals_RemovesDecimalPoint()
    {
        Assert.Equal("0", NumberFormat.AdjustDecimals("0.0", -1));
    }

    [Fact]
    public void AdjustDecimals_NoNegativeDecimals()
    {
        Assert.Equal("0", NumberFormat.AdjustDecimals("0", -1));
    }

    [Fact]
    public void AdjustDecimals_WithThousands()
    {
        Assert.Equal("#,##0.000", NumberFormat.AdjustDecimals("#,##0.00", 1));
    }

    [Fact]
    public void AdjustDecimals_WithPercentage()
    {
        Assert.Equal("0.00%", NumberFormat.AdjustDecimals("0.0%", 1));
    }

    [Fact]
    public void AdjustDecimals_NullFormat()
    {
        Assert.Equal("0.0", NumberFormat.AdjustDecimals(null, 1));
    }

    // Scientific format tests

    [Fact]
    public void Format_Scientific_Basic()
    {
        Assert.Equal("1.23E+04", NumberFormat.Apply("0.00E+00", 12345.0, CellDataType.Number));
    }

    [Fact]
    public void Format_Scientific_SmallNumber()
    {
        Assert.Equal("5.00E-04", NumberFormat.Apply("0.00E+00", 0.0005, CellDataType.Number));
    }

    [Fact]
    public void Format_Scientific_Negative()
    {
        Assert.Equal("-1.23E+04", NumberFormat.Apply("0.00E+00", -12345.0, CellDataType.Number));
    }

    [Fact]
    public void Format_Scientific_Zero()
    {
        Assert.Equal("0.00E+00", NumberFormat.Apply("0.00E+00", 0.0, CellDataType.Number));
    }

    [Fact]
    public void Format_Scientific_OneDecimal()
    {
        Assert.Equal("1.2E+04", NumberFormat.Apply("0.0E+00", 12345.0, CellDataType.Number));
    }

    [Fact]
    public void Format_Scientific_NoDecimals()
    {
        Assert.Equal("1E+04", NumberFormat.Apply("0E+00", 12345.0, CellDataType.Number));
    }

    [Fact]
    public void Format_Scientific_MinimalExponent()
    {
        Assert.Equal("1.23E+4", NumberFormat.Apply("0.00E+0", 12345.0, CellDataType.Number));
    }

    // AdjustDecimals scientific tests

    [Fact]
    public void AdjustDecimals_Scientific()
    {
        Assert.Equal("0.000E+00", NumberFormat.AdjustDecimals("0.00E+00", 1));
    }

    [Fact]
    public void AdjustDecimals_Scientific_Decrease()
    {
        Assert.Equal("0.0E+00", NumberFormat.AdjustDecimals("0.00E+00", -1));
    }

    // Underscore/Asterisk/QuestionMark tests

    [Fact]
    public void Format_Underscore_ProducesSpace()
    {
        Assert.Equal(" 5", NumberFormat.Apply("_)0", 5.0, CellDataType.Number));
    }

    [Fact]
    public void Format_Asterisk_Ignored()
    {
        Assert.Equal("5", NumberFormat.Apply("*-0", 5.0, CellDataType.Number));
    }

    [Fact]
    public void Format_QuestionMark_PadsWithSpaces()
    {
        Assert.Equal("1.5 ", NumberFormat.Apply("0.??", 1.5, CellDataType.Number));
    }

    [Theory]
    [InlineData("0.00", 1.005, "1.01")]
    [InlineData("0.00", 2.675, "2.68")]
    [InlineData("0.00", -1.005, "-1.01")]
    [InlineData("0.00", 1.00499, "1.00")]
    [InlineData("0.00", 0.995, "1.00")]
    [InlineData("0.0", 0.15, "0.2")]
    [InlineData("#,##0.00", 1234567.285, "1,234,567.29")]
    [InlineData("0.0%", 0.0035, "0.4%")]
    [InlineData("0.0%", 0.056499999999999946, "5.6%")]
    [InlineData("0.0%", 0.5014999999999995, "50.2%")]
    [InlineData("0.00,", 1005.0, "1.01")]
    [InlineData("0.00,", 708934.9999999995, "708.94")]
    [InlineData("0.00E+00", 1.005, "1.01E+00")]
    [InlineData("0.00E+00", 100500.0, "1.01E+05")]
    [InlineData("0.00E+00", 999999999999999.0, "1.00E+15")]
    [InlineData("0", 1234567890123456.0, "1234567890123460")]
    [InlineData("0.00", 12345678901234.565, "12345678901234.60")]
    [InlineData("#,##0", 1e30, "1,000,000,000,000,000,000,000,000,000,000")]
    [InlineData("0.00000000000000000000", 0.3, "0.30000000000000000000")]
    public void Format_Rounding_UsesDecimalDigits(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    [Theory]
    [InlineData("0.00", double.NaN, "NaN")]
    [InlineData("0.00;(0.00);\"-\"", double.NaN, "NaN")]
    [InlineData("0.00;(0.00);\"-\"", double.NegativeInfinity, "-Infinity")]
    [InlineData("yyyy-mm-dd", double.PositiveInfinity, "Infinity")]
    public void Format_NonFiniteNumber_IgnoresFormat(string format, double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply(format, value, CellDataType.Number));
    }

    // Accounting format tests

    [Fact]
    public void Format_Accounting_Positive()
    {
        Assert.Equal(" $1,234.50 ", NumberFormat.Apply("_($* #,##0.00_);_($* (#,##0.00);_($* \"-\"??_);_(@_)", 1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_Accounting_Negative()
    {
        Assert.Equal(" $(1,234.50)", NumberFormat.Apply("_($* #,##0.00_);_($* (#,##0.00);_($* \"-\"??_);_(@_)", -1234.5, CellDataType.Number));
    }

    [Fact]
    public void Format_Accounting_Zero()
    {
        Assert.Equal(" $- ", NumberFormat.Apply("_($* #,##0.00_);_($* (#,##0.00);_($* \"-\"??_);_(@_)", 0.0, CellDataType.Number));
    }

    [Theory]
    [InlineData(2958465, "9999")]
    [InlineData(2958466, "#######")]
    [InlineData(1e10, "#######")]
    [InlineData(-1e10, "#######")]
    [InlineData(2958465.9999, "9999")]
    public void Format_DateOutOfRange_ShowsNumberSigns(double value, string expected)
    {
        Assert.Equal(expected, NumberFormat.Apply("yyyy", value, CellDataType.Number));
    }
}
