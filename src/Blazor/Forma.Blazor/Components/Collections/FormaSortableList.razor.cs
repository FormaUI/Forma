namespace Forma.Blazor.Components.Collections;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Buttons;
using Forma.Framework.Browser.Interop.Behaviors;
using Forma.Framework.Css;
using Forma.Framework.Input.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>A list whose items can be reordered by dragging a handle or moving a focused item with the keyboard.</summary>
public sealed partial class FormaSortableList<TItem> : FormaElementBase, IDisableable
    where TItem : notnull
{
    /// <summary>The items the list renders, in their current order.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = default!;

    /// <summary>Raised with the reordered list after a drag or keyboard move.</summary>
    [Parameter] public EventCallback<IReadOnlyList<TItem>> ItemsChanged { get; set; }

    /// <summary>The template of an item's content, rendered beside its drag handle.</summary>
    [Parameter, EditorRequired] public RenderFragment<TItem> ItemTemplate { get; set; } = default!;

    /// <summary>The key that identifies an item across reorders.</summary>
    [Parameter] public Func<TItem, object> ItemKey { get; set; } = item => item;

    /// <summary>Whether reordering is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why reordering is disabled, which each row's handle shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Where on a row a drag may start.</summary>
    [Parameter] public SortableDragFrom DragFrom { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    private readonly Dictionary<object, FormaButton> _handles = [];

    // The items as the host last gave them, which the list draws and reorders until it gives them again, whatever its list holds
    // meanwhile.
    private TItem[] _items = [];
    private int[] _indexes = [];
    private ReorderInteraction _reorderInteraction = default!;
    private DotNetObjectReference<FormaSortableList<TItem>>? _selfReference;
    private bool _isAttached;
    private bool _hasAttachAnswered;
    private SortableDragFrom _attachedDragFrom;
    private string? _announcement;
    private bool _padsAnnouncement;

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    // The handles' drag and keys are the reordering's, so in an interactive render they are unavailable, keeping their focus, until its
    // first attach has answered.
    private ControlReadiness HandleReadiness
        => RendererInfo.IsInteractive && !_hasAttachAnswered ? ControlReadiness.Attaching : ControlReadiness.Ready;

    /// <inheritdoc />
    protected override void OnInitialized()
        => _reorderInteraction = new ReorderInteraction(Context.JS);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Items);
        ArgumentNullException.ThrowIfNull(ItemTemplate);
        ArgumentNullException.ThrowIfNull(ItemKey);

        _items = [.. Items];

        // The items are drawn by their places, which their runs reach them through.
        if (_indexes.Length != _items.Length)
        {
            _indexes = [.. Enumerable.Range(0, _items.Length)];
        }

        foreach (var key in _handles.Keys.Except(_items.Select(ItemKey)).ToList())
        {
            _handles.Remove(key);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Disabled || (_isAttached && _attachedDragFrom == DragFrom))
        {
            return;
        }

        // DragFrom is fixed when the listeners bind, so a change of DragFrom binds them again.
        // Claimed before the await, so a render arriving mid-call attaches no second listener.
        _isAttached = true;
        _attachedDragFrom = DragFrom;
        _selfReference ??= DotNetObjectReference.Create(this);

        // The host's policy reaches the router before the keys the script declares as routes.
        await InputRouter.ConfigureAsync();
        _isAttached = await _reorderInteraction.AttachAsync(RootElement, _selfReference, DragFrom == SortableDragFrom.Item);

        // The handles are unavailable until the reordering's first attach has answered.
        if (!_hasAttachAnswered)
        {
            _hasAttachAnswered = true;
            StateHasChanged();
        }
    }

    /// <summary>Moves focus to the first item's handle.</summary>
    public async ValueTask FocusAsync()
    {
        if (!Disabled && _items.Length > 0 && _handles.TryGetValue(ItemKey(_items[0]), out var handle))
        {
            await Context.TryFocusAsync(handle.RootElement);
        }
    }

    private string HandleLabel(int index)
    {
        var position = index + 1;
        var total = _items.Length;

        return L["Reorder item {Position} of {Total}. Drag, or use arrow keys to move.", position, total];
    }

    // Both indices are positions before the move; removing the source shifts a later target down by one.
    private static (List<TItem> Items, int NewIndex) Reorder(IReadOnlyList<TItem> items, int sourceIndex, int targetIndex, bool insertAfter)
    {
        var list = new List<TItem>(items);
        var item = list[sourceIndex];
        list.RemoveAt(sourceIndex);

        var shiftedTargetIndex = targetIndex > sourceIndex ? targetIndex - 1 : targetIndex;
        var insertIndex = Math.Clamp(shiftedTargetIndex + (insertAfter ? 1 : 0), 0, list.Count);

        list.Insert(insertIndex, item);
        return (list, insertIndex);
    }

    /// <summary>Moves the item at <paramref name="sourceIndex"/> before or after the item at <paramref name="targetIndex"/>.</summary>
    /// <remarks>A move naming a place outside the list is refused and logged.</remarks>
    [JSInvokable]
    public Task HandleReorderAsync(int sourceIndex, int targetIndex, bool insertAfter)
        => RunOnRendererAsync(() => ReorderAsync(sourceIndex, targetIndex, insertAfter));

    private Task ReorderAsync(int sourceIndex, int targetIndex, bool insertAfter)
    {
        if (sourceIndex < 0 || sourceIndex >= _items.Length || targetIndex < 0 || targetIndex >= _items.Length)
        {
            SortableListLog.ReorderRefused(Context.Logger, Context.RuntimeId);

            return Task.CompletedTask;
        }

        if (Disabled || sourceIndex == targetIndex)
        {
            return Task.CompletedTask;
        }

        var (reorderedItems, newIndex) = Reorder(_items, sourceIndex, targetIndex, insertAfter);

        // An alternating zero-width space makes a repeated announcement a new string, which the live region reads again.
        _padsAnnouncement = !_padsAnnouncement;

        var position = newIndex + 1;
        var total = reorderedItems.Count;

        _announcement = L["Moved to position {Position} of {Total}.", position, total]
            + (_padsAnnouncement ? "\u200B" : string.Empty);

        // The announcement renders before the host feeds the reordered list back.
        StateHasChanged();

        return ItemsChanged.InvokeAsync(reorderedItems);
    }

    // The browser's script discards what a handler answers, so a host's failure in a callback a handler runs goes to the
    // renderer as an event's does.
    [SuppressMessage("Design", "CA1031", Justification = "A host's callback failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task RunOnRendererAsync(Func<Task> handle)
    {
        try
        {
            await handle();
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-sortable-list")
            .Add("forma-sortable-list-row-drag", DragFrom == SortableDragFrom.Item && !Disabled);

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _reorderInteraction.DisposeAsync();
        _selfReference?.Dispose();
        await base.DisposeAsyncCore();
    }
}
