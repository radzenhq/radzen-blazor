using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using CellXf = (int FontId, int FillId, int BorderId, Radzen.TextAlign? TextAlign,
    Radzen.VerticalAlign? VerticalAlign, bool WrapText, int NumFmtId, bool? Locked, bool? FormulaHidden,
    bool QuotePrefix);

namespace Radzen.Documents.Spreadsheet;

#nullable enable

static class XlsxReader
{
    private const double EmuPerPixel = 9525.0;

    public static Workbook Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var workbook = new Workbook();
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        var styleInfo = ParseStyles(archive);
        var sharedStrings = ParseSharedStrings(archive);
        var sheetInfos = ParseSheetDefinitions(archive);

        ParseExternalLinks(archive, workbook);

        foreach (var sheetInfo in sheetInfos)
        {
            var sheet = LoadSheet(archive, sheetInfo, styleInfo, sharedStrings);
            workbook.AddSheet(sheet);
        }

        ParseDefinedNames(archive, workbook);

        foreach (var sheet in workbook.Sheets)
        {
            sheet.EndUpdate();
        }

        if (workbook.Sheets.Any(sheet => sheet.Filters.Count > 0))
        {
            foreach (var sheet in workbook.Sheets)
            {
                sheet.ReapplyFilters();
            }
        }

        ParseWorkbookProtection(archive, workbook);

