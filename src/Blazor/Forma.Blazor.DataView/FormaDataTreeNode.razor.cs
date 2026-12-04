namespace Forma.Blazor.Components.DataView;

using Microsoft.AspNetCore.Components;

/// <summary>One node of a tree: its disclosure, its box where selection is on, its thumbnail, its name and the caller's content.</summary>
/// <typeparam name="TItem">The item the node shows.</typeparam>
/// <remarks>
/// The tree hands the node its token, its place, what it keeps of the node and what it draws every node by, values a render of the tree
/// passes on only where they changed; the data view tells it when what it keeps of the item changed. It draws again only when one of
/// those, the item or its own state changed, in the round the data view is drawing.
/// </remarks>
public sealed partial class FormaDataTreeNode<TItem> : FormaComponentBase, IDataViewItem
    where TItem : notnull
{
    private DataViewItemGate _gate;
    private object? _itemKey;

    /// <summary>The token the selection behavior names the node by, which the tree asks for each time it draws and the node reads its item by.</summary>
    [Parameter] public int Token { get; set; }

    /// <summary>The node's level, the roots at one.</summary>
    [Parameter] public int Depth { get; set; }

    /// <summary>The node's place among its siblings, where the tree draws them.</summary>
    [Parameter] public int? SiblingPosition { get; set; }

    /// <summary>How many siblings the node has, itself among them, where the tree draws them.</summary>
    [Parameter] public int? SetSize { get; set; }

    /// <summary>The node's place among the nodes shown, where the tree virtualizes.</summary>
    [Parameter] public int? Position { get; set; }

    /// <summary>The identifier of the group of children the node owns, while it shows them.</summary>
    [Parameter] public string? OwnsId { get; set; }

    /// <summary>What the tree keeps of the node, one bit each: whether it is current, can open, is open, is loading its children, is the tab stop, and takes the focus from a node that went away.</summary>
    [Parameter] public int TreeState { get; set; }

    /// <summary>What the tree draws every node by.</summary>
    [Parameter] public int ViewRevision { get; set; }

    [CascadingParameter] private FormaDataTree<TItem> Tree { get; set; } = default!;

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    // The item the node shows, read by its token.
    private TItem Item { get; set; } = default!;

    /// <inheritdoc />
    object IDataViewItem.ItemKey
        => _itemKey!;

    // The field a node's box names to the input base as its value expression.
    private bool NodeSelection { get; }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataTree<TItem>);

    /// <inheritdoc />
    void IDataViewItem.Redraw()
        => StateHasChanged();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Tree is null || View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataTreeNode<TItem>)} must be rendered inside a {nameof(FormaDataTree<TItem>)}.");
        }

        Item = DataViewItemGate.ReadItem(View, Interaction, this, Token, ref _itemKey);

        // The first draw is not asked about, so what it draws by is recorded here.
        if (!_gate.IsRecorded)
        {
            _gate.Record(Item, Position, ViewRevision, Context.CultureState.Revision, GetState(), GetShape());
        }
    }

    /// <inheritdoc />
    protected override bool ShouldRender()
    {
        var state = GetState();
        var shape = GetShape();

        if (!_gate.Differs(Item, Position, ViewRevision, Context.CultureState.Revision, state, shape) || !Interaction.TryJoinRound(this))
        {
            return false;
        }

        _gate.Record(Item, Position, ViewRevision, Context.CultureState.Revision, state, shape);

        return true;
    }

    // What the node is drawn by of its own: the bits the other views' items share, and above them what the tree keeps of it.
    private int GetState()
        => DataViewItemGate.GetState(View, Item) | (TreeState << DataViewItemGate.SharedBitCount);

    // Where the node stands: its level, its place among its siblings and the group of children it owns.
    private (int Depth, int? SiblingPosition, int? SetSize, string? OwnsId) GetShape()
        => (Depth, SiblingPosition, SetSize, OwnsId);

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
