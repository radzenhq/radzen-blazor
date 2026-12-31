using System;
using System.Collections.Generic;
using System.Text;

namespace Radzen.Documents.Spreadsheet;

#nullable enable

[Flags]
internal enum TableArea
{
    None = 0,
    Headers = 1,
    Data = 2,
    Totals = 4,
    ThisRow = 8,
    All = Headers | Data | Totals
}

internal sealed record StructuredReference(string TableName, TableArea Area, string? FirstColumn, string? LastColumn)
{
    public const string RefError = "#REF!";

    public static bool TryParse(string tableName, string body, out StructuredReference? reference)
    {
        reference = null;

        if (!TrySplit(body, out var items, out var columnRange))
        {
            return false;
        }

        var area = TableArea.None;
        string? firstColumn = null;
        string? lastColumn = null;

        foreach (var (text, isKeyword) in items)
        {
            if (isKeyword)
            {
                if (!TryGetArea(text, out var keyword) || (area & keyword) != 0 || firstColumn is not null)
                {
                    return false;
                }

                area |= keyword;
            }
            else
            {
                if (firstColumn is not null)
                {
                    return false;
                }

                firstColumn = text;
            }
        }

        if (columnRange is not null)
        {
            if (firstColumn is not null)
            {
                return false;
            }

            (firstColumn, lastColumn) = columnRange.Value;
        }

        if (area is not (TableArea.None or TableArea.Headers or TableArea.Data or TableArea.Totals or TableArea.ThisRow or TableArea.All
            or (TableArea.Headers | TableArea.Data) or (TableArea.Data | TableArea.Totals)))
        {
            return false;
        }

        reference = new StructuredReference(tableName, area == TableArea.None ? TableArea.Data : area, firstColumn, lastColumn ?? firstColumn);
        return true;
    }

    public static StructuredReference ForTable(string tableName) => new(tableName, TableArea.Data, null, null);

    public override string ToString()
    {
        List<string> items = Area switch
        {
            TableArea.Data => [],
            TableArea.All => ["[#All]"],
            TableArea.Headers => ["[#Headers]"],
            TableArea.Totals => ["[#Totals]"],
            TableArea.ThisRow => ["[#This Row]"],
            TableArea.Headers | TableArea.Data => ["[#Headers]", "[#Data]"],
            _ => ["[#Data]", "[#Totals]"]
        };

        if (FirstColumn is not null)
        {
            items.Add(FirstColumn == LastColumn ? $"[{Escape(FirstColumn)}]" : $"[{Escape(FirstColumn)}]:[{Escape(LastColumn!)}]");
        }

        return items.Count switch
        {
            0 => TableName,
            1 when FirstColumn == LastColumn => TableName + items[0],
            _ => $"{TableName}[{string.Join(',', items)}]"
        };
    }

