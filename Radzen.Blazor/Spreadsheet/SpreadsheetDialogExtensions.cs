using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Radzen.Documents.Spreadsheet;

namespace Radzen.Blazor.Spreadsheet;

#nullable enable

internal static class SpreadsheetDialogExtensions
{
    public static async Task<dynamic?> OpenAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this DialogService dialogService,
        ISpreadsheet? spreadsheet, Worksheet? worksheet, string title, Dictionary<string, object?>? parameters = null, DialogOptions? options = null) where T : IComponent
    {
        options ??= new DialogOptions();
        options.CloseAriaLabel = spreadsheet?.Localize(nameof(RadzenStrings.Dialog_CloseAriaLabel));
        options.ChildContent = _ => Cascade(nameof(RadzenComponent.DefaultUICulture), spreadsheet?.UICulture ?? CultureInfo.CurrentUICulture,
            Cascade(nameof(RadzenComponent.DefaultCulture), worksheet?.Culture ?? CultureInfo.CurrentCulture, builder =>
            {
                builder.OpenComponent<T>(0);
                builder.AddMultipleAttributes(1, parameters!);
                builder.CloseComponent();
            }));

        var result = await dialogService.OpenAsync<T>(title, parameters, options);

        if (spreadsheet is RadzenSpreadsheet component)
        {
            await component.Element.FocusAsync();
        }

        return result;
    }

    public static ConfirmOptions CreateMessageOptions(this ISpreadsheet spreadsheet) => new()
    {
        OkButtonText = spreadsheet.Localize(nameof(RadzenStrings.Dialog_OkText)),
        CancelButtonText = spreadsheet.Localize(nameof(RadzenStrings.Dialog_CancelText)),
        CloseAriaLabel = spreadsheet.Localize(nameof(RadzenStrings.Dialog_CloseAriaLabel)),
    };

    private static RenderFragment Cascade(string name, CultureInfo culture, RenderFragment content) => builder =>
    {
        builder.OpenComponent<CascadingValue<CultureInfo>>(0);
        builder.AddAttribute(1, nameof(CascadingValue<CultureInfo>.Name), name);
        builder.AddAttribute(2, nameof(CascadingValue<CultureInfo>.Value), culture);
        builder.AddAttribute(3, nameof(CascadingValue<CultureInfo>.ChildContent), content);
        builder.CloseComponent();
    };
}
