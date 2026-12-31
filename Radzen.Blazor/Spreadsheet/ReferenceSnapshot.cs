using System.Collections.Generic;
using System.Linq;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet;

#nullable enable

internal sealed class ReferenceSnapshot
{
    private readonly Workbook workbook;
    private readonly Dictionary<Cell, (CellRef Address, string Formula)> formulas = [];
    private readonly List<(IDictionary<string, string> Names, string Name, string RefersTo)> definedNames;
    private readonly List<(DataValidationRule Rule, string? Formula1, string? Formula2)> validationFormulas;
    private readonly List<(ChartSeries Series, string? Categories, string? Values, string? Name)> seriesReferences;

    public ReferenceSnapshot(Worksheet sheet, IEnumerable<Cell> cells)
    {
        workbook = sheet.Workbook;

        foreach (var cell in cells)
        {
            if (!string.IsNullOrEmpty(cell.Formula))
            {
                formulas[cell] = (cell.Address, cell.Formula);
            }
        }

        definedNames = workbook.CaptureDefinedNames();
        validationFormulas = [.. workbook.GetValidationRules(sheet).Select(entry => (entry.Rule, entry.Rule.Formula1, entry.Rule.Formula2))];
        seriesReferences = [.. workbook.Sheets.SelectMany(worksheet => worksheet.Charts).SelectMany(chart => chart.Series)
            .Select(series => (series, series.Categories, series.Values, series.Name))];
    }

    private ReferenceSnapshot(ReferenceSnapshot previous)
    {
        workbook = previous.workbook;

        foreach (var cell in previous.formulas.Keys)
        {
            if (!string.IsNullOrEmpty(cell.Formula))
            {
                formulas[cell] = (cell.Address, cell.Formula);
            }
        }

        definedNames = [.. previous.definedNames.Select(entry => (entry.Names, entry.Name, entry.Names[entry.Name]))];
        validationFormulas = [.. previous.validationFormulas.Select(entry => (entry.Rule, entry.Rule.Formula1, entry.Rule.Formula2))];
        seriesReferences = [.. previous.seriesReferences.Select(entry => (entry.Series, entry.Series.Categories, entry.Series.Values, entry.Series.Name))];
    }

    public ReferenceSnapshot KeepAndCaptureChanges()
    {
        workbook.UpdateTableReferences();

        foreach (var (cell, (_, formula)) in formulas)
        {
            if (cell.Formula == formula)
            {
                formulas.Remove(cell);
            }
        }

        validationFormulas.RemoveAll(entry => entry.Rule.Formula1 == entry.Formula1 && entry.Rule.Formula2 == entry.Formula2);
        definedNames.RemoveAll(entry => entry.Names[entry.Name] == entry.RefersTo);
        seriesReferences.RemoveAll(entry => entry.Series.Categories == entry.Categories && entry.Series.Values == entry.Values && entry.Series.Name == entry.Name);

        return new ReferenceSnapshot(this);
    }

    public void Restore()
    {
        if (definedNames.Count > 0)
        {
            workbook.RestoreDefinedNames(definedNames);
        }

        foreach (var (cell, (address, formula)) in formulas)
        {
            cell.Worksheet.Cells[address].Formula = formula;
        }

        foreach (var (rule, formula1, formula2) in validationFormulas)
        {
            rule.Formula1 = formula1;
            rule.Formula2 = formula2;
        }

        foreach (var (series, categories, values, name) in seriesReferences)
        {
            series.Categories = categories;
            series.Values = values;
            series.Name = name;
        }

        foreach (var worksheet in workbook.Sheets.Where(worksheet => worksheet.Charts.Count > 0))
        {
            worksheet.OnChartsChanged();
        }
    }
}
