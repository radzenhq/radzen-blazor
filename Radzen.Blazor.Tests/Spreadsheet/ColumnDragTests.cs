using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class ColumnDragTests : IDisposable
{
    private const string Indicator = ".rz-spreadsheet-column-drop-indicator";

    private readonly TestContext context = new();
    private readonly Worksheet sheet = new Workbook().AddSheet("Sheet1", 10, 6);

    public ColumnDragTests()
    {
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.Setup<VirtualRegion>("Radzen.createVirtualItemContainer", _ => true)
            .SetResult(new VirtualRegion { Width = 1000, Height = 600, ScrollWidth = 1000, ScrollHeight = 600 });
        context.Services.AddRadzenComponents();

        for (var column = 0; column < 6; column++)
        {
            sheet.Cells[0, column].Value = ((char)('A' + column)).ToString();
            sheet.Columns[column] = 100;
        }
    }

    public void Dispose() => context.Dispose();

    private string Headers => string.Concat(Enumerable.Range(0, 6).Select(column => sheet.Cells[0, column].Value));

    private IRenderedComponent<RadzenSpreadsheet> Render(Action<ComponentParameterCollectionBuilder<RadzenSpreadsheet>>? configure = null) =>
        context.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, sheet.Workbook);
            configure?.Invoke(p);
        });

    private Task Select(IRenderedComponent<RadzenSpreadsheet> spreadsheet, int column) => spreadsheet.InvokeAsync(() => sheet.Selection.Select(new ColumnRef(column)));

    private static async Task Press(IRenderedComponent<RadzenSpreadsheet> spreadsheet, int column, int moveBy)
    {
        await spreadsheet.InvokeAsync(() => spreadsheet.Instance.OnColumnPointerDownAsync(new CellEventArgs { Column = column, Pointer = new PointerEventArgs { ClientX = 500, OffsetX = 50 } }));
        await spreadsheet.InvokeAsync(() => spreadsheet.Instance.OnColumnPointerMoveAsync(new PointerEventArgs { ClientX = 500 + moveBy }));
    }

    private static Task Release(IRenderedComponent<RadzenSpreadsheet> spreadsheet) => spreadsheet.InvokeAsync(spreadsheet.Instance.OnSelectionPointerUpAsync);

    [Theory]
    [InlineData(1, 160, "ACBDEF", 2)]
    [InlineData(1, 260, "ACDBEF", 3)]
    [InlineData(1, 900, "ACDEFB", 5)]
    [InlineData(3, -210, "ADBCEF", 1)]
    [InlineData(3, -900, "DABCEF", 0)]
    [InlineData(1, 90, "ABCDEF", 1)]
    public async Task DraggingASelectedColumn_MovesItAndKeepsItSelected(int column, int moveBy, string expected, int target)
    {
        var spreadsheet = Render();
        await Select(spreadsheet, column);

        await Press(spreadsheet, column, moveBy);
        Assert.Equal(target != column, spreadsheet.FindAll(Indicator).Count > 0);

        await Release(spreadsheet);
        Assert.Equal((expected, target), (Headers, sheet.Selection.Range.Start.Column));
        Assert.Empty(spreadsheet.FindAll(Indicator));

        await spreadsheet.InvokeAsync(() => spreadsheet.Instance.Undo());
        Assert.Equal("ABCDEF", Headers);
    }

    [Fact]
    public async Task DraggingAnotherColumn_SelectsColumns()
    {
        var spreadsheet = Render();
        await Select(spreadsheet, 4);

        await Press(spreadsheet, 1, 200);
        await Release(spreadsheet);

        Assert.Equal(("ABCDEF", 1, 3), (Headers, sheet.Selection.Range.Start.Column, sheet.Selection.Range.End.Column));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EscapeOrACancelledPointer_CancelsTheDrag(bool escape)
    {
        var spreadsheet = Render();
        await Select(spreadsheet, 1);

        await Press(spreadsheet, 1, 260);
        await spreadsheet.InvokeAsync(async () =>
        {
            if (escape)
            {
                await spreadsheet.Instance.OnKeyDownAsync(new KeyboardEventArgs { Key = "Escape", Code = "Escape" }, true);
            }
            else
            {
                spreadsheet.Instance.OnColumnPointerCancelAsync();
            }
        });
        Assert.Empty(spreadsheet.FindAll(Indicator));

        await Release(spreadsheet);
        Assert.Equal("ABCDEF", Headers);
    }

    [Fact]
    public async Task MoveThatSplitsATable_ShowsNoIndicatorAndDoesNothing()
    {
        sheet.AddTable("Sales", RangeRef.Parse("B1:C5"));
        var spreadsheet = Render();
        await Select(spreadsheet, 1);

        await Press(spreadsheet, 1, 360);
        Assert.Empty(spreadsheet.FindAll(Indicator));

        await Release(spreadsheet);
        Assert.Equal("ABCDEF", Headers);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task ReadOnlyOrWithoutColumnReorder_ColumnsAreNotDraggable(bool readOnly, bool allowColumnReorder)
    {
        var spreadsheet = Render(p => p.Add(x => x.ReadOnly, readOnly).Add(x => x.AllowColumnReorder, allowColumnReorder));
        await Select(spreadsheet, 1);
        Assert.Empty(spreadsheet.FindAll(".rz-spreadsheet-header-draggable"));

        await Press(spreadsheet, 1, 260);
        await Release(spreadsheet);

        Assert.Equal("ABCDEF", Headers);
    }

    [Fact]
    public async Task ProtectedSheet_ColumnsAreNotDraggable()
    {
        sheet.Protection.IsProtected = true;
        var spreadsheet = Render();
        await Select(spreadsheet, 1);
        Assert.Empty(spreadsheet.FindAll(".rz-spreadsheet-header-draggable"));

        await Press(spreadsheet, 1, 260);
        await Release(spreadsheet);

        Assert.Equal(("ABCDEF", 1), (Headers, sheet.Selection.Range.Start.Column));
    }

    [Theory]
    [InlineData(0, 260, "BDAEF")]
    [InlineData(3, -260, "DABEF")]
    public async Task Dragging_WorksAcrossFrozenAndHiddenColumns(int column, int moveBy, string expected)
    {
        sheet.Columns.Frozen = 1;
        sheet.Columns.Hide(2);
        var spreadsheet = Render();
        await Select(spreadsheet, column);

        await Press(spreadsheet, column, moveBy);
        await Release(spreadsheet);

        Assert.Equal(expected, string.Concat(Enumerable.Range(0, 6).Where(index => !sheet.Columns.IsHidden(index)).Select(index => sheet.Cells[0, index].Value)));
    }

    [Fact]
    public async Task WithoutEditing_ColumnsCanStillBeMoved()
    {
        var spreadsheet = Render(p => p.Add(x => x.AllowEditing, false));
        await Select(spreadsheet, 1);

        await Press(spreadsheet, 1, 260);
        await Release(spreadsheet);

        Assert.Equal("ACDBEF", Headers);
    }

    [Theory]
    [InlineData(false, true, "move-column-left,move-column-right")]
    [InlineData(true, false, "insert-column-before,insert-column-after,delete-column")]
    [InlineData(true, true, "insert-column-before,insert-column-after,move-column-left,move-column-right,delete-column")]
    public async Task Menu_ShowsTheAllowedColumnItems(bool allowEditing, bool allowColumnReorder, string expected)
    {
        var spreadsheet = Render(p => p.Add(x => x.AllowEditing, allowEditing).Add(x => x.AllowColumnReorder, allowColumnReorder)
            .Add(x => x.AllowClipboard, false).Add(x => x.AllowResizing, false));

        var menu = await OpenMenu(spreadsheet, 1);

        Assert.Equal(expected, string.Join(',', menu.Items!.Select(item => item.Value)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Application_CanCancelTheMove(bool allowEditing)
    {
        MoveColumnCommand? command = null;
        var spreadsheet = Render(p => p.Add(x => x.AllowEditing, allowEditing).Add(x => x.CommandExecuting, EventCallback.Factory.Create<SpreadsheetCommandEventArgs>(this, args =>
        {
            command = args.Command as MoveColumnCommand;
            args.PreventDefault();
        })));
        await Select(spreadsheet, 1);

        await Press(spreadsheet, 1, 260);
        await Release(spreadsheet);

        Assert.Equal((1, 3, "ABCDEF"), (command!.FromIndex, command.ToIndex, Headers));
    }

    [Theory]
    [InlineData(1, "move-column-left", "BACDEF", 0)]
    [InlineData(1, "move-column-right", "ACDBEF", 3)]
    public async Task MenuItems_MoveTheColumnPastTheNextVisibleOne(int column, string item, string expected, int target)
    {
        sheet.Columns.Hide(2);
        var spreadsheet = Render();
        var menu = await OpenMenu(spreadsheet, column);

        await spreadsheet.InvokeAsync(() => menu.Click!(new MenuItemEventArgs { Value = item }));

        Assert.Equal((expected, target), (Headers, sheet.Selection.Range.Start.Column));
    }

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(2, false, true)]
    [InlineData(1, true, false)]
    [InlineData(3, true, true)]
    [InlineData(5, false, true)]
    public async Task MenuItems_SkipTablesAndMergedCellsOrAreDisabled(int column, bool left, bool right)
    {
        sheet.AddTable("Sales", RangeRef.Parse("B1:C5"));
        sheet.MergedCells.Add(RangeRef.Parse("D7:E7"));
        var menu = await OpenMenu(Render(), column);

        Assert.Equal((left, right), (menu.Items!.Single(item => Equals(item.Value, "move-column-left")).Disabled, menu.Items!.Single(item => Equals(item.Value, "move-column-right")).Disabled));
    }

    private async Task<ContextMenuOptions> OpenMenu(IRenderedComponent<RadzenSpreadsheet> spreadsheet, int column)
    {
        ContextMenuOptions? menu = null;
        context.Services.GetRequiredService<ContextMenuService>().OnOpen += (_, options) => menu = options;
        await spreadsheet.InvokeAsync(() => spreadsheet.Instance.OnColumnContextMenuAsync(new CellEventArgs { Column = column, Pointer = new PointerEventArgs() }));
        return menu!;
    }

    [Fact]
    public async Task OnlyASingleSelectedColumn_LooksDraggable()
    {
        var spreadsheet = Render();

        await Select(spreadsheet, 1);
        Assert.Equal("B", spreadsheet.Find(".rz-spreadsheet-header-draggable").TextContent.Trim());

        await spreadsheet.InvokeAsync(() => sheet.Selection.Merge(new CellRef(9, 2)));
        Assert.Empty(spreadsheet.FindAll(".rz-spreadsheet-header-draggable"));
    }
}
