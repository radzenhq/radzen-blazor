namespace Radzen.Documents.Spreadsheet;

using System;
using System.Collections.Generic;
using System.Linq;

#nullable enable

/// <summary>
/// Represents a filter applied to a sheet, which includes a filter criterion and the range of rows that the filter applies to.
/// </summary>
public class SheetFilter(FilterCriterion criterion, RangeRef range)
{
    /// <summary>
    /// Gets or sets the filter criterion used to filter rows in the sheet.
    /// </summary>
    public FilterCriterion Criterion { get; } = criterion;

    /// <summary>
    /// Gets or sets the range of rows that the filter applies to.
    /// </summary>
    public RangeRef Range { get; internal set; } = range;

    /// <summary>
    /// Gets a value indicating whether the application filters the data itself. The sheet lists an external
    /// filter and marks its column header, but never evaluates it, hides rows for it or saves it to XLSX.
    /// </summary>
    public bool IsExternal { get; init; }

    /// <summary>
    /// Gets the index of the column the criterion reads, or <c>null</c> when it does not read exactly one column.
    /// </summary>
    public int? Column => GetColumns() is { Count: 1 } columns ? columns.Single() : null;

    internal bool TargetsCell(int row, int column)
    {
        if (!Range.Contains(row, column))
        {
            return false;
        }

        if (Range.Start.Column == Range.End.Column)
        {
            return true;
        }

        var columns = GetColumns();
        return columns.Count == 0 || columns.Contains(column);
    }

    private HashSet<int> GetColumns()
    {
        var visitor = new ColumnVisitor();
        Criterion.Accept(visitor);
        return visitor.Columns;
    }

    private sealed class ColumnVisitor : FilterCriterionVisitorBase
    {
        public HashSet<int> Columns { get; } = [];

        protected override void DefaultVisit(FilterCriterion criterion)
        {
            if (criterion is FilterCriterionLeaf leaf)
            {
                Columns.Add(leaf.Column);
            }
        }

        public override void Visit(TopFilterCriterion criterion) => Columns.Add(criterion.Column);

        public override void Visit(DynamicFilterCriterion criterion) => Columns.Add(criterion.Column);

        public override void Visit(CellColorFilterCriterion criterion) => Columns.Add(criterion.Column);
    }
}

/// <summary>
/// Represents a base class for filter criteria used in filtering rows of a spreadsheet.
/// </summary>
public abstract class FilterCriterion
{
    /// <summary>
    /// Determines whether the specified row in the given sheet matches the filter criterion.
    /// </summary>
    /// <param name="sheet"></param>
    /// <param name="row"></param>
    /// <returns></returns>
    public abstract bool Matches(Worksheet sheet, int row);

    /// <summary>
    /// Called once before iteration begins, with the range the filter is being applied to.
    /// Default is no-op. Distribution-aware criteria (top/bottom, above-average) override this
    /// to compute their threshold.
    /// </summary>
    public virtual void OnApply(Worksheet sheet, RangeRef range) { }

    /// <summary>
    /// Accepts a visitor that can perform operations on this filter criterion.
    /// </summary>
    public abstract void Accept(IFilterCriterionVisitor visitor);
}

/// <summary>
/// Defines a visitor interface for filter criteria, allowing different operations to be performed on various types of filter criteria.
/// </summary>
public interface IFilterCriterionVisitor
{
    /// <summary>
    /// Visits an OrCriterion.
    /// </summary>
    void Visit(OrCriterion criterion);

    /// <summary>
    /// Visits an AndCriterion.
    /// </summary>
    void Visit(AndCriterion criterion);

    /// <summary>
    /// Visits an EqualToCriterion.
    /// </summary>
    void Visit(EqualToCriterion criterion);

    /// <summary>
    /// Visits a GreaterThanCriterion.
    /// </summary>
    void Visit(GreaterThanCriterion criterion);

    /// <summary>
    /// Visits an InListCriterion.
    /// </summary>
    void Visit(InListCriterion criterion);

    /// <summary>
    /// Visits an IsNullCriterion.
    /// </summary>
    void Visit(IsNullCriterion criterion);

    /// <summary>
    /// Visits a LessThanCriterion.
    /// </summary>
    void Visit(LessThanCriterion criterion);

