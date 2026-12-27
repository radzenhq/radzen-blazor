using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class OnDemandCellStoreTests
{
    private const int LastRow = 200;

    // Row 0 is a header. A null value is a cell that the store does not have.
    private sealed class OnDemandSheet : Worksheet
    {
        public OnDemandSheet(params int?[] values) : base(LastRow + 1, 2) => Show(values);

        public void Show(int?[] values) => Cells = new OnDemandStore(this, values);
    }

    private sealed class OnDemandStore(Worksheet sheet, int?[] values) : CellStore(sheet)
    {
        public override Cell this[int row, int column]
        {
            get => TryGet(row, column, out var cell) ? cell : base[row, column];
            set => base[row, column] = value;
        }

        public override bool TryGet(int row, int column, out Cell cell)
        {
            if (base.TryGet(row, column, out cell))
            {
                return true;
            }

            object? value = column != 0 || row < 0 || row > values.Length ? null : row == 0 ? "Number" : values[row - 1];

            if (value is null)
            {
                return false;
            }

            cell = base[row, column];
            cell.Value = value;
            return true;
        }
    }

    private static int?[] Numbers => [.. Enumerable.Range(1, LastRow).Select(number => (int?)number)];

    private static OnDemandSheet CreateSheet(params int?[] values)
    {
        var sheet = new OnDemandSheet(values);
        new Workbook().AddSheet(sheet);
        sheet.AutoFilter.Range = new RangeRef(new CellRef(0, 0), new CellRef(LastRow, 1));
        return sheet;
    }

    private static TestContext CreateContext()
    {
        var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.Setup<VirtualRegion>("Radzen.createVirtualItemContainer", _ => true)
            .SetResult(new VirtualRegion { Width = 800, Height = 600, ScrollWidth = 800, ScrollHeight = 600 });
        ctx.Services.AddRadzenComponents();
        return ctx;
    }

    private static object?[] VisibleValues(Worksheet sheet) =>
        [.. Enumerable.Range(1, LastRow).Where(row => !sheet.Rows.IsHidden(row)).Select(row => sheet.Cells[row, 0].Value)];

    private static SheetFilter GreaterThan(int value) =>
        new(new GreaterThanCriterion { Column = 0, Value = value }, new RangeRef(new CellRef(0, 0), new CellRef(LastRow, 0)));

    [Fact]
    public void Filter_ReadsCellsThatWereNeverShown()
    {
        var sheet = CreateSheet(Numbers);

        sheet.AddFilter(GreaterThan(197));

        Assert.Equal([198d, 199d, 200d], VisibleValues(sheet));
    }

    [Fact]
    public void Copy_ReadsCellsThatWereNeverShown()
    {
        var sheet = CreateSheet(Numbers);

        Assert.Equal("150\n151\n152", sheet.GetDelimitedString(RangeRef.Parse("A151:A153")));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 9)]
    [InlineData(9, 100)]
    [InlineData(100, 151)]
    public async Task CtrlDown_StopsAtTheEdgesOfTheData(int from, int to)
    {
        using var ctx = CreateContext();
        var sheet = CreateSheet([.. Numbers.Select(number => number is (> 3 and < 9) or (> 100 and <= 150) ? null : number)]);
        var spreadsheet = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, sheet.Workbook));

        await spreadsheet.InvokeAsync(() => sheet.Selection.Select(new CellRef(from, 0)));
        await spreadsheet.InvokeAsync(() => spreadsheet.Instance.OnKeyDownAsync(
            new KeyboardEventArgs { Key = "ArrowDown", Code = "ArrowDown", CtrlKey = true }, true));

        Assert.Equal(new CellRef(to, 0), sheet.Selection.Cell);
    }

    [Fact]
    public void SortFromTheMenu_CanBeAppliedToTheSource()
    {
        using var ctx = CreateContext();
        var sheet = CreateSheet(Numbers);
        var filter = GreaterThan(197);
        sheet.AddFilter(filter);
        SortCommand? sort = null;

        var spreadsheet = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, sheet.Workbook)
            .Add(x => x.CommandExecuting, (SpreadsheetCommandEventArgs args) =>
            {
                sort = Assert.IsType<SortCommand>(args.Command);
                args.PreventDefault();
                sheet.Show([.. Numbers.Reverse()]);
                sheet.RemoveFilter(filter);
                sheet.AddFilter(filter);
            }));

        spreadsheet.FindComponents<CellView>().First(view => view.Instance.Row == 0 && view.Instance.Column == 0)
            .Find("button.rz-spreadsheet-cell-chevron").Click();
        spreadsheet.FindComponent<CellMenu>().FindAll(".rz-navigation-item-link")
            .Single(item => item.TextContent.Contains("Sort descending", StringComparison.OrdinalIgnoreCase)).Click();

        Assert.NotNull(sort);
        Assert.Equal((new RangeRef(new CellRef(1, 0), new CellRef(LastRow, 1)), 0, SortOrder.Descending), (sort.Range, sort.Column, sort.Order));
        Assert.Equal([200d, 199d, 198d], VisibleValues(sheet));
    }

    [Fact]
    public void Sort_DoesNothing_WhenTheRangeIsOnlyAHeader()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 2, 1);
        sheet.Cells[0, 0].Value = "Z header";
        sheet.Cells[1, 0].Value = "A row";

        var command = new SortCommand(sheet, RangeRef.Parse("A1:A1"), SortOrder.Ascending, 0, skipHeaderRow: true);

        Assert.False(command.Execute());
        Assert.Equal(RangeRef.Invalid, command.Range);
        Assert.Equal("Z header", sheet.Cells[0, 0].Value);
    }

    [Theory]
    [InlineData(false, "B2:C5")]
    [InlineData(true, "B3:C5")]
    public void MultiKeySortCommand_ExposesRangeAndKeys(bool skipHeaderRow, string expectedRange)
    {
        SortKey[] keys = [new() { ColumnIndex = 1, Order = SortOrder.Descending }, new() { ColumnIndex = 0 }];

        var command = new MultiKeySortCommand(CreateSheet(Numbers), RangeRef.Parse("B2:C5"), keys, skipHeaderRow);

        Assert.Equal(RangeRef.Parse(expectedRange), command.Range);
        Assert.Equal(keys, command.Keys);
    }

    [Fact]
    public void SortByKeys_DoesNothing_WhenTheRangeIsOnlyAHeader()
    {
        var sheet = new Workbook().AddSheet("Sheet1", 2, 1);
        sheet.Cells[0, 0].Value = "Z header";
        sheet.Cells[1, 0].Value = "A row";

        var command = new MultiKeySortCommand(sheet, RangeRef.Parse("A1:A1"), [new SortKey()], skipHeaderRow: true);

        Assert.False(command.Execute());
        Assert.Equal(RangeRef.Invalid, command.Range);
        Assert.Equal("Z header", sheet.Cells[0, 0].Value);
    }
}
