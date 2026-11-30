using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Radzen.Blazor.Rendering;
using Radzen.Documents.Spreadsheet;
using SpreadsheetBorder = Radzen.Documents.Spreadsheet.BorderStyle;
using SpreadsheetFormat = Radzen.Documents.Spreadsheet.Format;

namespace Radzen.Blazor
{
    public partial class RadzenDataGrid<TItem> where TItem : notnull
    {
        private bool exporting;

        /// <summary>
        /// Exports the DataGrid to an Excel workbook and downloads it in the browser.
        /// </summary>
        /// <param name="fileName">The downloaded file name.</param>
        /// <param name="options">The export options.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        public async Task ExportToExcelAsync(string fileName = "export.xlsx", DataGridExcelExportOptions? options = null)
        {
            var workbook = await ToWorkbookAsync(options);
            using var stream = new MemoryStream();
            workbook.SaveToStream(stream);
            await DownloadAsync(fileName, stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        }

        /// <summary>
        /// Exports the DataGrid to a CSV file and downloads it in the browser.
        /// </summary>
        /// <param name="fileName">The downloaded file name.</param>
        /// <param name="options">The CSV export options.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        public async Task ExportToCsvAsync(string fileName = "export.csv", DataGridCsvExportOptions? options = null)
        {
            options ??= new DataGridCsvExportOptions();
            var workbook = await ToCsvWorkbookAsync(options);
            using var stream = new MemoryStream();
            workbook.SaveAsCsv(stream, options.CsvOptions);
            await DownloadAsync(fileName, stream, "text/csv");
        }

        private async Task DownloadAsync(string fileName, MemoryStream stream, string mimeType)
        {
            stream.Position = 0;
            using var streamReference = new DotNetStreamReference(stream);
            await JSRuntime!.InvokeVoidAsync("Radzen.downloadFile", fileName, streamReference, mimeType);
        }

        /// <summary>
        /// Creates an Excel workbook containing the exported DataGrid rows.
        /// </summary>
        /// <param name="options">The export options.</param>
        /// <returns>The workbook.</returns>
        public Task<Workbook> ToWorkbookAsync(DataGridExcelExportOptions? options = null)
        {
            return CreateWorkbookAsync(options ?? new DataGridExcelExportOptions(), false);
        }

        internal Task<Workbook> ToCsvWorkbookAsync(DataGridCsvExportOptions options)
        {
            return CreateWorkbookAsync(options, true);
        }

        private async Task<Workbook> CreateWorkbookAsync(DataGridExportOptions options, bool formattedStrings)
        {
            ValidateOptions(options);
            var escapeFormulas = (options as DataGridCsvExportOptions)?.EscapeFormulas == true;
            var columns = GetExportColumns();
            var (theme, rightToLeft) = await GetExportStyleAsync(options);
            var headerBackground = ToHexColor(theme?.HeaderBackground);
            var headerColor = ToHexColor(theme?.HeaderColor);
            var rowBackground = ToHexColor(theme?.RowBackground);
            var alternatingRowBackground = ToHexColor(theme?.AlternatingRowBackground);
            var rowColor = ToHexColor(theme?.RowColor);
            var (horizontalGridLines, verticalGridLines) = ResolveGridLines(theme);
            var horizontalBorder = theme != null && horizontalGridLines ? new SpreadsheetBorder { Color = ToHexColor(theme.HorizontalBorder) ?? "#D3D7DC" } : null;
            var verticalBorder = theme != null && verticalGridLines ? new SpreadsheetBorder { Color = ToHexColor(theme.VerticalBorder) ?? "#D3D7DC" } : null;
            var fontSize = ParseCssLength(theme?.FontSize);
            var workbook = new Workbook { Culture = Culture };
            var sheet = workbook.AddSheet(GetSheetName(options.Title), 1, columns.Count);
            sheet.RightToLeft = rightToLeft;
            sheet.BeginUpdate();
            try
            {
                for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                {
                    var cell = sheet.Cells[0, columnIndex];
                    SetStringValue(cell, columns[columnIndex].GetTitle());
                    cell.Format = new SpreadsheetFormat { Bold = true, BackgroundColor = headerBackground, Color = headerColor, FontSize = fontSize };
                    ApplyExcelBorders(cell, horizontalBorder, verticalBorder);
                }

                var rowIndex = 1;
                await foreach (var item in GetExportRows(options, options.CancellationToken))
                {
                    sheet.Rows.Count = rowIndex + 1;
                    var background = rowIndex % 2 == 1 ? rowBackground : alternatingRowBackground;
                    for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
                    {
                        var column = columns[columnIndex];
                        var cell = sheet.Cells[rowIndex, columnIndex];
                        if (formattedStrings)
                        {
                            var text = Convert.ToString(column.GetValue(item), Culture) ?? string.Empty;
                            SetStringValue(cell, escapeFormulas && IsFormulaLike(text) ? "'" + text : text);
                        }
                        else
                        {
                            SetWorkbookValue(cell, column, item);
                            cell.Format.BackgroundColor = background;
                            cell.Format.Color = rowColor;
                            cell.Format.FontSize = fontSize;
                            ApplyExcelBorders(cell, horizontalBorder, verticalBorder);
                        }
                    }
                    rowIndex++;
                }
            }
            finally
            {
                sheet.EndUpdate();
            }
            return workbook;
        }

        private List<RadzenDataGridColumn<TItem>> GetExportColumns()
        {
            return FlattenColumns(ColumnsCollection).Where(column => !string.IsNullOrEmpty(column.Property) || column.ExportValue != null).ToList();
        }

        private static IEnumerable<RadzenDataGridColumn<TItem>> FlattenColumns(IEnumerable<RadzenDataGridColumn<TItem>> columns)
        {
            foreach (var column in columns.Where(column => column.GetVisible()))
            {
                if (column.ColumnsCollection.Count > 0)
                {
                    foreach (var child in FlattenColumns(column.ColumnsCollection))
                    {
                        yield return child;
                    }
                }
                else
                {
                    yield return column;
                }
            }
        }

        private async IAsyncEnumerable<TItem> GetExportRows(DataGridExportOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (!LoadData.HasDelegate || options.Scope == DataGridExportScope.CurrentPage)
            {
                var rows = options.Scope == DataGridExportScope.CurrentPage ? PagedView : View;
                foreach (var item in rows)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    yield return item;
                }
                yield break;
            }

            if (exporting)
            {
                throw new InvalidOperationException("A DataGrid export is already in progress.");
            }

            var wasLoading = IsLoading;
            var restoreStart = lastLoadDataArgs != null ? lastLoadDataStart : skip;
            var restoreTop = lastLoadDataArgs != null && lastLoadDataTop > 0 ? lastLoadDataTop : PageSize;
            IsLoading = true;
            await InvokeAsync(StateHasChanged);
            exporting = true;
            try
            {
                var loaded = 0;
                object? previousFirst = null;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await InvokeLoadData(loaded, options.ChunkSize, true);
                    IsLoading = true;
                    var chunk = View.ToList();
                    if (chunk.Count == 0 || loaded > 0 && Equals(chunk[0], previousFirst))
                    {
                        break;
                    }

                    previousFirst = chunk[0];
                    foreach (var item in chunk)
                    {
                        yield return item;
                    }

                    loaded += chunk.Count;
                    options.Progress?.Invoke(new DataGridExportProgress(loaded, Count));
                    if (Count > 0 ? loaded >= Count : chunk.Count < options.ChunkSize)
                    {
                        break;
                    }
                }
            }
            finally
            {
                try
                {
                    await InvokeLoadData(restoreStart, restoreTop, true);
                }
                finally
                {
                    exporting = false;
                    IsLoading = wasLoading;
                    OnDataChanged();
                    if (virtualize != null)
                    {
                        await virtualize.RefreshDataAsync();
                    }
                    await InvokeAsync(StateHasChanged);
                }
            }
        }

