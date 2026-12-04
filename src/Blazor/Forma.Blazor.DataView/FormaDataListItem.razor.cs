namespace Forma.Blazor.Components.DataView;

using Microsoft.AspNetCore.Components;

/// <summary>One item of a list: its box where selection is on, its thumbnail, its name and the caller's secondary text.</summary>
/// <typeparam name="TItem">The item the list item shows.</typeparam>
/// <remarks>
/// The list hands the item its token, its place and what the list draws every item by, values a render of the list passes on only where
/// they changed; the data view tells it when what it keeps of the item changed. It draws again only when one of those, the item or its
/// own state changed, in the round the data view is drawing.
/// </remarks>
public sealed partial class FormaDataListItem<TItem> : FormaComponentBase, IDataViewItem
    where TItem : notnull
{
    private DataViewItemGate _gate;
    private object? _itemKey;

    /// <summary>The token the selection behavior names the item by, which the list asks for each time it draws and the item is read by.</summary>
    [Parameter] public int Token { get; set; }

    /// <summary>The item's place in the whole set, where a virtualizing list draws it.</summary>
    [Parameter] public int? Position { get; set; }

    /// <summary>What the list draws every item by.</summary>
    [Parameter] public int ViewRevision { get; set; }

    [CascadingParameter] private FormaDataList<TItem> List { get; set; } = default!;

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    // The item the list item shows, read by its token.
    private TItem Item { get; set; } = default!;

    /// <inheritdoc />
    object IDataViewItem.ItemKey
        => _itemKey!;

    // The field an item's box names to the input base as its value expression.
    private bool ItemSelection { get; }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataList<TItem>);

    /// <inheritdoc />
    void IDataViewItem.Redraw()
        => StateHasChanged();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (List is null || View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataListItem<TItem>)} must be rendered inside a {nameof(FormaDataList<TItem>)}.");
        }

        Item = DataViewItemGate.ReadItem(View, Interaction, this, Token, ref _itemKey);

        // The first draw is not asked about, so what it draws by is recorded here.
        if (!_gate.IsRecorded)
        {
            _gate.Record(Item, Position, ViewRevision, Context.CultureState.Revision, DataViewItemGate.GetState(View, Item));
        }
    }

    /// <inheritdoc />
    protected override bool ShouldRender()
    {
        var state = DataViewItemGate.GetState(View, Item);

        if (!_gate.Differs(Item, Position, ViewRevision, Context.CultureState.Revision, state) || !Interaction.TryJoinRound(this))
        {
            return false;
        }

        _gate.Record(Item, Position, ViewRevision, Context.CultureState.Revision, state);

        return true;
    }

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        if (_itemKey is not null)
        {
            Interaction.UnregisterItem(this);
        }

        return base.DisposeAsyncCore();
    }
}
