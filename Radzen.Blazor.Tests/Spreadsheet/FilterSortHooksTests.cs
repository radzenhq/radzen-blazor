using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class FilterSortHooksTests
{
    private const int DataRows = 100_000;

    private sealed class OnDemandSheet : Worksheet
    {
        public OnDemandSheet() : base(DataRows + 1, 3)
        {
            Store = new OnDemandStore(this);
            Cells = Store;
            AutoFilter.Range = new RangeRef(new CellRef(0, 0), new CellRef(DataRows, 2));
        }

        public OnDemandStore Store { get; }
    }

    private sealed class OnDemandStore(Worksheet sheet) : CellStore(sheet)
    {
        public int Created => data.Count;

        public override Cell this[int row, int column]
        {
            get
            {
                if (TryGet(row, column, out var existing))
                {
                    return existing;
                }

                var cell = base[row, column];
                cell.Value = row == 0 ? $"Column {column}" : $"Value {row}";
                return cell;
            }
            set => base[row, column] = value;
        }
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

    private static IRenderedComponent<RadzenSpreadsheet> Render(TestContext ctx, Worksheet sheet,
        Action<SpreadsheetLoadColumnFilterDataEventArgs> load = null, Action<ICommand> handle = null)
    {
        var workbook = new Workbook();
        workbook.AddSheet(sheet);

        return ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, workbook);

            if (load is not null)
            {
                p.Add(x => x.LoadColumnFilterData, load);
            }

            if (handle is not null)
            {
                p.Add(x => x.CommandExecuting, (SpreadsheetCommandEventArgs args) =>
                {
                    handle(args.Command);
                    args.PreventDefault();
                });
            }
        });
    }

    private static IRenderedComponent<CellView> Header(IRenderedComponent<RadzenSpreadsheet> c, int column) =>
        c.FindComponents<CellView>().First(view => view.Instance.Row == 0 && view.Instance.Column == column);

    private static string MenuIcon(IRenderedComponent<RadzenSpreadsheet> c, int column) =>
        Header(c, column).FindComponent<RadzenButton>().Instance.Icon;

    private static string SortIcon(IRenderedComponent<RadzenSpreadsheet> c, int column) =>
        Header(c, column).FindComponents<RadzenIcon>().SingleOrDefault()?.Instance.Icon;

    private static IRenderedComponent<CellMenu> OpenMenu(IRenderedComponent<RadzenSpreadsheet> c, int column)
    {
        foreach (var popup in c.FindComponents<RadzenPopup>().Where(popup => popup.Instance.IsOpen))
        {
            popup.InvokeAsync(popup.Instance.OnClose);
        }

        Header(c, column).Find("button.rz-spreadsheet-cell-chevron").Click();
        return c.FindComponent<CellMenu>();
    }

    private static Dictionary<string, bool> Values(IRenderedComponent<CellMenu> menu)
    {
        var labels = menu.FindComponents<RadzenLabel>().ToDictionary(label => label.Instance.Component!, label => label.Instance.Text!);
        return menu.FindComponents<RadzenCheckBox<bool>>().ToDictionary(box => labels[box.Instance.Name!], box => box.Instance.Value);
    }

    private static Task Untick(IRenderedComponent<CellMenu> menu, string text) => SetTicked(menu, text, false);

    private static Task SetTicked(IRenderedComponent<CellMenu> menu, string text, bool ticked)
    {
        var name = menu.FindComponents<RadzenLabel>().Single(label => label.Instance.Text == text).Instance.Component;
        var box = menu.FindComponents<RadzenCheckBox<bool>>().Single(box => box.Instance.Name == name);
        return menu.InvokeAsync(() => box.Instance.Change.InvokeAsync(ticked));
    }

    private static void Click(IRenderedComponent<CellMenu> menu, string text) =>
        menu.FindAll("button").Single(button => button.TextContent.Contains(text, StringComparison.Ordinal)).Click();

    private static void ClickItem(IRenderedComponent<CellMenu> menu, string text) =>
        menu.FindAll(".rz-navigation-item-link").Single(item => item.TextContent.Contains(text, StringComparison.Ordinal)).Click();

    private static SheetFilter External(FilterCriterion criterion, int column) =>
        new(criterion, new RangeRef(new CellRef(0, column), new CellRef(DataRows, column))) { IsExternal = true };

    private static InListCriterion ChosenList(ICommand command) =>
        Assert.IsType<InListCriterion>(Assert.IsType<FilterCommand>(command).Filter.Criterion);

    [Fact]
    public void Menu_ListsTheApplicationsValues_WithoutReadingTheColumn()
    {
        using var ctx = CreateContext();
        var sheet = new OnDemandSheet();
        SpreadsheetLoadColumnFilterDataEventArgs seen = null;
        var c = Render(ctx, sheet, args =>
        {
            seen = args;
            args.Data = ["Pears", "Apples", "Pears", 12.5, 1, "001", null, " "];
        });
        var before = sheet.Store.Created;

        var menu = OpenMenu(c, 1);

        Assert.Same(sheet, seen.Worksheet);
        Assert.Equal((0, 1), (seen.Row, seen.Column));
        Assert.Equal(sheet.AutoFilter.Range, seen.Range);
        Assert.Equal(["Pears", "Apples", "12.5", "1", "(Blank)"], Values(menu).Keys);
        Assert.All(Values(menu).Values, Assert.True);
        Assert.Equal(before, sheet.Store.Created);
    }

    [Fact]
    public void Menu_ReadsTheSheet_WhenTheHandlerSetsNoData()
    {
        using var ctx = CreateContext();
        var sheet = new Worksheet(3, 2);
        sheet.Cells[1, 0].Value = "Cables";
        sheet.Cells[2, 0].Value = "Docks";
        sheet.AutoFilter.Range = RangeRef.Parse("A1:B3");
        sheet.AddFilter(new SheetFilter(new InListCriterion { Column = 0, Values = ["Elsewhere"] }, RangeRef.Parse("A1:A3")) { IsExternal = true });
        sheet.AddFilter(new SheetFilter(new InListCriterion { Column = 1, Values = ["Elsewhere"] }, RangeRef.Parse("B1:B3")) { IsExternal = true });
        var c = Render(ctx, sheet, _ => { });

        Assert.Equal(new Dictionary<string, bool> { ["Cables"] = true, ["Docks"] = true }, Values(OpenMenu(c, 0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Menu_IgnoresValuesThatArriveAfterAnotherButtonWasClicked(bool listValidation)
    {
        using var ctx = CreateContext();
        var workbook = new Workbook();
        var sheet = new OnDemandSheet();
        sheet.Validation.Add(RangeRef.Parse("B2"), new DataValidationRule { Type = DataValidationType.List, Formula1 = "\"a,b\"" });
        workbook.AddSheet(sheet);
        var slow = new TaskCompletionSource();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, workbook)
            .Add(x => x.LoadColumnFilterData, async (SpreadsheetLoadColumnFilterDataEventArgs args) =>
            {
                if (args.Column == 0)
                {
                    await slow.Task;
                }

                args.Data = [$"From {args.Column}"];
            }));

        var first = Header(c, 0).Find("button.rz-spreadsheet-cell-chevron").ClickAsync(new());
        var row = listValidation ? 1 : 0;
        c.FindComponents<CellView>().First(view => view.Instance.Row == row && view.Instance.Column == 1).Find("button.rz-spreadsheet-cell-chevron").Click();
        slow.SetResult();
        await first;

        Assert.Equal(listValidation ? [] : ["From 1"], c.FindComponents<CellMenu>().SelectMany(menu => Values(menu).Keys));
    }

    [Fact]
    public async Task ChoosingValues_GivesTheFilterToTheApplication()
    {
        using var ctx = CreateContext();
        var sheet = new OnDemandSheet();
        ICommand command = null;
        var c = Render(ctx, sheet, args => args.Data = ["Apples", "Pears", 3, null], seen => command = seen);
        var before = sheet.Store.Created;

        var menu = OpenMenu(c, 1);
        await Untick(menu, "Pears");
        Click(menu, "OK");

        Assert.Equal(1, Assert.IsType<FilterCommand>(command).Filter.Column);
        Assert.Equal(["Apples", 3, null], ChosenList(command).Values);
        Assert.Empty(sheet.Filters);
        Assert.Equal(before, sheet.Store.Created);
    }

    [Fact]
    public async Task ChoosingValues_KeepsFilteredValuesThatTheApplicationDidNotList()
    {
        using var ctx = CreateContext();
        var sheet = new OnDemandSheet();
        sheet.AddFilter(External(new InListCriterion { Column = 1, Values = ["Apples", "Pears", "3", 46024] }, 1));
        ICommand command = null;
        var c = Render(ctx, sheet, args => args.Data = ["Apples", 3, new DateTime(2026, 1, 2), "Plums"], seen => command = seen);

        var menu = OpenMenu(c, 1);
        Assert.Equal([true, true, true, false], Values(menu).Values);
        await Untick(menu, "3");
        await Untick(menu, Values(menu).Keys.ElementAt(2));
        Click(menu, "OK");
        Assert.Equal(["Apples", "Pears"], ChosenList(command).Values);

        menu = OpenMenu(c, 1);
        foreach (var text in Values(menu).Keys.Take(3))
        {
            await Untick(menu, text);
        }

        Assert.True(menu.FindComponents<RadzenButton>().Single(button => button.Instance.Text == "OK").Instance.Disabled);
        await menu.InvokeAsync(() => menu.FindComponent<RadzenCheckBox<bool?>>().Instance.Change.InvokeAsync(false));
        await SetTicked(menu, "Plums", true);
        Click(menu, "OK");
        Assert.Equal(["Plums"], ChosenList(command).Values);
    }

    [Fact]
    public async Task ChoosingValues_KeepsAFilteredDate_WhenTheApplicationListsItsSerialNumber()
    {
        using var ctx = CreateContext();
        var sheet = new OnDemandSheet();
        var date = new DateTime(2026, 1, 2);
        sheet.AddFilter(External(new InListCriterion { Column = 1, Values = [date, "Apples"] }, 1));
        ICommand command = null;
        var c = Render(ctx, sheet, args => args.Data = [46024, "Apples", "Pears", "Plums"], seen => command = seen);

        var menu = OpenMenu(c, 1);
        Assert.Equal([false, true, false, false], Values(menu).Values);
        await SetTicked(menu, "Pears", true);
        Click(menu, "OK");

        Assert.Equal(new HashSet<object> { date, "Apples", "Pears" }, ChosenList(command).Values.ToHashSet());
    }

    [Theory]
    [InlineData("", true)]
    [InlineData(null, false)]
    public async Task Menu_TicksTheValuesThatTheFilterKeeps(string blank, bool blankTicked)
    {
        using var ctx = CreateContext();
        var sheet = new Worksheet(3, 2);
        sheet.Cells[1, 0].Value = 1;
        sheet.Cells[2, 0].Data = CellData.FromString("001");
        sheet.AutoFilter.Range = RangeRef.Parse("A1:B3");
        sheet.AddFilter(new SheetFilter(new InListCriterion { Column = 0, Values = ["001"] }, RangeRef.Parse("A1:A3")));
        var c = Render(ctx, sheet, args => args.Data = [1, 2, blank]);

        Assert.False(sheet.Rows.IsHidden(1));
        Assert.Equal([true, false, false], Values(OpenMenu(c, 0)).Values);

        await c.InvokeAsync(() => sheet.AddFilter(new SheetFilter(new OrCriterion
        {
            Criteria = [new GreaterThanCriterion { Column = 0, Value = 1 }, new EqualToCriterion { Column = 0, Value = "" }]
        }, RangeRef.Parse("A1:A3")) { IsExternal = true }));

        Assert.Equal([false, true, blankTicked], Values(OpenMenu(c, 0)).Values);
    }

    [Fact]
    public async Task ChoosingDates_FiltersTheDatesOfTheSheet()
    {
        using var ctx = CreateContext();
        var sheet = new Worksheet(4, 2);
        sheet.Cells[1, 0].Value = new DateTime(2026, 1, 2);
        sheet.Cells[2, 0].Value = new DateTime(2026, 1, 3);
        sheet.Cells[3, 0].Value = new DateTime(2026, 5, 5);
        sheet.AutoFilter.Range = RangeRef.Parse("A1:B4");
        sheet.AddFilter(new SheetFilter(new InListCriterion { Column = 0, DateGroups = [new() { Year = 2026 }] }, RangeRef.Parse("A1:A4")));
        var c = Render(ctx, sheet, args => args.Data = [new DateTime(2026, 1, 2), new DateTime(2026, 1, 3), new DateTime(2025, 1, 1), new DateTime(2024, 1, 1)]);

        var menu = OpenMenu(c, 0);
        Assert.Equal([true, true, false, false], Values(menu).Values);
        await Untick(menu, Values(menu).Keys.First());
        await SetTicked(menu, Values(menu).Keys.First(), true);
        await SetTicked(menu, Values(menu).Keys.ElementAt(2), true);
        Click(menu, "OK");
        Assert.Equal([false, false, false], Enumerable.Range(1, 3).Select(sheet.Rows.IsHidden));

        menu = OpenMenu(c, 0);
        await Untick(menu, Values(menu).Keys.First());
        Click(menu, "OK");

        Assert.Equal((true, false), (sheet.Rows.IsHidden(1), sheet.Rows.IsHidden(2)));
    }

    [Fact]
    public void ClearFilterAndSort_GiveTheirCommandsToTheApplication()
    {
        using var ctx = CreateContext();
        var sheet = new OnDemandSheet();
        var filter = External(new InListCriterion { Column = 1, Values = ["Apples"] }, 1);
        sheet.AddFilter(filter);
        ICommand command = null;
        var c = Render(ctx, sheet, args => args.Data = ["Apples", "Pears"], seen => command = seen);
        var before = sheet.Store.Created;

        ClickItem(OpenMenu(c, 1), "Clear");
        Assert.Same(filter, Assert.IsType<RemoveFilterCommand>(command).Filter);

        ClickItem(OpenMenu(c, 2), "Sort descending");
        var sort = Assert.IsType<SortCommand>(command);
        Assert.Equal((2, SortOrder.Descending, sheet.AutoFilter.Range, true), (sort.Column, sort.Order, sort.Range, sort.SkipHeaderRow));
        Assert.Equal(before, sheet.Store.Created);
    }

    [Fact]
    public async Task Header_ShowsItsFilterAndSortOrder()
    {
        using var ctx = CreateContext();
        var sheet = new Worksheet(3, 2);
        sheet.AutoFilter.Range = RangeRef.Parse("A1:B3");
        var c = Render(ctx, sheet);
        Assert.Equal(("expand_more", null), (MenuIcon(c, 1), SortIcon(c, 1)));

        await c.InvokeAsync(() => sheet.AddFilter(new SheetFilter(new IsNullCriterion { Column = 1 }, RangeRef.Parse("A1:B3")) { IsExternal = true }));
        await c.InvokeAsync(() => sheet.SetSortIndicator(0, 1, SortOrder.Ascending));
        Assert.Equal(("filter_alt", "arrow_upward"), (MenuIcon(c, 1), SortIcon(c, 1)));

        await c.InvokeAsync(() => sheet.Sort(RangeRef.Parse("A2:B3"), SortOrder.Descending, 0));
        await c.InvokeAsync(() => sheet.ClearFilters());
        Assert.Equal(("expand_more", null), (MenuIcon(c, 1), SortIcon(c, 1)));
        Assert.Equal(("expand_more", "arrow_downward"), (MenuIcon(c, 0), SortIcon(c, 0)));
    }
}
