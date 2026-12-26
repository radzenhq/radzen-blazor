using System.IO;
using System.Linq;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class ExternalFilterTests
{
    private static Worksheet CreateSheet()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 4, 3);
        sheet.Cells[0, 0].Value = "Product";
        sheet.Cells[1, 0].Value = "Cables";
        sheet.Cells[2, 0].Value = "Monitors";
        sheet.Cells[3, 0].Value = "Docks";
        sheet.AutoFilter.Range = RangeRef.Parse("A1:C4");
        return sheet;
    }

    private static SheetFilter Only(string value, bool external) =>
        new(new InListCriterion { Column = 0, Values = [value] }, RangeRef.Parse("A1:A4")) { IsExternal = external };

    private static int[] HiddenRows(Worksheet sheet) =>
        [.. Enumerable.Range(0, sheet.RowCount).Where(sheet.Rows.IsHidden)];

    [Fact]
    public void ExternalFilter_NeverChangesWhichRowsAreHidden()
    {
        var sheet = CreateSheet();
        sheet.Rows.Hide(2);
        var filter = Only("Cables", external: true);

        sheet.AddFilter(filter);
        Assert.Equal([2], HiddenRows(sheet));

        sheet.Sort(RangeRef.Parse("A2:C4"), SortOrder.Ascending);
        Assert.Equal([2], HiddenRows(sheet));

        sheet.RemoveFilter(filter);
        Assert.Equal([2], HiddenRows(sheet));

        sheet.AddFilter(filter);
        sheet.ClearFilters();
        Assert.Empty(sheet.Filters);
        Assert.Equal([2], HiddenRows(sheet));
    }

    [Fact]
    public void BuiltInFilter_StillHidesRows_NextToAnExternalOne()
    {
        var sheet = CreateSheet();
        sheet.AddFilter(new SheetFilter(new EqualToCriterion { Column = 1, Value = "x" }, RangeRef.Parse("B1:B4")) { IsExternal = true });

        sheet.AddFilter(Only("Monitors", external: false));
        Assert.Equal([1, 3], HiddenRows(sheet));

        sheet.AddFilter(Only("Monitors", external: true));
        Assert.Empty(HiddenRows(sheet));

        sheet.AddFilter(Only("Monitors", external: false));
        sheet.ClearFilters();
        Assert.Empty(HiddenRows(sheet));
    }

    [Fact]
    public void Column_IsTheOneColumnTheCriterionReads()
    {
        var range = RangeRef.Parse("A1:C4");

        Assert.Equal(2, new SheetFilter(new AndCriterion
        {
            Criteria = [new GreaterThanCriterion { Column = 2, Value = 1 }, new LessThanCriterion { Column = 2, Value = 9 }]
        }, range).Column);
        Assert.Null(new SheetFilter(new OrCriterion
        {
            Criteria = [new IsNullCriterion { Column = 0 }, new IsNullCriterion { Column = 1 }]
        }, range).Column);
    }

    [Fact]
    public void Xlsx_LeavesExternalFiltersOut()
    {
        var sheet = CreateSheet();
        sheet.AddFilter(Only("Cables", external: true));

        using var stream = new MemoryStream();
        sheet.Workbook.SaveToStream(stream);
        stream.Position = 0;
        var loaded = Workbook.LoadFromStream(stream).Sheets[0];

        Assert.Equal(RangeRef.Parse("A1:C4"), loaded.AutoFilter.Range);
        Assert.Empty(loaded.Filters);
    }
}
