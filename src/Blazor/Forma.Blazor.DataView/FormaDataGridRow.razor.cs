namespace Forma.Blazor.Components.DataView;

using Microsoft.AspNetCore.Components;

/// <summary>One row of a grid: the item's selection control where selection is on, then a cell per column.</summary>
/// <typeparam name="TItem">The item the row shows.</typeparam>
/// <remarks>
/// The grid hands the row its token, its place and what it draws every row by, values a render of the grid passes on only where they
/// changed; the data view tells it when what it keeps of the item changed. It draws again only when one of those, the item or its own
/// state changed, in the round the data view is drawing; a row being edited draws with every render of the grid.
/// </remarks>
public sealed partial class FormaDataGridRow<TItem> : FormaComponentBase, IDataViewItem
    where TItem : notnull
{
    private DataViewItemGate _gate;
    private object? _itemKey;

    /// <summary>The token the selection behavior names the item by, which the grid asks for each time it draws and the row reads its item by.</summary>
    [Parameter] public int Token { get; set; }

    /// <summary>The item's place in the whole set, where a virtualizing grid draws the row.</summary>
    [Parameter] public int? Position { get; set; }

    /// <summary>What the grid draws every row by.</summary>
    [Parameter] public int ViewRevision { get; set; }

    /// <summary>The render of the grid the row is drawn in while it is edited, which changes with every render; zero while it isn't.</summary>
    [Parameter] public int EditPass { get; set; }

    [CascadingParameter] private FormaDataGrid<TItem> Grid { get; set; } = default!;

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    // The item the row shows, read by its token.
    private TItem Item { get; set; } = default!;

    /// <inheritdoc />
    object IDataViewItem.ItemKey
        => _itemKey!;

    // The field a row's box names to the input base as its value expression.
    private bool RowSelection { get; }

    // The name of a row's box, its item's where the host names its items.
    private string BoxLabel
        => View.NamesItems ? L["Select {Name}", View.ItemName(Item)] : L["Select Row"];

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataGrid<TItem>);

    private string? RowClass
        => Grid.GetRowClass(Item);

    // A row that cannot be selected says nothing of it, so it is never announced as an unselected choice.
    private string? AriaSelected
        => (View.EnableCheckedSelection || View.EnableItemSelection) && View.IsSelectable(Item)
            ? View.IsSelected(Item) ? "true" : "false"
            : null;

    /// <inheritdoc />
    void IDataViewItem.Redraw()
        => StateHasChanged();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Grid is null || View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataGridRow<TItem>)} must be rendered inside a {nameof(FormaDataGrid<TItem>)}.");
        }

        Item = DataViewItemGate.ReadItem(View, Interaction, this, Token, ref _itemKey);

        // The first draw is not asked about, so what it draws by is recorded here.
        if (!_gate.IsRecorded)
        {
            _gate.Record(Item, Position, ViewRevision, Context.CultureState.Revision, GetState());
        }
    }

    /// <inheritdoc />
    protected override bool ShouldRender()
    {
        var state = GetState();

        // A row being edited draws at once, its editors in the same render as the grid around them.
        if (!Grid.IsEditing(Item) && (!_gate.Differs(Item, Position, ViewRevision, Context.CultureState.Revision, state) || !Interaction.TryJoinRound(this)))
        {
            return false;
        }

        _gate.Record(Item, Position, ViewRevision, Context.CultureState.Revision, state);

        return true;
    }

    private int GetState()
        => DataViewItemGate.GetState(View, Item) | (Grid.IsEditing(Item) ? 1 << DataViewItemGate.SharedBitCount : 0);

    // A row holds nothing but cells, so the tooltip giving a disabled row's reason stands in its first column's cell.
    private bool HoldsDisabledReason(FormaColumnBase<TItem> column)
        => ReferenceEquals(column, Grid.ShownColumns.FirstOrDefault());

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