        private void SetWorkbookValue(Radzen.Documents.Spreadsheet.Cell cell, RadzenDataGridColumn<TItem> column, TItem item)
        {
            var exportValue = column.GetRawValue(item);
            var formatString = exportValue is DateOnly && string.IsNullOrEmpty(column.FormatString) ? "{0:d}" : column.FormatString;
            var rawValue = ToSpreadsheetValue(exportValue);
            if (rawValue == null)
            {
                return;
            }

            var valueType = Nullable.GetUnderlyingType(column.FilterPropertyType ?? rawValue.GetType()) ?? column.FilterPropertyType ?? rawValue.GetType();
            if (rawValue is Enum || valueType?.IsEnum == true)
            {
                SetStringValue(cell, Convert.ToString(column.GetValue(item), Culture) ?? string.Empty);
                return;
            }

            if (TryGetNumberFormat(formatString, rawValue, out var numberFormat) && IsSpreadsheetScalar(rawValue))
            {
                SetNativeValue(cell, rawValue);
                cell.Format.NumberFormat = numberFormat;
                return;
            }

            if (string.IsNullOrEmpty(column.FormatString) && IsSpreadsheetScalar(rawValue))
            {
                SetNativeValue(cell, rawValue);
                return;
            }

            SetStringValue(cell, Convert.ToString(column.GetValue(item), Culture) ?? string.Empty);
        }