        return workbook;
    }

    // ECMA-376 part 1, 18.2.5 (definedName)
    private static void ParseDefinedNames(ZipArchive archive, Workbook workbook)
    {
        var entry = archive.GetEntry("xl/workbook.xml");
        if (entry is null)
        {
            return;
        }

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var ns = doc.Root!.Name.Namespace;

        var sheetNames = doc.Descendants(ns + "sheet").Select(sheet => sheet.Attribute("name")?.Value).ToList();

        foreach (var element in doc.Descendants(ns + "definedName"))
        {
            var name = element.Attribute("name")?.Value;

            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            var names = workbook.DefinedNames;
            var hiddenNames = workbook.HiddenDefinedNames;

            if (element.Attribute("localSheetId")?.Value is { } localSheetId)
            {
                if (!int.TryParse(localSheetId, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                    || index >= sheetNames.Count
                    || sheetNames[index] is not { } sheetName
                    || workbook.GetSheet(sheetName) is not { } sheet)
                {
                    continue;
                }

                names = sheet.DefinedNames;
                hiddenNames = sheet.HiddenDefinedNames;
            }

            names[name] = element.Value;

            if (element.Attribute("hidden")?.Value is "1" or "true")
            {
                hiddenNames.Add(name);
            }
        }
    }

    private static void ParseExternalLinks(ZipArchive archive, Workbook workbook)
    {
        var workbookEntry = archive.GetEntry("xl/workbook.xml");
        var relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels");

        if (workbookEntry is null || relsEntry is null)
        {
            return;
        }

        XDocument workbookDoc;
        using (var stream = workbookEntry.Open())
        {
            workbookDoc = XDocument.Load(stream);
        }

        XDocument relsDoc;
        using (var stream = relsEntry.Open())
        {
            relsDoc = XDocument.Load(stream);
        }

        var ns = workbookDoc.Root!.Name.Namespace;
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace relsNs = "http://schemas.openxmlformats.org/package/2006/relationships";

        var targets = relsDoc.Descendants(relsNs + "Relationship")
            .Where(relationship => relationship.Attribute("Id") is not null && relationship.Attribute("Target") is not null)
            .ToDictionary(relationship => relationship.Attribute("Id")!.Value, relationship => relationship.Attribute("Target")!.Value.Replace("\\", "/", StringComparison.Ordinal));

        foreach (var reference in workbookDoc.Descendants(ns + "externalReference"))
        {
            if (reference.Attribute(r + "id")?.Value is not { } id || !targets.TryGetValue(id, out var target))
            {
                continue;
            }

            var partPath = ResolveTarget("xl/workbook.xml", target);

            if (archive.GetEntry(partPath) is not { } partEntry)
            {
                continue;
            }

            workbook.ExternalLinks.Add(new ExternalLink(ReadAllBytes(partEntry), archive.GetEntry(GetRelationshipsPath(partPath)) is { } partRels ? ReadAllBytes(partRels) : null));
        }
    }

    private static byte[] ReadAllBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        return buffer.ToArray();
    }

    private static StyleInfo ParseStyles(ZipArchive archive)
    {
        var fontStyles = new Dictionary<int, (string? Color, bool Bold, bool Italic, bool Underline, bool Strikethrough, string? FontFamily, double? FontSize)>();
        var fillColors = new Dictionary<int, string>();
        var cellStyles = new Dictionary<int, (int FontId, int FillId, int BorderId, TextAlign? TextAlign, VerticalAlign? VerticalAlign, bool WrapText, int NumFmtId, bool? Locked, bool? FormulaHidden, bool QuotePrefix)>(0);
        var numberFormats = new Dictionary<int, string>();
        var borderStyles = new Dictionary<int, (BorderStyle? Top, BorderStyle? Right, BorderStyle? Bottom, BorderStyle? Left)>();
        var dxfs = new List<Format>();

        var stylesEntry = archive.GetEntry("xl/styles.xml");
        if (stylesEntry is not null)
        {
            using var s = stylesEntry.Open();
            var stylesDoc = XDocument.Load(s);
            var stylesNs = stylesDoc.Root!.Name.Namespace;

            ParseFonts(stylesDoc, stylesNs, fontStyles);
            ParseFills(stylesDoc, stylesNs, fillColors);
            ParseNumberFormats(stylesDoc, stylesNs, numberFormats);
            ParseBorders(stylesDoc, stylesNs, borderStyles);
            ParseCellStyles(stylesDoc, stylesNs, fontStyles, fillColors, numberFormats, borderStyles, cellStyles);
            ParseDxfs(stylesDoc, stylesNs, dxfs);
        }

        return new StyleInfo(fontStyles, fillColors, cellStyles, numberFormats, borderStyles, dxfs);
    }

    private static void ParseDxfs(XDocument stylesDoc, XNamespace stylesNs, List<Format> dxfs)
    {
        var dxfsElement = stylesDoc.Root!.Element(stylesNs + "dxfs");
        if (dxfsElement is null)
        {
            return;
        }

        foreach (var dxf in dxfsElement.Elements(stylesNs + "dxf"))
        {
            var format = new Format();

            var font = dxf.Element(stylesNs + "font");
            if (font is not null)
            {
                format.Bold = ParseDxfFontFlag(font.Element(stylesNs + "b"));
                format.Italic = ParseDxfFontFlag(font.Element(stylesNs + "i"));
                format.Underline = ParseDxfFontFlag(font.Element(stylesNs + "u"));
                format.Strikethrough = ParseDxfFontFlag(font.Element(stylesNs + "strike"));

                var rgb = font.Element(stylesNs + "color")?.Attribute("rgb")?.Value;
                if (rgb is not null && rgb.Length == 8)
                {
                    format.Color = "#" + rgb[2..];
                }

                format.FontFamily = font.Element(stylesNs + "name")?.Attribute("val")?.Value;

                var sz = font.Element(stylesNs + "sz")?.Attribute("val")?.Value;
                if (sz is not null && double.TryParse(sz, NumberStyles.Float, CultureInfo.InvariantCulture, out var fontSize))
                {
                    format.FontSize = fontSize;
                }
            }

            // ECMA-376 §18.8.14: a dxf solid fill carries its color in patternFill/bgColor.
            var patternFill = dxf.Element(stylesNs + "fill")?.Element(stylesNs + "patternFill");
            var fillRgb = (patternFill?.Element(stylesNs + "bgColor") ?? patternFill?.Element(stylesNs + "fgColor"))?.Attribute("rgb")?.Value;
            if (fillRgb is not null && fillRgb.Length == 8)
            {
                format.BackgroundColor = "#" + fillRgb[2..];
            }

            var border = dxf.Element(stylesNs + "border");
            if (border is not null)
            {
                format.BorderLeft = ParseBorderSide(border.Element(stylesNs + "left"), stylesNs);
                format.BorderRight = ParseBorderSide(border.Element(stylesNs + "right"), stylesNs);
                format.BorderTop = ParseBorderSide(border.Element(stylesNs + "top"), stylesNs);
                format.BorderBottom = ParseBorderSide(border.Element(stylesNs + "bottom"), stylesNs);
            }

            dxfs.Add(format);
        }
    }

    private static bool ParseDxfFontFlag(XElement? element)
    {
        if (element is null)
        {
            return false;
        }

        var val = element.Attribute("val")?.Value;
        return val is not ("0" or "false");
    }

    private static void ParseFonts(XDocument stylesDoc, XNamespace stylesNs, Dictionary<int, (string? Color, bool Bold, bool Italic, bool Underline, bool Strikethrough, string? FontFamily, double? FontSize)> fontStyles)
    {
        var fonts = stylesDoc.Descendants(stylesNs + "font").ToList();
        for (var i = 0; i < fonts.Count; i++)
        {
            var color = fonts[i].Element(stylesNs + "color")?.Attribute("rgb")?.Value;
            string? colorValue = null;
            if (color is not null)
            {
                colorValue = "#" + color[2..]; // Convert from "FFFF0000" to "#FF0000"
            }
            bool bold = fonts[i].Element(stylesNs + "b") is not null;
            bool italic = fonts[i].Element(stylesNs + "i") is not null;
            bool underline = fonts[i].Element(stylesNs + "u") is not null;
            bool strikethrough = fonts[i].Element(stylesNs + "strike") is not null;

            var fontName = fonts[i].Element(stylesNs + "name")?.Attribute("val")?.Value;
            string? fontFamily = fontName is not null && fontName != "Aptos Narrow" ? fontName : null;

            var szValue = fonts[i].Element(stylesNs + "sz")?.Attribute("val")?.Value;
            double? fontSize = null;
            if (szValue is not null && double.TryParse(szValue, System.Globalization.NumberStyles.Float, CultureInfo.InvariantCulture, out var sz) && sz != 11)
            {
                fontSize = sz;
            }

            fontStyles[i] = (colorValue, bold, italic, underline, strikethrough, fontFamily, fontSize);
        }
    }

    private static void ParseBorders(XDocument stylesDoc, XNamespace stylesNs, Dictionary<int, (BorderStyle? Top, BorderStyle? Right, BorderStyle? Bottom, BorderStyle? Left)> borderStyles)
    {
        var borders = stylesDoc.Descendants(stylesNs + "border").ToList();
        for (var i = 0; i < borders.Count; i++)
        {
            var top = ParseBorderSide(borders[i].Element(stylesNs + "top"), stylesNs);
            var right = ParseBorderSide(borders[i].Element(stylesNs + "right"), stylesNs);
            var bottom = ParseBorderSide(borders[i].Element(stylesNs + "bottom"), stylesNs);
            var left = ParseBorderSide(borders[i].Element(stylesNs + "left"), stylesNs);

            if (top is not null || right is not null || bottom is not null || left is not null)
            {
                borderStyles[i] = (top, right, bottom, left);
            }
        }
    }

    private static BorderStyle? ParseBorderSide(XElement? element, XNamespace ns)
    {
        if (element is null)
        {
            return null;
        }

        var styleAttr = element.Attribute("style")?.Value;
        if (string.IsNullOrEmpty(styleAttr))
        {
            return null;
        }

        var lineStyle = BorderStyle.FromXlsxStyle(styleAttr);
        if (lineStyle == BorderLineStyle.None)
        {
            return null;
        }

        var colorElement = element.Element(ns + "color");
        var rgbColor = colorElement?.Attribute("rgb")?.Value;
        var color = rgbColor is not null ? "#" + rgbColor[2..] : "#000000";

        return new BorderStyle { LineStyle = lineStyle, Color = color };
    }

    private static void ParseFills(XDocument stylesDoc, XNamespace stylesNs, Dictionary<int, string> fillColors)
    {
        var fills = stylesDoc.Descendants(stylesNs + "fill").ToList();
        for (var i = 0; i < fills.Count; i++)
        {
            var fgColor = fills[i].Element(stylesNs + "patternFill")?.Element(stylesNs + "fgColor")?.Attribute("rgb")?.Value;
            if (fgColor is not null)
            {
                fillColors[i] = "#" + fgColor[2..]; // Convert from "FFFF0000" to "#FF0000"
            }
        }
    }

    private static void ParseNumberFormats(XDocument stylesDoc, XNamespace stylesNs, Dictionary<int, string> numberFormats)
    {
        var numFmts = stylesDoc.Descendants(stylesNs + "numFmt").ToList();
        foreach (var numFmt in numFmts)
        {
            var numFmtId = numFmt.Attribute("numFmtId")?.Value;
            var formatCode = numFmt.Attribute("formatCode")?.Value;
            if (numFmtId is not null && formatCode is not null)
            {
                numberFormats[int.Parse(numFmtId, CultureInfo.InvariantCulture)] = formatCode;
            }
        }
    }

    private static void ParseCellStyles(XDocument stylesDoc, XNamespace stylesNs,
        Dictionary<int, (string? Color, bool Bold, bool Italic, bool Underline, bool Strikethrough, string? FontFamily, double? FontSize)> fontStyles,
        Dictionary<int, string> fillColors,
        Dictionary<int, string> numberFormats,
        Dictionary<int, (BorderStyle? Top, BorderStyle? Right, BorderStyle? Bottom, BorderStyle? Left)> borderStyles,
        Dictionary<int, (int FontId, int FillId, int BorderId, TextAlign? TextAlign, VerticalAlign? VerticalAlign, bool WrapText, int NumFmtId, bool? Locked, bool? FormulaHidden, bool QuotePrefix)> cellStyles)
    {
        var cellXfs = stylesDoc.Descendants(stylesNs + "cellXfs").FirstOrDefault()?.Elements(stylesNs + "xf").ToList() ?? [];
        for (var i = 0; i < cellXfs.Count; i++)
        {
            var fontId = cellXfs[i].Attribute("fontId")?.Value;
            var fillId = cellXfs[i].Attribute("fillId")?.Value;
            var borderId = cellXfs[i].Attribute("borderId")?.Value;
            var applyFont = cellXfs[i].Attribute("applyFont")?.Value;
            var applyFill = cellXfs[i].Attribute("applyFill")?.Value;
            var applyBorder = cellXfs[i].Attribute("applyBorder")?.Value;
            var applyAlignment = cellXfs[i].Attribute("applyAlignment")?.Value;
            var numFmtIdAttr = cellXfs[i].Attribute("numFmtId")?.Value;
            var numFmtId = numFmtIdAttr is not null ? int.Parse(numFmtIdAttr, CultureInfo.InvariantCulture) : 0;
            var quotePrefix = cellXfs[i].Attribute("quotePrefix")?.Value == "1";

            if (fontId is not null && fillId is not null)
            {
                var fontIdValue = int.Parse(fontId, CultureInfo.InvariantCulture);
                var fillIdValue = int.Parse(fillId, CultureInfo.InvariantCulture);
                var borderIdValue = borderId is not null ? int.Parse(borderId, CultureInfo.InvariantCulture) : 0;

                var (textAlign, verticalAlign, wrapText) = ParseAlignment(cellXfs[i], stylesNs, applyAlignment);

                var applyProtection = cellXfs[i].Attribute("applyProtection")?.Value;
                var (locked, formulaHidden) = ParseProtection(cellXfs[i], stylesNs, applyProtection);

                if (applyFont == "1" && fontStyles.ContainsKey(fontIdValue) ||
                    applyFill == "1" && fillColors.ContainsKey(fillIdValue) ||
                    applyBorder == "1" && borderStyles.ContainsKey(borderIdValue) ||
                    applyAlignment == "1" ||
                    applyProtection == "1" ||
                    numFmtId > 0 ||
                    quotePrefix)
                {
                    cellStyles[i] = (fontIdValue, fillIdValue, borderIdValue, textAlign, verticalAlign, wrapText, numFmtId, locked, formulaHidden, quotePrefix);
                }
            }
        }
    }

    private static (TextAlign? TextAlign, VerticalAlign? VerticalAlign, bool WrapText) ParseAlignment(XElement cellXf, XNamespace stylesNs, string? applyAlignment)
    {
        TextAlign? textAlign = null;
        VerticalAlign? verticalAlign = null;
        var wrapText = false;

        if (applyAlignment == "1")
        {
            var alignment = cellXf.Element(stylesNs + "alignment");
            if (alignment is not null)
            {
                var horizontal = alignment.Attribute("horizontal")?.Value;
                if (horizontal is not null)
                {
                    textAlign = horizontal switch
                    {
                        "center" => TextAlign.Center,
                        "right" => TextAlign.Right,
                        "justify" => TextAlign.Justify,
                        _ => TextAlign.Left
                    };
                }
                var vertical = alignment.Attribute("vertical")?.Value;
                if (vertical is not null)
                {
                    verticalAlign = vertical switch
                    {
                        "center" => VerticalAlign.Middle,
                        "bottom" => VerticalAlign.Bottom,
                        _ => VerticalAlign.Top
                    };
                }
                wrapText = alignment.Attribute("wrapText")?.Value == "1";
            }
        }

        return (textAlign, verticalAlign, wrapText);
    }

    private static (bool? Locked, bool? FormulaHidden) ParseProtection(XElement cellXf, XNamespace stylesNs, string? applyProtection)
    {
        bool? locked = null;
        bool? formulaHidden = null;

        if (applyProtection == "1")
        {
            var protection = cellXf.Element(stylesNs + "protection");
            if (protection is not null)
            {
                var lockedAttr = protection.Attribute("locked")?.Value;
                if (lockedAttr is not null)
                {
                    locked = lockedAttr != "0";
                }

                var hiddenAttr = protection.Attribute("hidden")?.Value;
                if (hiddenAttr is not null)
                {
                    formulaHidden = hiddenAttr == "1";
                }
            }
        }

        return (locked, formulaHidden);
    }

    private static List<string> ParseSharedStrings(ZipArchive archive)
    {
        var sharedStrings = new List<string>();
        var sharedEntry = archive.GetEntry("xl/sharedStrings.xml");

        if (sharedEntry is not null)
        {
            using var s = sharedEntry.Open();
            var doc = XDocument.Load(s);
            var ns = doc.Root!.Name.Namespace;

            sharedStrings = doc.Root.Elements(ns + "si").Select(si => RstText(si, ns)).ToList();
        }

        return sharedStrings;
    }

    private static string RstText(XElement element, XNamespace ns)
    {
        var textName = ns + "t";
        var runName = ns + "r";

        string? first = null;
        StringBuilder? builder = null;

        for (var node = element.FirstNode; node is not null; node = node.NextNode)
        {
            if (node is not XElement child)
            {
                continue;
            }

            if (child.Name == textName)
            {
                Collect(child.Value, ref first, ref builder);
            }
            else if (child.Name == runName)
            {
                for (var runNode = child.FirstNode; runNode is not null; runNode = runNode.NextNode)
                {
                    if (runNode is XElement text && text.Name == textName)
                    {
                        Collect(text.Value, ref first, ref builder);
                    }
                }
            }
        }

        return builder?.ToString() ?? first ?? string.Empty;
    }

    private static void Collect(string value, ref string? first, ref StringBuilder? builder)
    {
        if (builder is not null)
        {
            builder.Append(value);
        }
        else if (first is null)
        {
            first = value;
        }
        else
        {
            builder = new StringBuilder(first).Append(value);
        }
    }

    private static List<WorksheetInfo> ParseSheetDefinitions(ZipArchive archive)
    {
        var workbookEntry = archive.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException("workbook.xml not found");

        using var wbStream = workbookEntry.Open();
        var wbDoc = XDocument.Load(wbStream);
        var ns = wbDoc.Root!.Name.Namespace;
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        var sheets = wbDoc.Descendants(ns + "sheet")
        .Select(sheet => new
        {
            Name = sheet.Attribute("name")!.Value,
            WorksheetId = sheet.Attribute("sheetId")!.Value,
            RelId = sheet.Attribute(r + "id")!.Value
        })
        .ToList();

        // Parse workbook relationships to resolve actual .xml file for each sheet
        var relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException("workbook.xml.rels not found");
        using var relsStream = relsEntry.Open();
        var relsDoc = XDocument.Load(relsStream);
        var relsNs = XNamespace.Get("http://schemas.openxmlformats.org/package/2006/relationships");

        var relMap = relsDoc.Descendants(relsNs + "Relationship")
            .ToDictionary(
                r => r.Attribute("Id")!.Value,
                r => r.Attribute("Target")!.Value.Replace("\\", "/", StringComparison.Ordinal)
            );

        return sheets.Select(sheet => new WorksheetInfo(sheet.Name, sheet.WorksheetId, sheet.RelId, relMap))
            .Where(sheet => sheet.HasValidPath)
            .ToList();
    }

    private static Worksheet LoadSheet(ZipArchive archive, WorksheetInfo sheetInfo, StyleInfo styleInfo, List<string> sharedStrings)
    {
        var sheetEntry = archive.GetEntry(sheetInfo.FullPath);
        if (sheetEntry is null)
        {
            return new Worksheet(100, 100) { Name = sheetInfo.Name };
        }

        using var sheetStream = sheetEntry.Open();
        var (sheetDoc, sheetRows) = ReadSheet(sheetStream);
        var sNs = sheetDoc.Root!.Name.Namespace;

        var (rows, columns) = ComputeSheetSize(sheetDoc, sNs, sheetRows);
        var sheet = new Worksheet(rows, columns) { Name = sheetInfo.Name };
        sheet.BeginUpdate();

        sheet.Rows.LoadSize(ParseDefaultRowHeight(sheetDoc, sNs));

        ParseSheetView(sheetDoc, sNs, sheet);

        ParseColumnWidths(sheetDoc, sNs, sheet, styleInfo);

        ParseRowsAndCells(sheetRows, sNs, sheet, styleInfo, sharedStrings);

        ParseMergedCells(sheetDoc, sNs, sheet);

        ParseAutoFilter(sheetDoc, sNs, sheet);

        ParseDataValidations(sheetDoc, sNs, sheet);

        ParseConditionalFormatting(sheetDoc, sNs, sheet, styleInfo);

        ParseHyperlinks(archive, sheetInfo, sheetDoc, sNs, sheet);

        ParseDrawings(archive, sheetInfo, sheetDoc, sNs, sheet);

        // Parse tables (must run after rows/cells so column-name fallback can read header values)
        ParseTables(archive, sheetInfo, sheetDoc, sNs, sheet);

        ParseSheetProtection(sheetDoc, sNs, sheet);

        return sheet;
    }

    private sealed class SheetRow(string? index, string? height, bool isCustomHeight, bool isHidden)
    {
        public string? Index { get; } = index;

        public string? Height { get; } = height;

        public bool IsCustomHeight { get; } = isCustomHeight;

        public bool IsHidden { get; } = isHidden;

        public List<SheetCell> Cells { get; } = [];
    }

    private readonly record struct SheetCell(string? Reference, string? Style, string? Type, string? Value, bool HasFormula, string? Formula, string? SharedIndex, XElement? InlineString);

    private static (XDocument Document, List<SheetRow> Rows) ReadSheet(Stream stream)
    {
        var settings = new XmlReaderSettings
        {
            IgnoreWhitespace = true,
            DtdProcessing = DtdProcessing.Parse,
            MaxCharactersFromEntities = 10_000_000
        };

        using var reader = XmlReader.Create(stream, settings);
        var rows = new List<SheetRow>();

        reader.MoveToContent();

        var ns = reader.NamespaceURI;
        var root = new XElement(XName.Get(reader.LocalName, ns));
        var document = new XDocument(root);

        if (reader.IsEmptyElement)
        {
            return (document, rows);
        }

        reader.Read();

        while (!reader.EOF && reader.NodeType != XmlNodeType.EndElement)
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                reader.Read();
            }
            else if (reader.LocalName == "sheetData" && reader.NamespaceURI == ns)
            {
                var previousRow = 0;

                ReadChildren(reader, ns, "row", () =>
                {
                    var row = ReadRow(reader, ns, previousRow);
                    if (int.TryParse(row.Index, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rowNumber))
                    {
                        previousRow = rowNumber;
                    }
                    rows.Add(row);
                });
            }
            else
            {
                root.Add(XNode.ReadFrom(reader));
            }
        }

        return (document, rows);
    }

    private static void ReadChildren(XmlReader reader, string ns, string name, Action read)
    {
        if (reader.IsEmptyElement)
        {
            reader.Read();
            return;
        }

        var depth = reader.Depth;
        reader.Read();

        while (!reader.EOF && !(reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth))
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                reader.Read();
            }
            else if (reader.LocalName == name && reader.NamespaceURI == ns)
            {
                read();
            }
            else
            {
                reader.Skip();
            }
        }

        reader.Read();
    }

    private static SheetRow ReadRow(XmlReader reader, string ns, int previousRow)
    {
        // ECMA-376 Part 1, 18.3.1.73: a row without r follows the previous row.
        var index = reader.GetAttribute("r") ?? (previousRow + 1).ToString(CultureInfo.InvariantCulture);
        var row = new SheetRow(index, reader.GetAttribute("ht"), reader.GetAttribute("customHeight") is "1" or "true", reader.GetAttribute("hidden") is "1" or "true");
        var hasRowNumber = int.TryParse(index, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rowNumber);
        var nextColumn = 0;
        string? previousReference = null;

        ReadChildren(reader, ns, "c", () =>
        {
            var cell = ReadCell(reader, ns);

            if (cell.Reference is not null)
            {
                previousReference = cell.Reference;
            }
            // ECMA-376 Part 1, 18.3.1.4: a cell without r takes the column after the previous cell in its row.
            else if (hasRowNumber)
            {
                if (previousReference is not null)
                {
                    nextColumn = CellRef.Parse(previousReference).Column + 1;
                    previousReference = null;
                }

                cell = cell with { Reference = new CellRef(rowNumber - 1, nextColumn++).ToString() };
            }

            row.Cells.Add(cell);
        });

        return row;
    }

    private static SheetCell ReadCell(XmlReader reader, string ns)
    {
        var reference = reader.GetAttribute("r");
        var style = reader.GetAttribute("s");
        var type = reader.GetAttribute("t");
        string? value = null;
        var hasFormula = false;
        string? formula = null;
        string? sharedIndex = null;
        XElement? inlineString = null;

        if (reader.IsEmptyElement)
        {
            reader.Read();
            return new SheetCell(reference, style, type, value, hasFormula, formula, sharedIndex, inlineString);
        }

        var depth = reader.Depth;
        reader.Read();

        while (!reader.EOF && !(reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth))
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                reader.Read();
            }
            else if (reader.NamespaceURI == ns && reader.LocalName == "v" && value is null)
            {
                value = reader.ReadElementContentAsString();
            }
            else if (reader.NamespaceURI == ns && reader.LocalName == "f" && !hasFormula)
            {
                hasFormula = true;
                sharedIndex = reader.GetAttribute("si");
                formula = reader.ReadElementContentAsString();
            }
            else if (reader.NamespaceURI == ns && reader.LocalName == "is" && inlineString is null)
            {
                inlineString = (XElement)XNode.ReadFrom(reader);
            }
            else
            {
                reader.Skip();
            }
        }

        reader.Read();

        return new SheetCell(reference, style, type, value, hasFormula, formula, sharedIndex, inlineString);
    }

    private static (int Rows, int Columns) ComputeSheetSize(XDocument sheetDoc, XNamespace sNs, List<SheetRow> sheetRows)
    {
        var maxRow = 1;
        var maxColumn = 1;
        var hasDimension = false;

        var dimensionRef = sheetDoc.Descendants(sNs + "dimension").FirstOrDefault()?.Attribute("ref")?.Value;
        if (!string.IsNullOrEmpty(dimensionRef))
        {
            var range = RangeRef.Parse(dimensionRef);
            if (!range.Equals(RangeRef.Invalid) && !range.Start.Equals(range.End))
            {
                hasDimension = true;
                maxRow = Math.Max(maxRow, range.End.Row + 1);
                maxColumn = Math.Max(maxColumn, range.End.Column + 1);
            }
        }

        if (!hasDimension)
        {
            maxRow = 100;
            maxColumn = 100;
        }

        // The dimension element is optional and sometimes understated, so cross-check against the
        // actual row and cell references.
        foreach (var row in sheetRows)
        {
            if (int.TryParse(row.Index, out var r))
            {
                maxRow = Math.Max(maxRow, r);
            }

            foreach (var cell in row.Cells)
            {
                if (!string.IsNullOrEmpty(cell.Reference))
                {
                    var address = CellRef.Parse(cell.Reference);
                    maxRow = Math.Max(maxRow, address.Row + 1);
                    maxColumn = Math.Max(maxColumn, address.Column + 1);
                }
            }
        }

        return (maxRow, maxColumn);
    }

    private static double ParseDefaultRowHeight(XDocument sheetDoc, XNamespace sNs)
    {
        var defaultRowHeight = 20.0;
        var sheetFormatPr = sheetDoc.Descendants(sNs + "sheetFormatPr").FirstOrDefault();
        if (sheetFormatPr is not null)
        {
            var defaultHeight = sheetFormatPr.Attribute("defaultRowHeight")?.Value;
            if (defaultHeight is not null && double.TryParse(defaultHeight, NumberStyles.Float, CultureInfo.InvariantCulture, out var heightPoints))
            {
                var pixelHeight = Math.Round(heightPoints * (96.0 / 72.0));

                if (Axis.IsValidSize(pixelHeight))
                {
                    defaultRowHeight = pixelHeight;
                }
            }
        }

        return defaultRowHeight;
    }

    private static void ParseSheetView(XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        var sheetView = sheetDoc.Descendants(sNs + "sheetView").FirstOrDefault();
        if (sheetView is not null)
        {
            var rightToLeft = sheetView.Attribute("rightToLeft")?.Value;
            sheet.RightToLeft = rightToLeft == "1" || rightToLeft == "true";

            var pane = sheetView.Element(sNs + "pane");
            if (pane is not null)
            {
                var xSplit = pane.Attribute("xSplit")?.Value;
                var ySplit = pane.Attribute("ySplit")?.Value;

                if (xSplit is not null && int.TryParse(xSplit, out var frozenColumns))
                {
                    sheet.Columns.Frozen = frozenColumns;
                }

                if (ySplit is not null && int.TryParse(ySplit, out var frozenRows))
                {
                    sheet.Rows.Frozen = frozenRows;
                }
            }
        }
    }

    private static void ParseColumnWidths(XDocument sheetDoc, XNamespace sNs, Worksheet sheet, StyleInfo styleInfo)
    {
        // Column widths are measured in characters of the maximum digit width of the Normal style's font.
        var mdw = ColumnWidthConversion.DefaultMdw;

        if (styleInfo.FontStyles.TryGetValue(0, out var normalFont))
        {
            mdw = ColumnWidthConversion.GetMdw(normalFont.FontFamily, normalFont.FontSize);
        }

        var sheetFormatPr = sheetDoc.Descendants(sNs + "sheetFormatPr").FirstOrDefault();
        var defaultColWidth = sheetFormatPr?.Attribute("defaultColWidth")?.Value;

        if (defaultColWidth is not null &&
            double.TryParse(defaultColWidth, NumberStyles.Float, CultureInfo.InvariantCulture, out var defaultWidth))
        {
            var defaultPixelWidth = ColumnWidthConversion.CharsToPixels(defaultWidth, mdw);

            if (Axis.IsValidSize(defaultPixelWidth))
            {
                sheet.Columns.LoadSize(defaultPixelWidth);
            }
        }
        else if (defaultColWidth is null)
        {
            sheet.BaseColumnWidth = sheetFormatPr?.Attribute("baseColWidth")?.Value ?? "8";
        }

        var cols = sheetDoc.Descendants(sNs + "cols").FirstOrDefault();
        if (cols is not null)
        {
            foreach (var col in cols.Elements(sNs + "col"))
            {
                var min = col.Attribute("min")?.Value;
                var max = col.Attribute("max")?.Value;

                if (min is null || max is null ||
                    !int.TryParse(min, out var minCol) ||
                    !int.TryParse(max, out var maxCol))
                {
                    continue;
                }

                var bestFit = col.Attribute("bestFit")?.Value is "1" or "true";
                var hasWidth = double.TryParse(col.Attribute("width")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var colWidth);
                var pixelWidth = ColumnWidthConversion.CharsToPixels(colWidth, mdw);
                var isCustomWidth = col.Attribute("customWidth")?.Value is "1" or "true";
                var isHidden = col.Attribute("hidden")?.Value is "1" or "true";

                for (var i = minCol - 1; i <= maxCol - 1 && i < sheet.Columns.Count; i++)
                {
                    if (hasWidth && (colWidth > 0 || !isHidden) && (isCustomWidth || pixelWidth != sheet.Columns.Size))
                    {
                        sheet.Columns[i] = pixelWidth;
                    }

                    if (bestFit)
                    {
                        sheet.Columns.SetAutoFit(i);
                    }

                    if (isHidden)
                    {
                        sheet.Columns.Hide(i);
                    }
                }
            }
        }
    }

    private static void ParseRowsAndCells(List<SheetRow> sheetRows, XNamespace sNs, Worksheet sheet, StyleInfo styleInfo, List<string> sharedStrings)
    {
        var sharedFormulas = new Dictionary<string, (string Formula, FormulaSyntaxTree Tree, CellRef Master)>();

        foreach (var row in sheetRows)
        {
            ParseRow(row, sNs, sheet, styleInfo, sharedStrings, sharedFormulas);
        }
    }

    private static void ParseRow(SheetRow row, XNamespace sNs, Worksheet sheet, StyleInfo styleInfo, List<string> sharedStrings, Dictionary<string, (string Formula, FormulaSyntaxTree Tree, CellRef Master)> sharedFormulas)
    {
        var rowIndex = row.Index;
        var rowHeight = row.Height;

        if (rowIndex is not null && int.TryParse(rowIndex, out var rowNum))
        {
            var actualRowIndex = rowNum - 1; // Convert from 1-based to 0-based
            if (actualRowIndex >= 0 && actualRowIndex < sheet.Rows.Count)
            {
                if (row.IsHidden)
                {
                    sheet.Rows.Hide(actualRowIndex);
                }

                if (rowHeight is not null && double.TryParse(rowHeight, NumberStyles.Float, CultureInfo.InvariantCulture, out var heightPoints))
                {
                    // Excel row height is in points, convert to pixels
                    // 1 point = 1/72 inch, 1 inch = 96 pixels (standard DPI)
                    // So: pixels = points * (96/72) = points * 1.333...
                    var pixelHeight = Math.Round(heightPoints * (96.0 / 72.0));

                    if (row.IsCustomHeight)
                    {
                        sheet.Rows[actualRowIndex] = pixelHeight;
                    }
                    else if (pixelHeight != sheet.Rows.Size)
                    {
                        sheet.Rows.SetAutomaticSize(actualRowIndex, pixelHeight);
                    }
                }
            }
        }

        foreach (var cell in row.Cells)
        {
            ParseCell(cell, sNs, sheet, styleInfo, sharedStrings, sharedFormulas);
        }
    }

    private static void ParseCell(SheetCell cell, XNamespace sNs, Worksheet sheet, StyleInfo styleInfo, List<string> sharedStrings, Dictionary<string, (string Formula, FormulaSyntaxTree Tree, CellRef Master)> sharedFormulas)
    {
        if (cell.Reference is null)
        {
            return;
        }

        var address = CellRef.Parse(cell.Reference);

        var cellValue = cell.Value;

        var style = ResolveStyle(cell.Style, styleInfo);

        if (cellValue is null && !cell.HasFormula && cell.InlineString is null)
        {
            ApplyCellStyle(sheet, address, styleInfo, style);

            return;
        }

        var cellType = cell.Type ?? "n";

        if (cellValue is null && cell.InlineString is not null)
        {
            cellValue = RstText(cell.InlineString, sNs);

            cellType = "inlineStr";
        }

        var formulaValue = cell.Formula;

        // ECMA-376 part 1, 18.3.1.40 (shared formulas)
        if (cell.HasFormula && cell.SharedIndex is string si)
        {
            if (!string.IsNullOrEmpty(formulaValue))
            {
                var sharedFormula = "=" + formulaValue;
                sharedFormulas[si] = (sharedFormula, FormulaParser.Parse(sharedFormula), address);
            }
            else if (sharedFormulas.TryGetValue(si, out var shared))
            {
                formulaValue = Worksheet.AdjustParsedFormulaForCopy(shared.Formula, shared.Tree,
                    address.Row - shared.Master.Row, address.Column - shared.Master.Column);
            }
        }

        if (!string.IsNullOrEmpty(formulaValue))
        {
            if (!formulaValue.StartsWith('=', StringComparison.Ordinal))
            {
                formulaValue = "=" + formulaValue;
            }
            sheet.Cells[address.Row, address.Column].Formula = formulaValue;
        }
        else if (cellValue is not null)
        {
            // ECMA-376 part 1, 18.18.11 (t="b"), 22.9.2.19 (ST_Xstring)
            if (cellType == "b")
            {
                sheet.Cells[address.Row, address.Column].Value =
                    cellValue is "1" || bool.TryParse(cellValue, out var flag) && flag;
            }
            else
            {
                var value = cellType switch
                {
                    "s" => sharedStrings[Convert.ToInt32(cellValue, CultureInfo.InvariantCulture)],
                    _ => cellValue
                };

                // ECMA-376 part 1, 18.18.11 (ST_CellType) and 18.8.45 (quotePrefix)
                if (cellType is "s" or "str" or "inlineStr")
                {
                    sheet.Cells[address.Row, address.Column].SetText(value, style is { QuotePrefix: true });
                }
                else
                {
                    sheet.Cells[address.Row, address.Column].SetValueInvariant(value);
                }
            }
        }

        ApplyCellStyle(sheet, address, styleInfo, style);
    }

    private static CellXf? ResolveStyle(string? styleId, StyleInfo styleInfo) =>
        styleId is not null &&
        styleInfo.CellStyles.TryGetValue(int.Parse(styleId, CultureInfo.InvariantCulture), out var found)
            ? found
            : null;

    private static void ApplyCellStyle(Worksheet sheet, CellRef address, StyleInfo styleInfo, CellXf? resolved)
    {
        if (resolved is { } style)
        {
            var fmt = sheet.Cells[address.Row, address.Column].Format;

            if (styleInfo.FontStyles.TryGetValue(style.FontId, out var fontStyle))
            {
                if (fontStyle.Color is not null)
                {
                    fmt.Color = fontStyle.Color;
                }
                fmt.Bold = fontStyle.Bold;
                fmt.Italic = fontStyle.Italic;
                fmt.Underline = fontStyle.Underline;
                fmt.Strikethrough = fontStyle.Strikethrough;
                if (fontStyle.FontFamily is not null)
                {
                    fmt.FontFamily = fontStyle.FontFamily;
                }
                if (fontStyle.FontSize is not null)
                {
                    fmt.FontSize = fontStyle.FontSize;
                }
            }
            fmt.TextAlign = style.TextAlign;
            fmt.VerticalAlign = style.VerticalAlign;
            fmt.WrapText = style.WrapText;
            if (styleInfo.FillColors.TryGetValue(style.FillId, out var fillColor))
            {
                fmt.BackgroundColor = fillColor;
            }
            if (styleInfo.BorderStyles.TryGetValue(style.BorderId, out var borderStyle))
            {
                fmt.BorderTop = borderStyle.Top?.Clone();
                fmt.BorderRight = borderStyle.Right?.Clone();
                fmt.BorderBottom = borderStyle.Bottom?.Clone();
                fmt.BorderLeft = borderStyle.Left?.Clone();
            }
            if (style.NumFmtId > 0)
            {
                var formatCode = styleInfo.NumberFormats.TryGetValue(style.NumFmtId, out var custom)
                    ? custom
                    : NumberFormatPresets.GetFormatCode(style.NumFmtId);

                if (formatCode is not null && !string.Equals(formatCode, "General", StringComparison.OrdinalIgnoreCase))
                {
                    fmt.NumberFormat = formatCode;
                }
            }
            if (style.Locked is not null)
            {
                fmt.Locked = style.Locked;
            }
            if (style.FormulaHidden is not null)
            {
                fmt.FormulaHidden = style.FormulaHidden;
            }
            if (style.QuotePrefix)
            {
                sheet.Cells[address.Row, address.Column].QuotePrefix = true;
            }
        }
    }

    private static void ParseConditionalFormatting(XDocument sheetDoc, XNamespace sNs, Worksheet sheet, StyleInfo styleInfo)
    {
        var parsed = new List<(int Priority, List<RangeRef> Ranges, ConditionalFormatBase Rule)>();

        foreach (var cfElement in sheetDoc.Root!.Elements(sNs + "conditionalFormatting"))
        {
            var sqref = cfElement.Attribute("sqref")?.Value;
            if (string.IsNullOrEmpty(sqref))
            {
                continue;
            }

            var ranges = new List<RangeRef>();
            foreach (var part in sqref.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var range = RangeRef.Parse(part);
                if (!range.Equals(RangeRef.Invalid))
                {
                    ranges.Add(range);
                }
            }

            if (ranges.Count == 0)
            {
                continue;
            }

            foreach (var cfRule in cfElement.Elements(sNs + "cfRule"))
            {
                var rule = ParseCfRule(cfRule, sNs, styleInfo);
                if (rule is null)
                {
                    continue;
                }

                var priorityAttr = cfRule.Attribute("priority")?.Value;
                var priority = priorityAttr is not null && int.TryParse(priorityAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p) ? p : int.MaxValue;

                parsed.Add((priority, ranges, rule));
            }
        }

        // ECMA-376 §18.3.1.10 gives precedence to the lowest priority number, while
        // ConditionalFormatStore.Calculate lets later rules override earlier ones, so rules are
        // added in descending priority order.
        foreach (var (_, ranges, rule) in parsed.OrderByDescending(e => e.Priority))
        {
            foreach (var range in ranges)
            {
                sheet.ConditionalFormats.Add(range, rule);
            }
        }
    }

    private static ConditionalFormatBase? ParseCfRule(XElement cfRule, XNamespace sNs, StyleInfo styleInfo)
    {
        var dxfIdAttr = cfRule.Attribute("dxfId")?.Value;
        if (dxfIdAttr is null
            || !int.TryParse(dxfIdAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dxfId)
            || dxfId < 0
            || dxfId >= styleInfo.Dxfs.Count)
        {
            return null;
        }

        var format = styleInfo.Dxfs[dxfId];
        var formulas = cfRule.Elements(sNs + "formula").Select(f => f.Value).ToList();

        switch (cfRule.Attribute("type")?.Value)
        {
            case "cellIs":
                return ParseCellIsRule(cfRule.Attribute("operator")?.Value, formulas, format);
            case "containsText":
                var text = cfRule.Attribute("text")?.Value;
                return text is not null ? new TextContainsRule { Text = text, Format = format } : null;
            case "top10":
                if (cfRule.Attribute("percent")?.Value is "1" or "true")
                {
                    return null;
                }

                var rankAttr = cfRule.Attribute("rank")?.Value;
                var rank = rankAttr is not null && int.TryParse(rankAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ? r : 10;
                return new Top10Rule
                {
                    Count = rank,
                    Bottom = cfRule.Attribute("bottom")?.Value is "1" or "true",
                    Format = format
                };
            default:
                return null;
        }
    }

    private static ConditionalFormatBase? ParseCellIsRule(string? op, List<string> formulas, Format format)
    {
        switch (op)
        {
            case "greaterThan" when TryParseFormulaNumber(formulas, 0, out var value):
                return new GreaterThanRule { Value = value, Format = format };
            case "lessThan" when TryParseFormulaNumber(formulas, 0, out var value):
                return new LessThanRule { Value = value, Format = format };
            case "between" when TryParseFormulaNumber(formulas, 0, out var minimum) && TryParseFormulaNumber(formulas, 1, out var maximum):
                return new BetweenRule { Minimum = minimum, Maximum = maximum, Format = format };
            case "equal" when formulas.Count > 0:
                if (TryParseFormulaNumber(formulas, 0, out var number))
                {
                    return new EqualToRule { Value = number, Format = format };
                }

                var formula = formulas[0];
                if (formula.Length >= 2 && formula.StartsWith('"', StringComparison.Ordinal) && formula.EndsWith('"', StringComparison.Ordinal))
                {
                    return new EqualToRule
                    {
                        Value = formula[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal),
                        Format = format
                    };
                }

                return null;
            default:
                return null;
        }
    }

    private static bool TryParseFormulaNumber(List<string> formulas, int index, out double value)
    {
        value = 0;
        return index < formulas.Count && double.TryParse(formulas[index], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static void ParseMergedCells(XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        var mergeCells = sheetDoc.Descendants(sNs + "mergeCell")
            .Select(m => m.Attribute("ref")?.Value)
            .ToList();

        foreach (var mergedRange in mergeCells)
        {
            if (string.IsNullOrEmpty(mergedRange))
            {
                continue;
            }

            var range = RangeRef.Parse(mergedRange);
            sheet.MergedCells.Add(range);
        }
    }

    private static void ParseAutoFilter(XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        var autoFilterElement = sheetDoc.Descendants(sNs + "autoFilter").FirstOrDefault();
        if (autoFilterElement is not null)
        {
            var refAttribute = autoFilterElement.Attribute("ref")?.Value;
            if (!string.IsNullOrEmpty(refAttribute))
            {
                var range = RangeRef.Parse(refAttribute);
                sheet.AutoFilter.Range = range;

                var filterColumns = autoFilterElement.Elements(sNs + "filterColumn").ToList();
                foreach (var filterColumn in filterColumns)
                {
                    ParseFilterColumn(filterColumn, sNs, range, sheet);
                }
            }
        }
    }

    private static void ParseFilterColumn(XElement filterColumn, XNamespace sNs, RangeRef range, Worksheet sheet)
    {
        var colIdAttribute = filterColumn.Attribute("colId")?.Value;
        if (string.IsNullOrEmpty(colIdAttribute) || !int.TryParse(colIdAttribute, out var colId))
        {
            return;
        }

        var actualColumn = range.Start.Column + colId;

        // Slice range to a single column for the per-column filter contract.
        var sliceRange = new RangeRef(
            new CellRef(range.Start.Row, actualColumn),
            new CellRef(range.End.Row, actualColumn));

        // <top10 val="N" top="0|1" percent="0|1"/>
        var top10Element = filterColumn.Element(sNs + "top10");
        if (top10Element is not null)
        {
            var val = top10Element.Attribute("val")?.Value;
            var top = top10Element.Attribute("top")?.Value != "0";
            var percent = top10Element.Attribute("percent")?.Value == "1";
            if (int.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var count))
            {
                sheet.AddFilterWithoutApplying(new SheetFilter(
                    new TopFilterCriterion
                    {
                        Column = actualColumn,
                        Count = count,
                        Percent = percent,
                        Bottom = !top,
                    },
                    sliceRange));
            }
            return;
        }

        // <dynamicFilter type="aboveAverage"/>
        var dynElement = filterColumn.Element(sNs + "dynamicFilter");
        if (dynElement is not null)
        {
            var typeAttr = dynElement.Attribute("type")?.Value;
            sheet.AddFilterWithoutApplying(new SheetFilter(
                new DynamicFilterCriterion
                {
                    Column = actualColumn,
                    Type = XlsxWriter.DynamicFilterTypeFromXml(typeAttr),
                },
                sliceRange));
            return;
        }

        // <colorFilter dxfId="0" cellColor="1" radzen:color="#FFFF00"/>
        var colorElement = filterColumn.Element(sNs + "colorFilter");
        if (colorElement is not null)
        {
            // Read the radzen-private color attribute we round-trip until dxfs land.
            var radzenNs = XNamespace.Get("urn:schemas-radzen:spreadsheet");
            var color = colorElement.Attribute(radzenNs + "color")?.Value
                ?? colorElement.Attribute("color")?.Value;
            var fontColor = colorElement.Attribute("cellColor")?.Value == "0";
            if (!string.IsNullOrEmpty(color))
            {
                sheet.AddFilterWithoutApplying(new SheetFilter(
                    new CellColorFilterCriterion
                    {
                        Column = actualColumn,
                        Color = color,
                        FontColor = fontColor,
                    },
                    sliceRange));
            }
            return;
        }

        var customFiltersElement = filterColumn.Element(sNs + "customFilters");
        XNamespace richDataNs = "http://schemas.microsoft.com/office/spreadsheetml/2017/richdata2";
        var filtersElement = filterColumn.Element(sNs + "filters") ?? filterColumn.Descendants(richDataNs + "filters")
            .FirstOrDefault(filters => filters.HasElements && filters.Elements().All(item => item.Attribute("key") is null));

        if (customFiltersElement is not null)
        {
            var criterion = DeserializeFilterCriterion(customFiltersElement, actualColumn);
            sheet.AddFilterWithoutApplying(new SheetFilter(criterion, sliceRange));
        }
        else if (filtersElement is not null)
        {
            var criterion = DeserializeFilterCriterion(filtersElement, actualColumn);
            sheet.AddFilterWithoutApplying(new SheetFilter(criterion, sliceRange));
        }
    }

    private static void ParseHyperlinks(ZipArchive archive, WorksheetInfo sheetInfo, XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        var hyperlinks = sheetDoc.Descendants(sNs + "hyperlink").ToList();
        if (hyperlinks.Count == 0)
        {
            return;
        }

        var relMap = new Dictionary<string, string>();
        var relsEntry = archive.GetEntry(GetRelationshipsPath(sheetInfo.FullPath));
        if (relsEntry is not null)
        {
            using var relsStream = relsEntry.Open();
            var relsDoc = XDocument.Load(relsStream);
            var relsNs = XNamespace.Get("http://schemas.openxmlformats.org/package/2006/relationships");
            foreach (var rel in relsDoc.Descendants(relsNs + "Relationship"))
            {
                var id = rel.Attribute("Id")?.Value;
                var target = rel.Attribute("Target")?.Value;
                if (id is not null && target is not null)
                {
                    relMap[id] = target;
                }
            }
        }

        XNamespace rNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        foreach (var hyperlink in hyperlinks)
        {
            var cellRef = hyperlink.Attribute("ref")?.Value;
            var relId = hyperlink.Attribute(rNs + "id")?.Value;
            var display = hyperlink.Attribute("display")?.Value;

            if (cellRef is not null && relId is not null && relMap.TryGetValue(relId, out var url))
            {
                // ECMA-376 part 1, 18.18.62 (ST_Ref)
                var range = RangeRef.Parse(cellRef);

                for (var row = range.Start.Row; row <= range.End.Row && row < sheet.RowCount; row++)
                {
                    for (var column = range.Start.Column; column <= range.End.Column && column < sheet.ColumnCount; column++)
                    {
                        sheet.Cells[row, column].Hyperlink = new Hyperlink
                        {
                            Url = url,
                            Text = display
                        };
                    }
                }
            }
        }
    }

    private static void ParseDrawings(ZipArchive archive, WorksheetInfo sheetInfo, XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        XNamespace rNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        var drawingElement = sheetDoc.Descendants(sNs + "drawing").FirstOrDefault();
        if (drawingElement is null)
        {
            return;
        }

        var drawingRelId = drawingElement.Attribute(rNs + "id")?.Value;
        if (drawingRelId is null)
        {
            return;
        }

        var relsEntry = archive.GetEntry(GetRelationshipsPath(sheetInfo.FullPath));
        if (relsEntry is null)
        {
            return;
        }

        var sheetRelMap = new Dictionary<string, string>();
        using (var relsStream = relsEntry.Open())
        {
            var relsDoc = XDocument.Load(relsStream);
            var relsNs = XNamespace.Get("http://schemas.openxmlformats.org/package/2006/relationships");
            foreach (var rel in relsDoc.Descendants(relsNs + "Relationship"))
            {
                var id = rel.Attribute("Id")?.Value;
                var target = rel.Attribute("Target")?.Value;
                if (id is not null && target is not null)
                {
                    sheetRelMap[id] = target;
                }
            }
        }

        if (!sheetRelMap.TryGetValue(drawingRelId, out var drawingTarget))
        {
            return;
        }

        var drawingPath = ResolveTarget(sheetInfo.FullPath, drawingTarget);
        var drawingEntry = archive.GetEntry(drawingPath);
        if (drawingEntry is null)
        {
            return;
        }

        // Load drawing relationships (for resolving image rIds)
        var drawingRelMap = new Dictionary<string, string>();
        var drawingRelsEntry = archive.GetEntry(GetRelationshipsPath(drawingPath));
        if (drawingRelsEntry is not null)
        {
            using var drawingRelsStream = drawingRelsEntry.Open();
            var drawingRelsDoc = XDocument.Load(drawingRelsStream);
            var relsNs = XNamespace.Get("http://schemas.openxmlformats.org/package/2006/relationships");
            foreach (var rel in drawingRelsDoc.Descendants(relsNs + "Relationship"))
            {
                var id = rel.Attribute("Id")?.Value;
                var target = rel.Attribute("Target")?.Value;
                if (id is not null && target is not null)
                {
                    drawingRelMap[id] = target;
                }
            }
        }

        XNamespace xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";

        using var drawingStream = drawingEntry.Open();
        var drawingDoc = XDocument.Load(drawingStream);

        foreach (var anchor in drawingDoc.Root!.Elements())
        {
            DrawingAnchorMode mode;
            if (anchor.Name == xdr + "twoCellAnchor")
            {
                mode = DrawingAnchorMode.TwoCellAnchor;
            }
            else if (anchor.Name == xdr + "oneCellAnchor")
            {
                mode = DrawingAnchorMode.OneCellAnchor;
            }
            else
            {
                continue;
            }

            var from = ParseCellAnchor(anchor.Element(xdr + "from"), xdr);
            if (from is null)
            {
                continue;
            }

            CellAnchor? to = null;
            double anchorWidth = 0, anchorHeight = 0;

            if (mode == DrawingAnchorMode.TwoCellAnchor)
            {
                to = ParseCellAnchor(anchor.Element(xdr + "to"), xdr);
                if (to is null)
                {
                    continue;
                }
            }
            else
            {
                var ext = anchor.Element(xdr + "ext");
                if (ext is not null)
                {
                    if (long.TryParse(ext.Attribute("cx")?.Value, out var cx))
                    {
                        anchorWidth = cx / EmuPerPixel;
                    }
                    if (long.TryParse(ext.Attribute("cy")?.Value, out var cy))
                    {
                        anchorHeight = cy / EmuPerPixel;
                    }
                }
            }

            var graphicFrame = anchor.Element(xdr + "graphicFrame");
            if (graphicFrame is not null)
            {
                ParseChartFromGraphicFrame(archive, graphicFrame, drawingRelMap, drawingPath, rNs, a, sheet, mode, from, to, anchorWidth, anchorHeight);
                continue;
            }

            var pic = anchor.Element(xdr + "pic");
            if (pic is null)
            {
                continue;
            }

            var image = new SheetImage
            {
                AnchorMode = mode,
                From = from
            };

            if (mode == DrawingAnchorMode.TwoCellAnchor)
            {
                image.To = to;
            }
            else
            {
                image.Width = anchorWidth;
                image.Height = anchorHeight;
            }

            var blipFill = pic.Element(xdr + "blipFill");
            var blip = blipFill?.Element(a + "blip");
            var embedId = blip?.Attribute(rNs + "embed")?.Value;
            if (embedId is null || !drawingRelMap.TryGetValue(embedId, out var imageTarget))
            {
                continue;
            }

            var imagePath = ResolveTarget(drawingPath, imageTarget);
            var imageEntry = archive.GetEntry(imagePath);
            if (imageEntry is null)
            {
                continue;
            }

            using var imageStream = imageEntry.Open();
            using var ms = new System.IO.MemoryStream();
            imageStream.CopyTo(ms);
            image.Data = ms.ToArray();

            var ext2 = imagePath.Split('.').Last().ToLowerInvariant();
            image.ContentType = ext2 switch
            {
                "png" => "image/png",
                "jpg" or "jpeg" => "image/jpeg",
                "gif" => "image/gif",
                "bmp" => "image/bmp",
                "svg" => "image/svg+xml",
                "webp" => "image/webp",
                "tiff" or "tif" => "image/tiff",
                _ => "image/png"
            };

            var nvPicPr = pic.Element(xdr + "nvPicPr");
            var cNvPr = nvPicPr?.Element(xdr + "cNvPr");
            image.Name = cNvPr?.Attribute("name")?.Value;
            image.Description = cNvPr?.Attribute("descr")?.Value;

            sheet.AddImage(image);
        }
    }

    private static void ParseChartFromGraphicFrame(
        ZipArchive archive, XElement graphicFrame, Dictionary<string, string> drawingRelMap,
        string drawingPath, XNamespace rNs, XNamespace a,
        Worksheet sheet, DrawingAnchorMode mode, CellAnchor from, CellAnchor? to, double width, double height)
    {
        // Look for <a:graphic><a:graphicData uri="...chart..."><c:chart r:id="..."/></a:graphicData></a:graphic>
        var graphic = graphicFrame.Element(a + "graphic");
        var graphicData = graphic?.Element(a + "graphicData");
        var uri = graphicData?.Attribute("uri")?.Value;

        if (uri != "http://schemas.openxmlformats.org/drawingml/2006/chart")
        {
            return;
        }

        XNamespace c = "http://schemas.openxmlformats.org/drawingml/2006/chart";
        var chartElement = graphicData?.Element(c + "chart");
        var chartRelId = chartElement?.Attribute(rNs + "id")?.Value;

        if (chartRelId is null || !drawingRelMap.TryGetValue(chartRelId, out var chartTarget))
        {
            return;
        }

        var chartPath = ResolveTarget(drawingPath, chartTarget);
        var chartEntry = archive.GetEntry(chartPath);
        if (chartEntry is null)
        {
            return;
        }

        using var chartStream = chartEntry.Open();
        var chartDoc = XDocument.Load(chartStream);

        var chart = ParseChart(chartDoc, c, a);
        if (chart is null)
        {
            return;
        }

        chart.AnchorMode = mode;
        chart.From = from;
        chart.To = to;
        chart.Width = width;
        chart.Height = height;

        XNamespace xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        var nvGraphicFramePr = graphicFrame.Element(xdr + "nvGraphicFramePr");
        var cNvPr = nvGraphicFramePr?.Element(xdr + "cNvPr");
        chart.Name = cNvPr?.Attribute("name")?.Value;

        sheet.AddChart(chart);
    }

    private static SheetChart? ParseChart(XDocument chartDoc, XNamespace c, XNamespace a)
    {
        var chartSpace = chartDoc.Root;
        if (chartSpace is null)
        {
            return null;
        }

        var chart = new SheetChart
        {
            RawChartXml = chartDoc.ToString()
        };

        var chartElement = chartSpace.Element(c + "chart");
        if (chartElement is null)
        {
            chart.ChartType = SpreadsheetChartType.Unsupported;
            return chart;
        }

        var titleElement = chartElement.Element(c + "title");
        if (titleElement is not null)
        {
            chart.Title = ParseChartTitle(titleElement, c, a);
        }

        var legendElement = chartElement.Element(c + "legend");
        if (legendElement is not null)
        {
            chart.ShowLegend = true;
            var legendPos = legendElement.Element(c + "legendPos")?.Attribute("val")?.Value;
            chart.LegendPosition = legendPos switch
            {
                "t" => ChartLegendPosition.Top,
                "b" => ChartLegendPosition.Bottom,
                "l" => ChartLegendPosition.Left,
                "r" or "tr" => ChartLegendPosition.Right,
                _ => ChartLegendPosition.Right
            };
        }

        var plotArea = chartElement.Element(c + "plotArea");
        if (plotArea is null)
        {
            chart.ChartType = SpreadsheetChartType.Unsupported;
            return chart;
        }

        foreach (var groupElement in plotArea.Elements())
        {
            var localName = groupElement.Name.LocalName;
            var chartType = localName switch
            {
                "barChart" => ParseBarChartType(groupElement, c),
                "lineChart" => SpreadsheetChartType.Line,
                "areaChart" => ParseAreaChartType(groupElement, c),
                "pieChart" => SpreadsheetChartType.Pie,
                "doughnutChart" => SpreadsheetChartType.Donut,
                "scatterChart" => SpreadsheetChartType.Scatter,
                _ => (SpreadsheetChartType?)null
            };

            if (chartType is null)
            {
                continue;
            }

            chart.ChartType = chartType.Value;

            foreach (var ser in groupElement.Elements(c + "ser"))
            {
                var series = ParseChartSeries(ser, c, a);
                if (series is not null)
                {
                    chart.Series.Add(series);
                }
            }

            break; // Use the first recognized chart type group
        }

        if (chart.Series.Count == 0 && chart.ChartType != SpreadsheetChartType.Unsupported)
        {
            chart.ChartType = SpreadsheetChartType.Unsupported;
        }

        return chart;
    }

    private static SpreadsheetChartType ParseBarChartType(XElement barChart, XNamespace c)
    {
        var barDir = barChart.Element(c + "barDir")?.Attribute("val")?.Value ?? "col";
        var grouping = barChart.Element(c + "grouping")?.Attribute("val")?.Value ?? "clustered";

        return (barDir, grouping) switch
        {
            ("bar", "stacked") => SpreadsheetChartType.StackedBar,
            ("bar", "percentStacked") => SpreadsheetChartType.FullStackedBar,
            ("bar", _) => SpreadsheetChartType.Bar,
            (_, "stacked") => SpreadsheetChartType.StackedColumn,
            (_, "percentStacked") => SpreadsheetChartType.FullStackedColumn,
            _ => SpreadsheetChartType.Column
        };
    }

    private static SpreadsheetChartType ParseAreaChartType(XElement areaChart, XNamespace c)
    {
        var grouping = areaChart.Element(c + "grouping")?.Attribute("val")?.Value ?? "standard";

        return grouping switch
        {
            "stacked" => SpreadsheetChartType.StackedArea,
            "percentStacked" => SpreadsheetChartType.FullStackedArea,
            _ => SpreadsheetChartType.Area
        };
    }

    private static string? ParseChartTitle(XElement titleElement, XNamespace c, XNamespace a)
    {
        // c:title > c:tx > c:rich > a:p > a:r > a:t
        var tx = titleElement.Element(c + "tx");
        var rich = tx?.Element(c + "rich");
        if (rich is not null)
        {
            var result = new System.Text.StringBuilder();
            foreach (var p in rich.Elements(a + "p"))
            {
                foreach (var r in p.Elements(a + "r"))
                {
                    var t = r.Element(a + "t")?.Value;
                    if (t is not null)
                    {
                        result.Append(t);
                    }
                }
            }
            return result.Length > 0 ? result.ToString() : null;
        }

        // c:title > c:tx > c:strRef > c:strCache > c:pt > c:v
        var strRef = tx?.Element(c + "strRef");
        var strCache = strRef?.Element(c + "strCache");
        var pt = strCache?.Element(c + "pt");
        return pt?.Element(c + "v")?.Value;
    }

    private static ChartSeries? ParseChartSeries(XElement ser, XNamespace c, XNamespace a)
    {
        var series = new ChartSeries();

        var idx = ser.Element(c + "idx")?.Attribute("val")?.Value;
        if (idx is not null && int.TryParse(idx, out var index))
        {
            series.Index = index;
        }

        var tx = ser.Element(c + "tx");
        if (tx is not null)
        {
            var strRef = tx.Element(c + "strRef");
            if (strRef is not null)
            {
                series.Name = strRef.Element(c + "strCache")?.Element(c + "pt")?.Element(c + "v")?.Value;
            }
            else
            {
                series.Name = tx.Element(c + "v")?.Value;
            }
        }

        var cat = ser.Element(c + "cat");
        if (cat is not null)
        {
            var strRef = cat.Element(c + "strRef");
            var numRef = cat.Element(c + "numRef");
            var refElement = strRef ?? numRef;

            if (refElement is not null)
            {
                series.Categories = refElement.Element(c + "f")?.Value;

                var cache = refElement.Element(c + "strCache") ?? refElement.Element(c + "numCache");
                if (cache is not null)
                {
                    foreach (var pt in cache.Elements(c + "pt"))
                    {
                        series.CategoryCache.Add(pt.Element(c + "v")?.Value ?? "");
                    }
                }
            }
        }

        var val = ser.Element(c + "val");
        if (val is not null)
        {
            var numRef = val.Element(c + "numRef");
            if (numRef is not null)
            {
                series.Values = numRef.Element(c + "f")?.Value;

                var numCache = numRef.Element(c + "numCache");
                if (numCache is not null)
                {
                    foreach (var pt in numCache.Elements(c + "pt"))
                    {
                        var v = pt.Element(c + "v")?.Value;
                        if (v is not null && double.TryParse(v, System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture, out var dv))
                        {
                            series.ValueCache.Add(dv);
                        }
                        else
                        {
                            series.ValueCache.Add(null);
                        }
                    }
                }
            }
        }

        // Parse color from spPr > solidFill > srgbClr
        var spPr = ser.Element(c + "spPr");
        var solidFill = spPr?.Element(a + "solidFill");
        var srgbClr = solidFill?.Element(a + "srgbClr");
        var colorVal = srgbClr?.Attribute("val")?.Value;
        if (colorVal is not null)
        {
            series.Color = $"#{colorVal}";
        }

        return series;
    }

    private static CellAnchor? ParseCellAnchor(XElement? element, XNamespace xdr)
    {
        if (element is null)
        {
            return null;
        }

        var col = element.Element(xdr + "col")?.Value;
        var colOff = element.Element(xdr + "colOff")?.Value;
        var row = element.Element(xdr + "row")?.Value;
        var rowOff = element.Element(xdr + "rowOff")?.Value;

        if (col is null || row is null)
        {
            return null;
        }

        return new CellAnchor
        {
            Column = int.Parse(col, System.Globalization.CultureInfo.InvariantCulture),
            ColumnOffset = long.TryParse(colOff, out var co) ? co / EmuPerPixel : 0,
            Row = int.Parse(row, System.Globalization.CultureInfo.InvariantCulture),
            RowOffset = long.TryParse(rowOff, out var ro) ? ro / EmuPerPixel : 0
        };
    }

    private static readonly Uri PackageRoot = new("http://package/");

    // ECMA-376 Part 2, 9.3: a relationship target is a URI reference resolved against the source part name.
    private static string ResolveTarget(string sourcePartPath, string target)
    {
        var uri = new Uri(new Uri(PackageRoot, sourcePartPath), target);

        return Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
    }

    // ECMA-376 Part 2, 9.3: the relationships of a part live in _rels/<part file name>.rels next to the part.
    private static string GetRelationshipsPath(string partPath)
    {
        var slash = partPath.LastIndexOf('/', StringComparison.Ordinal);

        return $"{partPath[..(slash + 1)]}_rels/{partPath[(slash + 1)..]}.rels";
    }

    private static void ParseTables(ZipArchive archive, WorksheetInfo sheetInfo, XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        XNamespace rNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        var tableParts = sheetDoc.Descendants(sNs + "tablePart").ToList();
        if (tableParts.Count == 0)
        {
            return;
        }

        var relsEntry = archive.GetEntry(GetRelationshipsPath(sheetInfo.FullPath));
        if (relsEntry is null)
        {
            return;
        }

        var sheetRelMap = new Dictionary<string, string>();
        using (var relsStream = relsEntry.Open())
        {
            var relsDoc = XDocument.Load(relsStream);
            var relsNs = XNamespace.Get("http://schemas.openxmlformats.org/package/2006/relationships");
            foreach (var rel in relsDoc.Descendants(relsNs + "Relationship"))
            {
                var id = rel.Attribute("Id")?.Value;
                var target = rel.Attribute("Target")?.Value;
                if (id is not null && target is not null)
                {
                    sheetRelMap[id] = target;
                }
            }
        }

        foreach (var tablePart in tableParts)
        {
            var relId = tablePart.Attribute(rNs + "id")?.Value;
            if (relId is null || !sheetRelMap.TryGetValue(relId, out var target))
            {
                continue;
            }

            var tablePath = ResolveTarget(sheetInfo.FullPath, target);
            var tableEntry = archive.GetEntry(tablePath);
            if (tableEntry is null)
            {
                continue;
            }

            using var tableStream = tableEntry.Open();
            var tableDoc = XDocument.Load(tableStream);
            var tNs = tableDoc.Root!.Name.Namespace;
            var root = tableDoc.Root!;

            var name = root.Attribute("name")?.Value ?? "Table";
            var displayName = root.Attribute("displayName")?.Value;
            var refStr = root.Attribute("ref")?.Value;
            var headerRowCount = root.Attribute("headerRowCount")?.Value;
            var totalsRowCount = root.Attribute("totalsRowCount")?.Value;

            if (refStr is null || !TryParseRange(refStr, out var range))
            {
                continue;
            }

            var hasHeaders = headerRowCount != "0";
            var totalsShown = totalsRowCount == "1";
            // totalsRowShown is supplied to the constructor so the structural setter
            // doesn't try to expand the range — the saved range already contains
            // the totals row when totalsRowCount=1.
            var table = sheet.AddLoadedTable(name, range, hasHeaders, totalsShown);
            if (displayName is not null && displayName != name)
            {
                table.DisplayName = displayName;
            }

            // Filter button: presence of <autoFilter> child indicates ShowFilterButton=true
            var hasAutoFilter = root.Element(tNs + "autoFilter") is not null;
            table.ShowFilterButton = hasAutoFilter;

            var styleInfo = root.Element(tNs + "tableStyleInfo");
            if (styleInfo is not null)
            {
                table.TableStyle = styleInfo.Attribute("name")?.Value;
                table.HighlightFirstColumn = styleInfo.Attribute("showFirstColumn")?.Value == "1";
                table.HighlightLastColumn = styleInfo.Attribute("showLastColumn")?.Value == "1";
                table.ShowBandedRows = styleInfo.Attribute("showRowStripes")?.Value != "0";
                table.ShowBandedColumns = styleInfo.Attribute("showColumnStripes")?.Value == "1";
            }

            var tableColumns = root.Element(tNs + "tableColumns");
            if (tableColumns is not null)
            {
                var columnElements = tableColumns.Elements(tNs + "tableColumn").Take(table.Columns.Count).ToList();

                for (var column = 0; column < columnElements.Count; column++)
                {
                    var colName = columnElements[column].Attribute("name")?.Value;
                    if (colName is not null && colName != table.Columns[column].Name)
                    {
                        table.Columns[column].Name = colName;
                    }
                }

                var i = 0;
                foreach (var colElem in columnElements)
                {
                    var totalsFunction = colElem.Attribute("totalsRowFunction")?.Value;
                    if (totalsFunction is not null)
                    {
                        table.Columns[i].TotalsCalculation = XlsxWriter.TotalsCalculationFromXml(totalsFunction);
                    }

                    var calcFormula = colElem.Element(tNs + "calculatedColumnFormula")?.Value;
                    if (!string.IsNullOrEmpty(calcFormula))
                    {
                        table.Columns[i].Formula = calcFormula.StartsWith('=', StringComparison.Ordinal) ? calcFormula : "=" + calcFormula;
                    }
                    i++;
                }
            }
        }
    }

    private static bool TryParseRange(string s, out RangeRef range)
    {
        range = default;
        var parts = s.Split(':');
        if (parts.Length == 1)
        {
            if (CellRef.TryParse(parts[0], out var only))
            {
                range = new RangeRef(only, only);
                return true;
            }
            return false;
        }
        if (parts.Length == 2
            && CellRef.TryParse(parts[0], out var start)
            && CellRef.TryParse(parts[1], out var end))
        {
            range = new RangeRef(start, end);
            return true;
        }
        return false;
    }

    private static void ParseSheetProtection(XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        var protElement = sheetDoc.Descendants(sNs + "sheetProtection").FirstOrDefault();
        if (protElement is null)
        {
            return;
        }

        var p = sheet.Protection;
        p.IsProtected = protElement.Attribute("sheet")?.Value == "1";

        // XLSX: attribute absent or "1" = forbidden; "0" = allowed
        p.AllowFormatCells = protElement.Attribute("formatCells")?.Value == "0";
        p.AllowFormatRows = protElement.Attribute("formatRows")?.Value == "0";
        p.AllowFormatColumns = protElement.Attribute("formatColumns")?.Value == "0";
        p.AllowInsertColumns = protElement.Attribute("insertColumns")?.Value == "0";
        p.AllowInsertRows = protElement.Attribute("insertRows")?.Value == "0";
        p.AllowInsertHyperlinks = protElement.Attribute("insertHyperlinks")?.Value == "0";
        p.AllowDeleteColumns = protElement.Attribute("deleteColumns")?.Value == "0";
        p.AllowDeleteRows = protElement.Attribute("deleteRows")?.Value == "0";
        p.AllowSort = protElement.Attribute("sort")?.Value == "0";
        p.AllowAutoFilter = protElement.Attribute("autoFilter")?.Value == "0";

        // selectLockedCells/selectUnlockedCells: "1" means forbidden, absent means allowed
        p.AllowSelectLockedCells = protElement.Attribute("selectLockedCells")?.Value != "1";
        p.AllowSelectUnlockedCells = protElement.Attribute("selectUnlockedCells")?.Value != "1";

        // Password hashes (preserved for round-trip)
        p.PasswordHash = protElement.Attribute("password")?.Value;
        p.AlgorithmName = protElement.Attribute("algorithmName")?.Value;
        p.HashValue = protElement.Attribute("hashValue")?.Value;
        p.SaltValue = protElement.Attribute("saltValue")?.Value;
        var spinCountAttr = protElement.Attribute("spinCount")?.Value;
        if (spinCountAttr is not null && int.TryParse(spinCountAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sc))
        {
            p.SpinCount = sc;
        }
    }

    private static void ParseWorkbookProtection(ZipArchive archive, Workbook workbook)
    {
        var entry = archive.GetEntry("xl/workbook.xml");
        if (entry is null)
        {
            return;
        }

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var ns = doc.Root!.Name.Namespace;

        var protElement = doc.Descendants(ns + "workbookProtection").FirstOrDefault();
        if (protElement is null)
        {
            return;
        }

        var p = workbook.Protection;
        p.LockStructure = protElement.Attribute("lockStructure")?.Value == "1";
        p.PasswordHash = protElement.Attribute("workbookPassword")?.Value ?? protElement.Attribute("password")?.Value;
        p.AlgorithmName = protElement.Attribute("workbookAlgorithmName")?.Value;
        p.HashValue = protElement.Attribute("workbookHashValue")?.Value;
        p.SaltValue = protElement.Attribute("workbookSaltValue")?.Value;
        var spinCountAttr = protElement.Attribute("workbookSpinCount")?.Value;
        if (spinCountAttr is not null && int.TryParse(spinCountAttr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sc))
        {
            p.SpinCount = sc;
        }
    }

    private class StyleInfo
    {
        public Dictionary<int, (string? Color, bool Bold, bool Italic, bool Underline, bool Strikethrough, string? FontFamily, double? FontSize)> FontStyles { get; }
        public Dictionary<int, string> FillColors { get; }
        public Dictionary<int, (int FontId, int FillId, int BorderId, TextAlign? TextAlign, VerticalAlign? VerticalAlign, bool WrapText, int NumFmtId, bool? Locked, bool? FormulaHidden, bool QuotePrefix)> CellStyles { get; }
        public Dictionary<int, string> NumberFormats { get; }
        public Dictionary<int, (BorderStyle? Top, BorderStyle? Right, BorderStyle? Bottom, BorderStyle? Left)> BorderStyles { get; }
        public List<Format> Dxfs { get; }

        public StyleInfo(
            Dictionary<int, (string? Color, bool Bold, bool Italic, bool Underline, bool Strikethrough, string? FontFamily, double? FontSize)> fontStyles,
            Dictionary<int, string> fillColors,
            Dictionary<int, (int FontId, int FillId, int BorderId, TextAlign? TextAlign, VerticalAlign? VerticalAlign, bool WrapText, int NumFmtId, bool? Locked, bool? FormulaHidden, bool QuotePrefix)> cellStyles,
            Dictionary<int, string> numberFormats,
            Dictionary<int, (BorderStyle? Top, BorderStyle? Right, BorderStyle? Bottom, BorderStyle? Left)> borderStyles,
            List<Format> dxfs)
        {
            FontStyles = fontStyles;
            FillColors = fillColors;
            CellStyles = cellStyles;
            NumberFormats = numberFormats;
            BorderStyles = borderStyles;
            Dxfs = dxfs;
        }
    }

    private class WorksheetInfo
    {
        public string Name { get; }
        public string WorksheetId { get; }
        public string RelId { get; }
        public Dictionary<string, string> RelMap { get; }
        public bool HasValidPath => RelMap.TryGetValue(RelId, out _);
        public string FullPath
        {
            get
            {
                if (RelMap.TryGetValue(RelId, out var target))
                {
                    return ResolveTarget("xl/workbook.xml", target);
                }
                return string.Empty;
            }
        }

        public WorksheetInfo(string name, string sheetId, string relId, Dictionary<string, string> relMap)
        {
            Name = name;
            WorksheetId = sheetId;
            RelId = relId;
            RelMap = relMap;
        }
    }

    private static void ParseDataValidations(XDocument sheetDoc, XNamespace sNs, Worksheet sheet)
    {
        var dataValidationsElement = sheetDoc.Descendants(sNs + "dataValidations").FirstOrDefault();
        if (dataValidationsElement is null)
        {
            return;
        }

        foreach (var dvElement in dataValidationsElement.Elements(sNs + "dataValidation"))
        {
            var typeAttr = dvElement.Attribute("type")?.Value;
            var operatorAttr = dvElement.Attribute("operator")?.Value;
            var sqrefAttr = dvElement.Attribute("sqref")?.Value;
            var allowBlankAttr = dvElement.Attribute("allowBlank")?.Value;
            var errorAttr = dvElement.Attribute("error")?.Value;
            var errorTitleAttr = dvElement.Attribute("errorTitle")?.Value;
            var promptAttr = dvElement.Attribute("prompt")?.Value;
            var promptTitleAttr = dvElement.Attribute("promptTitle")?.Value;
            var showErrorMessageAttr = dvElement.Attribute("showErrorMessage")?.Value;
            var showInputMessageAttr = dvElement.Attribute("showInputMessage")?.Value;
            var errorStyleAttr = dvElement.Attribute("errorStyle")?.Value;

            if (string.IsNullOrEmpty(sqrefAttr))
            {
                continue;
            }

            var type = typeAttr switch
            {
                "whole" => DataValidationType.WholeNumber,
                "decimal" => DataValidationType.Decimal,
                "list" => DataValidationType.List,
                "date" => DataValidationType.Date,
                "time" => DataValidationType.Time,
                "textLength" => DataValidationType.TextLength,
                "custom" => DataValidationType.Custom,
                _ => DataValidationType.WholeNumber
            };

            var op = operatorAttr switch
            {
                "between" => DataValidationOperator.Between,
                "notBetween" => DataValidationOperator.NotBetween,
                "equal" => DataValidationOperator.Equal,
                "notEqual" => DataValidationOperator.NotEqual,
                "greaterThan" => DataValidationOperator.GreaterThan,
                "lessThan" => DataValidationOperator.LessThan,
                "greaterThanOrEqual" => DataValidationOperator.GreaterThanOrEqual,
                "lessThanOrEqual" => DataValidationOperator.LessThanOrEqual,
                _ => DataValidationOperator.Between
            };

            var errorStyle = errorStyleAttr switch
            {
                "warning" => DataValidationErrorStyle.Warning,
                "information" => DataValidationErrorStyle.Information,
                _ => DataValidationErrorStyle.Stop
            };

            var formula1 = dvElement.Element(sNs + "formula1")?.Value;
            var formula2 = dvElement.Element(sNs + "formula2")?.Value;

            if (type == DataValidationType.List && !string.IsNullOrWhiteSpace(formula1) && !formula1.TrimStart().StartsWith('"', StringComparison.Ordinal))
            {
                formula1 = "=" + formula1;
            }
            else if (type == DataValidationType.List && formula1 is not null)
            {
                formula1 = Regex.Match(formula1, @"^\s*""(?<text>(?:[^""]|"""")*)""\s*\z") is { Success: true } match
                    ? match.Groups["text"].Value.Replace("\"\"", "\"", StringComparison.Ordinal)
                    : string.Join(",", formula1.Split(',').Select(p => Regex.Replace(p.Trim(), @"^""(.*)""\z", "$1", RegexOptions.Singleline)));
            }

            var rule = new DataValidationRule
            {
                Type = type,
                Operator = op,
                Formula1 = formula1,
                Formula2 = formula2,
                AllowBlank = allowBlankAttr != "0",
                Error = errorAttr ?? "The value you entered is not valid.",
                ErrorTitle = errorTitleAttr,
                InputMessage = promptAttr,
                InputTitle = promptTitleAttr,
                ShowErrorMessage = showErrorMessageAttr == "1",
                ShowInputMessage = showInputMessageAttr == "1",
                ErrorStyle = errorStyle
            };

            // Handle multiple sqref ranges (space-separated)
            var sqrefs = sqrefAttr.Split(' ');
            foreach (var sqref in sqrefs)
            {
                if (!string.IsNullOrEmpty(sqref))
                {
                    var range = RangeRef.Parse(sqref);
                    sheet.Validation.Add(range, rule);
                }
            }
        }
    }


    private static FilterCriterion DeserializeFilterCriterion(XElement element, int columnIndex)
    {
        var ns = element.Name.Namespace;

        if (element.Name.LocalName == "customFilters")
        {
            var customFilters = element.Elements(ns + "customFilter").ToList();
            if (customFilters.Count == 0)
            {
                throw new NotSupportedException("No customFilter elements found in customFilters");
            }

            if (customFilters.Count == 1)
            {
                return DeserializeCustomFilter(customFilters[0], columnIndex);
            }

            // Multiple filters - check if it's AND or OR logic
            var isAnd = element.Attribute("and")?.Value == "1";

            if (isAnd)
            {
                var criteria = customFilters.Select(f => DeserializeCustomFilter(f, columnIndex)).ToArray();
                return new AndCriterion { Criteria = criteria };
            }
            else
            {
                var criteria = customFilters.Select(f => DeserializeCustomFilter(f, columnIndex)).ToArray();
                return new OrCriterion { Criteria = criteria };
            }
        }
        else if (element.Name.LocalName == "filters")
        {
            var filters = element.Elements(ns + "filter").ToList();
            var blank = element.Attribute("blank")?.Value is "1" or "true";

            var dateGroups = element.Elements(ns + "dateGroupItem").Select(DeserializeDateGroup).ToArray();

            if (filters.Count == 0 && dateGroups.Length == 0 && !blank)
            {
                throw new NotSupportedException("No filter elements found in filters");
            }

            var values = filters.Select(f => f.Attribute("val")?.Value).ToList();

            if (blank)
            {
                values.Add(null);
            }

            return new InListCriterion { Column = columnIndex, Values = [.. values], DateGroups = dateGroups, TextCulture = CultureInfo.InvariantCulture };
        }

        throw new NotSupportedException($"Filter element type {element.Name.LocalName} is not supported for deserialization.");
    }

    private static FilterDateGroup DeserializeDateGroup(XElement element)
    {
        var partCount = element.Attribute("dateTimeGrouping")?.Value switch
        {
            "year" => 1,
            "month" => 2,
            "day" => 3,
            "hour" => 4,
            "minute" => 5,
            _ => 6
        };

        int? Part(int position, string name) => position <= partCount ? (int?)element.Attribute(name) : null;

        return new FilterDateGroup
        {
            Year = Part(1, "year") ?? 0,
            Month = Part(2, "month"),
            Day = Part(3, "day"),
            Hour = Part(4, "hour"),
            Minute = Part(5, "minute"),
            Second = Part(6, "second")
        };
    }

    private static FilterCriterion DeserializeCustomFilter(XElement element, int columnIndex)
    {
        var operatorName = element.Attribute("operator")?.Value ?? "equal";
        var value = element.Attribute("val")?.Value ?? "";

        if (operatorName is "equal" or "notEqual"
            && Regex.Match(value, @"^(?<start>\*?)(?<text>(?:~.|[^~*?])*)(?<end>\*?)\z", RegexOptions.Singleline) is { Success: true } match)
        {
            value = Wildcard.Unescape(match.Groups["text"].Value);
            operatorName = (operatorName, match.Groups["start"].Value, match.Groups["end"].Value) switch
            {
                ("equal", "*", "*") => "contains",
                ("notEqual", "*", "*") => "notContains",
                ("equal", "*", _) => "endsWith",
                ("notEqual", "*", _) => "notEndsWith",
                ("equal", _, "*") => "beginsWith",
                ("notEqual", _, "*") => "notBeginsWith",
                _ => operatorName
            };
        }

        return operatorName switch
        {
            "equal" => string.IsNullOrEmpty(value)
                ? new IsNullCriterion { Column = columnIndex }
                : new EqualToCriterion { Column = columnIndex, Value = value },
            "notEqual" => new NotEqualToCriterion { Column = columnIndex, Value = InListCriterion.IsBlank(value) ? null : value },
            "greaterThan" => new GreaterThanCriterion { Column = columnIndex, Value = value },
            "lessThan" => new LessThanCriterion { Column = columnIndex, Value = value },
            "greaterThanOrEqual" => new GreaterThanOrEqualCriterion { Column = columnIndex, Value = value },
            "lessThanOrEqual" => new LessThanOrEqualCriterion { Column = columnIndex, Value = value },
            "beginsWith" => new StartsWithCriterion { Column = columnIndex, Value = value },
            "notBeginsWith" => new DoesNotStartWithCriterion { Column = columnIndex, Value = value },
            "endsWith" => new EndsWithCriterion { Column = columnIndex, Value = value },
            "notEndsWith" => new DoesNotEndWithCriterion { Column = columnIndex, Value = value },
            "contains" => new ContainsCriterion { Column = columnIndex, Value = value },
            "notContains" => new DoesNotContainCriterion { Column = columnIndex, Value = value },
            _ => throw new NotSupportedException($"Filter operator {operatorName} is not supported for deserialization.")
        };
    }
}
