namespace Forma.Blazor.Components.Collections;

/// <summary>A run of a long collection's items: its key, the index of its first item and how many it holds.</summary>
/// <param name="Key">The key the run is drawn under: the first run's own, or the key of the item it starts at.</param>
/// <param name="Start">The index of the run's first item.</param>
/// <param name="Count">How many items the run holds.</param>
/// <remarks>
/// An item starts a run where its key's hash falls on one value in <see cref="BoundaryOdds"/>, once the run before it holds
/// <see cref="MinCount"/> items, or where that run has reached <see cref="MaxCount"/>; runs hold about eighty items on average and
/// never more than the maximum, and keys whose hashes are alike still split into runs of the minimum or the maximum. The boundary
/// rests on the item's own key, so adding or removing an item moves no other item to another run, unless it brings a run's count
/// across the minimum or the maximum at the item starting the next. A key that already started a run starts no other, so keys that
/// repeat leave every run a key of its own.
/// </remarks>
internal readonly record struct ItemRun(object? Key, int Start, int Count)
{
    /// <summary>The fewest items a run holds before an item's key can start another.</summary>
    public const int MinCount = 16;

    /// <summary>The most items a run holds; a collection no longer than this draws in one run.</summary>
    public const int MaxCount = 192;

    /// <summary>One in how many keys starts a run, once the run before it holds the minimum.</summary>
    public const int BoundaryOdds = 64;

    // The key of the first run, which starts at the collection's first item whatever that item is.
    private static readonly object FirstKey = new();

    /// <summary>Splits <paramref name="items"/> into runs.</summary>
    /// <typeparam name="TItem">The item the collection holds.</typeparam>
    /// <param name="items">The items, in the order they stand.</param>
    /// <param name="itemKey">The stable key of an item, unique among the items.</param>
    /// <returns>The runs, in order, together holding every item once.</returns>
    public static IReadOnlyList<ItemRun> Split<TItem>(IReadOnlyList<TItem> items, Func<TItem, object> itemKey)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(itemKey);

        if (items.Count == 0)
        {
            return [];
        }

        if (items.Count <= MaxCount)
        {
            return [new ItemRun(FirstKey, 0, items.Count)];
        }

        var runs = new List<ItemRun>((items.Count / BoundaryOdds) + 1);
        var runKeys = new HashSet<object>();
        object? runKey = FirstKey;
        var start = 0;

        for (var index = start + MinCount; index < items.Count; index++)
        {
            var count = index - start;
            var key = itemKey(items[index]);
            var isRepeated = key is not null && runKeys.Contains(key);

            if (count >= MaxCount || (!isRepeated && IsBoundary(key)))
            {
                runs.Add(new ItemRun(runKey, start, count));
                runKey = isRepeated ? new RepeatedKey(key!, runs.Count) : key;

                if (key is not null)
                {
                    runKeys.Add(key);
                }

                start = index;
                index += MinCount - 1;
            }
        }

        runs.Add(new ItemRun(runKey, start, items.Count - start));

        return runs;
    }

    // Whether the key's hash falls on the boundary, its bits spread by Fibonacci hashing so that sequential keys spread too.
    private static bool IsBoundary(object? key)
        => unchecked((uint)(key?.GetHashCode() ?? 0) * 0x9E3779B9u) < uint.MaxValue / BoundaryOdds;

    // The key of a run its maximum started at an item whose key already started another.
    private sealed record RepeatedKey(object Key, int Run);
}
