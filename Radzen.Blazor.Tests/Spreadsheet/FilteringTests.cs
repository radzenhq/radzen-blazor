using System;
using System.Linq;
using Xunit;

using Radzen.Documents.Spreadsheet;
namespace Radzen.Blazor.Spreadsheet.Tests;

public class FilteringTests
{
    private readonly Worksheet sheet = new(10, 10);

    [Fact]
    public void Should_FilterEqualToCriterion()
    {
        sheet.Cells[0, 0].Value = "Header"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "A";
        sheet.Cells[2, 0].Value = "B";
        sheet.Cells[3, 0].Value = "A";

        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // "A" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "B" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "A" - matches
    }

    [Fact]
    public void Should_ShowRowsAfterApplyingDifferentCriterion()
    {
        sheet.Cells[0, 0].Value = "Header"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "A";
        sheet.Cells[2, 0].Value = "B";
        sheet.Cells[3, 0].Value = "A";

        var filterA = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filterA);

        Assert.True(sheet.Rows.IsHidden(2)); // row 2 ("B") hidden by filterA

        // Remove previous filter and apply new one
        sheet.RemoveFilter(filterA);
        var filterB = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "B" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filterB);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "A" - doesn't match
        Assert.False(sheet.Rows.IsHidden(2)); // "B" - matches
        Assert.True(sheet.Rows.IsHidden(3));  // "A" - doesn't match
    }

    [Fact]
    public void Should_TreatNumericStringsEqualToNumbers()
    {
        var sheet = new Worksheet(5, 1);
        sheet.Cells[0, 0].Value = "Header"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "10";     // row 1: string
        sheet.Cells[2, 0].Value = 10;       // row 2: number
        sheet.Cells[3, 0].Value = "10.0";   // row 3: string
        sheet.Cells[4, 0].Value = "abc";    // row 4: non-numeric string

        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = 10 },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // "10"
        Assert.False(sheet.Rows.IsHidden(2)); // 10
        Assert.False(sheet.Rows.IsHidden(3)); // "10.0"
        Assert.True(sheet.Rows.IsHidden(4));  // "abc" → not a number
    }

    [Fact]
    public void Should_FilterWithOrCriterion()
    {
        // Setup:
        // Row 0: Header row (should not be filtered)
        // Row 1: A=Active, B=20
        // Row 2: A=Pending, B=70
        // Row 3: A=Inactive, B=90

        sheet.Cells[0, 0].Value = "Status"; sheet.Cells[0, 1].Value = "Value"; // Header row
        sheet.Cells[1, 0].Value = "Active";
        sheet.Cells[1, 1].Value = 20;
        sheet.Cells[2, 0].Value = "Pending";
        sheet.Cells[2, 1].Value = 70;
        sheet.Cells[3, 0].Value = "Inactive";
        sheet.Cells[3, 1].Value = 90;

        var filter = new SheetFilter(
            new OrCriterion
            {
                Criteria = [
                    new EqualToCriterion { Column = 0, Value = "Pending" },
                    new EqualToCriterion { Column = 1, Value = 90 }
                ]
            },
            RangeRef.Parse("A1:B4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // A=Active, B=20 — doesn't match either
        Assert.False(sheet.Rows.IsHidden(2)); // A=Pending — matches
        Assert.False(sheet.Rows.IsHidden(3)); // B=90 — matches
    }

    [Fact]
    public void Should_FilterWithAndCriterion()
    {
        var sheet = new Worksheet(4, 2);

        sheet.Cells[0, 0].Value = "Status"; sheet.Cells[0, 1].Value = "Value"; // Header row
        sheet.Cells[1, 0].Value = "Active"; sheet.Cells[1, 1].Value = 85;
        sheet.Cells[2, 0].Value = "Active"; sheet.Cells[2, 1].Value = 60;
        sheet.Cells[3, 0].Value = "Inactive"; sheet.Cells[3, 1].Value = 90;

        var filter = new SheetFilter(
            new AndCriterion
            {
                Criteria = [
                    new EqualToCriterion { Column = 0, Value = "Active" },
                    new EqualToCriterion { Column = 1, Value = 85 }
                ]
            },
            RangeRef.Parse("A1:B4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // Matches both
        Assert.True(sheet.Rows.IsHidden(2));  // B too low
        Assert.True(sheet.Rows.IsHidden(3));  // Not Active
    }

    [Fact]
    public void Should_FilterWithNestedOrInAndCriterion()
    {
        var sheet = new Worksheet(5, 2);

        sheet.Cells[0, 0].Value = "Status"; sheet.Cells[0, 1].Value = "Value"; // Header row
        sheet.Cells[1, 0].Value = "Active"; sheet.Cells[1, 1].Value = 90;
        sheet.Cells[2, 0].Value = "Pending"; sheet.Cells[2, 1].Value = 45;
        sheet.Cells[3, 0].Value = "Pending"; sheet.Cells[3, 1].Value = 95;
        sheet.Cells[4, 0].Value = "Inactive"; sheet.Cells[4, 1].Value = 100;

        var filter = new SheetFilter(
            new AndCriterion
            {
                Criteria = [
                    new OrCriterion {
                        Criteria = [
                            new EqualToCriterion { Column = 0, Value = "Active" },
                            new EqualToCriterion { Column = 0, Value = "Pending" }
                        ]
                    },
                    new GreaterThanCriterion {
                        Column = 1, Value = 80
                    }
                ]
            },
            RangeRef.Parse("A1:B5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // Active + 90
        Assert.True(sheet.Rows.IsHidden(2));  // Pending + 45 (too low)
        Assert.False(sheet.Rows.IsHidden(3)); // Pending + 95
        Assert.True(sheet.Rows.IsHidden(4));  // Inactive
    }

    [Fact]
    public void Should_FilterWithInListCriterion()
    {
        sheet.Cells[0, 0].Value = "Fruit"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "Cherry";
        sheet.Cells[4, 0].Value = "Date";

        var filter = new SheetFilter(
            new InListCriterion { Column = 0, Values = ["Apple", "Cherry"] },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // Apple - matches
        Assert.True(sheet.Rows.IsHidden(2));  // Banana - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // Cherry - matches
        Assert.True(sheet.Rows.IsHidden(4));  // Date - doesn't match
    }

    [Fact]
    public void Should_FilterWithInListCriterionForNumbers()
    {
        sheet.Cells[0, 0].Value = "Number"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = 10;
        sheet.Cells[2, 0].Value = 20;
        sheet.Cells[3, 0].Value = 30;
        sheet.Cells[4, 0].Value = 40;

        var filter = new SheetFilter(
            new InListCriterion { Column = 0, Values = [10, 30, 50] },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // 10 - matches
        Assert.True(sheet.Rows.IsHidden(2));  // 20 - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // 30 - matches
        Assert.True(sheet.Rows.IsHidden(4));  // 40 - doesn't match
    }

    [Fact]
    public void Should_FilterWithInListCriterionForMixedTypes()
    {
        sheet.Cells[0, 0].Value = "10";    // string
        sheet.Cells[1, 0].Value = 20;      // number
        sheet.Cells[2, 0].Value = "30.0";  // string
        sheet.Cells[3, 0].Value = 40;      // number

        var filter = new SheetFilter(
            new InListCriterion { Column = 0, Values = [10, 30, "20"] },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "10" matches 10 (numeric coercion)
        Assert.False(sheet.Rows.IsHidden(1)); // 20 matches "20" (numeric coercion)
        Assert.False(sheet.Rows.IsHidden(2)); // "30.0" matches 30 (numeric coercion)
        Assert.True(sheet.Rows.IsHidden(3));  // 40 - doesn't match
    }

    [Fact]
    public void Should_FilterWithInListCriterionForNullValues()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = null;
        sheet.Cells[2, 0].Value = "Cherry";

        var filter = new SheetFilter(
            new InListCriterion { Column = 0, Values = ["Apple", null, "Cherry"] },
            RangeRef.Parse("A1:A3")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Apple - matches
        Assert.False(sheet.Rows.IsHidden(1)); // null - matches
        Assert.False(sheet.Rows.IsHidden(2)); // Cherry - matches
    }

    [Fact]
    public void Should_FilterWithInListCriterionForEmptyList()
    {
        sheet.Cells[0, 0].Value = "Fruit"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "Cherry";

        var filter = new SheetFilter(
            new InListCriterion { Column = 0, Values = [] },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // No matches in empty list
        Assert.True(sheet.Rows.IsHidden(2));  // No matches in empty list
        Assert.True(sheet.Rows.IsHidden(3));  // No matches in empty list
    }

    [Fact]
    public void Should_FilterWithInListCriterionInComplexFilter()
    {
        var sheet = new Worksheet(6, 2);

        sheet.Cells[1, 0].Value = "Active"; sheet.Cells[1, 1].Value = 90;
        sheet.Cells[2, 0].Value = "Pending"; sheet.Cells[2, 1].Value = 45;
        sheet.Cells[3, 0].Value = "Inactive"; sheet.Cells[3, 1].Value = 95;
        sheet.Cells[4, 0].Value = "Suspended"; sheet.Cells[4, 1].Value = 100;
        sheet.Cells[5, 0].Value = "Active"; sheet.Cells[5, 1].Value = 30;

        var filter = new SheetFilter(
            new AndCriterion
            {
                Criteria = [
                    new InListCriterion {
                        Column = 0,
                        Values = ["Active", "Pending", "Suspended"]
                    },
                    new GreaterThanCriterion {
                        Column = 1, Value = 50
                    }
                ]
            },
            RangeRef.Parse("A2:B6")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(1)); // Active + 90 - matches both
        Assert.True(sheet.Rows.IsHidden(2));  // Pending + 45 - matches status but not value (should be hidden)
        Assert.True(sheet.Rows.IsHidden(3));  // Inactive + 95 - doesn't match status
        Assert.False(sheet.Rows.IsHidden(4)); // Suspended + 100 - matches both
        Assert.True(sheet.Rows.IsHidden(5));  // Active + 30 - matches status but not value
    }

    [Fact]
    public void Should_FilterWithIsNullCriterion()
    {
        sheet.Cells[0, 0].Value = "Value"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = null;
        sheet.Cells[2, 0].Value = "Apple";
        sheet.Cells[3, 0].Value = 10;
        sheet.Cells[4, 0].Value = null;

        var filter = new SheetFilter(
            new IsNullCriterion { Column = 0 },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // null - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "Apple" - doesn't match
        Assert.True(sheet.Rows.IsHidden(3));  // 10 - doesn't match
        Assert.False(sheet.Rows.IsHidden(4)); // null - matches
    }

    [Fact]
    public void Should_RemoveFilter()
    {
        sheet.Cells[0, 0].Value = "Header"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "A";
        sheet.Cells[2, 0].Value = "B";
        sheet.Cells[3, 0].Value = "A";

        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A4")
        );

        // Add filter
        sheet.AddFilter(filter);

        // Verify filter is applied
        Assert.Single(sheet.Filters);
        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // "A" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "B" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "A" - matches

        // Remove filter
        var removed = sheet.RemoveFilter(filter);

        // Verify filter is removed
        Assert.True(removed);
        Assert.Empty(sheet.Filters);
        Assert.False(sheet.Rows.IsHidden(0));
        Assert.False(sheet.Rows.IsHidden(1));
        Assert.False(sheet.Rows.IsHidden(2));
        Assert.False(sheet.Rows.IsHidden(3));
    }

    [Fact]
    public void Should_RemoveFilterAt()
    {
        sheet.Cells[0, 0].Value = "A";
        sheet.Cells[1, 0].Value = "B";
        sheet.Cells[2, 0].Value = "A";

        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A3")
        );

        // Add filter
        sheet.AddFilter(filter);

        // Verify filter is applied
        Assert.Single(sheet.Filters);
        Assert.False(sheet.Rows.IsHidden(0));
        Assert.True(sheet.Rows.IsHidden(1));
        Assert.False(sheet.Rows.IsHidden(2));

        // Remove filter at index 0
        sheet.RemoveFilterAt(0);

        // Verify filter is removed
        Assert.Empty(sheet.Filters);
        Assert.False(sheet.Rows.IsHidden(0));
        Assert.False(sheet.Rows.IsHidden(1));
        Assert.False(sheet.Rows.IsHidden(2));
    }

    [Fact]
    public void Should_RemoveFilterReturnFalseForNonExistentFilter()
    {
        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A3")
        );

        // Try to remove filter that was never added
        var removed = sheet.RemoveFilter(filter);

        // Should return false
        Assert.False(removed);
        Assert.Empty(sheet.Filters);
    }

    [Fact]
    public void Should_RemoveFilterAtThrowForInvalidIndex()
    {
        // Try to remove filter at invalid index
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.RemoveFilterAt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.RemoveFilterAt(-1));
    }

    [Fact]
    public void Should_RemoveFilterAtThrowForNullFilter()
    {
        Assert.Throws<ArgumentNullException>(() => sheet.RemoveFilter(null!));
    }

    [Fact]
    public void Should_ApplyFiltersShowHiddenRowsWhenFilterRemoved()
    {
        sheet.Cells[0, 0].Value = "A";
        sheet.Cells[1, 0].Value = "B";
        sheet.Cells[2, 0].Value = "A";

        var filter = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A3")
        );

        // Add filter
        sheet.AddFilter(filter);

        // Verify rows are hidden
        Assert.True(sheet.Rows.IsHidden(1)); // "B" doesn't match

        // Remove filter
        sheet.RemoveFilter(filter);

        // Verify all rows are now visible
        Assert.False(sheet.Rows.IsHidden(0));
        Assert.False(sheet.Rows.IsHidden(1));
        Assert.False(sheet.Rows.IsHidden(2));
    }

    [Fact]
    public void Should_HandleMultipleFiltersWithRemove()
    {
        sheet.Cells[0, 0].Value = "Letter"; sheet.Cells[0, 1].Value = "Number"; // Header row
        sheet.Cells[1, 0].Value = "A"; sheet.Cells[1, 1].Value = 10;
        sheet.Cells[2, 0].Value = "B"; sheet.Cells[2, 1].Value = 20;
        sheet.Cells[3, 0].Value = "A"; sheet.Cells[3, 1].Value = 30;

        var filter1 = new SheetFilter(
            new EqualToCriterion { Column = 0, Value = "A" },
            RangeRef.Parse("A1:A4")
        );

        var filter2 = new SheetFilter(
            new GreaterThanCriterion { Column = 1, Value = 15 },
            RangeRef.Parse("B1:B4")
        );

        // Add both filters
        sheet.AddFilter(filter1);
        sheet.AddFilter(filter2);

        // Verify both filters are applied
        Assert.Equal(2, sheet.Filters.Count);
        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // A=10 matches first filter but not second (10 <= 15)
        Assert.True(sheet.Rows.IsHidden(2));  // B=20 matches second filter but not first
        Assert.False(sheet.Rows.IsHidden(3)); // A=30 matches both filters

        // Remove first filter using the same instance
        var removed = sheet.RemoveFilter(filter1);
        Assert.True(removed);

        // Verify only second filter remains
        Assert.Single(sheet.Filters);
        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1)); // A=10 doesn't match second filter (10 <= 15)
        Assert.False(sheet.Rows.IsHidden(2)); // B=20 matches second filter (20 > 15)
        Assert.False(sheet.Rows.IsHidden(3)); // A=30 matches second filter (30 > 15)

        // Remove second filter using the same instance
        removed = sheet.RemoveFilter(filter2);
        Assert.True(removed);

        // Verify no filters remain
        Assert.Empty(sheet.Filters);
        Assert.False(sheet.Rows.IsHidden(0));
        Assert.False(sheet.Rows.IsHidden(1));
        Assert.False(sheet.Rows.IsHidden(2));
        Assert.False(sheet.Rows.IsHidden(3));
    }

    [Fact]
    public void Should_FilterWithLessThanCriterion()
    {
        sheet.Cells[0, 0].Value = "Number"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = 10;
        sheet.Cells[2, 0].Value = 20;
        sheet.Cells[3, 0].Value = 30;
        sheet.Cells[4, 0].Value = 40;

        var filter = new SheetFilter(
            new LessThanCriterion { Column = 0, Value = 25 },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // 10 < 25 - matches
        Assert.False(sheet.Rows.IsHidden(2)); // 20 < 25 - matches
        Assert.True(sheet.Rows.IsHidden(3));  // 30 >= 25 - doesn't match
        Assert.True(sheet.Rows.IsHidden(4));  // 40 >= 25 - doesn't match
    }

    [Fact]
    public void Should_FilterWithLessThanCriterionForMixedTypes()
    {
        sheet.Cells[0, 0].Value = "10";    // string
        sheet.Cells[1, 0].Value = 20;      // number
        sheet.Cells[2, 0].Value = "30.0";  // string
        sheet.Cells[3, 0].Value = 40;      // number

        var filter = new SheetFilter(
            new LessThanCriterion { Column = 0, Value = 25 },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "10" < 25 - matches
        Assert.False(sheet.Rows.IsHidden(1)); // 20 < 25 - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "30.0" >= 25 - doesn't match
        Assert.True(sheet.Rows.IsHidden(3));  // 40 >= 25 - doesn't match
    }

    [Fact]
    public void Should_FilterWithLessThanCriterionForNonNumericValues()
    {
        sheet.Cells[0, 0].Value = "Value"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = 10;

        var filter = new SheetFilter(
            new LessThanCriterion { Column = 0, Value = 20 },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "Apple" - not numeric, doesn't match
        Assert.True(sheet.Rows.IsHidden(2));  // "Banana" - not numeric, doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // 10 < 20 - matches
    }

    [Fact]
    public void Should_FilterWithGreaterThanOrEqualCriterion()
    {
        sheet.Cells[0, 0].Value = "Number"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = 10;
        sheet.Cells[2, 0].Value = 20;
        sheet.Cells[3, 0].Value = 30;
        sheet.Cells[4, 0].Value = 40;

        var filter = new SheetFilter(
            new GreaterThanOrEqualCriterion { Column = 0, Value = 25 },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // 10 < 25 - doesn't match
        Assert.True(sheet.Rows.IsHidden(2));  // 20 < 25 - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // 30 >= 25 - matches
        Assert.False(sheet.Rows.IsHidden(4)); // 40 >= 25 - matches
    }

    [Fact]
    public void Should_FilterWithGreaterThanOrEqualCriterionForExactMatch()
    {
        sheet.Cells[0, 0].Value = "Number"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = 10;
        sheet.Cells[2, 0].Value = 25;
        sheet.Cells[3, 0].Value = 30;

        var filter = new SheetFilter(
            new GreaterThanOrEqualCriterion { Column = 0, Value = 25 },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // 10 < 25 - doesn't match
        Assert.False(sheet.Rows.IsHidden(2)); // 25 >= 25 - matches (exact)
        Assert.False(sheet.Rows.IsHidden(3)); // 30 >= 25 - matches
    }

    [Fact]
    public void Should_FilterWithLessThanOrEqualCriterion()
    {
        sheet.Cells[0, 0].Value = 10;
        sheet.Cells[1, 0].Value = 20;
        sheet.Cells[2, 0].Value = 30;
        sheet.Cells[3, 0].Value = 40;

        var filter = new SheetFilter(
            new LessThanOrEqualCriterion { Column = 0, Value = 25 },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // 10 <= 25 - matches
        Assert.False(sheet.Rows.IsHidden(1)); // 20 <= 25 - matches
        Assert.True(sheet.Rows.IsHidden(2));  // 30 > 25 - doesn't match
        Assert.True(sheet.Rows.IsHidden(3));  // 40 > 25 - doesn't match
    }

    [Fact]
    public void Should_FilterWithLessThanOrEqualCriterionForExactMatch()
    {
        sheet.Cells[0, 0].Value = 10;
        sheet.Cells[1, 0].Value = 25;
        sheet.Cells[2, 0].Value = 30;

        var filter = new SheetFilter(
            new LessThanOrEqualCriterion { Column = 0, Value = 25 },
            RangeRef.Parse("A1:A3")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // 10 <= 25 - matches
        Assert.False(sheet.Rows.IsHidden(1)); // 25 <= 25 - matches (exact)
        Assert.True(sheet.Rows.IsHidden(2));  // 30 > 25 - doesn't match
    }

    [Fact]
    public void Should_FilterWithNotEqualToCriterion()
    {
        sheet.Cells[0, 0].Value = "Fruit"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "Apple";
        sheet.Cells[4, 0].Value = "Cherry";

        var filter = new SheetFilter(
            new NotEqualToCriterion { Column = 0, Value = "Apple" },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "Apple" == "Apple" - doesn't match
        Assert.False(sheet.Rows.IsHidden(2)); // "Banana" != "Apple" - matches
        Assert.True(sheet.Rows.IsHidden(3));  // "Apple" == "Apple" - doesn't match
        Assert.False(sheet.Rows.IsHidden(4)); // "Cherry" != "Apple" - matches
    }

    [Fact]
    public void Should_FilterWithNotEqualToCriterionForNumbers()
    {
        sheet.Cells[0, 0].Value = "Number"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = 10;
        sheet.Cells[2, 0].Value = 20;
        sheet.Cells[3, 0].Value = 10;
        sheet.Cells[4, 0].Value = 30;

        var filter = new SheetFilter(
            new NotEqualToCriterion { Column = 0, Value = 10 },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // 10 == 10 - doesn't match
        Assert.False(sheet.Rows.IsHidden(2)); // 20 != 10 - matches
        Assert.True(sheet.Rows.IsHidden(3));  // 10 == 10 - doesn't match
        Assert.False(sheet.Rows.IsHidden(4)); // 30 != 10 - matches
    }

    [Fact]
    public void Should_FilterWithNotEqualToCriterionForMixedTypes()
    {
        sheet.Cells[0, 0].Value = "Value"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "10";    // string
        sheet.Cells[2, 0].Value = 20;      // number
        sheet.Cells[3, 0].Value = "10.0";  // string
        sheet.Cells[4, 0].Value = 40;      // number

        var filter = new SheetFilter(
            new NotEqualToCriterion { Column = 0, Value = 10 },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "10" == 10 (numeric coercion) - doesn't match
        Assert.False(sheet.Rows.IsHidden(2)); // 20 != 10 - matches
        Assert.True(sheet.Rows.IsHidden(3));  // "10.0" == 10 (numeric coercion) - doesn't match
        Assert.False(sheet.Rows.IsHidden(4)); // 40 != 10 - matches
    }

    [Fact]
    public void Should_FilterWithNotEqualToCriterionForNonNumericStrings()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = "Banana";
        sheet.Cells[2, 0].Value = 10;

        var filter = new SheetFilter(
            new NotEqualToCriterion { Column = 0, Value = 10 },
            RangeRef.Parse("A1:A3")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "Apple" != 10 - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "Banana" != 10 - matches
        Assert.True(sheet.Rows.IsHidden(2));  // 10 == 10 - doesn't match
    }

    [Fact]
    public void Should_FilterWithNotEqualToCriterionForNullValues()
    {
        sheet.Cells[0, 0].Value = "Value"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = null;
        sheet.Cells[2, 0].Value = "Apple";
        sheet.Cells[3, 0].Value = null;

        var filter = new SheetFilter(
            new NotEqualToCriterion { Column = 0, Value = "Apple" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // null != "Apple" but null handling returns false
        Assert.True(sheet.Rows.IsHidden(2));  // "Apple" == "Apple" - doesn't match
        Assert.True(sheet.Rows.IsHidden(3));  // null != "Apple" but null handling returns false
    }

    [Fact]
    public void Should_FilterWithComplexCombinationOfNewCriteria()
    {
        var sheet = new Worksheet(6, 2);

        sheet.Cells[1, 0].Value = "Active"; sheet.Cells[1, 1].Value = 85;
        sheet.Cells[2, 0].Value = "Pending"; sheet.Cells[2, 1].Value = 60;
        sheet.Cells[3, 0].Value = "Inactive"; sheet.Cells[3, 1].Value = 90;
        sheet.Cells[4, 0].Value = "Suspended"; sheet.Cells[4, 1].Value = 45;
        sheet.Cells[5, 0].Value = "Active"; sheet.Cells[5, 1].Value = 95;

        var filter = new SheetFilter(
            new AndCriterion
            {
                Criteria = [
                    new OrCriterion {
                        Criteria = [
                            new EqualToCriterion { Column = 0, Value = "Active" },
                            new NotEqualToCriterion { Column = 0, Value = "Inactive" }
                        ]
                    },
                    new AndCriterion {
                        Criteria = [
                            new GreaterThanOrEqualCriterion { Column = 1, Value = 50 },
                            new LessThanOrEqualCriterion { Column = 1, Value = 90 }
                        ]
                    }
                ]
            },
            RangeRef.Parse("A2:B6")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(1)); // Active + 85 - matches both criteria
        Assert.False(sheet.Rows.IsHidden(2)); // Pending + 60 - matches both criteria
        Assert.True(sheet.Rows.IsHidden(3));  // Inactive + 90 - doesn't match first criterion
        Assert.True(sheet.Rows.IsHidden(4));  // Suspended + 45 - doesn't match second criterion
        Assert.True(sheet.Rows.IsHidden(5));  // Active + 95 - doesn't match second criterion
    }

    [Fact]
    public void Should_FilterWithStartsWithCriterion()
    {
        sheet.Cells[0, 0].Value = "Word"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Application";
        sheet.Cells[3, 0].Value = "Banana";
        sheet.Cells[4, 0].Value = "App";

        var filter = new SheetFilter(
            new StartsWithCriterion { Column = 0, Value = "App" },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.False(sheet.Rows.IsHidden(1)); // "Apple" starts with "App" - matches
        Assert.False(sheet.Rows.IsHidden(2)); // "Application" starts with "App" - matches
        Assert.True(sheet.Rows.IsHidden(3));  // "Banana" doesn't start with "App" - doesn't match
        Assert.False(sheet.Rows.IsHidden(4)); // "App" starts with "App" - matches
    }

    [Fact]
    public void Should_FilterWithStartsWithCriterionForNumbers()
    {
        sheet.Cells[0, 0].Value = 123;
        sheet.Cells[1, 0].Value = 1234;
        sheet.Cells[2, 0].Value = 234;
        sheet.Cells[3, 0].Value = 12;

        var filter = new SheetFilter(
            new StartsWithCriterion { Column = 0, Value = "12" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "123" starts with "12" - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "1234" starts with "12" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "234" doesn't start with "12" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "12" starts with "12" - matches
    }

    [Fact]
    public void Should_FilterWithStartsWithCriterionCaseInsensitive()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = "apple";
        sheet.Cells[2, 0].Value = "APPLE";
        sheet.Cells[3, 0].Value = "Banana";

        var filter = new SheetFilter(
            new StartsWithCriterion { Column = 0, Value = "app" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "Apple" starts with "app" (case insensitive) - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "apple" starts with "app" - matches
        Assert.False(sheet.Rows.IsHidden(2)); // "APPLE" starts with "app" (case insensitive) - matches
        Assert.True(sheet.Rows.IsHidden(3));  // "Banana" doesn't start with "app" - doesn't match
    }

    [Fact]
    public void Should_FilterWithDoesNotStartWithCriterion()
    {
        sheet.Cells[0, 0].Value = "Word"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Application";
        sheet.Cells[3, 0].Value = "Banana";
        sheet.Cells[4, 0].Value = "App";

        var filter = new SheetFilter(
            new DoesNotStartWithCriterion { Column = 0, Value = "App" },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "Apple" starts with "App" - doesn't match
        Assert.True(sheet.Rows.IsHidden(2));  // "Application" starts with "App" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "Banana" doesn't start with "App" - matches
        Assert.True(sheet.Rows.IsHidden(4));  // "App" starts with "App" - doesn't match
    }

    [Fact]
    public void Should_FilterWithEndsWithCriterion()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = "Pineapple";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "Ple";

        var filter = new SheetFilter(
            new EndsWithCriterion { Column = 0, Value = "ple" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "Apple" ends with "ple" - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "Pineapple" ends with "ple" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "Banana" doesn't end with "ple" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "Ple" ends with "ple" - matches
    }

    [Fact]
    public void Should_FilterWithEndsWithCriterionForNumbers()
    {
        sheet.Cells[0, 0].Value = 123;
        sheet.Cells[1, 0].Value = 234;
        sheet.Cells[2, 0].Value = 345;
        sheet.Cells[3, 0].Value = 23;

        var filter = new SheetFilter(
            new EndsWithCriterion { Column = 0, Value = "23" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "123" ends with "23" - matches
        Assert.True(sheet.Rows.IsHidden(1));  // "234" ends with "34", not "23" - doesn't match
        Assert.True(sheet.Rows.IsHidden(2));  // "345" doesn't end with "23" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "23" ends with "23" - matches
    }

    [Fact]
    public void Should_FilterWithEndsWithCriterionCaseInsensitive()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = "PINEAPPLE";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "PLE";

        var filter = new SheetFilter(
            new EndsWithCriterion { Column = 0, Value = "PLE" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "Apple" ends with "PLE" (case insensitive) - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "PINEAPPLE" ends with "PLE" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "Banana" doesn't end with "PLE" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "PLE" ends with "PLE" - matches
    }

    [Fact]
    public void Should_FilterWithDoesNotEndWithCriterion()
    {
        sheet.Cells[0, 0].Value = "Word"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Pineapple";
        sheet.Cells[3, 0].Value = "Banana";
        sheet.Cells[4, 0].Value = "Ple";

        var filter = new SheetFilter(
            new DoesNotEndWithCriterion { Column = 0, Value = "ple" },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "Apple" ends with "ple" - doesn't match
        Assert.True(sheet.Rows.IsHidden(2));  // "Pineapple" ends with "ple" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "Banana" doesn't end with "ple" - matches
        Assert.True(sheet.Rows.IsHidden(4));  // "Ple" ends with "ple" - doesn't match
    }

    [Fact]
    public void Should_FilterWithContainsCriterion()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = "Pineapple";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "Application";

        var filter = new SheetFilter(
            new ContainsCriterion { Column = 0, Value = "app" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "Apple" contains "app" - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "Pineapple" contains "app" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "Banana" doesn't contain "app" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "Application" contains "app" - matches
    }

    [Fact]
    public void Should_FilterWithContainsCriterionForNumbers()
    {
        sheet.Cells[0, 0].Value = 123;
        sheet.Cells[1, 0].Value = 234;
        sheet.Cells[2, 0].Value = 345;
        sheet.Cells[3, 0].Value = 1234;

        var filter = new SheetFilter(
            new ContainsCriterion { Column = 0, Value = "23" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "123" contains "23" - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "234" contains "23" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "345" doesn't contain "23" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "1234" contains "23" - matches
    }

    [Fact]
    public void Should_FilterWithContainsCriterionCaseInsensitive()
    {
        sheet.Cells[0, 0].Value = "Apple";
        sheet.Cells[1, 0].Value = "PINEAPPLE";
        sheet.Cells[2, 0].Value = "Banana";
        sheet.Cells[3, 0].Value = "Application";

        var filter = new SheetFilter(
            new ContainsCriterion { Column = 0, Value = "APP" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // "Apple" contains "APP" (case insensitive) - matches
        Assert.False(sheet.Rows.IsHidden(1)); // "PINEAPPLE" contains "APP" - matches
        Assert.True(sheet.Rows.IsHidden(2));  // "Banana" doesn't contain "APP" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "Application" contains "APP" (case insensitive) - matches
    }

    [Fact]
    public void Should_FilterWithDoesNotContainCriterion()
    {
        sheet.Cells[0, 0].Value = "Word"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = "Apple";
        sheet.Cells[2, 0].Value = "Pineapple";
        sheet.Cells[3, 0].Value = "Banana";
        sheet.Cells[4, 0].Value = "Application";

        var filter = new SheetFilter(
            new DoesNotContainCriterion { Column = 0, Value = "app" },
            RangeRef.Parse("A1:A5")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // "Apple" contains "app" - doesn't match
        Assert.True(sheet.Rows.IsHidden(2));  // "Pineapple" contains "app" - doesn't match
        Assert.False(sheet.Rows.IsHidden(3)); // "Banana" doesn't contain "app" - matches
        Assert.True(sheet.Rows.IsHidden(4));  // "Application" contains "app" - doesn't match
    }

    [Fact]
    public void Should_FilterWithStringCriteriaForNullValues()
    {
        sheet.Cells[0, 0].Value = "Value"; // Header row (should not be filtered)
        sheet.Cells[1, 0].Value = null;
        sheet.Cells[2, 0].Value = "Apple";
        sheet.Cells[3, 0].Value = null;

        var filter = new SheetFilter(
            new StartsWithCriterion { Column = 0, Value = "App" },
            RangeRef.Parse("A1:A4")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(0)); // Header row should remain visible
        Assert.True(sheet.Rows.IsHidden(1));  // null - doesn't match
        Assert.False(sheet.Rows.IsHidden(2)); // "Apple" starts with "App" - matches
        Assert.True(sheet.Rows.IsHidden(3));  // null - doesn't match
    }

    [Fact]
    public void Should_FilterWithComplexStringCriteriaCombination()
    {
        var sheet = new Worksheet(6, 2);

        sheet.Cells[1, 0].Value = "Apple"; sheet.Cells[1, 1].Value = "Red";
        sheet.Cells[2, 0].Value = "Banana"; sheet.Cells[2, 1].Value = "Yellow";
        sheet.Cells[3, 0].Value = "Pineapple"; sheet.Cells[3, 1].Value = "Yellow";
        sheet.Cells[4, 0].Value = "Orange"; sheet.Cells[4, 1].Value = "Orange";
        sheet.Cells[5, 0].Value = "Grape"; sheet.Cells[5, 1].Value = "Purple";

        var filter = new SheetFilter(
            new AndCriterion
            {
                Criteria = [
                    new OrCriterion {
                        Criteria = [
                            new StartsWithCriterion { Column = 0, Value = "A" },
                            new EndsWithCriterion { Column = 0, Value = "e" }
                        ]
                    },
                    new ContainsCriterion { Column = 1, Value = "e" }
                ]
            },
            RangeRef.Parse("A2:B6")
        );
        sheet.AddFilter(filter);

        Assert.False(sheet.Rows.IsHidden(1)); // Apple + Red (starts with A, contains e) - matches both
        Assert.True(sheet.Rows.IsHidden(2));  // Banana + Yellow (ends with a, not e, but color contains e) - doesn't match first criterion
        Assert.False(sheet.Rows.IsHidden(3)); // Pineapple + Yellow (ends with e, color contains e) - matches both
        Assert.False(sheet.Rows.IsHidden(4)); // Orange + Orange (ends with e, contains e) - matches both
        Assert.False(sheet.Rows.IsHidden(5)); // Grape + Purple (ends with e, color contains e) - matches both
    }

    [Fact]
    public void Should_FilterWithInListCriterionByValueBlankAndDate()
    {
        object[] values = [1, "001", "a", "A", "", "  ", null, new DateTime(2026, 1, 2, 3, 4, 5), 46025, 46024, "NaN"];
        var sheet = new Worksheet(values.Length + 1, 1);

        for (var i = 0; i < values.Length; i++)
        {
            sheet.Cells[i + 1, 0].Data = values[i] is string text ? CellData.FromString(text) : new CellData(values[i]);
        }

        sheet.Cells[9, 0].Format = new Format { NumberFormat = "yyyy-mm-dd" };

        (InListCriterion Criterion, int[] Rows)[] cases =
        [
            (new() { Values = [1] }, [1, 2]),
            (new() { Values = ["001"] }, [2]),
            (new() { Values = ["a"] }, [3, 4]),
            (new() { Values = [""] }, [5]),
            (new() { Values = [null] }, [5, 6, 7]),
            (new() { Values = ["NaN"] }, [11]),
            (new() { Values = [double.NaN] }, []),
            (new() { Values = [46024] }, [10]),
            (new() { Values = [46025] }, [9]),
            (new() { Values = [new DateTime(2026, 1, 2)] }, []),
            (new() { Values = [new DateTime(2026, 1, 2, 3, 4, 5, 400)] }, [8]),
            (new() { Values = [new DateTime(2026, 1, 3)] }, [9]),
            (new() { DateGroups = [new() { Year = 2026 }] }, [8, 9]),
            (new() { DateGroups = [new() { Year = 2026, Day = 2 }] }, [8]),
            (new() { Values = ["a", null], DateGroups = [new() { Year = 2025 }, new() { Year = 2026, Month = 1, Day = 3 }] }, [3, 4, 5, 6, 7, 9]),
        ];

        foreach (var (criterion, rows) in cases)
        {
            sheet.AddFilter(new SheetFilter(criterion, new RangeRef(new CellRef(0, 0), new CellRef(values.Length, 0))));

            Assert.Equal(rows, Enumerable.Range(1, values.Length).Where(row => !sheet.Rows.IsHidden(row)));
        }

        Assert.False(new InListCriterion { Values = [""] }.Matches(null));
    }

    [Fact]
    public void Should_UseTheCurrentValuesOfInListCriterionWhenAppliedAgain()
    {
        sheet.Cells[1, 0].Value = "a";
        sheet.Cells[2, 0].Value = "b";
        var list = new InListCriterion { Column = 0, Values = ["a"] };

        foreach (var criterion in new FilterCriterion[] { list, new AndCriterion { Criteria = [list] }, new OrCriterion { Criteria = [list] } })
        {
            list.Values[0] = "a";
            sheet.AddFilter(new SheetFilter(criterion, RangeRef.Parse("A1:A3")));
            Assert.False(sheet.Rows.IsHidden(1));

            list.Values[0] = "b";
            sheet.AddFilter(new SheetFilter(criterion, RangeRef.Parse("A1:A3")));
            Assert.True(sheet.Rows.IsHidden(1));
            Assert.False(sheet.Rows.IsHidden(2));
        }
    }

    [Fact]
    public void Should_FilterWithTopFilterCriterionInAndCriterion()
    {
        for (var row = 1; row <= 4; row++)
        {
            sheet.Cells[row, 0].Value = row;
            sheet.Cells[row, 1].Value = row == 4 ? "b" : "a";
        }

        sheet.AddFilter(new SheetFilter(
            new AndCriterion { Criteria = [new TopFilterCriterion { Column = 0, Count = 2 }, new EqualToCriterion { Column = 1, Value = "a" }] },
            RangeRef.Parse("A1:B5")));

        Assert.Equal([3], Enumerable.Range(1, 4).Where(row => !sheet.Rows.IsHidden(row)));
    }
}