    /// <summary>
    /// Visits a GreaterThanOrEqualCriterion.
    /// </summary>
    void Visit(GreaterThanOrEqualCriterion criterion);

    /// <summary>
    /// Visits a LessThanOrEqualCriterion.
    /// </summary>
    void Visit(LessThanOrEqualCriterion criterion);

    /// <summary>
    /// Visits a NotEqualToCriterion.
    /// </summary>
    void Visit(NotEqualToCriterion criterion);

    /// <summary>
    /// Visits a StartsWithCriterion.
    /// </summary>
    void Visit(StartsWithCriterion criterion);

    /// <summary>
    /// Visits a DoesNotStartWithCriterion.
    /// </summary>
    void Visit(DoesNotStartWithCriterion criterion);

    /// <summary>
    /// Visits an EndsWithCriterion.
    /// </summary>
    void Visit(EndsWithCriterion criterion);

    /// <summary>
    /// Visits a DoesNotEndWithCriterion.
    /// </summary>
    void Visit(DoesNotEndWithCriterion criterion);

    /// <summary>
    /// Visits a ContainsCriterion.
    /// </summary>
    void Visit(ContainsCriterion criterion);

    /// <summary>
    /// Visits a DoesNotContainCriterion.
    /// </summary>
    void Visit(DoesNotContainCriterion criterion);

    /// <summary>
    /// Visits a TopFilterCriterion.
    /// </summary>
    void Visit(TopFilterCriterion criterion);

    /// <summary>
    /// Visits a DynamicFilterCriterion.
    /// </summary>
    void Visit(DynamicFilterCriterion criterion);

    /// <summary>
    /// Visits a CellColorFilterCriterion.
    /// </summary>
    void Visit(CellColorFilterCriterion criterion);
}

/// <summary>
/// Base implementation of <see cref="IFilterCriterionVisitor"/> with no-op defaults.
/// Composite criteria (Or, And) recurse into their children by default.
/// Override only the methods you need.
/// </summary>
public abstract class FilterCriterionVisitorBase : IFilterCriterionVisitor
{
    /// <summary>
    /// Default visit handler invoked by every Visit overload that is not
    /// otherwise overridden. Override to provide a common fallback for unhandled criteria.
    /// </summary>
    protected virtual void DefaultVisit(FilterCriterion criterion)
    {
    }

    /// <inheritdoc/>
    public virtual void Visit(OrCriterion criterion)
    {
        ArgumentNullException.ThrowIfNull(criterion);

        foreach (var c in criterion.Criteria)
        {
            c.Accept(this);
        }
    }

    /// <inheritdoc/>
    public virtual void Visit(AndCriterion criterion)
    {
        ArgumentNullException.ThrowIfNull(criterion);

        foreach (var c in criterion.Criteria)
        {
            c.Accept(this);
        }
    }

