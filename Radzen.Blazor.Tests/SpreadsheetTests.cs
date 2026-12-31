using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Blazor;
using Radzen.Blazor.Spreadsheet;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Tests;

public class SpreadsheetTests
{
    private static TestContext CreateContext()
    {
        var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        // VirtualGrid relies on a JS-measured region. Loose mode returns null for class types,
        // which would NRE inside its first render. Hand it a stub so OnAfterRender completes.
        ctx.JSInterop.Setup<VirtualRegion>("Radzen.createVirtualItemContainer", _ => true)
            .SetResult(new VirtualRegion { Width = 800, Height = 600, ScrollWidth = 800, ScrollHeight = 600 });
        ctx.Services.AddRadzenComponents();
        return ctx;
    }

    private static Workbook NewWorkbook()
    {
        var wb = new Workbook();
        wb.AddSheet("Sheet1", 10, 10);
        return wb;
    }

    [Fact]
    public void CultureParameter_StampsWorkbookAndRerendersFormattedCells()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = 1234.5;
        sheet.Cells[0, 0].Format.NumberFormat = "#,##0.00";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, wb)
            .Add(x => x.Culture, CultureInfo.InvariantCulture));

        Assert.Same(CultureInfo.InvariantCulture, wb.Culture);
        Assert.Contains("1,234.50", c.Markup);

        var german = CultureInfo.GetCultureInfo("de-DE");
        c.SetParametersAndRender(p => p.Add(x => x.Culture, german));

        Assert.Same(german, wb.Culture);
        Assert.Contains("1.234,50", c.Markup);
    }

    [Fact]
    public void HandSetWorkbookCulture_SurvivesParameterSets()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, wb)
            .Add(x => x.Culture, CultureInfo.InvariantCulture));

        var german = CultureInfo.GetCultureInfo("de-DE");
        wb.Culture = german;

        c.SetParametersAndRender(p => p.Add(x => x.ReadOnly, true));

        Assert.Same(german, wb.Culture);
    }

    // ExecuteAsync triggers cell-change StateHasChanged callbacks that have to run on
    // the Blazor dispatcher. Wrap with InvokeAsync so tests can call the API freely.
    private static async Task<bool> Run(IRenderedComponent<RadzenSpreadsheet> c, ICommand command)
    {
        var result = false;
        await c.InvokeAsync(async () => result = await c.Instance.ExecuteAsync(command));
        return result;
    }

    // ── Default rendering ───────────────────────────────────────────────

    [Fact]
    public void Spreadsheet_Renders_HostCssClass()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>();
        Assert.Contains("rz-spreadsheet", c.Markup);
    }

    [Fact]
    public void Spreadsheet_Defaults_RenderToolbarFormulaBarAndSheetTabs()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, NewWorkbook()));

        Assert.Contains("rz-tabview", c.Markup);                       // toolbar
        Assert.Contains("rz-spreadsheet-formula-editor", c.Markup); // formula bar
        Assert.Contains("rz-spreadsheet-sheet-tabs", c.Markup);     // sheet strip
    }

    // ── ShowToolbar / ShowFormulaBar / ShowSheetTabs ────────────────────

    [Fact]
    public void ShowToolbar_False_HidesToolbarToolsetLabels()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.ShowToolbar, false);
        });

        // Every toolset label is gone; the bottom sheet-tabs strip stays.
        var home = RadzenStrings.ResourceManager.GetString(nameof(RadzenStrings.Spreadsheet_HomeTab))!;
        var insert = RadzenStrings.ResourceManager.GetString(nameof(RadzenStrings.Spreadsheet_InsertTab))!;
        Assert.DoesNotContain(home, c.Markup);
        Assert.DoesNotContain(insert, c.Markup);
    }

    [Fact]
    public void ShowFormulaBar_False_HidesFormulaEditor()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.ShowFormulaBar, false);
        });

        Assert.DoesNotContain("rz-spreadsheet-formula-editor", c.Markup);
    }

    [Fact]
    public void ShowSheetTabs_False_HidesSheetTabsStrip()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.ShowSheetTabs, false);
        });

        Assert.DoesNotContain("rz-spreadsheet-sheet-tabs", c.Markup);
    }

    [Fact]
    public void Headers_ByDefault_AreRendered()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, NewWorkbook()));

        Assert.Contains("rz-spreadsheet-column-header", c.Markup);
        Assert.Contains("rz-spreadsheet-row-header", c.Markup);
        Assert.Contains("rz-spreadsheet-corner-header", c.Markup);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Headers_RenderOnlyWhenEnabled(bool showColumnHeaders, bool showRowHeaders)
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.ShowColumnHeaders, showColumnHeaders);
            p.Add(x => x.ShowRowHeaders, showRowHeaders);
        });

        Assert.Equal(showColumnHeaders, c.Markup.Contains("rz-spreadsheet-column-header"));
        Assert.Equal(showRowHeaders, c.Markup.Contains("rz-spreadsheet-row-header"));
        Assert.Equal(showColumnHeaders && showRowHeaders, c.Markup.Contains("rz-spreadsheet-corner-header"));
        Assert.Contains("rz-spreadsheet-cell", c.Markup);
    }

    [Fact]
    public void Headers_CanBeToggledAtRuntime()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        Assert.Contains("rz-spreadsheet-column-header", c.Markup);

        c.SetParametersAndRender(p => p.Add(x => x.ShowColumnHeaders, false).Add(x => x.ShowRowHeaders, false));
        Assert.DoesNotContain("rz-spreadsheet-column-header", c.Markup);
        Assert.DoesNotContain("rz-spreadsheet-row-header", c.Markup);

        c.SetParametersAndRender(p => p.Add(x => x.ShowColumnHeaders, true).Add(x => x.ShowRowHeaders, true));
        Assert.Contains("rz-spreadsheet-column-header", c.Markup);
        Assert.Contains("rz-spreadsheet-row-header", c.Markup);
    }

    [Fact]
    public void Headers_Hidden_StayHiddenAfterSwitchingSheets()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        wb.AddSheet("Sheet2", 10, 10);
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.ShowColumnHeaders, false);
            p.Add(x => x.ShowRowHeaders, false);
        });

        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 1));

        Assert.Equal(1, c.Instance.SelectedSheetIndex);
        Assert.DoesNotContain("rz-spreadsheet-column-header", c.Markup);
        Assert.DoesNotContain("rz-spreadsheet-row-header", c.Markup);
        Assert.Contains("rz-spreadsheet-cell", c.Markup);

        c.SetParametersAndRender(p => p.Add(x => x.ShowColumnHeaders, true).Add(x => x.ShowRowHeaders, true));
        Assert.Contains("rz-spreadsheet-column-header", c.Markup);
        Assert.Contains("rz-spreadsheet-row-header", c.Markup);

        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 0));
        Assert.Contains("rz-spreadsheet-column-header", c.Markup);
        Assert.Contains("rz-spreadsheet-row-header", c.Markup);
    }

    [Fact]
    public void FrozenPanes_WithHeadersHidden_StillRenderSplitters()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Rows.Frozen = 1;
        sheet.Columns.Frozen = 1;

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.ShowColumnHeaders, false);
            p.Add(x => x.ShowRowHeaders, false);
        });

        Assert.Contains("rz-spreadsheet-vertical-splitter", c.Markup);
        Assert.Contains("rz-spreadsheet-horizontal-splitter", c.Markup);
    }

    // ── ChildContent (custom toolbar) ──

    [Fact]
    public void ChildContent_Replaces_DefaultToolsets()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.AddChildContent("<RadzenTabsItem Text=\"My Tab\"><div>my tools</div></RadzenTabsItem>");
        });

        // Default labels are gone, the supplied toolset is rendered, the toolbar shell stays.
        var home = RadzenStrings.ResourceManager.GetString(nameof(RadzenStrings.Spreadsheet_HomeTab))!;
        Assert.DoesNotContain(home, c.Markup);
        Assert.Contains("My Tab", c.Markup);
        Assert.Contains("rz-tabview", c.Markup);
    }

    [Fact]
    public void ChildContent_DoesNotInclude_TableDesignToolset_AutomaticallyInsideTable()
    {
        // ChildContent fully replaces the toolbar — the host does NOT inject the
        // Table Design tab. Users add the TableDesignToolset component themselves to opt in.
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.AddTable("T1", RangeRef.Parse("A1:B2"));
        sheet.Selection.Select(CellRef.Parse("A1"));

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.AddChildContent("<RadzenTabsItem Text=\"Only Mine\"><div /></RadzenTabsItem>");
        });

        var tableDesign = RadzenStrings.ResourceManager.GetString(nameof(RadzenStrings.Spreadsheet_TableDesignTab))!;
        Assert.Contains("Only Mine", c.Markup);
        Assert.DoesNotContain(tableDesign, c.Markup);
    }

    [Fact]
    public void TableDesignToolset_InChildContent_ShowsWhenCellInsideTable()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.AddTable("T1", RangeRef.Parse("A1:B2"));
        sheet.Selection.Select(CellRef.Parse("A1"));

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.AddChildContent<Radzen.Blazor.RadzenSpreadsheetTableDesignToolset>(tab =>
                tab.Add(t => t.Worksheet, sheet));
        });

        var tableDesign = RadzenStrings.ResourceManager.GetString(nameof(RadzenStrings.Spreadsheet_TableDesignTab))!;
        Assert.Contains(tableDesign, c.Markup);
    }

    [Fact]
    public void TableDesignToolset_InChildContent_HiddenWhenCellOutsideTable()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.AddTable("T1", RangeRef.Parse("A1:B2"));
        sheet.Selection.Select(CellRef.Parse("E5")); // outside table

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.AddChildContent<Radzen.Blazor.RadzenSpreadsheetTableDesignToolset>(tab =>
                tab.Add(t => t.Worksheet, sheet));
        });

        var tableDesign = RadzenStrings.ResourceManager.GetString(nameof(RadzenStrings.Spreadsheet_TableDesignTab))!;
        Assert.DoesNotContain(tableDesign, c.Markup);
    }

    // ── ReadOnly ────────────────────────────────────────────────────────

    [Fact]
    public async Task ReadOnly_True_RejectsExecuteAsync()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.ReadOnly, true);
        });

        var ran = await Run(c,new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
    }

    [Fact]
    public async Task ReadOnly_False_AllowsExecuteAsync()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "hello";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        var ran = await Run(c,new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.True(ran);
        Assert.Null(sheet.Cells["A1"].Value);
    }

    [Fact]
    public void ReadOnly_True_DisablesAddSheetButton()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.ReadOnly, true);
        });

        // The add-sheet button is inside the sheet tabs strip and should be disabled.
        var addButton = c.Find(".rz-spreadsheet-add-sheet");
        Assert.True(addButton.HasAttribute("disabled"));
    }

    // ── Allow* gating ───────────────────────────────────────────────────

    [Fact]
    public async Task AllowEditing_False_RejectsClearContents()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowEditing, false);
        });

        var ran = await Run(c,new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowFiltering_False_RejectsFilterCommand()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowFiltering, false);
        });

        var filter = new SheetFilter(new EqualToCriterion { Column = 0, Value = "x" }, RangeRef.Parse("A1:A5"));
        var ran = await Run(c,new FilterCommand(sheet, filter));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowSorting_False_RejectsSortCommand()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowSorting, false);
        });

        var ran = await Run(c,new SortCommand(sheet, RangeRef.Parse("A1:A5"), SortOrder.Ascending, 0));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowCellFormatting_False_RejectsFormatCommand()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowCellFormatting, false);
        });

        var ran = await Run(c,new FormatCommand(sheet, RangeRef.Parse("A1"), new Format { Bold = true }));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowMerge_False_RejectsMergeCommand()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowMerge, false);
        });

        var ran = await Run(c,new MergeCellsCommand(sheet, RangeRef.Parse("A1:B2")));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowImages_False_RejectsInsertImage()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowImages, false);
        });

        var image = new SheetImage { From = new CellAnchor { Row = 0, Column = 0 }, Width = 100, Height = 100 };
        var ran = await Run(c,new InsertImageCommand(sheet, image));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowCharts_False_RejectsInsertChart()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowCharts, false);
        });

        var chart = new SheetChart { From = new CellAnchor { Row = 0, Column = 0 } };
        var ran = await Run(c,new InsertChartCommand(sheet, chart));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowTables_False_RejectsInsertTable()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowTables, false);
        });

        var ran = await Run(c,new InsertTableCommand(sheet, "T1", RangeRef.Parse("A1:B2")));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowHyperlinks_False_RejectsHyperlinkCommand()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowHyperlinks, false);
        });

        var ran = await Run(c,new HyperlinkCommand(sheet, CellRef.Parse("A1"), new Hyperlink { Url = "https://example.com" }));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowDataValidation_False_RejectsDataValidation()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowDataValidation, false);
        });

        var rule = new DataValidationRule { Type = DataValidationType.WholeNumber };
        var ran = await Run(c,new DataValidationCommand(sheet, RangeRef.Parse("A1"), rule));

        Assert.False(ran);
    }

    [Fact]
    public async Task AllowConditionalFormatting_False_RejectsConditionalFormat()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowConditionalFormatting, false);
        });

        var rule = new GreaterThanRule { Value = 10, Format = new Format() };
        var ran = await Run(c,new ConditionalFormatCommand(sheet, RangeRef.Parse("A1"), rule));

        Assert.False(ran);
    }

    [Fact]
    public async Task DisabledAllowFlag_DoesNotAffectUnrelatedCommand()
    {
        // AllowImages = false should not block a FormatCommand. Independence check.
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowImages, false);
        });

        var ran = await Run(c,new FormatCommand(sheet, RangeRef.Parse("A1"), new Format { Bold = true }));

        Assert.True(ran);
    }

    // ── Undo / Redo gating ──────────────────────────────────────────────

    [Fact]
    public async Task AllowUndoRedo_False_DisablesCanUndoEvenWithHistory()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "hello";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));
        Assert.True(c.Instance.CanUndo);

        c.SetParametersAndRender(p => p.Add(x => x.AllowUndoRedo, false));

        Assert.False(c.Instance.CanUndo);
        Assert.False(c.Instance.CanRedo);
    }

    [Fact]
    public async Task ReadOnly_True_DisablesCanUndo()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "hello";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));
        Assert.True(c.Instance.CanUndo);

        c.SetParametersAndRender(p => p.Add(x => x.ReadOnly, true));

        Assert.False(c.Instance.CanUndo);
    }

    [Fact]
    public async Task Undo_IsNoOp_WhenAllowUndoRedoFalse()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "hello";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));
        Assert.Null(sheet.Cells["A1"].Value);

        c.SetParametersAndRender(p => p.Add(x => x.AllowUndoRedo, false));
        c.Instance.Undo();

        Assert.Null(sheet.Cells["A1"].Value); // not restored
    }

    // ── IsFeatureAllowed ────────────────────────────────────────────────

    [Fact]
    public void IsFeatureAllowed_ReturnsTrue_ByDefault()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, NewWorkbook()));

        foreach (SpreadsheetFeature f in System.Enum.GetValues(typeof(SpreadsheetFeature)))
        {
            Assert.True(c.Instance.IsFeatureAllowed(f), $"Feature {f} should be allowed by default");
        }
    }

    [Fact]
    public void IsFeatureAllowed_ReadOnly_TurnsOff_AllFeaturesExceptClipboard()
    {
        // Clipboard is intentionally decoupled from ReadOnly so view-only users can
        // still copy data unless the host explicitly sets AllowClipboard to false.
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.ReadOnly, true);
        });

        foreach (SpreadsheetFeature f in System.Enum.GetValues(typeof(SpreadsheetFeature)))
        {
            if (f == SpreadsheetFeature.Clipboard)
            {
                Assert.True(c.Instance.IsFeatureAllowed(f), "Clipboard should stay on under ReadOnly");
            }
            else
            {
                Assert.False(c.Instance.IsFeatureAllowed(f), $"Feature {f} should be off in ReadOnly mode");
            }
        }
    }

    [Fact]
    public void IsFeatureAllowed_AllowClipboard_False_TurnsOff_Clipboard_EvenWhenNotReadOnly()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.AllowClipboard, false);
        });

        Assert.False(c.Instance.IsFeatureAllowed(SpreadsheetFeature.Clipboard));
    }

    [Fact]
    public void IsFeatureAllowed_MapsToCorrectAllowParameter()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, NewWorkbook());
            p.Add(x => x.AllowCharts, false);
        });

        Assert.False(c.Instance.IsFeatureAllowed(SpreadsheetFeature.Charts));
        Assert.True(c.Instance.IsFeatureAllowed(SpreadsheetFeature.Editing));
        Assert.True(c.Instance.IsFeatureAllowed(SpreadsheetFeature.CellFormatting));
    }

    // ── CommandExecuting / PreventDefault ───────────────────────────────

    [Fact]
    public async Task CommandExecuting_Fires_BeforeCommandRuns()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "before";

        ICommand seen = null;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(args =>
            {
                seen = args.Command;
                // When this fires, the command MUST NOT have run yet.
                Assert.Equal("before", sheet.Cells["A1"].Value);
            }));
        });

        var cmd = new ClearContentsCommand(sheet, RangeRef.Parse("A1"));
        var ran = await Run(c,cmd);

        Assert.True(ran);
        Assert.Same(cmd, seen);
        Assert.Null(sheet.Cells["A1"].Value);
    }

    [Fact]
    public async Task PreventDefault_Sync_RejectsCommand()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "keep";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(args => args.PreventDefault()));
        });

        var ran = await Run(c,new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
        Assert.Equal("keep", sheet.Cells["A1"].Value);
    }

    [Fact]
    public async Task PreventDefault_Async_RejectsCommand()
    {
        // Whole point of the async refactor: PreventDefault must work after awaits.
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "keep";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(async args =>
            {
                await Task.Yield();
                args.PreventDefault();
            }));
        });

        var ran = await Run(c,new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
        Assert.Equal("keep", sheet.Cells["A1"].Value);
    }

    [Fact]
    public async Task PreventDefault_OnlyForMatchingCommand()
    {
        // Veto FormatCommand but let ClearContentsCommand through.
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "hello";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(args =>
            {
                if (args.Command is FormatCommand)
                {
                    args.PreventDefault();
                }
            }));
        });

        var formatRan = await Run(c, new FormatCommand(sheet, RangeRef.Parse("A1"), new Format { Bold = true }));
        var clearRan = await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(formatRan);
        Assert.True(clearRan);
        Assert.Null(sheet.Cells["A1"].Value);
    }

    [Fact]
    public async Task CommandExecuting_NotFired_WhenReadOnly()
    {
        // ReadOnly is the first gate; the event should not fire for rejected commands.
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];

        var fired = false;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.ReadOnly, true);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(_ => fired = true));
        });

        var ran = await Run(c,new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
        Assert.False(fired);
    }

    [Fact]
    public async Task CommandExecuting_NotFired_WhenAllowFlagDisabled()
    {
        // Allow* check happens before the event, same shape as ReadOnly.
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];

        var fired = false;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowCharts, false);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(_ => fired = true));
        });

        var chart = new SheetChart { From = new CellAnchor { Row = 0, Column = 0 } };
        var ran = await Run(c,new InsertChartCommand(sheet, chart));

        Assert.False(ran);
        Assert.False(fired);
    }

    // ── Change ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Change_Fires_AfterCommandRuns()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "before";

        SpreadsheetChangeEventArgs seen = null;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.Change, EventCallbackFactory.Create<SpreadsheetChangeEventArgs>(args =>
            {
                seen = args;
                Assert.Null(sheet.Cells["A1"].Value);
            }));
        });

        var cmd = new ClearContentsCommand(sheet, RangeRef.Parse("A1"));
        var ran = await Run(c, cmd);

        Assert.True(ran);
        Assert.NotNull(seen);
        Assert.Equal(SpreadsheetChangeReason.Command, seen.Reason);
        Assert.Same(cmd, seen.Command);
        Assert.Same(sheet, seen.Worksheet);
    }

    [Fact]
    public async Task Change_NotFired_WhenCommandRejected()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];

        var fired = false;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.CommandExecuting, EventCallbackFactory.Create<SpreadsheetCommandEventArgs>(args => args.PreventDefault()));
            p.Add(x => x.Change, EventCallbackFactory.Create<SpreadsheetChangeEventArgs>(_ => fired = true));
        });

        var ran = await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
        Assert.False(fired);
    }

    [Fact]
    public async Task Change_NotFired_WhenReadOnly()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];

        var fired = false;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.ReadOnly, true);
            p.Add(x => x.Change, EventCallbackFactory.Create<SpreadsheetChangeEventArgs>(_ => fired = true));
        });

        var ran = await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        Assert.False(ran);
        Assert.False(fired);
    }

    [Fact]
    public async Task Change_Fires_OnUndoAndRedo()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "before";

        var seen = new List<SpreadsheetChangeReason>();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.Change, EventCallbackFactory.Create<SpreadsheetChangeEventArgs>(args => seen.Add(args.Reason)));
        });

        await Run(c, new ClearContentsCommand(sheet, RangeRef.Parse("A1")));

        await c.InvokeAsync(() => c.Instance.Undo());
        Assert.Equal("before", sheet.Cells["A1"].Value);

        await c.InvokeAsync(() => c.Instance.Redo());
        Assert.Null(sheet.Cells["A1"].Value);

        Assert.Equal(new[] { SpreadsheetChangeReason.Command, SpreadsheetChangeReason.Undo, SpreadsheetChangeReason.Redo }, seen);
    }

    [Fact]
    public async Task Change_NotFired_WhenNothingToUndoOrRedo()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();

        var fired = false;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.Change, EventCallbackFactory.Create<SpreadsheetChangeEventArgs>(_ => fired = true));
        });

        await c.InvokeAsync(() => c.Instance.Undo());
        await c.InvokeAsync(() => c.Instance.Redo());

        Assert.False(fired);
    }

    [Fact]
    public void Change_Fires_WhenSheetAdded()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();

        SpreadsheetChangeEventArgs seen = null;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.Change, EventCallbackFactory.Create<SpreadsheetChangeEventArgs>(args => seen = args));
        });

        c.Find(".rz-spreadsheet-add-sheet").Click();

        Assert.NotNull(seen);
        Assert.Equal(SpreadsheetChangeReason.SheetAdded, seen.Reason);
        Assert.Equal(2, wb.Sheets.Count);
        Assert.Same(wb.Sheets[1], seen.Worksheet);
        Assert.Null(seen.Command);
    }

    // ── SelectedSheetIndex (@bind-SelectedSheetIndex) ──────────────────────

    private static Workbook TwoSheetWorkbook()
    {
        var wb = new Workbook();
        var alpha = wb.AddSheet("Alpha", 10, 10);
        alpha.Cells["A1"].Value = "AlphaCell";
        alpha.Selection.Select(CellRef.Parse("A1"));
        var beta = wb.AddSheet("Beta", 10, 10);
        beta.Cells["A1"].Value = "BetaCell";
        beta.Selection.Select(CellRef.Parse("A1"));
        return wb;
    }

    [Fact]
    public void SelectedSheetIndex_DefaultsToFirstSheet()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, TwoSheetWorkbook()));

        Assert.Equal(0, c.Instance.SelectedSheetIndex);
        Assert.Contains("AlphaCell", c.Markup);
    }

    [Fact]
    public void SelectedSheetIndex_Set_SelectsMatchingSheet()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, TwoSheetWorkbook()));

        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 1));

        Assert.Equal(1, c.Instance.SelectedSheetIndex);
        Assert.Contains("BetaCell", c.Markup);
    }

    [Fact]
    public void SelectedSheetIndex_InitialValue_HonoredWhenWorkbookLoads()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, TwoSheetWorkbook());
            p.Add(x => x.SelectedSheetIndex, 1);
        });

        Assert.Equal(1, c.Instance.SelectedSheetIndex);
        Assert.Contains("BetaCell", c.Markup);
    }

    [Fact]
    public void SelectedSheetIndex_OutOfRange_ClampsToLastSheet()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, TwoSheetWorkbook()));

        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 99));

        Assert.Contains("BetaCell", c.Markup);        // clamped to the last valid sheet
        Assert.DoesNotContain("AlphaCell", c.Markup);
    }

    [Fact]
    public void SelectedSheetIndex_AddSheet_FiresChangedWithNewIndex()
    {
        using var ctx = CreateContext();
        var reported = new List<int>();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, TwoSheetWorkbook());
            p.Add(x => x.SelectedSheetIndexChanged, EventCallbackFactory.Create<int>(reported.Add));
        });

        c.Find(".rz-spreadsheet-add-sheet").Click();

        Assert.Equal(2, reported[^1]); // the new third sheet becomes active and is reported back
    }
    
    private static TestContext CreateContextMenuContext(out List<ContextMenuOptions> menus)
    {
        var ctx = CreateContext();
        var opened = new List<ContextMenuOptions>();
        ctx.Services.GetRequiredService<ContextMenuService>().OnOpen += (_, options) => opened.Add(options);
        menus = opened;
        return ctx;
    }

    private static CellEventArgs ContextMenuArgs(int row = 0, int column = 0) => new()
    {
        Row = row,
        Column = column,
        Pointer = new Microsoft.AspNetCore.Components.Web.PointerEventArgs()
    };

    private static Task OpenCellContextMenu(IRenderedComponent<RadzenSpreadsheet> c, string cell)
    {
        var address = CellRef.Parse(cell);
        return c.InvokeAsync(() => c.Instance.OnCellContextMenuAsync(ContextMenuArgs(address.Row, address.Column)));
    }

    private static Task OpenRowContextMenu(IRenderedComponent<RadzenSpreadsheet> c, int row) =>
        c.InvokeAsync(() => c.Instance.OnRowContextMenuAsync(ContextMenuArgs(row: row)));

    private static Task OpenColumnContextMenu(IRenderedComponent<RadzenSpreadsheet> c, int column) =>
        c.InvokeAsync(() => c.Instance.OnColumnContextMenuAsync(ContextMenuArgs(column: column)));

    private static Task ClickContextMenuItem(IRenderedComponent<RadzenSpreadsheet> c, List<ContextMenuOptions> menus, string value) =>
        c.InvokeAsync(() => menus[^1].Click!(new MenuItemEventArgs { Value = value }));

    private static IEnumerable<object?> ContextMenuValues(List<ContextMenuOptions> menus) =>
        menus[^1].Items!.Select(item => item.Value);

    [Fact]
    public async Task CellContextMenu_InsideSelection_KeepsSelection()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:A5")));

        await OpenCellContextMenu(c, "A3");

        Assert.Equal(RangeRef.Parse("A2:A5"), sheet.Selection.Range);
    }

    [Fact]
    public async Task CellContextMenu_OutsideSelection_SelectsClickedCell()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:A5")));

        await OpenCellContextMenu(c, "C3");

        Assert.Equal(CellRef.Parse("C3"), sheet.Selection.Cell);
        Assert.Equal(RangeRef.Parse("C3:C3"), sheet.Selection.Range);
    }

    [Fact]
    public async Task RowContextMenu_InsideRowSelection_KeepsSelection()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A3:J6")));

        await OpenRowContextMenu(c, 3);

        Assert.Equal(RangeRef.Parse("A3:J6"), sheet.Selection.Range);
    }

    [Fact]
    public async Task RowContextMenu_OutsideRowSelection_SelectsClickedRow()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A3:J6")));

        await OpenRowContextMenu(c, 7);

        Assert.Equal(RangeRef.Parse("A8:J8"), sheet.Selection.Range);
    }

    [Fact]
    public async Task RowContextMenu_InsideCellSelection_SelectsClickedRow()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:A5")));

        await OpenRowContextMenu(c, 2);

        Assert.Equal(RangeRef.Parse("A3:J3"), sheet.Selection.Range);
    }

    [Fact]
    public async Task ColumnContextMenu_InsideColumnSelection_KeepsSelection()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("B1:D10")));

        await OpenColumnContextMenu(c, 2);

        Assert.Equal(RangeRef.Parse("B1:D10"), sheet.Selection.Range);
    }

    [Fact]
    public async Task ColumnContextMenu_OutsideColumnSelection_SelectsClickedColumn()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("B1:D10")));

        await OpenColumnContextMenu(c, 5);

        Assert.Equal(RangeRef.Parse("F1:F10"), sheet.Selection.Range);
    }

    [Fact]
    public async Task RowContextMenu_Delete_RemovesEverySelectedRow()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        for (var row = 0; row < 6; row++)
        {
            sheet.Cells[row, 0].Value = $"row{row}";
        }
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:J4")));

        await OpenRowContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "delete-row");

        Assert.Equal("row0", sheet.Cells[0, 0].Value);
        Assert.Equal("row4", sheet.Cells[1, 0].Value);
        Assert.Equal("row5", sheet.Cells[2, 0].Value);
    }

    [Fact]
    public async Task RowContextMenu_DeleteUndo_RestoresEverySelectedRow()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        for (var row = 0; row < 6; row++)
        {
            sheet.Cells[row, 0].Value = $"row{row}";
        }
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:J4")));

        await OpenRowContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "delete-row");
        await c.InvokeAsync(c.Instance.Undo);

        Assert.Equal(new object[] { "row0", "row1", "row2", "row3", "row4", "row5" }, Enumerable.Range(0, 6).Select(row => sheet.Cells[row, 0].Value));
    }

    [Fact]
    public async Task ColumnContextMenu_Delete_RemovesEverySelectedColumn()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        for (var column = 0; column < 6; column++)
        {
            sheet.Cells[0, column].Value = $"column{column}";
        }
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("B1:D10")));

        await OpenColumnContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "delete-column");

        Assert.Equal("column0", sheet.Cells[0, 0].Value);
        Assert.Equal("column4", sheet.Cells[0, 1].Value);
        Assert.Equal("column5", sheet.Cells[0, 2].Value);
    }

    [Fact]
    public async Task RowContextMenu_Hide_HidesEverySelectedRow()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = 1;
        sheet.Cells["A2"].Value = 2;
        sheet.Cells["C1"].Formula = "=SUBTOTAL(109,A1:A2)";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:J4")));

        await OpenRowContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "hide-row");

        Assert.Equal(new[] { false, true, true, true, false }, Enumerable.Range(0, 5).Select(sheet.Rows.IsHidden));
        Assert.Equal(1d, sheet.Cells["C1"].Value);

        await OpenRowContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "unhide-row");

        Assert.Equal(3d, sheet.Cells["C1"].Value);
    }

    [Fact]
    public async Task DefaultRowHeight_ResizesTheRenderedRows()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[1, 0].Value = "x";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await c.InvokeAsync(() => sheet.Rows.Size = 64);

        var style = c.Find(".rz-spreadsheet-cell[data-row='1'][data-column='0']").GetAttribute("style");
        Assert.Contains("height: 64px", style);
    }

    [Theory]
    [InlineData("hide-row")]
    [InlineData("unhide-row")]
    public async Task RowContextMenu_HideAndUnhide_RaiseOneRowsChange(string action)
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Rows.Hide(1);
        sheet.Rows.Hide(2);
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A1:J5")));
        await OpenRowContextMenu(c, 0);
        var changes = 0;
        sheet.Rows.Changed += () => changes++;

        await ClickContextMenuItem(c, menus, action);

        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData("hide-column")]
    [InlineData("unhide-column")]
    public async Task ColumnContextMenu_HideAndUnhide_RaiseOneColumnsChange(string action)
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Columns.Hide(1);
        sheet.Columns.Hide(2);
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A1:E10")));
        await OpenColumnContextMenu(c, 0);
        var changes = 0;
        sheet.Columns.Changed += () => changes++;

        await ClickContextMenuItem(c, menus, action);

        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task ColumnContextMenu_Hide_HidesEverySelectedColumn()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("B1:D10")));

        await OpenColumnContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "hide-column");

        Assert.Equal(new[] { false, true, true, true, false }, Enumerable.Range(0, 5).Select(sheet.Columns.IsHidden));
    }

    [Fact]
    public async Task RowContextMenu_Unhide_RestoresHiddenRowInsideSelection()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Rows.Hide(3);
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A3:J5")));

        await OpenRowContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "unhide-row");

        Assert.False(sheet.Rows.IsHidden(3));
    }

    [Fact]
    public async Task ColumnContextMenu_Unhide_RestoresHiddenColumnInsideSelection()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Columns.Hide(3);
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("C1:E10")));

        await OpenColumnContextMenu(c, 2);
        await ClickContextMenuItem(c, menus, "unhide-column");

        Assert.False(sheet.Columns.IsHidden(3));
    }

    [Fact]
    public async Task RowContextMenu_EveryRowSelected_OffersNoDeleteOrHide()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A1:J10")));

        await OpenRowContextMenu(c, 2);

        Assert.DoesNotContain("delete-row", ContextMenuValues(menus));
        Assert.DoesNotContain("hide-row", ContextMenuValues(menus));
        Assert.Contains("unhide-row", ContextMenuValues(menus));
    }

    [Fact]
    public async Task ColumnContextMenu_EveryColumnSelected_OffersNoDeleteOrHide()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A1:J10")));

        await OpenColumnContextMenu(c, 2);

        Assert.DoesNotContain("delete-column", ContextMenuValues(menus));
        Assert.DoesNotContain("hide-column", ContextMenuValues(menus));
        Assert.Contains("unhide-column", ContextMenuValues(menus));
    }

    [Fact]
    public async Task CellContextMenu_Sort_OnlyReordersSelection()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "zulu";
        sheet.Cells["A2"].Value = "charlie";
        sheet.Cells["A3"].Value = "alpha";
        sheet.Cells["A4"].Value = "bravo";
        sheet.Cells["A5"].Value = "aardvark";
        sheet.Cells["B2"].Value = "keeps row";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:A4")));

        await OpenCellContextMenu(c, "A3");
        await ClickContextMenuItem(c, menus, "sort-ascending");

        Assert.Equal("zulu", sheet.Cells["A1"].Value);
        Assert.Equal("alpha", sheet.Cells["A2"].Value);
        Assert.Equal("bravo", sheet.Cells["A3"].Value);
        Assert.Equal("charlie", sheet.Cells["A4"].Value);
        Assert.Equal("aardvark", sheet.Cells["A5"].Value);
        Assert.Equal("keeps row", sheet.Cells["B2"].Value);
    }

    [Fact]
    public async Task CellContextMenu_SortUndo_RestoresSelection()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A2"].Value = "bravo";
        sheet.Cells["A3"].Value = "alpha";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:A3")));

        await OpenCellContextMenu(c, "A2");
        await ClickContextMenuItem(c, menus, "sort-ascending");
        await c.InvokeAsync(c.Instance.Undo);

        Assert.Equal("bravo", sheet.Cells["A2"].Value);
        Assert.Equal("alpha", sheet.Cells["A3"].Value);
    }

    [Fact]
    public async Task CellContextMenu_SortDescending_KeysOnClickedColumnOfSelection()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["B2"].Value = "first";
        sheet.Cells["C2"].Value = 1d;
        sheet.Cells["B3"].Value = "second";
        sheet.Cells["C3"].Value = 2d;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("B2:C3")));

        await OpenCellContextMenu(c, "C2");
        await ClickContextMenuItem(c, menus, "sort-descending");

        Assert.Equal("second", sheet.Cells["B2"].Value);
        Assert.Equal(2d, sheet.Cells["C2"].Value);
        Assert.Equal("first", sheet.Cells["B3"].Value);
        Assert.Equal(1d, sheet.Cells["C3"].Value);
    }

    [Fact]
    public async Task CellContextMenu_Sort_SingleCellSelection_SortsWholeSheet()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "bravo";
        sheet.Cells["A2"].Value = "alpha";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await OpenCellContextMenu(c, "A1");
        await ClickContextMenuItem(c, menus, "sort-ascending");

        Assert.Equal("alpha", sheet.Cells["A1"].Value);
        Assert.Equal("bravo", sheet.Cells["A2"].Value);
    }

    [Fact]
    public async Task CellContextMenu_Sort_MergedCellSelection_SortsWholeSheet()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["C1"].Value = "bravo";
        sheet.Cells["C2"].Value = "alpha";
        sheet.MergedCells.Add(RangeRef.Parse("C1:D1"));
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await OpenCellContextMenu(c, "C1");
        await ClickContextMenuItem(c, menus, "sort-ascending");

        Assert.Equal("alpha", sheet.Cells["C1"].Value);
        Assert.Equal("bravo", sheet.Cells["C2"].Value);
    }

    [Fact]
    public async Task CellContextMenu_Sort_InsideAutoFilter_SortsFilterRange()
    {
        using var ctx = CreateContextMenuContext(out var menus);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells["A1"].Value = "header";
        sheet.Cells["A2"].Value = "charlie";
        sheet.Cells["A3"].Value = "bravo";
        sheet.Cells["A4"].Value = "alpha";
        sheet.AutoFilter.Range = RangeRef.Parse("A1:A4");
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        await c.InvokeAsync(() => sheet.Selection.Select(RangeRef.Parse("A2:A3")));

        await OpenCellContextMenu(c, "A2");
        await ClickContextMenuItem(c, menus, "sort-ascending");

        Assert.Equal("header", sheet.Cells["A1"].Value);
        Assert.Equal("alpha", sheet.Cells["A2"].Value);
        Assert.Equal("bravo", sheet.Cells["A3"].Value);
        Assert.Equal("charlie", sheet.Cells["A4"].Value);
    }

    // ── Auto fit column width ───────────────────────────────────────────

    // SetupModule intercepts the InvokeAsync<IJSObjectReference> that creates the Spreadsheet JS
    // object, so measureTexts can return a canned result and its payload can be inspected.
    private static BunitJSModuleInterop SetupSpreadsheetJs(TestContext ctx, params double[] widths)
    {
        var module = ctx.JSInterop.SetupModule("Radzen.createSpreadsheet", _ => true);
        module.Mode = JSRuntimeMode.Loose;
        if (widths.Length > 0)
        {
            module.Setup<double[]>("measureTexts", _ => true).SetResult(widths);
        }
        return module;
    }

    private static Task AutoFit(IRenderedComponent<RadzenSpreadsheet> c, int column)
        => c.InvokeAsync(() => c.Instance.OnColumnResizeDoubleClickAsync(new CellEventArgs
        {
            Column = column,
            Pointer = new Microsoft.AspNetCore.Components.Web.PointerEventArgs()
        }));

    private static List<TextMeasureItem> MeasuredItems(BunitJSModuleInterop module)
    {
        var invocation = Assert.Single(module.Invocations["measureTexts"]);
        return Assert.IsType<List<TextMeasureItem>>(invocation.Arguments[0]);
    }

    [Fact]
    public async Task AutoFitColumn_ResizesToMeasuredWidth()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "Short";
        sheet.Cells[1, 0].Value = "This is a much longer string";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        Assert.Equal(300, sheet.Columns[0]);
        Assert.True(sheet.Columns.IsAutoFit(0));
    }

    [Fact]
    public async Task AutoFitColumn_MeasuresDisplayedValue_NotFormulaText()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[1, 0].Value = 1d;
        sheet.Cells[2, 0].Value = 2d;
        sheet.Cells[0, 0].Formula = "=A2+A3";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var texts = MeasuredItems(module).Select(item => item.Text).ToList();
        Assert.Contains("3", texts);
        Assert.DoesNotContain("=A2+A3", texts);
    }

    [Fact]
    public async Task AutoFitColumn_MeasuresNumberFormattedText()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = 39448d;
        sheet.Cells[0, 0].Format.NumberFormat = "0.00";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, wb)
            .Add(x => x.Culture, CultureInfo.InvariantCulture));

        await AutoFit(c, 0);

        var texts = MeasuredItems(module).Select(item => item.Text).ToList();
        Assert.Contains("39448.00", texts);
        Assert.DoesNotContain("39448", texts);
    }

    [Fact]
    public async Task AutoFitColumn_EmptyColumn_KeepsWidth()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Columns[1] = 50;

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 1);

        Assert.Equal(50, sheet.Columns[1]);
        Assert.False(sheet.Columns.IsAutoFit(1));
        module.VerifyNotInvoke("measureTexts");
    }

    [Fact]
    public async Task AutoFitColumn_IgnoresMergedCells()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "extremely long merged content that spans two columns";
        sheet.MergedCells.Add(new RangeRef(new CellRef(0, 0), new CellRef(0, 1)));
        sheet.Cells[1, 0].Value = "tiny";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var texts = MeasuredItems(module).Select(item => item.Text).ToList();
        Assert.Equal(["tiny"], texts);
    }

    [Fact]
    public async Task AutoFitColumn_IncludesHiddenRows()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "short";
        sheet.Cells[1, 0].Value = "very long content in a hidden row";
        sheet.Rows.Hide(1);

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var texts = MeasuredItems(module).Select(item => item.Text).ToList();
        Assert.Contains("very long content in a hidden row", texts);
    }

    [Fact]
    public async Task AutoFitColumn_ClampsToMaxAndMinWidth()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx, 50000);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);
        Assert.Equal(ColumnWidthConversion.MaxWidthInPixels, sheet.Columns[0]);

        using var ctx2 = CreateContext();
        SetupSpreadsheetJs(ctx2, 5);
        var wb2 = NewWorkbook();
        var sheet2 = wb2.Sheets[0];
        sheet2.Cells[0, 0].Value = "content";

        var c2 = ctx2.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb2));

        await AutoFit(c2, 0);
        Assert.Equal(RadzenSpreadsheet.MinColumnWidth, sheet2.Columns[0]);
    }

    [Fact]
    public async Task AutoFitColumn_Undo_RestoresWidthAndFlag()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";
        sheet.Columns[0] = 120;

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);
        Assert.Equal(300, sheet.Columns[0]);
        Assert.True(sheet.Columns.IsAutoFit(0));

        await c.InvokeAsync(c.Instance.Undo);

        Assert.Equal(120, sheet.Columns[0]);
        Assert.False(sheet.Columns.IsAutoFit(0));
    }

    [Theory]
    [InlineData(22, 100, 40, false)]
    [InlineData(22.1, 127.8, 0, false)]
    [InlineData(10, 10, 0, false)]
    [InlineData(22, 100, 40, true)]
    public async Task ResizeDrag_UndoneOrReturnedToTheStart_RestoresTheSize(double height, double width, double distance, bool ownSize)
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Rows.Size = height;
        sheet.Columns.Size = width;

        if (ownSize)
        {
            sheet.Rows[1] = height;
            sheet.Columns[1] = width;
        }

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await DragResize(c, distance);
        Assert.Equal(height + distance, sheet.Rows[1]);
        Assert.Equal(width + distance, sheet.Columns[1]);

        if (distance != 0)
        {
            await c.InvokeAsync(c.Instance.Undo);
            await c.InvokeAsync(c.Instance.Undo);
        }

        Assert.Equal(height, sheet.Rows[1]);
        Assert.Equal(width, sheet.Columns[1]);
        Assert.Equal(ownSize, sheet.Rows.HasOwnSize(1));
        Assert.Equal(ownSize, sheet.Columns.HasOwnSize(1));
    }

    [Fact]
    public async Task ResizeDrag_IsCanceled_WhenAnotherSheetIsSelected()
    {
        using var ctx = CreateContext();
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        var other = wb.AddSheet("Other", 10, 10);
        other.Rows[1] = sheet.Rows[1];
        other.Columns[1] = sheet.Columns[1];
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));
        var start = new CellEventArgs { Row = 1, Column = 1, Pointer = new PointerEventArgs { ClientX = 100, ClientY = 100 } };
        var end = new PointerEventArgs { ClientX = 130, ClientY = 130 };

        await c.InvokeAsync(() => c.Instance.OnRowResizePointerDownAsync(start));
        await c.InvokeAsync(() => c.Instance.OnRowResizePointerMoveAsync(end));
        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 1));
        await c.InvokeAsync(() => c.Instance.OnRowResizePointerMoveAsync(end));
        await c.InvokeAsync(() => c.Instance.OnRowResizePointerUpAsync(end));

        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 0));
        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerDownAsync(start));
        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerMoveAsync(end));
        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 1));
        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerMoveAsync(end));
        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerUpAsync(end));

        Assert.False(sheet.Rows.HasOwnSize(1));
        Assert.False(sheet.Columns.HasOwnSize(1));
        Assert.True(other.Rows.HasOwnSize(1));
        Assert.True(other.Columns.HasOwnSize(1));
        Assert.Equal(sheet.Rows[1], other.Rows[1]);
        Assert.Equal(sheet.Columns[1], other.Columns[1]);
        Assert.False(c.Instance.CanUndo);
    }

    [Fact]
    public async Task AutoFitColumn_Undo_RestoresTheDefaultSize()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);
        Assert.True(sheet.Columns.HasOwnSize(0));

        await c.InvokeAsync(c.Instance.Undo);

        Assert.False(sheet.Columns.HasOwnSize(0));
    }

    private static async Task DragResize(IRenderedComponent<RadzenSpreadsheet> c, double distance)
    {
        var start = new CellEventArgs { Row = 1, Column = 1, Pointer = new PointerEventArgs { ClientX = 100, ClientY = 100 } };
        var away = new PointerEventArgs { ClientX = 130, ClientY = 130 };
        var end = new PointerEventArgs { ClientX = 100 + distance, ClientY = 100 + distance };

        await c.InvokeAsync(() => c.Instance.OnRowResizePointerDownAsync(start));
        await c.InvokeAsync(() => c.Instance.OnRowResizePointerMoveAsync(away));
        await c.InvokeAsync(() => c.Instance.OnRowResizePointerUpAsync(end));

        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerDownAsync(start));
        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerMoveAsync(away));
        await c.InvokeAsync(() => c.Instance.OnColumnResizePointerUpAsync(end));
    }

    [Fact]
    public async Task AutoFitColumn_ManualResize_ClearsFlag()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);
        Assert.True(sheet.Columns.IsAutoFit(0));

        await Run(c, new ResizeColumnCommand(sheet, 0, 300, 150));

        Assert.Equal(150, sheet.Columns[0]);
        Assert.False(sheet.Columns.IsAutoFit(0));
    }

    [Fact]
    public async Task AutoFitColumn_ResizingDisallowed_DoesNothing()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p =>
        {
            p.Add(x => x.Workbook, wb);
            p.Add(x => x.AllowResizing, false);
        });

        await AutoFit(c, 0);

        Assert.Equal(100, sheet.Columns[0]);
        module.VerifyNotInvoke("measureTexts");
    }

    [Fact]
    public async Task AutoFitColumn_DeduplicatesIdenticalCells()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "Same";
        sheet.Cells[1, 0].Value = "Same";
        sheet.Cells[2, 0].Value = "Same";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        Assert.Single(MeasuredItems(module));
    }

    [Fact]
    public async Task AutoFitColumn_NullMeasurement_DoesNothing()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        Assert.Equal(100, sheet.Columns[0]);
        Assert.False(sheet.Columns.IsAutoFit(0));
    }

    [Fact]
    public async Task AutoFitColumn_OutOfRangeOrHiddenColumn_DoesNothing()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 2].Value = "content";
        sheet.Columns.Hide(2);

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, -1);
        await AutoFit(c, sheet.Columns.Count);
        await AutoFit(c, 2);

        Assert.Equal(100, sheet.Columns[2]);
        Assert.False(sheet.Columns.IsAutoFit(2));
        module.VerifyNotInvoke("measureTexts");
    }

    [Fact]
    public async Task AutoFitColumn_ConditionalFormat_AffectsFontAndSkipsDedupe()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = 5d;
        sheet.Cells[5, 0].Value = 5d; // identical twin outside the rule range
        sheet.ConditionalFormats.Add(new RangeRef(new CellRef(0, 0), new CellRef(1, 0)),
            new GreaterThanRule { Value = 0, Format = new Format { Bold = true } });

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var items = MeasuredItems(module);
        Assert.Contains(items, item => item.Text == "5" && item.Bold);
        Assert.Contains(items, item => item.Text == "5" && !item.Bold);
    }

    [Fact]
    public async Task AutoFitColumn_WrapText_MeasuresLongestLine()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "short\nthe longest line here";
        sheet.Cells[0, 0].Format.WrapText = true;
        sheet.Cells[1, 0].Value = "a\nbb";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var texts = MeasuredItems(module).Select(item => item.Text).ToList();
        Assert.Contains("the longest line here", texts);
        Assert.Contains("a bb", texts);
    }

    [Fact]
    public async Task AutoFitColumn_TruncatesAndCapsPayload()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = new Workbook();
        var sheet = wb.AddSheet("Sheet1", 250, 5);
        sheet.Cells[0, 0].Value = new string('A', 1500);
        for (var row = 1; row < 220; row++)
        {
            sheet.Cells[row, 0].Value = $"item {row}";
            sheet.Cells[row, 0].Format.FontSize = row + 1d; // distinct font group per cell
        }

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var items = MeasuredItems(module);
        Assert.Equal(1000, items.Max(item => item.Text.Length));
        Assert.True(items.Count <= 200);
    }

    [Fact]
    public async Task AutoFitColumn_PoisonCell_IsSkipped()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx, 300);
        var wb = new Workbook();
        var sheet = wb.AddSheet("Sheet1", 200, 5);
        sheet.Cells[0, 0].Value = "good";
        // Out-of-range date serial in a row outside the rendered viewport
        sheet.Cells[150, 0].Value = 1e10;
        sheet.Cells[150, 0].Format.NumberFormat = "dddd, mmmm dd, yyyy";

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        var texts = MeasuredItems(module).Select(item => item.Text).ToList();
        Assert.Contains("good", texts);
        Assert.Equal(300, sheet.Columns[0]);
    }

    [Fact]
    public async Task AutoFitColumn_AlreadyAtFitWidth_StillSetsFlag()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = "content";
        sheet.Columns[0] = 300;

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);
        Assert.Equal(300, sheet.Columns[0]);
        Assert.True(sheet.Columns.IsAutoFit(0));

        await c.InvokeAsync(c.Instance.Undo);
        Assert.False(sheet.Columns.IsAutoFit(0));
    }

    [Fact]
    public async Task AutoFitColumn_Top10RuleOverSparseColumn_DoesNotThrow()
    {
        using var ctx = CreateContext();
        SetupSpreadsheetJs(ctx, 300);
        var wb = NewWorkbook();
        var sheet = wb.Sheets[0];
        sheet.Cells[0, 0].Value = 1d;
        sheet.Cells[1, 0].Value = 2d;
        sheet.ConditionalFormats.Add(new RangeRef(new CellRef(0, 0), new CellRef(9, 0)),
            new Top10Rule { Count = 1, Format = new Format { Bold = true } });

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, wb));

        await AutoFit(c, 0);

        Assert.Equal(300, sheet.Columns[0]);
    }

    private static class EventCallbackFactory
    {
        // Bunit doesn't expose Microsoft.AspNetCore.Components.EventCallbackFactory directly,
        // so we wrap the typed factory with a tiny helper for readability.
        public static Microsoft.AspNetCore.Components.EventCallback<T> Create<T>(System.Action<T> handler)
            => new Microsoft.AspNetCore.Components.EventCallbackFactory().Create<T>(new object(), handler);

        public static Microsoft.AspNetCore.Components.EventCallback<T> Create<T>(System.Func<T, Task> handler)
            => new Microsoft.AspNetCore.Components.EventCallbackFactory().Create<T>(new object(), handler);
    }

    [Fact]
    public void Visible_Toggle_RecreatesTheJsObject()
    {
        using var ctx = CreateContext();
        var module = SetupSpreadsheetJs(ctx);

        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, NewWorkbook())
            .Add(x => x.Visible, false));

        Assert.Equal(string.Empty, c.Markup.Trim());
        Assert.Empty(ctx.JSInterop.Invocations.Where(i => i.Identifier == "Radzen.createSpreadsheet"));

        c.SetParametersAndRender(p => p.Add(x => x.Visible, true));

        Assert.Contains("rz-spreadsheet", c.Markup);
        Assert.Single(ctx.JSInterop.Invocations.Where(i => i.Identifier == "Radzen.createSpreadsheet"));

        c.SetParametersAndRender(p => p.Add(x => x.Visible, false));

        Assert.Equal(string.Empty, c.Markup.Trim());
        Assert.Single(module.Invocations.Where(i => i.Identifier == "dispose"));

        c.SetParametersAndRender(p => p.Add(x => x.Visible, true));

        Assert.Equal(2, ctx.JSInterop.Invocations.Count(i => i.Identifier == "Radzen.createSpreadsheet"));
    }

    private static Workbook NewScrollableWorkbook()
    {
        var wb = new Workbook();
        wb.AddSheet("Sheet1", 200, 60);
        wb.AddSheet("Sheet2", 200, 60);
        return wb;
    }

    private static (double Left, double Top)[] ScrollCalls(TestContext ctx) =>
        [.. ctx.JSInterop.Invocations
            .Where(i => i.Identifier == "Radzen.scrollElementTo")
            .Select(i => ((double)i.Arguments[1]!, (double)i.Arguments[2]!))];

    [Fact]
    public async Task ReplacingWorkbook_ScrollsElementToTheOrigin()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, NewScrollableWorkbook()));
        var grid = c.FindComponent<VirtualGrid>().Instance;
        await c.InvokeAsync(() => grid.OnScroll(2000, 1500));

        Assert.Empty(ScrollCalls(ctx));

        c.SetParametersAndRender(p => p.Add(x => x.Workbook, NewScrollableWorkbook()));

        Assert.Equal([(0, 0)], ScrollCalls(ctx));
    }

    [Fact]
    public async Task ChangingSheet_ScrollsElementToTheOffsetsOfThatSheet()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, NewScrollableWorkbook()));
        var grid = c.FindComponent<VirtualGrid>().Instance;
        await c.InvokeAsync(() => grid.OnScroll(2000, 1500));

        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 1));
        c.SetParametersAndRender(p => p.Add(x => x.SelectedSheetIndex, 0));

        Assert.Equal([(0, 0), (2000, 1500)], ScrollCalls(ctx));
    }

    private sealed class ScrollAfterSheetChangeHost : ComponentBase
    {
        private readonly Workbook workbook = NewScrollableWorkbook();
        private RadzenSpreadsheet? spreadsheet;
        private bool scroll;

        [Parameter]
        public int Index { get; set; }

        protected override void OnParametersSet() => scroll = Index == 1;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<RadzenSpreadsheet>(0);
            builder.AddAttribute(1, nameof(RadzenSpreadsheet.Workbook), workbook);
            builder.AddAttribute(2, nameof(RadzenSpreadsheet.SelectedSheetIndex), Index);
            builder.AddComponentReferenceCapture(3, value => spreadsheet = (RadzenSpreadsheet)value);
            builder.CloseComponent();
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (scroll)
            {
                scroll = false;
                await spreadsheet!.ScrollToAsync(new CellRef(150, 0));
            }
        }
    }

    [Fact]
    public void ScrollToAsync_AfterSheetChange_IsNotUndone()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<ScrollAfterSheetChangeHost>();

        c.SetParametersAndRender(p => p.Add(x => x.Index, 1));

        var last = ScrollCalls(ctx).Last();
        Assert.True(last.Top > 0, $"The last scroll went to {last}.");
    }

    [Fact]
    public async Task ScrollToAsync_InSelectedSheetIndexChanged_ScrollsTheNewSheet()
    {
        using var ctx = CreateContext();
        var workbook = NewScrollableWorkbook();
        workbook.Sheets[1].Rows[0] = 500;
        RadzenSpreadsheet? spreadsheet = null;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, workbook)
            .Add(x => x.SelectedSheetIndexChanged, _ => spreadsheet!.ScrollToAsync(new CellRef(150, 0))));
        spreadsheet = c.Instance;

        var tabs = c.FindComponents<RadzenTabs>().Single(t => t.Instance.TabPosition == TabPosition.Bottom);
        await c.InvokeAsync(() => tabs.Instance.Change.InvokeAsync(1));

        var expected = new SheetView(workbook.Sheets[1]).GetRowPixelRange(150).End - 600;
        Assert.Equal((0, expected), ScrollCalls(ctx).Last());
    }

    [Fact]
    public void ScrollToAsync_InSelectedSheetIndexChanged_AfterAddSheetClick_IsNotUndone()
    {
        using var ctx = CreateContext();
        RadzenSpreadsheet? spreadsheet = null;
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, NewScrollableWorkbook())
            .Add(x => x.SelectedSheetIndexChanged, _ => spreadsheet!.ScrollToAsync(new CellRef(90, 0))));
        spreadsheet = c.Instance;

        c.Find(".rz-spreadsheet-add-sheet").Click();

        var last = ScrollCalls(ctx).Last();
        Assert.True(last.Top > 0, $"The last scroll went to {last}.");
    }

    [Fact]
    public async Task ScrollToAsync_InWorkbookChanged_IsNotUndone()
    {
        using var ctx = CreateContext();
        IRenderedComponent<RadzenSpreadsheet>? c = null;
        c = ctx.RenderComponent<RadzenSpreadsheet>(p => p
            .Add(x => x.Workbook, NewScrollableWorkbook())
            .Add(x => x.WorkbookChanged, async wb =>
            {
                await c!.Instance.ScrollToAsync(new CellRef(150, 0));
                c.SetParametersAndRender(p => p.Add(x => x.Workbook, wb));
            }));

        await c.InvokeAsync(() => c.Instance.LoadWorkbookAsync(NewScrollableWorkbook()));

        var last = ScrollCalls(ctx).Last();
        Assert.True(last.Top > 0, $"The last scroll went to {last}.");
    }

    [Fact]
    public async Task ScrollToAsync_WithoutWorkbook_DoesNotScrollTheNextWorkbook()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, NewScrollableWorkbook()));

        c.SetParametersAndRender(p => p.Add(x => x.Workbook, null));
        await c.InvokeAsync(() => c.Instance.ScrollToAsync(new CellRef(150, 0)));
        c.SetParametersAndRender(p => p.Add(x => x.Workbook, NewScrollableWorkbook()));

        Assert.DoesNotContain(ScrollCalls(ctx), call => call.Top > 0);
    }

    [Fact]
    public async Task ScrollToAsync_WhileHidden_DoesNotScrollAnotherSheet()
    {
        using var ctx = CreateContext();
        var workbook = NewScrollableWorkbook();
        workbook.AddSheet("Sheet3", 200, 60);
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, workbook));

        c.SetParametersAndRender(p => p.Add(x => x.Visible, false).Add(x => x.SelectedSheetIndex, 1));
        await c.InvokeAsync(() => c.Instance.ScrollToAsync(new CellRef(150, 0)));
        c.SetParametersAndRender(p => p.Add(x => x.Visible, true).Add(x => x.SelectedSheetIndex, 2));

        Assert.DoesNotContain(ScrollCalls(ctx), call => call.Top > 0);
    }

    [Fact]
    public async Task LoadWorkbookAsync_WithTheShownWorkbook_ResetsTheView()
    {
        using var ctx = CreateContext();
        var workbook = NewScrollableWorkbook();
        var c = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, workbook));
        var grid = c.FindComponent<VirtualGrid>().Instance;
        var view = grid.View;
        await c.InvokeAsync(() => grid.OnScroll(2000, 1500));

        await c.InvokeAsync(() => c.Instance.LoadWorkbookAsync(workbook));

        Assert.NotSame(view, grid.View);
        Assert.Equal((0, 0), ScrollCalls(ctx).Last());
    }

    private sealed class TwoScrollsHost : ComponentBase
    {
        private readonly Workbook workbook = NewScrollableWorkbook();
        private RadzenSpreadsheet? spreadsheet;
        private bool scroll;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<RadzenSpreadsheet>(0);
            builder.AddAttribute(1, nameof(RadzenSpreadsheet.Workbook), workbook);
            builder.AddAttribute(2, nameof(RadzenSpreadsheet.SelectedSheetIndexChanged), EventCallback.Factory.Create<int>(this, async _ =>
            {
                scroll = true;
                await spreadsheet!.ScrollToAsync(new CellRef(90, 0));
            }));
            builder.AddComponentReferenceCapture(3, value => spreadsheet = (RadzenSpreadsheet)value);
            builder.CloseComponent();
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (scroll)
            {
                scroll = false;
                await spreadsheet!.ScrollToAsync(new CellRef(60, 0));
            }
        }
    }

    [Fact]
    public void ScrollToAsync_LastRequestWins()
    {
        using var ctx = CreateContext();
        var c = ctx.RenderComponent<TwoScrollsHost>();

        c.Find(".rz-spreadsheet-add-sheet").Click();

        var top = new SheetView(NewScrollableWorkbook().Sheets[0]).GetRowPixelRange(60).End - 600;
        Assert.Equal((0, top), ScrollCalls(ctx).Last());
    }
}
