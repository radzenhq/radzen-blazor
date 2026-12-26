using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen.Documents.Spreadsheet;
using Xunit;

namespace Radzen.Blazor.Spreadsheet.Tests;

public class FilterDialogTests
{
    [Fact]
    public async Task Ok_CreatesAFilterForOnlyItsColumn()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddRadzenComponents();
        var sheet = new Worksheet(3, 3);
        sheet.AutoFilter.Range = RangeRef.Parse("A1:C3");
        var result = ctx.Services.GetRequiredService<DialogService>().OpenAsync<FilterDialog>("Filter");
        var dialog = ctx.RenderComponent<FilterDialog>(p => p
            .Add(x => x.Worksheet, sheet)
            .Add(x => x.Row, 0)
            .Add(x => x.Column, 1));

        dialog.FindAll("button").Single(button => button.TextContent.Contains("OK", StringComparison.Ordinal)).Click();

        Assert.Equal(RangeRef.Parse("B1:B3"), Assert.IsType<SheetFilter>((object)await result).Range);
    }

    [Fact]
    public async Task Ok_KeepsTheNotEmptyFilter()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddRadzenComponents();
        var sheet = new Worksheet(3, 3);
        sheet.AutoFilter.Range = RangeRef.Parse("A1:C3");
        var result = ctx.Services.GetRequiredService<DialogService>().OpenAsync<FilterDialog>("Filter");
        var dialog = ctx.RenderComponent<FilterDialog>(p => p
            .Add(x => x.Worksheet, sheet)
            .Add(x => x.Filter, new NotEqualToCriterion { Column = 0 }));

        dialog.FindAll("button").Single(button => button.TextContent.Contains("OK", StringComparison.Ordinal)).Click();

        Assert.Null(Assert.IsType<NotEqualToCriterion>(Assert.IsType<SheetFilter>((object)await result).Criterion).Value);
    }
}