    /// <inheritdoc/>
    public virtual void Visit(EqualToCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(GreaterThanCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(InListCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(IsNullCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(LessThanCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(GreaterThanOrEqualCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(LessThanOrEqualCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(NotEqualToCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(StartsWithCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(DoesNotStartWithCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(EndsWithCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(DoesNotEndWithCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(ContainsCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(DoesNotContainCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(TopFilterCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(DynamicFilterCriterion criterion) => DefaultVisit(criterion);

    /// <inheritdoc/>
    public virtual void Visit(CellColorFilterCriterion criterion) => DefaultVisit(criterion);
}

/// <summary>
/// Represents a filter criterion that combines multiple criteria using a logical OR operation.
/// </summary>
public class OrCriterion : FilterCriterion
{
    /// <summary>
    /// Gets or sets the array of filter criteria that will be combined using a logical OR operation.
    /// </summary>
    public FilterCriterion[] Criteria { get; init; } = [];

    /// <inheritdoc/>
    public override void OnApply(Worksheet sheet, RangeRef range)
    {
        foreach (var criterion in Criteria)
        {
            criterion.OnApply(sheet, range);
        }
    }

    /// <inheritdoc/>
    public override bool Matches(Worksheet sheet, int row)
    {
        foreach (var criterion in Criteria)
        {
            if (criterion.Matches(sheet, row))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that combines multiple criteria using a logical AND operation.
/// </summary>
public class AndCriterion : FilterCriterion
{
    /// <summary>
    /// Gets or sets the array of filter criteria that will be combined using a logical AND operation.
    /// </summary>
    public FilterCriterion[] Criteria { get; init; } = [];

    /// <inheritdoc/>
    public override void OnApply(Worksheet sheet, RangeRef range)
    {
        foreach (var criterion in Criteria)
        {
            criterion.OnApply(sheet, range);
        }
    }

    /// <inheritdoc/>
    public override bool Matches(Worksheet sheet, int row)
    {
        foreach (var criterion in Criteria)
        {
            if (!criterion.Matches(sheet, row))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a base class for filter criteria that operate on a specific column in a spreadsheet.
/// </summary>
public abstract class FilterCriterionLeaf : FilterCriterion
{
    /// <summary>
    /// Gets or sets the index of the column that this filter criterion applies to.
    /// </summary>
    public int Column { get; set; }

    /// <inheritdoc/>
    public override bool Matches(Worksheet sheet, int row)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var value = sheet.Cells.TryGet(row, Column, out var cell) ? cell.Value : null;
        return Matches(value);
    }

    /// <summary>
    /// Determines whether the specified value matches the filter criterion.
    /// </summary>
    public abstract bool Matches(object? value);

    /// <summary>
    /// Attempts to coerce the given value into a double for comparison purposes.
    /// </summary>
    /// <param name="value"></param>
    /// <param name="result"></param>
    /// <returns></returns>
    protected static bool TryCoerce(object? value, out double result)
        => NumericCoercion.TryCoerceToDouble(value, out result);
}

/// <summary>
/// Represents a base class for filter criteria that operate on numeric values.
/// </summary>
public abstract class NumericFilterCriterion : FilterCriterionLeaf
{
    /// <summary>
    /// Gets or sets the value that this filter criterion checks against.
    /// </summary>
    public object? Value { get; init; }

    /// <inheritdoc/>
    public override bool Matches(object? value)
    {
        if (value is null || Value is null)
        {
            return false;
        }

        if (TryCoerce(value, out var numericValue) && TryCoerce(Value, out var numericCriterion))
        {
            return Matches(numericValue, numericCriterion);
        }

        return false;
    }

    /// <summary>
    /// Performs the specific numeric operation for this filter criterion.
    /// </summary>
    /// <param name="numericValue">The numeric value to check.</param>
    /// <param name="numericCriterion">The criterion numeric value to check against.</param>
    /// <returns>True if the operation succeeds; otherwise, false.</returns>
    protected abstract bool Matches(double numericValue, double numericCriterion);
}

/// <summary>
/// Represents a filter criterion that checks for equality with a specified value.
/// </summary>
public class EqualToCriterion : FilterCriterionLeaf
{
    /// <summary>
    /// Gets or sets the value that this filter criterion checks for equality against.
    /// </summary>
    public object? Value { get; init; }

    /// <inheritdoc/>
    public override bool Matches(object? value)
    {
        if (value is null || Value is null)
        {
            return false;
        }

        if (Equals(value, Value))
        {
            return true;
        }

        if (TryCoerce(value, out var numericValue) && TryCoerce(Value, out var numericCriterion))
        {
            return numericValue == numericCriterion;
        }

        return false;
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks for inequality with a specified value.
/// </summary>
public class GreaterThanCriterion : NumericFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(double numericValue, double numericCriterion) => numericValue > numericCriterion;

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if the value is less than a specified value.
/// </summary>
public class LessThanCriterion : NumericFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(double numericValue, double numericCriterion) => numericValue < numericCriterion;

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if the value is greater than or equal to a specified value.
/// </summary>
public class GreaterThanOrEqualCriterion : NumericFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(double numericValue, double numericCriterion) => numericValue >= numericCriterion;

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if the value is less than or equal to a specified value.
/// </summary>
public class LessThanOrEqualCriterion : NumericFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(double numericValue, double numericCriterion) => numericValue <= numericCriterion;

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks for inequality with a specified value.
/// </summary>
public class NotEqualToCriterion : FilterCriterionLeaf
{
    /// <summary>
    /// Gets or sets the value that this filter criterion checks for inequality against.
    /// </summary>
    public object? Value { get; init; }

    /// <inheritdoc/>
    public override bool Matches(object? value)
    {
        if (value is null || Value is null)
        {
            return false;
        }

        if (Equals(value, Value))
        {
            return false;
        }

        if (TryCoerce(value, out var numericValue) && TryCoerce(Value, out var numericCriterion))
        {
            return numericValue != numericCriterion;
        }

        return true;
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a period in the date list of an Excel filter: a year, or a month, day, hour, minute or second in it.
/// The parts that are <c>null</c> match any date.
/// </summary>
public sealed record FilterDateGroup
{
    private static readonly TimeSpan SerialTolerance = TimeSpan.FromMilliseconds(0.5);

    /// <summary>
    /// Gets the year.
    /// </summary>
    public int Year { get; init; }

    /// <summary>
    /// Gets the month, from 1 to 12.
    /// </summary>
    public int? Month { get; init; }

    /// <summary>
    /// Gets the day of the month.
    /// </summary>
    public int? Day { get; init; }

    /// <summary>
    /// Gets the hour, from 0 to 23.
    /// </summary>
    public int? Hour { get; init; }

    /// <summary>
    /// Gets the minute.
    /// </summary>
    public int? Minute { get; init; }

    /// <summary>
    /// Gets the second.
    /// </summary>
    public int? Second { get; init; }

    /// <summary>
    /// Determines whether the specified date is in this period. A date less than half a millisecond before the next second
    /// counts as that second, because XLSX files store dates as rounded numbers.
    /// </summary>
    public bool Contains(DateTime date) => Contains(FromDate(date));

    internal bool Contains(FilterDateGroup date) =>
        date.Year == Year &&
        (Month is null || date.Month == Month) &&
        (Day is null || date.Day == Day) &&
        (Hour is null || date.Hour == Hour) &&
        (Minute is null || date.Minute == Minute) &&
        (Second is null || date.Second == Second);

    internal FilterDateGroup WithPrecisionOf(FilterDateGroup group) => new()
    {
        Year = Year,
        Month = group.Month is null ? null : Month,
        Day = group.Day is null ? null : Day,
        Hour = group.Hour is null ? null : Hour,
        Minute = group.Minute is null ? null : Minute,
        Second = group.Second is null ? null : Second
    };

    internal DateTime ToDate() => new(Year, Month ?? 1, Day ?? 1, Hour ?? 0, Minute ?? 0, Second ?? 0);

    internal static FilterDateGroup FromDate(DateTime date)
    {
        if (date < DateTime.MaxValue - SerialTolerance)
        {
            date += SerialTolerance;
        }

        return new()
        {
            Year = date.Year,
            Month = date.Month,
            Day = date.Day,
            Hour = date.Hour,
            Minute = date.Minute,
            Second = date.Second
        };
    }
}

/// <summary>
/// Represents a filter criterion that checks if the value is in a predefined list of values.
/// </summary>
public class InListCriterion : FilterCriterionLeaf
{
    /// <summary>
    /// Gets or sets the list of values that this filter criterion checks against.
    /// A <c>null</c> item matches the values that Excel lists as (Blanks): no value, empty text and text with only spaces.
    /// A <see cref="DateTime"/> item matches only dates in the same second (see <see cref="FilterDateGroup.Contains(DateTime)"/>), not numbers with the same serial number.
    /// </summary>
    public object?[] Values { get; init; } = [];

    /// <summary>
    /// Gets the list of periods that this filter criterion checks dates against.
    /// A date matches if it is in one of the periods, or if it matches one of the <see cref="Values"/>.
    /// </summary>
    public IReadOnlyList<FilterDateGroup> DateGroups { get; init; } = [];

    internal static bool IsBlank(object? value) => value is null || (value is string text && !text.AsSpan().ContainsAnyExcept(' '));

    private Lookup? lookup;

    /// <inheritdoc/>
    public override void OnApply(Worksheet sheet, RangeRef range) => lookup = null;

    /// <inheritdoc/>
    public override bool Matches(Worksheet sheet, int row)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        if (!sheet.Cells.TryGet(row, Column, out var cell))
        {
            return Matches(null);
        }

        var value = cell.GetFilterValue();

        if (value is FilterDateGroup date)
        {
            return GetLookup().MatchesDate(date) || Matches(cell.Value);
        }

        return Matches(value);
    }

    /// <inheritdoc/>
    public override bool Matches(object? value) => GetLookup().Matches(value);

    private Lookup GetLookup() => lookup ??= new Lookup(this);

    private sealed class Lookup
    {
        private readonly HashSet<object?> values;
        private readonly bool hasBlank;
        private readonly HashSet<double> numbers = [];
        private readonly HashSet<FilterDateGroup> dates;
        private readonly HashSet<FilterDateGroup> precisionMasks = [];

        public Lookup(InListCriterion criterion)
        {
            values = [.. criterion.Values];
            hasBlank = values.Contains(null);
            dates = [.. criterion.DateGroups];

            foreach (var value in criterion.Values)
            {
                if (value is DateTime date)
                {
                    dates.Add(FilterDateGroup.FromDate(date));
                }
                else if (TryCoerce(value, out var number) && !double.IsNaN(number))
                {
                    numbers.Add(number);
                }
            }

            foreach (var group in dates)
            {
                precisionMasks.Add(FilterDateGroup.FromDate(default).WithPrecisionOf(group));
            }
        }

        public bool Matches(object? value) =>
            (hasBlank && IsBlank(value)) ||
            values.Contains(value) ||
            (numbers.Count > 0 && TryCoerce(value, out var number) && numbers.Contains(number)) ||
            (value is DateTime date && MatchesDate(FilterDateGroup.FromDate(date)));

        public bool MatchesDate(FilterDateGroup date)
        {
            foreach (var mask in precisionMasks)
            {
                if (dates.Contains(date.WithPrecisionOf(mask)))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that matches only if the value is null.
/// </summary>
public class IsNullCriterion : FilterCriterionLeaf
{
    /// <inheritdoc/>
    public override bool Matches(object? value)
    {
        return value is null;
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a base class for filter criteria that operate on string values.
/// </summary>
public abstract class StringFilterCriterion : FilterCriterionLeaf
{
    /// <summary>
    /// Gets or sets the value that this filter criterion checks against.
    /// </summary>
    public object? Value { get; init; }

    /// <inheritdoc/>
    public override bool Matches(object? value)
    {
        if (value is null || Value is null)
        {
            return false;
        }

        return Matches(value!.ToString()!, Value.ToString()!);
    }

    /// <summary>
    /// Performs the specific string operation for this filter criterion.
    /// </summary>
    /// <param name="stringValue">The string value to check.</param>
    /// <param name="stringCriterion">The criterion string to check against.</param>
    /// <returns>True if the operation succeeds; otherwise, false.</returns>
    protected abstract bool Matches(string stringValue, string stringCriterion);
}

/// <summary>
/// Represents a filter criterion that checks if a string value starts with a specified value.
/// </summary>
public class StartsWithCriterion : StringFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(string stringValue, string stringCriterion)
    {
        ArgumentNullException.ThrowIfNull(stringValue);
        return stringValue.StartsWith(stringCriterion, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if a string value does not start with a specified value.
/// </summary>
public class DoesNotStartWithCriterion : StringFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(string stringValue, string stringCriterion)
    {
        ArgumentNullException.ThrowIfNull(stringValue);
        return !stringValue.StartsWith(stringCriterion, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if a string value ends with a specified value.
/// </summary>
public class EndsWithCriterion : StringFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(string stringValue, string stringCriterion)
    {
        ArgumentNullException.ThrowIfNull(stringValue);
        return stringValue.EndsWith(stringCriterion, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if a string value does not end with a specified value.
/// </summary>
public class DoesNotEndWithCriterion : StringFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(string stringValue, string stringCriterion)
    {
        ArgumentNullException.ThrowIfNull(stringValue);
        return !stringValue.EndsWith(stringCriterion, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if a string value contains a specified value.
/// </summary>
public class ContainsCriterion : StringFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(string stringValue, string stringCriterion)
    {
        ArgumentNullException.ThrowIfNull(stringValue);
        return stringValue.Contains(stringCriterion, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

/// <summary>
/// Represents a filter criterion that checks if a string value does not contain a specified value.
/// </summary>
public class DoesNotContainCriterion : StringFilterCriterion
{
    /// <inheritdoc/>
    protected override bool Matches(string stringValue, string stringCriterion)
    {
        ArgumentNullException.ThrowIfNull(stringValue);
        return !stringValue.Contains(stringCriterion, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public override void Accept(IFilterCriterionVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit(this);
    }
}

public partial class Worksheet
{
    /// <summary>
    /// Gets the auto filter for this sheet. Always non-null. Set its Range property to enable or disable.
    /// </summary>
    public AutoFilter AutoFilter { get; private set; } = default!;

    private readonly List<SheetFilter> filters = [];

    /// <summary>
    /// Gets the list of filters applied to the sheet.
    /// </summary>
    public IReadOnlyList<SheetFilter> Filters => filters;

    /// <summary>
    /// Adds a filter to the sheet.
    /// </summary>
    public void AddFilter(SheetFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var evaluate = !filter.IsExternal || GetFilter(filter.Range) is { IsExternal: false };

        AddFilterWithoutApplying(filter);

        OnFiltersChanged(evaluate);
    }

    internal void AddFilterWithoutApplying(SheetFilter filter)
    {
        var existingFilter = GetFilter(filter.Range);

        if (existingFilter is not null)
        {
            filters.Remove(existingFilter);
        }

        filters.Add(filter);
    }

    /// <summary>
    /// Retrieves a filter for the specified range.
    /// </summary>
    public SheetFilter? GetFilter(RangeRef range)
    {
        if (range == RangeRef.Invalid)
        {
            return null;
        }

        foreach (var filter in filters)
        {
            if (filter.Range == range)
            {
                return filter;
            }
        }

        return null;
    }

    /// <summary>
    /// Removes a specific filter from the sheet.
    /// </summary>
    /// <param name="filter">The filter to remove.</param>
    /// <returns>True if the filter was found and removed; otherwise, false.</returns>
    public bool RemoveFilter(SheetFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var removed = filters.Remove(filter);

        if (removed)
        {
            OnFiltersChanged(evaluate: !filter.IsExternal);
        }

        return removed;
    }

    /// <summary>
    /// Removes a filter from the sheet at the specified index.
    /// </summary>
    /// <param name="index">The index of the filter to remove.</param>
    public void RemoveFilterAt(int index)
    {
        if (index < 0 || index >= filters.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var filter = filters[index];

        filters.RemoveAt(index);

        OnFiltersChanged(evaluate: !filter.IsExternal);
    }

    /// <summary>
    /// Clears all filters and shows all rows. Rows stay as they are when all filters are external.
    /// </summary>
    public void ClearFilters()
    {
        var showRows = filters.Count == 0 || filters.Exists(filter => !filter.IsExternal);

        filters.Clear();

        if (showRows)
        {
            Rows.ShowAll();
        }

        OnChromeChanged();
    }

    private void OnFiltersChanged(bool evaluate)
    {
        if (evaluate)
        {
            ApplyFilters();
        }

        OnChromeChanged();
    }

    private void ApplyFilters()
    {
        Rows.BeginUpdate();

        Rows.ShowAll();

        foreach (var filter in filters.Where(filter => !filter.IsExternal))
        {
            Filter(filter.Range, filter.Criterion);
        }

        Rows.EndUpdate();
    }

    // Re-evaluate active filters by value after a sort (Excel parity) or a load. No-op when no built-in
    // filters are active, so manually hidden rows are never disturbed.
    internal void ReapplyFilters()
    {
        if (filters.Exists(filter => !filter.IsExternal))
        {
            ApplyFilters();
        }
    }

    private void Filter(RangeRef range, FilterCriterion criterion)
    {
        if (range == RangeRef.Invalid)
        {
            return;
        }

        criterion.OnApply(this, range);

        // Excel treats the first row as a header and excludes it from filtering
        var startRow = range.Start.Row + 1;
        var endRow = range.End.Row;

        for (var row = startRow; row <= endRow; row++)
        {
            if (!criterion.Matches(this, row))
            {
                Rows.Hide(row);
            }
        }
    }
}
