using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Radzen.Blazor.Spreadsheet.Tools;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class SpreadsheetDialogCultureTests
{
    private const string TableNameAlert = "Table name alert";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly Dictionary<string, Func<IRenderedComponent<RadzenSpreadsheet>, Task>> Dialogs = new()
    {
        [nameof(RenameSheetDialog)] = c => ClickSplitButton(c.FindComponents<RadzenSplitButton>().First(button => button.Instance.Click.HasDelegate && button.Markup.Contains("Sheet1", StringComparison.Ordinal)), "rename"),
        [nameof(FilterDialog)] = c => ClickCellMenu(c, menu => menu.CustomFilter),
        [nameof(Top10FilterDialog)] = c => ClickCellMenu(c, menu => menu.Top10Filter),
        [nameof(FormatCellsDialog)] = c => c.InvokeAsync(() => FindInTabs<RadzenButton>(c, button => button.Text == Text(nameof(RadzenStrings.Spreadsheet_FormatCells))).Instance.Click.InvokeAsync(new MouseEventArgs())),
        [nameof(DrawingSizeDialog)] = c => c.InvokeAsync(() =>
        {
            var sheet = c.Instance.Workbook!.Sheets[0];
            sheet.SelectedChart = sheet.Charts[0];
            return c.Instance.OnKeyDownAsync(new KeyboardEventArgs { Key = "ContextMenu", Code = "ContextMenu" }, true);
        }),
        [nameof(SpreadsheetShortcutsDialog)] = c => c.InvokeAsync(() => c.Instance.OnKeyDownAsync(new KeyboardEventArgs { Key = "/", Code = "Slash", AltKey = true }, true)),
        [nameof(EditChartDialog)] = EditChart,
        [nameof(HyperlinkDialog)] = ClickTool<RadzenSpreadsheetInsertHyperlink>,
        [nameof(CustomSortDialog)] = ClickTool<RadzenSpreadsheetCustomSort>,
        [nameof(InsertTableDialog)] = ClickTool<RadzenSpreadsheetInsertTable>,
        [nameof(DataValidationDialog)] = c => ClickSplitButton(FindInTabs<RadzenSpreadsheetDataValidation>(c).FindComponent<RadzenSplitButton>(), "validate"),
        [nameof(ConditionalFormatDialog)] = c => ClickSplitButton(FindInTabs<RadzenSpreadsheetConditionalFormat>(c).FindComponent<RadzenSplitButton>(), "less"),
        [TableNameAlert] = c => c.InvokeAsync(() => FindInTabs<TableDesignPanel>(c).Find("input[name=tableNameInput]").Change("A 1")),
        ["Validation stop alert"] = c => EnterInvalidValue(c, DataValidationErrorStyle.Stop),
        ["Validation information alert"] = c => EnterInvalidValue(c, DataValidationErrorStyle.Information),
        ["Validation warning"] = c => EnterInvalidValue(c, DataValidationErrorStyle.Warning),
    };

    public static IEnumerable<object[]> DialogNames => Dialogs.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(DialogNames))]
    public async Task Dialog_UsesTheCulturesOfTheSpreadsheet(string name)
    {
        var uiCulture = CultureInfo.CurrentUICulture;
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

            using var ctx = CreateContext();
            var host = ctx.RenderComponent<RadzenDialog>();
            var spreadsheet = ctx.RenderComponent<RadzenSpreadsheet>(p =>
            {
                p.Add(x => x.Workbook, CreateWorkbook()).Add(x => x.UICulture, German).Add(x => x.Culture, German);

                if (name == TableNameAlert)
                {
                    p.AddChildContent<RadzenSpreadsheetTableDesignToolset>();
                }
            });

            _ = Dialogs[name](spreadsheet);

            host.WaitForAssertion(() => Assert.NotEmpty(host.FindAll(".rz-dialog-content")));
            await Task.Yield();

            Assert.Empty(EnglishTexts(host.Find(".rz-dialog")));

            if (host.FindAll("[role=alertdialog]").Count > 0)
            {
                return;
            }

            foreach (var component in host.FindComponents<ComponentBase>().Select(component => component.Instance))
            {
                if (component is RadzenComponent radzen)
                {
                    Assert.Equal((German, German), (radzen.UICulture, radzen.Culture));
                }
                else if (component is SpreadsheetDialogBase dialog)
                {
                    Assert.Equal(German, dialog.Culture);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = uiCulture;
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Dialog_UsesTheWorkbookCultureThatIsSetAfterLoading()
    {
        using var ctx = CreateContext();
        var host = ctx.RenderComponent<RadzenDialog>();
        var workbook = CreateWorkbook();
        var spreadsheet = ctx.RenderComponent<RadzenSpreadsheet>(p => p.Add(x => x.Workbook, workbook).Add(x => x.Culture, CultureInfo.InvariantCulture));
        workbook.Culture = German;

        _ = Dialogs[nameof(ConditionalFormatDialog)](spreadsheet);

        host.WaitForAssertion(() => Assert.Equal(German, host.FindComponent<ConditionalFormatDialog>().Instance.Culture));
    }

    [Fact]
    public void Tool_OpensItsDialogInACustomSpreadsheet()
    {
        using var ctx = CreateContext();
        var host = ctx.RenderComponent<RadzenDialog>();
        var workbook = CreateWorkbook();
        var spreadsheet = new CustomSpreadsheet();

        ctx.RenderComponent<RadzenSpreadsheetInsertHyperlink>(p => p
            .Add(x => x.Worksheet, workbook.Sheets[0])
            .AddCascadingValue<ISpreadsheet>(spreadsheet)).Find("button").Click();
        host.Find("input[name=url]").Change("https://www.radzen.com");
        Assert.Empty(EnglishTexts(host.Find(".rz-dialog")));
        host.FindAll(".rz-spreadsheet-dialog-actions button")[1].Click();

        Assert.IsType<HyperlinkCommand>(spreadsheet.Executed);
    }

    private sealed class CustomSpreadsheet : ISpreadsheet
    {
        public ICommand? Executed { get; private set; }
        public CultureInfo UICulture => German;
        public bool CanUndo => false;
        public bool CanRedo => false;
        public bool ReadOnly => false;
        public Task<bool> AcceptAsync() => Task.FromResult(true);
        public Task LoadWorkbookAsync(Workbook workbook) => Task.CompletedTask;
        public void Undo() { }
        public void Redo() { }
        public bool IsFeatureAllowed(SpreadsheetFeature feature) => true;
        public string Localize(string key) => Text(key);

        public Task<bool> ExecuteAsync(ICommand command)
        {
            Executed = command;
            return Task.FromResult(true);
        }
    }

    [Fact]
    public void Dialogs_AreAllCovered()
    {
        var dialogs = typeof(SpreadsheetDialogBase).Assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith("Radzen.Blazor.Spreadsheet", StringComparison.Ordinal) == true &&
                typeof(ComponentBase).IsAssignableFrom(type) && !type.IsAbstract && type.Name.EndsWith("Dialog", StringComparison.Ordinal));

        Assert.Empty(dialogs.Select(type => type.Name).Except(Dialogs.Keys));
    }

    private static string Text(string key) => RadzenStrings.ResourceManager.GetString(key, German)!;

    private static IEnumerable<string> EnglishTexts(IElement dialog)
    {
        var strings = RadzenStrings.ResourceManager.GetResourceSet(CultureInfo.InvariantCulture, true, true)!.Cast<DictionaryEntry>().ToList();
        var german = strings.Select(entry => Text((string)entry.Key)).ToHashSet();
        var english = strings.Select(entry => (string)entry.Value!).Where(text => !german.Contains(text)).ToHashSet();

        return dialog.QuerySelectorAll("*:not(.rz-badge):not([aria-hidden=true])")
            .SelectMany(element => element.ChildNodes.OfType<IText>().Select(node => node.Data.Trim())
                .Concat([element.GetAttribute("aria-label") ?? "", element.GetAttribute("title") ?? "", element.GetAttribute("placeholder") ?? ""]))
            .Where(english.Contains);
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

    private static Workbook CreateWorkbook()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1", 10, 5);
        sheet.Cells[0, 0].Value = 1.5;
        sheet.AddTable("Sales", RangeRef.Parse("A1:B3"));
        sheet.AddChart(new SheetChart { ChartType = SpreadsheetChartType.Column, From = new CellAnchor { Row = 4, Column = 1 }, Width = 200, Height = 100, Series = [new ChartSeries { Values = "Sheet1!$A$1:$A$3" }] });
        sheet.Selection.Select(CellRef.Parse("A1"));
        return workbook;
    }

    private static IRenderedComponent<T> FindInTabs<T>(IRenderedComponent<RadzenSpreadsheet> spreadsheet, Func<T, bool>? predicate = null) where T : IComponent
    {
        for (var i = 0; ; i++)
        {
            if (spreadsheet.FindComponents<T>().FirstOrDefault(component => predicate?.Invoke(component.Instance) != false) is { } found)
            {
                return found;
            }

            spreadsheet.FindAll("[role=tab]")[i].Click();
        }
    }

    private static Task ClickTool<T>(IRenderedComponent<RadzenSpreadsheet> spreadsheet) where T : IComponent
    {
        FindInTabs<T>(spreadsheet).Find("button").Click();
        return Task.CompletedTask;
    }

    private static Task ClickSplitButton(IRenderedComponent<RadzenSplitButton> button, string value) =>
        button.InvokeAsync(() => button.Instance.Click.InvokeAsync(new RadzenSplitButtonItem { Value = value }));

    private static Task ClickCellMenu(IRenderedComponent<RadzenSpreadsheet> spreadsheet, Func<CellMenu, EventCallback> item)
    {
        spreadsheet.Find("button.rz-spreadsheet-cell-chevron").Click();
        return spreadsheet.InvokeAsync(() => item(spreadsheet.FindComponent<CellMenu>().Instance).InvokeAsync());
    }

    private static Task EditChart(IRenderedComponent<RadzenSpreadsheet> spreadsheet)
    {
        ContextMenuOptions? menu = null;
        spreadsheet.Services.GetRequiredService<ContextMenuService>().OnOpen += (_, options) => menu = options;
        spreadsheet.Find(".rz-spreadsheet-chart").ContextMenu();
        return spreadsheet.InvokeAsync(() => menu!.Click!(new MenuItemEventArgs { Value = "edit-chart" }));
    }

    private static Task EnterInvalidValue(IRenderedComponent<RadzenSpreadsheet> spreadsheet, DataValidationErrorStyle style)
    {
        var worksheet = spreadsheet.Instance.Workbook!.Sheets[0];
        var address = CellRef.Parse("D1");
        var rule = new DataValidationRule { Type = DataValidationType.WholeNumber, Operator = DataValidationOperator.GreaterThan, Formula1 = "5", Error = "Zu klein", ErrorStyle = style };
        return spreadsheet.InvokeAsync(async () =>
        {
            worksheet.Validation.Add(new RangeRef(address, address), rule);
            worksheet.Selection.Select(address);
            await spreadsheet.Instance.OnKeyDownAsync(new KeyboardEventArgs { Key = "1", Code = "Digit1" }, true);
            await spreadsheet.Instance.AcceptAsync();
        });
    }
}