        private static void ApplyExcelBorders(Radzen.Documents.Spreadsheet.Cell cell, SpreadsheetBorder? horizontal, SpreadsheetBorder? vertical)
        {
            if (horizontal != null)
            {
                cell.Format.BorderTop = horizontal.Clone();
                cell.Format.BorderBottom = horizontal.Clone();
            }
            if (vertical != null)
            {
                cell.Format.BorderLeft = vertical.Clone();
                cell.Format.BorderRight = vertical.Clone();
            }
        }

        private static void SetNativeValue(Radzen.Documents.Spreadsheet.Cell cell, object? value)
        {
            if (value is string text)
            {
                SetStringValue(cell, text);
            }
            else
            {
                cell.Value = value;
            }
        }

        private static void SetStringValue(Radzen.Documents.Spreadsheet.Cell cell, string value)
        {
            cell.Data = CellData.FromString(value);
        }

        private bool TryGetNumberFormat(string formatString, object? value, out string numberFormat)
        {
            numberFormat = string.Empty;
            if (string.IsNullOrEmpty(formatString) || !formatString.StartsWith("{0:", StringComparison.Ordinal) || !formatString.EndsWith('}', StringComparison.Ordinal))
            {
                return false;
            }

            var specifier = formatString[3..^1];
            if (specifier.Contains('{', StringComparison.Ordinal) || specifier.Contains('}', StringComparison.Ordinal))
            {
                return false;
            }

            if (value is DateTime)
            {
                var pattern = GetDatePattern(specifier);
                return pattern != null && TryConvertDatePattern(pattern, out numberFormat);
            }

            if (specifier.Length == 0 || !IsNumericType(value?.GetType()))
            {
                return false;
            }

            if (IsCustomNumberPattern(specifier))
            {
                numberFormat = specifier;
                return true;
            }

            var decimalPlaces = specifier[0] switch
            {
                'C' or 'c' => Culture.NumberFormat.CurrencyDecimalDigits,
                'P' or 'p' => Culture.NumberFormat.PercentDecimalDigits,
                _ => Culture.NumberFormat.NumberDecimalDigits
            };
            if (specifier.Length > 1 && !int.TryParse(specifier[1..], NumberStyles.None, CultureInfo.InvariantCulture, out decimalPlaces))
            {
                return false;
            }
            var decimals = decimalPlaces > 0 ? "." + new string('0', decimalPlaces) : string.Empty;
            numberFormat = specifier[0] switch
            {
                'C' or 'c' => GetCurrencyNumberFormat(decimals),
                'N' or 'n' => "#,##0" + decimals,
                'F' or 'f' => "0" + decimals,
                'P' or 'p' => "0" + decimals + "%",
                _ => string.Empty
            };
            return numberFormat.Length > 0;
        }

        private string? GetDatePattern(string specifier)
        {
            var format = Culture.DateTimeFormat;
            return specifier switch
            {
                "d" => format.ShortDatePattern,
                "D" => format.LongDatePattern,
                "f" => format.LongDatePattern + " " + format.ShortTimePattern,
                "F" => format.FullDateTimePattern,
                "g" => format.ShortDatePattern + " " + format.ShortTimePattern,
                "G" => format.ShortDatePattern + " " + format.LongTimePattern,
                "t" => format.ShortTimePattern,
                "T" => format.LongTimePattern,
                "M" or "m" => format.MonthDayPattern,
                "Y" or "y" => format.YearMonthPattern,
                _ when specifier.Length > 1 => specifier,
                _ => null
            };
        }

