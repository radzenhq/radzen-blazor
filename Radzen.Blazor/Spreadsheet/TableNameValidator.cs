using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Radzen.Documents.Spreadsheet;

namespace Radzen.Blazor.Spreadsheet;

#nullable enable

internal static partial class TableNameValidator
{
    // https://support.microsoft.com/office/rename-an-excel-table-fbf49a4f-82a3-43eb-8ba2-44d21233b114
    [GeneratedRegex(@"^[\p{L}_\\][\p{L}\p{M}\p{N}._]{0,254}\z")]
    private static partial Regex Syntax();

    public static string? GetError(Worksheet worksheet, string name, Table? table, Func<string, string> localize)
    {
        if (!Syntax().IsMatch(name) || SheetNameFormat.IsReference(name) || bool.TryParse(name, out _))
        {
            return localize(nameof(RadzenStrings.Spreadsheet_TableNameInvalid));
        }

        if (worksheet.Workbook.IsNameInUse(name, worksheet, table))
        {
            return string.Format(CultureInfo.CurrentCulture, localize(nameof(RadzenStrings.Spreadsheet_TableNameInUse)), name);
        }

        return null;
    }
}
