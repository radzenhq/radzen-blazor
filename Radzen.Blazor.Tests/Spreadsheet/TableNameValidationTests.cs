using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class TableNameValidationTests
{
    private const string Invalid = nameof(RadzenStrings.Spreadsheet_TableNameInvalid);
    private const string InUse = nameof(RadzenStrings.Spreadsheet_TableNameInUse);

    private static Worksheet CreateSheet()
    {
        var workbook = new Workbook();
        workbook.DefinedNames["Rate"] = "Sheet1!$D$1";
        var sheet = workbook.AddSheet("Sheet1", 5, 5);
        sheet.DefinedNames["Local"] = "Sheet1!$D$2";
        sheet.AddTable("Sales", RangeRef.Parse("A1:B3"));
        return sheet;
    }

    private static TestContext CreateContext()
    {
        var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddRadzenComponents();
        return ctx;
    }

    [Theory]
    [InlineData("My_Table", null)]
    [InlineData("a.b", null)]
    [InlineData("été", null)]
    [InlineData("XFE1", null)]
    [InlineData("RCx", null)]
    [InlineData("My Table", Invalid)]
    [InlineData("a-b", Invalid)]
    [InlineData("1abc", Invalid)]
    [InlineData("FY2026", Invalid)]
    [InlineData("A01", Invalid)]
    [InlineData("r", Invalid)]
    [InlineData("R1C1", Invalid)]
    [InlineData("TRUE", Invalid)]
    [InlineData("SALES", InUse)]
    [InlineData("rate", InUse)]
    [InlineData("local", InUse)]
    public void GetError_FollowsTheRulesOfExcel(string name, string? expected)
    {
        Assert.Equal(expected, TableNameValidator.GetError(CreateSheet(), name, null, key => key));
    }

    [Theory]
    [InlineData(255, null)]
    [InlineData(256, Invalid)]
    public void GetError_LimitsTheLength(int length, string? expected)
    {
        Assert.Equal(expected, TableNameValidator.GetError(CreateSheet(), new string('n', length), null, key => key));
    }

    [Fact]
    public void GetError_AllowsATableToKeepItsNameInAnotherCase()
    {
        var sheet = CreateSheet();

        Assert.Null(TableNameValidator.GetError(sheet, "SALES", sheet.Tables[0], key => key));
    }

    [Fact]
    public async Task InsertTableDialog_StaysOpenUntilTheNameIsValid()
    {
        using var ctx = CreateContext();
        var result = ctx.Services.GetRequiredService<DialogService>().OpenAsync<InsertTableDialog>("Table");
        var draft = new InsertTableDraft { Name = "FY2026" };
        var dialog = ctx.RenderComponent<InsertTableDialog>(p => p.Add(x => x.Worksheet, CreateSheet()).Add(x => x.Draft, draft));

        void ClickOk() => dialog.FindAll("button").Single(button => button.TextContent.Contains("OK", StringComparison.Ordinal)).Click();

        ClickOk();
        Assert.False(result.IsCompleted);
        Assert.Contains("cell reference", dialog.Markup, StringComparison.Ordinal);

        dialog.Find("input[name=nameInput]").Change("Orders");
        ClickOk();
        Assert.Same(draft, (object)await result);
    }

    [Fact]
    public void TableDesignPanel_ShowsAnAlertAndKeepsTheNameWhenItIsInvalid()
    {
        using var ctx = CreateContext();
        var sheet = CreateSheet();
        sheet.Selection.Select(CellRef.Parse("A1"));
        string? alert = null;
        ctx.Services.GetRequiredService<DialogService>().OnOpen += (title, _, _, _) => alert = title;
        var panel = ctx.RenderComponent<TableDesignPanel>(p => p.Add(x => x.Worksheet, sheet));

        panel.Find("input[name=tableNameInput]").Change("My Table");
        Assert.Equal("Invalid Value", alert);
        Assert.Equal("Sales", sheet.Tables[0].Name);
        Assert.Equal("Sales", panel.Find("input[name=tableNameInput]").GetAttribute("value"));

        panel.Find("input[name=tableNameInput]").Change("Orders");
        Assert.Equal("Orders", sheet.Tables[0].Name);
    }
}
