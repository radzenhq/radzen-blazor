using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

#nullable enable

public class XlsxFilterListTests
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private static Workbook CreateWorkbook(params Action<Cell>[] cells)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", cells.Length + 1, 2);
        sheet.Cells[0, 0].Value = "Value";

        for (var i = 0; i < cells.Length; i++)
        {
            cells[i](sheet.Cells[i + 1, 0]);
            sheet.Cells[i + 1, 1].Value = "row";
        }

        sheet.AutoFilter.Range = new RangeRef(new CellRef(0, 0), new CellRef(cells.Length, 1));
        return workbook;
    }

    private static Action<Cell> Number(double value, string? format = null) => cell =>
    {
        cell.Value = value;
        cell.Format.NumberFormat = format;
    };

    private static Action<Cell> Text(string value) => cell => cell.SetText(value, quotePrefix: false);

    private static Action<Cell> Formula(string formula, string? format = null) => cell =>
    {
        cell.Formula = formula;
        cell.Format.NumberFormat = format;
    };

    private static readonly Action<Cell> Empty = _ => { };

    private static MemoryStream Save(Workbook workbook)
    {
        var stream = new MemoryStream();
        workbook.SaveToStream(stream);
        stream.Position = 0;
        return stream;
    }

    private static XDocument ReadSheet(Workbook workbook)
    {
        using var zip = new ZipArchive(Save(workbook));
        using var entry = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        return XDocument.Load(entry);
    }

    private static void Edit(Stream stream, string path, Action<XElement> edit)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true);
        var entry = zip.GetEntry(path)!;
        XDocument document;

        using (var input = entry.Open())
        {
            document = XDocument.Load(input);
        }

        edit(document.Root!);
        entry.Delete();

        using var output = zip.CreateEntry(path).Open();
        document.Save(output);
    }

    private static Worksheet Load(string filters, params Action<Cell>[] cells)
    {
        using var stream = Save(CreateWorkbook(cells));

        Edit(stream, "xl/worksheets/sheet1.xml", sheet => sheet.Descendants(Ns + "autoFilter").Single()
            .Add(XElement.Parse($"<filterColumn xmlns=\"{Ns}\" colId=\"0\">{filters}</filterColumn>")));

        stream.Position = 0;
        return Workbook.LoadFromStream(stream).Sheets[0];
    }

    private static int[] VisibleRows(Worksheet sheet) =>
        [.. Enumerable.Range(1, sheet.RowCount - 1).Where(row => !sheet.Rows.IsHidden(row))];

    [Fact]
    public void Load_BlankFilter_ShowsEmptyCellsAndTextWithOnlySpaces()
    {
        var sheet = Load("<filters blank=\"1\"/>", Empty, Formula("=\"\""), Text(""), Text(" "), Text("   "), Text("a"), Number(0), Text("\t"), Text("\n"), Text("\u00A0"));

        Assert.Equal([1, 2, 3, 4, 5], VisibleRows(sheet));
    }

    [Theory]
    [InlineData("=SUBTOTAL(109,Sheet1!A2:A4)")]
    [InlineData("=AGGREGATE(9,5,Sheet1!A2:A4)")]
    [InlineData("=_xlfn.AGGREGATE(9,5,Sheet1!A2:A4)")]
    [InlineData("=Total")]
    public void Load_Filter_UpdatesFormulasThatIgnoreHiddenRows(string formula)
    {
        var workbook = Load("<filters><filter val=\"2\"/></filters>", Number(1), Number(2), cell =>
        {
            cell.Value = 3;
            cell.Worksheet.Workbook.DefinedNames["Total"] = "SUBTOTAL(109,Sheet1!$A$2:$A$4)";
            var totals = cell.Worksheet.Workbook.AddSheet("Sheet2", 2, 1);
            totals.Cells[0, 0].Formula = formula;
            totals.Cells[1, 0].Formula = "=A1*10";
        }).Workbook;

        Assert.Equal(2d, workbook.Sheets[1].Cells[0, 0].Value);
        Assert.Equal(20d, workbook.Sheets[1].Cells[1, 0].Value);
    }

    [Fact]
    public void Load_DayFilter_ShowsTheDateCellsOfThatDay()
    {
        var sheet = Load("<filters><dateGroupItem year=\"2026\" month=\"1\" day=\"2\" dateTimeGrouping=\"day\"/></filters>",
            Number(46024, "mm/dd/yyyy"),
            Number(46024, "d-mmm-yy"),
            Number(46024.75, "mm/dd/yyyy h:mm"),
            Formula("=DATE(2026,1,2)", "mm/dd/yyyy"),
            Number(46025, "mm/dd/yyyy"),
            Text("01/02/2026"),
            Number(46024),
            Empty);

        Assert.Equal([1, 2, 3, 4], VisibleRows(sheet));
    }

    [Theory]
    [InlineData("year=\"2026\" dateTimeGrouping=\"year\"", new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData("year=\"2026\" month=\"1\" dateTimeGrouping=\"month\"", new[] { 1, 2, 3, 4, 5 })]
    [InlineData("year=\"2026\" month=\"1\" day=\"2\" hour=\"10\" dateTimeGrouping=\"hour\"", new[] { 1, 2, 3 })]
    [InlineData("year=\"2026\" month=\"1\" day=\"2\" hour=\"10\" minute=\"20\" dateTimeGrouping=\"minute\"", new[] { 1, 2 })]
    [InlineData("year=\"2026\" month=\"1\" day=\"2\" hour=\"10\" minute=\"20\" second=\"0\" dateTimeGrouping=\"second\"", new[] { 1 })]
    [InlineData("year=\"2026\" month=\"1\" day=\"9\" dateTimeGrouping=\"month\"", new[] { 1, 2, 3, 4, 5 })]
    public void Load_DateFilter_ComparesDownToTheGrouping(string attributes, int[] expected)
    {
        const string format = "yyyy-mm-dd hh:mm:ss";
        const double tenTwenty = 46024 + 620d / 1440;

        var sheet = Load($"<filters><dateGroupItem {attributes}/></filters>",
            Number(tenTwenty, format),
            Number(tenTwenty + 30d / 86400, format),
            Number(tenTwenty + 1d / 1440, format),
            Number(tenTwenty + 1d / 24, format),
            Number(tenTwenty + 1, format),
            Number(tenTwenty + 31, format),
            Number(tenTwenty + 365, format));

        Assert.Equal(expected, VisibleRows(sheet));
    }

    [Theory]
    [InlineData(-1d)]
    [InlineData(1e10)]
    public void Load_DateFilter_HidesNumbersThatAreNotDates(double value)
    {
        var sheet = Load("<filters><dateGroupItem year=\"2026\" dateTimeGrouping=\"year\"/></filters>", Number(value, "mm/dd/yyyy"), Number(46024, "mm/dd/yyyy"));

        Assert.Equal([2], VisibleRows(sheet));
    }

    private const string MixedFilters =
        "<filters blank=\"1\"><filter val=\"a\"/><dateGroupItem year=\"2026\" month=\"1\" dateTimeGrouping=\"month\"/>" +
        "<dateGroupItem year=\"2025\" month=\"3\" day=\"4\" hour=\"5\" minute=\"6\" second=\"7\" dateTimeGrouping=\"second\"/></filters>";

    [Fact]
    public void Load_MixedFilter_ShowsRowsThatMatchAnyItem()
    {
        var sheet = Load(MixedFilters, Text("a"), Empty, Number(46024, "mm/dd/yyyy"), Text("b"), Number(46060, "mm/dd/yyyy"));

        Assert.Equal([1, 2, 3], VisibleRows(sheet));
    }

    private static string RichFilter(string content) =>
        "<extLst><ext uri=\"{1AD28BCE-077C-4C59-8B6E-1921CE8616D4}\">" +
        $"<filterColumn xmlns=\"http://schemas.microsoft.com/office/spreadsheetml/2017/richdata2\">{content}</filterColumn></ext></extLst>";

    [Theory]
    [InlineData("", new[] { 1 })]
    [InlineData("<filter val=\"5\"/>", new[] { 1, 2 })]
    [InlineData("<filter val=\"5\"/><filter val=\"Apple\"/><filter blank=\"1\"/>", new[] { 1, 2, 3, 4 })]
    public void Load_RichFilter_ShowsTheSameRowsAfterSave(string values, int[] expected)
    {
        var sheet = Load(RichFilter($"<filters>{values}<dateGroupItem year=\"2026\" month=\"1\" day=\"2\" dateTimeGrouping=\"day\"/></filters>"),
            Number(46024, "yyyy-mm-dd"), Number(5), Text("Apple"), Empty, Number(7));

        Assert.Equal(expected, VisibleRows(sheet));
        Assert.Equal(expected, VisibleRows(Workbook.LoadFromStream(Save(sheet.Workbook)).Sheets[0]));
    }

    [Fact]
    public void Load_FilterOfARichValueField_IsIgnored()
    {
        var sheet = Load(RichFilter("<filters><filter key=\"When\" val=\"5\"/></filters>"), Number(5), Text("Apple"));

        Assert.Empty(sheet.Filters);
        Assert.Equal([1, 2], VisibleRows(sheet));
    }

    [Fact]
    public void Save_KeepsTheFilterListOfTheFile()
    {
        var sheet = Load(MixedFilters, Text("a"), Empty);

        var saved = ReadSheet(sheet.Workbook).Descendants(Ns + "filters").Single();
        saved.Attributes().Where(attribute => attribute.IsNamespaceDeclaration).Remove();

        var expected = XElement.Parse(MixedFilters);
        foreach (var element in expected.DescendantsAndSelf())
        {
            element.Name = Ns + element.Name.LocalName;
        }

        Assert.True(XNode.DeepEquals(expected, saved), saved.ToString());
    }

    [Fact]
    public void Save_WritesANullValueAsBlank()
    {
        var workbook = CreateWorkbook(Text("a"), Empty, Text("b"));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, ["a", null]);

        var saved = ReadSheet(workbook).Descendants(Ns + "filters").Single();

        Assert.Equal("1", saved.Attribute("blank")?.Value);
        Assert.Equal(["a"], saved.Elements(Ns + "filter").Select(filter => filter.Attribute("val")!.Value));
        Assert.Equal([1, 2], VisibleRows(Workbook.LoadFromStream(Save(workbook)).Sheets[0]));
    }

    private static void AssertVisibleRowsBeforeAndAfterSave(int[] expected, Workbook workbook)
    {
        Assert.Equal(expected, VisibleRows(workbook.Sheets[0]));
        Assert.Equal(expected, VisibleRows(Workbook.LoadFromStream(Save(workbook)).Sheets[0]));
    }

    [Fact]
    public void ApplyValueFilter_DateNearTheNextSecond_KeepsTheSameRowsAfterSave()
    {
        var value = new DateTime(2026, 1, 2, 23, 59, 59).AddMilliseconds(999.8);
        var workbook = CreateWorkbook(cell => cell.Value = value, cell => cell.Value = value.AddSeconds(-1));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [value]);

        AssertVisibleRowsBeforeAndAfterSave([1], workbook);
    }

    [Fact]
    public void ApplyValueFilter_NumberOfADateCell_ShowsThatSecondAfterSave()
    {
        const double half = 46024.5;
        var workbook = CreateWorkbook(Number(half, "h:mm:ss"), Number(half + 0.5 / 86400, "h:mm:ss"), Number(half + 1d / 86400, "h:mm:ss"));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [half]);

        Assert.Single(ReadSheet(workbook).Descendants(Ns + "filters").Elements(), item => item.Name == Ns + "dateGroupItem");
        Assert.Equal([1], VisibleRows(workbook.Sheets[0]));
        Assert.Equal([1, 2], VisibleRows(Workbook.LoadFromStream(Save(workbook)).Sheets[0]));
    }

    [Fact]
    public void ApplyValueFilter_Date_ShowsOnlyDatesBeforeAndAfterSave()
    {
        var workbook = CreateWorkbook(Number(46024, "mm/dd/yyyy"), Number(46024), Number(46025, "mm/dd/yyyy"), Text("46024"),
            cell => { cell.Value = new DateTime(2026, 1, 2); cell.Format.NumberFormat = "mm/dd/yyyy"; });
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [new DateTime(2026, 1, 2)]);

        AssertVisibleRowsBeforeAndAfterSave([1, 5], workbook);
    }

    [Fact]
    public void ApplyValueFilter_DateCellWithTheGeneralFormat_KeepsTheSameRowsAfterSave()
    {
        Action<Cell> Date(int day) => cell =>
        {
            cell.Value = new DateTime(2026, 1, day);
            cell.Format.NumberFormat = "General";
        };

        var workbook = CreateWorkbook(Date(2), Date(3));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [new DateTime(2026, 1, 2)]);

        AssertVisibleRowsBeforeAndAfterSave([1], workbook);
    }

    [Fact]
    public void ApplyValueFilter_DateCellThatShowsANumber_MatchesTheNumberBeforeAndAfterSave()
    {
        Workbook Filter(object value)
        {
            var workbook = CreateWorkbook(
                cell => { cell.Value = new DateTime(2026, 1, 2); cell.Format.NumberFormat = "0.00"; },
                Number(46024, "yyyy-mm-dd"),
                Text("a"));
            workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [value]);
            return workbook;
        }

        AssertVisibleRowsBeforeAndAfterSave([2], Filter(new DateTime(2026, 1, 2)));
        AssertVisibleRowsBeforeAndAfterSave([1, 2], Filter(46024d));
    }

    [Theory]
    [InlineData("<customFilters><customFilter val=\"*a\"/><customFilter val=\"*b*\"/></customFilters>", new[] { 4, 6 })]
    [InlineData("<customFilters and=\"1\"><customFilter operator=\"notEqual\" val=\"*a*\"/><customFilter operator=\"notEqual\" val=\"b*\"/></customFilters>", new[] { 1, 2, 3, 5 })]
    public void Load_TextFilter_ShowsTheSameRowsAsExcel(string filters, int[] rows)
    {
        var sheet = Load(filters, Number(1), Empty, Formula("=\"\""), Text("a"), Text(" "), Text("b"));

        Assert.Equal(rows, VisibleRows(sheet));
    }

    [Fact]
    public void Load_EqualFilter_KeepsATildeThatEscapesNothing()
    {
        var sheet = Load("<customFilters><customFilter operator=\"equal\" val=\"a~b\"/></customFilters>", Text("a~b"), Text("ab"));

        Assert.Equal([1], VisibleRows(sheet));
    }

    public static TheoryData<FilterCriterion, string, string> TextFilters => new()
    {
        { new StartsWithCriterion { Column = 0, Value = "a" }, "equal", "a*" },
        { new DoesNotEndWithCriterion { Column = 0, Value = "a" }, "notEqual", "*a" },
        { new ContainsCriterion { Column = 0, Value = "~*" }, "equal", "*~~~**" },
        { new EqualToCriterion { Column = 0, Value = "a*" }, "equal", "a~*" },
        { new NotEqualToCriterion { Column = 0, Value = "a~*" }, "notEqual", "a~~~*" }
    };

    [Theory]
    [MemberData(nameof(TextFilters))]
    public void Save_TextFilter_UsesWildcards(FilterCriterion criterion, string operatorName, string value)
    {
        var workbook = CreateWorkbook(Text("a"));
        workbook.Sheets[0].AddFilter(new SheetFilter(criterion, RangeRef.Parse("A1:A2")));

        var saved = ReadSheet(workbook).Descendants(Ns + "customFilter").Single();
        var loaded = Workbook.LoadFromStream(Save(workbook)).Sheets[0].Filters.Single();

        Assert.Equal((operatorName, value), (saved.Attribute("operator")!.Value, saved.Attribute("val")!.Value));
        Assert.Equivalent(criterion, loaded.Criterion);
        Assert.IsType(criterion.GetType(), loaded.Criterion);
    }

    [Fact]
    public void EmptyFilter_ShowsFormulasThatReturnEmptyText()
    {
        var workbook = CreateWorkbook(Number(1), Empty, Formula("=\"\""), Text("a"));
        workbook.Sheets[0].AddFilter(new SheetFilter(new IsNullCriterion { Column = 0 }, RangeRef.Parse("A1:A5")));

        AssertVisibleRowsBeforeAndAfterSave([2, 3], workbook);
    }

    [Fact]
    public void NotEmptyFilter_HidesFormulasThatReturnEmptyText()
    {
        var workbook = CreateWorkbook(Number(1), Empty, Formula("=\"\""), Text("a"));
        workbook.Sheets[0].AddFilter(new SheetFilter(new NotEqualToCriterion { Column = 0 }, RangeRef.Parse("A1:A5")));

        AssertVisibleRowsBeforeAndAfterSave([1, 4], workbook);
    }

    [Fact]
    public void NotEmptyFilter_IsSavedAsInExcel()
    {
        var workbook = CreateWorkbook(Number(1), Empty);
        workbook.Sheets[0].AddFilter(new SheetFilter(new NotEqualToCriterion { Column = 0 }, RangeRef.Parse("A1:A3")));

        var saved = ReadSheet(workbook).Descendants(Ns + "customFilter").Single();
        var loaded = Workbook.LoadFromStream(Save(workbook)).Sheets[0].Filters.Single();

        Assert.Equal(" ", saved.Attribute("val")!.Value);
        Assert.Null(Assert.IsType<NotEqualToCriterion>(loaded.Criterion).Value);
    }

    public static TheoryData<FilterCriterion, int[]> DateAndBooleanFilters => new()
    {
        { new GreaterThanCriterion { Column = 0, Value = new DateTime(2026, 1, 2) }, [2] },
        { new EqualToCriterion { Column = 0, Value = true }, [3] },
        { new NotEqualToCriterion { Column = 0, Value = true }, [1, 2, 4] },
        { new InListCriterion { Column = 0, Values = [true] }, [3] }
    };

    [Theory]
    [MemberData(nameof(DateAndBooleanFilters))]
    public void Save_KeepsDatesAndBooleansInFilters(FilterCriterion criterion, int[] rows)
    {
        var workbook = CreateWorkbook(cell => cell.Value = new DateTime(2026, 1, 2), cell => cell.Value = new DateTime(2026, 1, 3), cell => cell.Value = true, cell => cell.Value = false);
        workbook.Sheets[0].AddFilter(new SheetFilter(criterion, RangeRef.Parse("A1:A5")));

        AssertVisibleRowsBeforeAndAfterSave(rows, workbook);
    }

    public static TheoryData<FilterCriterion, int[]> NumberFilters => new()
    {
        { new InListCriterion { Column = 0, Values = [1.5] }, [1] },
        { new EqualToCriterion { Column = 0, Value = 1.5 }, [1] },
        { new GreaterThanCriterion { Column = 0, Value = 1.5 }, [2] }
    };

    [Theory]
    [MemberData(nameof(NumberFilters))]
    public void Save_KeepsFilterNumbers_InACultureWithADecimalComma(FilterCriterion criterion, int[] rows)
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var workbook = CreateWorkbook(Number(1.5), Number(15), Number(1));
            workbook.Sheets[0].AddFilter(new SheetFilter(criterion, RangeRef.Parse("A1:A4")));

            AssertVisibleRowsBeforeAndAfterSave(rows, workbook);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("1", new[] { 2, 3 })]
    [InlineData("1.00", new[] { 4, 6 })]
    [InlineData("001", new[] { 1, 5 })]
    [InlineData("$1.00", new[] { 7, 8 })]
    [InlineData("1.0", new[] { 9, 10 })]
    [InlineData("Apple", new[] { 11, 12 })]
    public void Load_TextFilter_ShowsTheCellsThatDisplayTheText(string text, int[] expected)
    {
        var sheet = Load($"<filters><filter val=\"{text}\"/></filters>",
            Text("001"), Text("1"), Number(1), Number(1, "0.00"), Number(1, "000"), Text("1.00"),
            Number(1, "$#,##0.00"), Text("$1.00"), Number(1.01, "0.0"), Number(0.99, "0.0"), Text("Apple"), Text("APPLE"));

        AssertVisibleRowsBeforeAndAfterSave(expected, sheet.Workbook);
    }

    [Theory]
    [InlineData("en-US", "$1,234.50")]
    [InlineData("de-DE", "$1.234,50")]
    public void Save_WritesNumbersAsTheCellsDisplayThem(string culture, string displayed)
    {
        foreach (var value in new object[] { 1234.5, displayed })
        {
            var workbook = CreateWorkbook(Number(1234.5, "$#,##0.00"), Number(2, "$#,##0.00"));
            workbook.Culture = CultureInfo.GetCultureInfo(culture);
            workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [value, 3]);

            Assert.Equal(["$1,234.50", "3"], ReadSheet(workbook).Descendants(Ns + "filter").Select(filter => filter.Attribute("val")!.Value));
            AssertVisibleRowsBeforeAndAfterSave([1], workbook);
        }
    }

    [Theory]
    [InlineData("mm/dd/yyyy")]
    [InlineData("\"y")]
    public void Load_TextFilter_ShowsANumberThatIsTooLargeForItsDateFormat(string format)
    {
        var sheet = Load("<filters><filter val=\"#######\"/></filters>", Number(1e10, format), Text("a"));

        AssertVisibleRowsBeforeAndAfterSave([1], sheet.Workbook);
    }

    [Fact]
    public void Save_KeepsTheRowsOfTextThatDiffersByCulture()
    {
        var workbook = CreateWorkbook(Number(1.234, "#,##0.###"), Number(1234, "#,##0.###"), Number(1.5, "@"));
        workbook.Culture = CultureInfo.GetCultureInfo("de-DE");

        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, ["1,234"]);
        AssertVisibleRowsBeforeAndAfterSave([1], workbook);

        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, ["1,5"]);
        AssertVisibleRowsBeforeAndAfterSave([3], workbook);
    }

    [Fact]
    public void Save_KeepsTheRowsOfNumbersThatTheFormatHides()
    {
        var workbook = CreateWorkbook(Number(0, "0;-0;;@"), Number(5, "0;-0;;@"));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [0]);

        AssertVisibleRowsBeforeAndAfterSave([1], workbook);
    }

    [Fact]
    public void Save_WritesTheItemsOfAllRowsInTheAutoFilterRange()
    {
        var workbook = CreateWorkbook(Number(1, "$0.00"), Number(2, "$0.00"), Number(3, "$0.00"));
        workbook.Sheets[0].AddFilter(new SheetFilter(new InListCriterion { Column = 0, Values = [1, 3] }, RangeRef.Parse("A1:A3")));

        AssertVisibleRowsBeforeAndAfterSave([1, 3], workbook);
    }

    [Fact]
    public void ApplyValueFilter_NumberOfADateBefore1900_ShowsThatDate()
    {
        var date = new DateTime(1850, 5, 5);
        var workbook = CreateWorkbook(cell => { cell.Value = date; cell.Format.NumberFormat = "yyyy"; }, Number(2, "yyyy"));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [date.ToNumber()]);

        AssertVisibleRowsBeforeAndAfterSave([1], workbook);
    }

    [Fact]
    public void Save_WritesNumbersWithoutAFormatAsExcelDisplaysThem()
    {
        var workbook = CreateWorkbook(Number(1d / 3), Number(1d / 3, "@"), Number(1234567890123), Number(0.5));
        workbook.Culture = CultureInfo.InvariantCulture;
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [1d / 3, "1.23457E+12"]);

        Assert.Equal(["0.333333333", "1.23457E+12"], ReadSheet(workbook).Descendants(Ns + "filter").Select(filter => filter.Attribute("val")!.Value));
        AssertVisibleRowsBeforeAndAfterSave([1, 2, 3], workbook);
    }

    [Fact]
    public void ApplyValueFilter_Text_UsesTheFormatSectionOfTheNumber()
    {
        var workbook = CreateWorkbook(Number(3000000, "0.00;yyyy"), Number(5, "0.00;yyyy"), Number(1, "0.00;yyyy"));
        workbook.Culture = CultureInfo.InvariantCulture;
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, ["3000000.00", 5]);

        Assert.Equal(["3000000.00", "5.00"], ReadSheet(workbook).Descendants(Ns + "filter").Select(filter => filter.Attribute("val")!.Value));
        AssertVisibleRowsBeforeAndAfterSave([1, 2], workbook);
    }

    [Fact]
    public void ApplyValueFilter_Text_ShowsTheDatesThatDisplayIt()
    {
        var workbook = CreateWorkbook(Number(46024, "yyyy"), Number(46024, "mm/dd/yyyy"), Text("2026"));
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, ["2026"]);

        AssertVisibleRowsBeforeAndAfterSave([1, 3], workbook);
    }

    [Theory]
    [InlineData(null, "01/02/2026 00:00:00")]
    [InlineData("@", 46024)]
    [InlineData("@", "01/02/2026 00:00:00")]
    [InlineData(";;;", 46024)]
    public void Save_KeepsTheRowsOfADateCellWithoutADateFormat(string? format, object value)
    {
        var workbook = CreateWorkbook(
            cell => { cell.Value = new DateTime(2026, 1, 2); cell.Format.NumberFormat = format; },
            cell => { cell.Value = new DateTime(2026, 1, 3); cell.Format.NumberFormat = format; });
        workbook.Culture = CultureInfo.InvariantCulture;
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [value]);

        AssertVisibleRowsBeforeAndAfterSave([1], workbook);
    }

    [Theory]
    [InlineData("$1.00")]
    [InlineData(" $1.00 ")]
    [InlineData(1)]
    public void ApplyValueFilter_IgnoresLeadingAndTrailingSpaces(object value)
    {
        const string accounting = "_($* #,##0.00_);_($* (#,##0.00);_($* \"-\"??_);_(@_)";
        var workbook = CreateWorkbook(Number(1, accounting), Number(1, "$0.00"), Number(2, accounting), Text("\u00A0$1.00"));
        workbook.Culture = CultureInfo.InvariantCulture;
        workbook.Sheets[0].AutoFilter.ApplyValueFilter(0, [value]);

        Assert.Equal("$1.00", Assert.Single(ReadSheet(workbook).Descendants(Ns + "filter")).Attribute("val")!.Value);
        AssertVisibleRowsBeforeAndAfterSave([1, 2], workbook);
    }
}
