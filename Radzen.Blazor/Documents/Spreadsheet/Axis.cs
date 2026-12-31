using System;
using System.Collections.Generic;
using System.Linq;

namespace Radzen.Documents.Spreadsheet;
#nullable enable

/// <summary>
/// Represents an axis in a spreadsheet, which can be used to manage the layout of rows or columns.
/// </summary>
/// <param name="size"></param>
/// <param name="count"></param>
public class Axis(double size, int count)
{
    private double size = size;
    private double originalSize = size;

    /// <summary>
    /// Gets or sets the default size, in pixels, of the items of the axis that have no size of their own.
    /// Saved as the default row height or default column width of the XLSX sheet.
    /// Setting this property triggers a change event.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or is less than 1.</exception>
    public double Size
    {
        get => size;
        set
        {
            if (!IsValidSize(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Size must be a finite number and at least 1.");
            }

            size = value;
            TriggerChange();
        }
    }

    internal static bool IsValidSize(double size) => double.IsFinite(size) && size >= 1;

    internal bool HasChangedSize => size != originalSize;

    internal void LoadSize(double value)
    {
        Size = value;
        originalSize = value;
    }

    private int count = count;

    /// <summary>
    /// Gets or sets the total number of items along this axis.
    /// Setting this property triggers a change event.
    /// </summary>
    public int Count
    {
        get => count;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Count cannot be negative.");
            }

            count = value;
            TriggerChange();
        }
    }

    /// <summary>
    /// Fires when an axis property changes (row/column hidden, shown, resized) or when an update batch completes via <see cref="EndUpdate"/>. Fires unconditionally on <c>EndUpdate</c> even if no state changed during the batch.
    /// </summary>
    public event Action? Changed;

    private Dictionary<int, double> data = [];

    private HashSet<int> hidden = [];

    private HashSet<int> autoFit = [];

    private Dictionary<int, double> automaticSizes = [];

    private bool isUpdating;

    /// <summary>
    /// Suspend updates to the axis. This is useful when making multiple changes at once to prevent unnecessary updates.
    /// </summary>
    public void BeginUpdate()
    {
        isUpdating = true;
    }

    /// <summary>
    /// Resume updates to the axis and trigger a change event.
    /// </summary>
    public void EndUpdate()
    {
        isUpdating = false;
        Changed?.Invoke();
    }

    private void TriggerChange()
    {
        if (!isUpdating)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Checks if the specified index is hidden.
    /// </summary>
    /// <param name="index"></param>
    /// <returns></returns>
    public bool IsHidden(int index)
    {
        return hidden.Contains(index);
    }

    /// <summary>
    /// Hides the specified index.
    ///</summary>

    public void Hide(int index)
    {
        if (!IsHidden(index))
        {
            hidden.Add(index);
            TriggerChange();
        }
    }

    /// <summary>
    /// Shows the specified index if it is hidden.
    /// </summary>
    public void Show(int index)
    {
        if (IsHidden(index))
        {
            hidden.Remove(index);
            TriggerChange();
        }
    }

    internal int NextVisible(int index, int direction, int fallback)
    {
        if (direction == 0)
        {
            return index;
        }

        direction = Math.Sign(direction);

        for (var i = Math.Max(0, Math.Min(Count - 1, index)); i >= 0 && i < Count; i += direction)
        {
            if (!IsHidden(i))
            {
                return i;
            }
        }

        return fallback;
    }

    /// <summary>
    /// Shows all hidden indices in the axis.
    /// </summary>
    public void ShowAll()
    {
        if (hidden.Count > 0)
        {
            hidden.Clear();
            TriggerChange();
        }
    }

    /// <summary>
    /// Checks if the size at the specified index was set by auto fit (persisted as bestFit in XLSX).
    /// </summary>
    public bool IsAutoFit(int index)
    {
        return autoFit.Contains(index);
    }

    // No change event: the flag has no visual effect, it only feeds the XLSX writer.
    internal void SetAutoFit(int index)
    {
        autoFit.Add(index);
    }

    internal void ClearAutoFit(int index)
    {
        autoFit.Remove(index);
    }

    /// <summary>
    /// Gets or sets the size of the axis at the specified index.
    /// </summary>
    public double this[int index]
    {
        get
        {
            if (data.TryGetValue(index, out var value))
            {
                return value;
            }

            return Size;
        }
        set
        {
            data[index] = value;
            TriggerChange();
        }
    }

    private int frozen;

    /// <summary>
    /// Gets or sets the number of frozen items in the axis.
    /// </summary>
    public int Frozen
    {
        get => frozen;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Frozen cannot be negative.");
            }

            frozen = value;
            TriggerChange();
        }
    }

    internal void ShiftUp(int deletedIndex, int count = 1)
    {
        int? Remap(int k) => k < deletedIndex ? k : k < deletedIndex + count ? null : k - count;

        DictionaryShift.Remap(data, Remap);
        DictionaryShift.Remap(hidden, Remap);
        DictionaryShift.Remap(autoFit, Remap);
        DictionaryShift.Remap(automaticSizes, Remap);
    }

    internal void ShiftDown(int fromIndex, int count)
    {
        int? Remap(int k) => k < fromIndex ? k : k + count;

        DictionaryShift.Remap(data, Remap);
        DictionaryShift.Remap(hidden, Remap);
        DictionaryShift.Remap(autoFit, Remap);
        DictionaryShift.Remap(automaticSizes, Remap);
    }

    internal void Move(ColumnMove move)
    {
        int? Remap(int k) => move.Map(k);

        DictionaryShift.Remap(data, Remap);
        DictionaryShift.Remap(hidden, Remap);
        DictionaryShift.Remap(autoFit, Remap);
        DictionaryShift.Remap(automaticSizes, Remap);

        TriggerChange();
    }

    internal Action Capture()
    {
        var saved = (data: data.ToArray(), hidden: hidden.ToArray(), autoFit: autoFit.ToArray(), automaticSizes: automaticSizes.ToArray());

        return () =>
        {
            data = new(saved.data);
            hidden = [.. saved.hidden];
            autoFit = [.. saved.autoFit];
            automaticSizes = new(saved.automaticSizes);

            TriggerChange();
        };
    }

    internal IEnumerable<int> GetCustomSizedIndices() => data.Keys;

    internal bool HasOwnSize(int index) => data.ContainsKey(index);

    internal void RestoreSize(int index, double size, bool isOwn)
    {
        if (isOwn)
        {
            this[index] = size;
        }
        else if (data.Remove(index))
        {
            TriggerChange();
        }
    }

    internal void SetAutomaticSize(int index, double value)
    {
        this[index] = value;
        automaticSizes[index] = value;
    }

    internal bool HasAutomaticSize(int index) => automaticSizes.TryGetValue(index, out var value) && value == this[index];

    internal IEnumerable<int> GetHiddenIndices() => hidden;

    /// <summary>
    /// Gets the total size of the axis, including all visible items, default values for hidden items, and the offset.
    /// </summary>
    public double Total
    {
        get
        {
            var total = 0d;
            var hiddenCustomCount = 0;

            foreach (var item in data)
            {
                if (!IsHidden(item.Key))
                {
                    total += item.Value;
                }
                else
                {
                    hiddenCustomCount++;
                }
            }

            return total + Size * (Count - data.Count - hidden.Count + hiddenCustomCount);
        }
    }
}
