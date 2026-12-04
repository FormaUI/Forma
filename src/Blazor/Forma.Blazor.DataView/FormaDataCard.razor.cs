namespace Forma.Blazor.Components.DataView;

using Microsoft.AspNetCore.Components;

/// <summary>One card of a set of cards: its thumbnail, its box where selection is on, its name and what the caller places beneath.</summary>
/// <typeparam name="TItem">The item the card shows.</typeparam>
/// <remarks>
/// The cards hand the card its token, its place and what they draw every card by, values a render of the cards passes on only where they
/// changed; the data view tells it when what it keeps of the item changed. It draws again only when one of those, the item or its own
/// state changed, in the round the data view is drawing.
/// </remarks>
public sealed partial class FormaDataCard<TItem> : FormaComponentBase, IDataViewItem
    where TItem : notnull
{
    private DataViewItemGate _gate;
    private object? _itemKey;

    /// <summary>The token the selection behavior names the item by, which the cards ask for each time they draw and the card reads its item by.</summary>
    [Parameter] public int Token { get; set; }

    /// <summary>The item's place in the whole set, where virtualizing cards draw it.</summary>
    [Parameter] public int? Position { get; set; }

    /// <summary>What the cards draw every card by.</summary>
    [Parameter] public int ViewRevision { get; set; }

    [CascadingParameter] private FormaDataCards<TItem> Cards { get; set; } = default!;

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    // The item the card shows, read by its token.
    private TItem Item { get; set; } = default!;

    /// <inheritdoc />
    object IDataViewItem.ItemKey
        => _itemKey!;

    // The field a card's box names to the input base as its value expression.
    private bool ItemSelection { get; }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataCards<TItem>);

    /// <inheritdoc />
    void IDataViewItem.Redraw()
        => StateHasChanged();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Cards is null || View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataCard<TItem>)} must be rendered inside a {nameof(FormaDataCards<TItem>)}.");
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