        // Translates a .NET date pattern into an Excel number format only when every token has an exact Excel equivalent.
        private bool TryConvertDatePattern(string pattern, out string numberFormat)
        {
            numberFormat = string.Empty;
            var tokens = new List<(char Symbol, int Length, string? Literal)>();
            for (var index = 0; index < pattern.Length; index++)
            {
                var symbol = pattern[index];
                if (symbol is '\'' or '"')
                {
                    var end = pattern.IndexOf(symbol, index + 1, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        return false;
                    }
                    var literal = pattern[(index + 1)..end];
                    if (literal.Contains('"', StringComparison.Ordinal) || literal.Contains('\\', StringComparison.Ordinal))
                    {
                        return false;
                    }
                    tokens.Add(('\0', 0, literal));
                    index = end;
                }
                else if (symbol == '\\')
                {
                    if (index + 1 >= pattern.Length)
                    {
                        return false;
                    }
                    index++;
                    tokens.Add(('\0', 0, pattern[index].ToString()));
                }
                else if (symbol == '/')
                {
                    tokens.Add(('\0', 0, Culture.DateTimeFormat.DateSeparator));
                }
                else if (symbol == ':')
                {
                    tokens.Add((':', 1, Culture.DateTimeFormat.TimeSeparator));
                }
                else if (char.IsAsciiLetter(symbol))
                {
                    var length = 1;
                    while (index + 1 < pattern.Length && pattern[index + 1] == symbol)
                    {
                        index++;
                        length++;
                    }
                    tokens.Add((symbol, length, null));
                }
                else if (symbol == '%')
                {
                    return false;
                }
                else
                {
                    tokens.Add(('\0', 0, symbol.ToString()));
                }
            }

            var hasAmPm = tokens.Any(token => token.Symbol == 't');
            var has24Hour = tokens.Any(token => token.Symbol == 'H');
            if (hasAmPm && has24Hour)
            {
                return false;
            }

            var result = new System.Text.StringBuilder();
            var afterHour = false;
            for (var index = 0; index < tokens.Count; index++)
            {
                var (symbol, length, literal) = tokens[index];
                switch (symbol)
                {
                    case 'd' when length <= 4:
                    case 's' when length <= 2:
                    case 'y' when length is >= 2 and <= 4:
                        result.Append(symbol, length);
                        break;
                    case 'M' when length <= 4 && !afterHour:
                        result.Append(symbol, length);
                        break;
                    case 'm' when length <= 2 && (IsNextToken(tokens, index, -1, 'h', 'H') || IsNextToken(tokens, index, 1, 's')):
                        result.Append(symbol, length);
                        break;
                    case 'H' when length <= 2:
                    case 'h' when length <= 2 && hasAmPm:
                        result.Append('h', length);
                        afterHour = true;
                        break;
                    case 't' when length <= 2:
                        result.Append(length == 1 ? "A/P" : "AM/PM");
                        break;
                    case '\0' or ':':
                        foreach (var character in literal!)
                        {
                            if (character != ' ')
                            {
                                result.Append('\\');
                            }
                            result.Append(character);
                        }
                        break;
                    default:
                        return false;
                }
            }

            numberFormat = result.ToString();
            return numberFormat.Length > 0;
        }

        private static bool IsNextToken(List<(char Symbol, int Length, string? Literal)> tokens, int index, int step, params char[] symbols)
        {
            var next = index + step;
            if (next >= 0 && next < tokens.Count && tokens[next].Symbol == ':')
            {
                next += step;
            }
            return next >= 0 && next < tokens.Count && symbols.Contains(tokens[next].Symbol);
        }

        // Only patterns whose meaning is identical in .NET and Excel: digits, one decimal point, grouping and one trailing percent.
        private static bool IsCustomNumberPattern(string specifier)
        {
            var number = specifier.EndsWith('%', StringComparison.Ordinal) ? specifier[..^1] : specifier;
            return number.Length > 0 && number.All(symbol => symbol is '0' or '#' or '.' or ',') &&
                number.Any(symbol => symbol is '0' or '#') && number.Count(symbol => symbol == '.') <= 1 &&
                !number.EndsWith(',', StringComparison.Ordinal) && !number.Contains(",.", StringComparison.Ordinal);
        }

        private static object? ToSpreadsheetValue(object? value)
        {
            return value is DateOnly date ? date.ToDateTime(TimeOnly.MinValue) : value;
        }

        private string GetCurrencyNumberFormat(string decimals)
        {
            var symbol = "\"" + Culture.NumberFormat.CurrencySymbol + "\"";
            var number = "#,##0" + decimals;
            return Culture.NumberFormat.CurrencyPositivePattern switch
            {
                0 => symbol + number,
                1 => number + symbol,
                2 => symbol + " " + number,
                _ => number + " " + symbol
            };
        }

