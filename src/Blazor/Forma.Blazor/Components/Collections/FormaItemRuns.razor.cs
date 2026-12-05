namespace Forma.Blazor.Components.Collections;

using Microsoft.AspNetCore.Components;

/// <summary>A long collection drawn in full, its items in runs of about a hundred, each run a component of its own, so no parent receives more than a run's items as siblings.</summary>
/// <typeparam name="TItem">The item the collection holds.</typeparam>
/// <remarks>
/// Blazor's browser renderer walks every sibling already in a parent as it inserts an item into it, so a parent drawn a few thousand
/// items at once takes a time that grows with the square of their number. A component is the parent its items are inserted into, so
/// drawn in runs, each item walks at most a run's siblings. A run draws no element of its own, so what the collection draws stands in its
/// parent as a single loop would draw it: the same elements, styles and accessibility tree. An item starts a run where its key falls on a
/// boundary, so an item's run follows from its own key rather than its place: adding or removing an item leaves the others in the runs
/// they stood in, where an item moved to another run would be drawn anew. A collection no longer than a run draws its items itself. Each
/// item's content keys its root by the item's key, as a loop's body would, and is drawn in the run's own frames, so the keys are compared
/// across the run.
/// </remarks>
public sealed partial class FormaItemRuns<TItem> : FormaComponentBase
{
    /// <summary>The items, in the order they stand.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = default!;

    /// <summary>The stable key of an item, unique among the items.</summary>
    [Parameter, EditorRequired] public Func<TItem, object> ItemKey { get; set; } = default!;

    /// <summary>What an item draws, its root keyed by the item's key.</summary>
    [Parameter, EditorRequired] public RenderFragment<TItem> ItemContent { get; set; } = default!;

    private IReadOnlyList<ItemRun> _runs = [];

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Items);
        ArgumentNullException.ThrowIfNull(ItemKey);
        ArgumentNullException.ThrowIfNull(ItemContent);

        _runs = ItemRun.Split(Items, ItemKey);
    }

    // The items themselves where they make one run, otherwise each run a component of its own, keyed by the run.
    private RenderFragment RenderRuns() => builder =>
    {
        if (_runs.Count == 1)
        {
            foreach (var item in Items)
            {
                ItemContent(item)(builder);
            }

            return;
        }

        foreach (var run in _runs)
        {
            builder.OpenComponent<FormaItemRun<TItem>>(0);
            builder.SetKey(run.Key);
            builder.AddComponentParameter(1, nameof(FormaItemRun<TItem>.Items), Items);
            builder.AddComponentParameter(2, nameof(FormaItemRun<TItem>.Start), run.Start);
            builder.AddComponentParameter(3, nameof(FormaItemRun<TItem>.Count), run.Count);
            builder.AddComponentParameter(4, nameof(FormaItemRun<TItem>.ItemContent), ItemContent);
            builder.CloseComponent();
        }
    };
}
