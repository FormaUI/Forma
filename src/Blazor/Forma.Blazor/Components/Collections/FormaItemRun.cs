namespace Forma.Blazor.Components.Collections;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

/// <summary>One run of the items a long collection draws, the parent its items are inserted into.</summary>
/// <typeparam name="TItem">The item the collection holds.</typeparam>
/// <remarks>An item's content is drawn in the run's own frames rather than a region of its own, so the keys its roots carry are compared across the whole run, and an item added or removed leaves the others in it as they were.</remarks>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Constructed by the renderer for each run a long collection draws.")]
internal sealed class FormaItemRun<TItem> : FormaComponentBase
{
    /// <summary>The whole collection's items.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = default!;

    /// <summary>The index of the run's first item.</summary>
    [Parameter, EditorRequired] public int Start { get; set; }

    /// <summary>How many items the run draws.</summary>
    [Parameter, EditorRequired] public int Count { get; set; }

    /// <summary>What an item draws.</summary>
    [Parameter, EditorRequired] public RenderFragment<TItem> ItemContent { get; set; } = default!;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        for (var index = Start; index < Start + Count; index++)
        {
            ItemContent(Items[index])(builder);
        }
    }
}