    private static string Escape(string name)
    {
        var builder = new StringBuilder(name.Length);

        foreach (var c in name)
        {
            if (c is '[' or ']' or '#' or '\'' or '@')
            {
                builder.Append('\'');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    public FormulaSyntaxNode Resolve(Cell formulaCell)
    {
        var table = formulaCell.Worksheet.Workbook.FindTable(TableName, formulaCell.Worksheet);

        if (table is null)
        {
            return Error(CellError.Ref);
        }

        var firstColumn = 0;
        var lastColumn = table.Columns.Count - 1;

        if (FirstColumn is not null)
        {
            firstColumn = table.IndexOfColumn(FirstColumn);
            lastColumn = table.IndexOfColumn(LastColumn!);

            if (firstColumn < 0 || lastColumn < 0)
            {
                return Error(CellError.Ref);
            }

            if (firstColumn > lastColumn)
            {
                (firstColumn, lastColumn) = (lastColumn, firstColumn);
            }
        }

        int firstRow;
        int lastRow;

        if (Area == TableArea.ThisRow)
        {
            var data = table.DataBodyRange;
            var row = formulaCell.Address.Row;

            if (formulaCell.Worksheet != table.Worksheet || row < data.Start.Row || row > data.End.Row)
            {
                return Error(CellError.Value);
            }

            firstRow = lastRow = row;
        }
        else
        {
            var headers = (Area & TableArea.Headers) != 0;
            var totals = (Area & TableArea.Totals) != 0;

            if ((headers && Area != TableArea.All && !table.ShowHeaderRow) || (totals && Area != TableArea.All && !table.ShowTotals))
            {
                return Error(CellError.Ref);
            }

            var data = table.DataBodyRange;
            var hasData = (Area & TableArea.Data) != 0 && data != RangeRef.Invalid;

            if (Area == TableArea.Data && !hasData)
            {
                return new EmptyArgumentSyntaxNode(new FormulaToken(FormulaTokenType.None, string.Empty));
            }

            firstRow = headers && table.ShowHeaderRow ? table.Range.Start.Row : hasData ? data.Start.Row : table.Range.End.Row;
            lastRow = totals && table.ShowTotals ? table.Range.End.Row : hasData ? data.End.Row : table.Range.Start.Row;
        }

        var sheetName = table.Worksheet.Name;
        var start = CellNode(new CellRef(firstRow, table.Range.Start.Column + firstColumn) { Worksheet = sheetName });

        if (firstRow == lastRow && firstColumn == lastColumn)
        {
            return start;
        }

        var end = CellNode(new CellRef(lastRow, table.Range.Start.Column + lastColumn) { Worksheet = sheetName });

        return new RangeSyntaxNode(new FormulaToken(FormulaTokenType.Colon, ":"), start, end);
    }

    public string ToRange(Cell formulaCell)
    {
        var (start, end) = Resolve(formulaCell) switch
        {
            RangeSyntaxNode range => (range.Start.Token.Address, range.End.Token.Address),
            CellSyntaxNode cell => (cell.Token.Address, cell.Token.Address),
            _ => (CellRef.Invalid, CellRef.Invalid)
        };

        if (start == CellRef.Invalid)
        {
            return RefError;
        }

        string Format(CellRef address) => (address with { Worksheet = null, IsColumnAbsolute = true, IsRowAbsolute = Area != TableArea.ThisRow }).ToString();

        var text = $"{SheetNameFormat.Quote(start.Worksheet!)}!{Format(start)}";

        return start == end ? text : $"{text}:{Format(end)}";
    }

    private static CellSyntaxNode CellNode(CellRef address) =>
        new(new FormulaToken(FormulaTokenType.CellIdentifier, address.ToString()) { Address = address });

    private static ErrorLiteralSyntaxNode Error(CellError error) =>
        new(new FormulaToken(FormulaTokenType.ErrorLiteral, error.ToString()) { ErrorValue = error });

    private static bool TryGetArea(string keyword, out TableArea area)
    {
        area = keyword.ToUpperInvariant() switch
        {
            "#ALL" => TableArea.All,
            "#DATA" => TableArea.Data,
            "#HEADERS" => TableArea.Headers,
            "#TOTALS" => TableArea.Totals,
            "#THIS ROW" => TableArea.ThisRow,
            _ => TableArea.None
        };

        return area != TableArea.None;
    }

    private static bool TrySplit(string body, out List<(string Text, bool IsKeyword)> items, out (string First, string Last)? columnRange)
    {
        items = [];
        columnRange = null;

        if (body.Length == 0)
        {
            return true;
        }

        if (body[0] != '[')
        {
            if (!TryReadName(body, 0, body.Length, out var text))
            {
                return false;
            }

            items.Add((text, body[0] == '#'));
            return true;
        }

        var position = 0;

        while (true)
        {
            if (!TryReadBracketed(body, ref position, out var text, out var isKeyword))
            {
                return false;
            }

            if (position < body.Length && body[position] == ':')
            {
                position++;

                if (isKeyword || !TryReadBracketed(body, ref position, out var last, out var lastIsKeyword) || lastIsKeyword || position != body.Length)
                {
                    return false;
                }

                columnRange = (text, last);
                return true;
            }

            items.Add((text, isKeyword));

            if (position == body.Length)
            {
                return true;
            }

            if (body[position] != ',')
            {
                return false;
            }

            position++;
        }
    }

    private static bool TryReadBracketed(string body, ref int position, out string text, out bool isKeyword)
    {
        text = string.Empty;
        isKeyword = false;

        if (position >= body.Length || body[position] != '[')
        {
            return false;
        }

        var end = FindClosingBracket(body, position);

        if (end < 0 || !TryReadName(body, position + 1, end, out text))
        {
            return false;
        }

        isKeyword = body[position + 1] == '#';
        position = end + 1;
        return true;
    }

    internal static int FindClosingBracket(string text, int open)
    {
        var depth = 0;

        for (var i = open; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '\'':
                    i++;
                    break;
                case '[':
                    depth++;
                    break;
                case ']':
                    if (--depth == 0)
                    {
                        return i;
                    }
                    break;
            }
        }

        return -1;
    }

    private static bool TryReadName(string body, int start, int end, out string name)
    {
        var builder = new StringBuilder(end - start);

        for (var i = start; i < end; i++)
        {
            var c = body[i];

            if (c == '\'')
            {
                if (++i >= end)
                {
                    name = string.Empty;
                    return false;
                }

                c = body[i];
            }
            else if (c is '[' or ']')
            {
                name = string.Empty;
                return false;
            }

            builder.Append(c);
        }

        name = builder.ToString();
        return name.Length > 0;
    }
}