        private async Task<(DataGridExportTheme? Theme, bool RightToLeft)> GetExportStyleAsync(DataGridExportOptions options)
        {
            var excelOptions = options as DataGridExcelExportOptions;
            var rightToLeft = excelOptions?.RightToLeft ?? false;
            var readTheme = excelOptions != null && options.UseTheme;
            var readDirection = excelOptions != null && excelOptions.RightToLeft == null;
            if ((!readTheme && !readDirection) || JSRuntime == null)
            {
                return (null, rightToLeft);
            }

            var names = new List<string>();
            if (readTheme)
            {
                names.Add("--rz-grid-header-background-color");
                names.Add("--rz-grid-header-color");
                names.Add(AllowAlternatingRows ? "--rz-grid-stripe-odd-background-color" : "--rz-grid-background-color");
                names.Add("--rz-grid-cell-color");
                names.Add(AllowAlternatingRows ? "--rz-grid-stripe-background-color" : "--rz-grid-background-color");
                names.Add("--rz-grid-bottom-cell-border");
                names.Add("--rz-grid-right-cell-border");
                names.Add("--rz-grid-cell-font-size");
            }
            if (readDirection)
            {
                names.Add("direction");
            }

            try
            {
                var values = await JSRuntime.InvokeAsync<string?[]?>("Radzen.cssVariables", Element, names);
                if (values == null || values.Length < names.Count)
                {
                    return (null, rightToLeft);
                }

                if (readDirection)
                {
                    rightToLeft = values[names.Count - 1] == "rtl";
                }

                var theme = readTheme ? new DataGridExportTheme
                {
                    HeaderBackground = values[0],
                    HeaderColor = values[1],
                    RowBackground = values[2],
                    RowColor = values[3],
                    AlternatingRowBackground = values[4],
                    HorizontalBorder = values[5],
                    VerticalBorder = values[6],
                    FontSize = values[7]
                } : null;

                return (theme, rightToLeft);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or ArgumentException or JSDisconnectedException or TaskCanceledException)
            {
                return (null, rightToLeft);
            }
        }

        private static double? ParseCssLength(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            var (suffix, factor) = trimmed switch
            {
                _ when trimmed.EndsWith("rem", StringComparison.OrdinalIgnoreCase) => ("rem", 12d),
                _ when trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase) => ("px", 0.75),
                _ when trimmed.EndsWith("pt", StringComparison.OrdinalIgnoreCase) => ("pt", 1d),
                _ => (null, 0d)
            };
            if (suffix == null)
            {
                return null;
            }

            return double.TryParse(trimmed[..^suffix.Length], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number * factor : null;
        }

        private static string? ToHexColor(string? value)
        {
            return value != null && RGB.Parse(value) is { Alpha: > 0 } color ? "#" + color.ToHex() : null;
        }

        private bool IsFormulaLike(string value)
        {
            return value.Length > 0 && value[0] is '=' or '@' or '+' or '-' && !double.TryParse(value, NumberStyles.Any, Culture, out _);
        }

        private static bool IsSpreadsheetScalar(object? value)
        {
            return value == null || value is string || value is bool || value is DateTime || IsNumericType(value.GetType());
        }

        private static bool IsNumericType(Type? type)
        {
            type = Nullable.GetUnderlyingType(type ?? typeof(object)) ?? type;
            return type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort) ||
                type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong) ||
                type == typeof(float) || type == typeof(double) || type == typeof(decimal);
        }

        private static string GetSheetName(string? title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return "Export";
            }

            var name = new string(title.Where(character => character is not ':' and not '\\' and not '/' and not '?' and not '*' and not '[' and not ']').Take(31).ToArray()).Trim();
            return name.Length > 0 ? name : "Export";
        }

        private (bool Horizontal, bool Vertical) ResolveGridLines(DataGridExportTheme? theme)
        {
            return GridLines switch
            {
                DataGridGridLines.Both => (true, true),
                DataGridGridLines.Horizontal => (true, false),
                DataGridGridLines.Vertical => (false, true),
                DataGridGridLines.None => (false, false),
                _ => theme != null ? (HasBorder(theme.HorizontalBorder), HasBorder(theme.VerticalBorder)) : (true, false)
            };
        }

        private static bool HasBorder(string? value)
        {
            if (string.IsNullOrEmpty(value) || value.Contains("none", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var width = value.Split(' ')[0];
            if (width.EndsWith("px", StringComparison.OrdinalIgnoreCase) && double.TryParse(width[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var pixels))
            {
                return pixels > 0;
            }

            return true;
        }

        private static void ValidateOptions(DataGridExportOptions options)
        {
            if (options.ChunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "ChunkSize must be greater than zero.");
            }
        }
    }

    internal class DataGridExportTheme
    {
        public string? HeaderBackground { get; set; }

        public string? HeaderColor { get; set; }

        public string? RowBackground { get; set; }

        public string? RowColor { get; set; }

        public string? AlternatingRowBackground { get; set; }

        public string? HorizontalBorder { get; set; }

        public string? VerticalBorder { get; set; }

        public string? FontSize { get; set; }
    }
}
