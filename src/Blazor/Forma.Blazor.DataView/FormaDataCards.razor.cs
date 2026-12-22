namespace Forma.Blazor.Components.DataView;

using System.Globalization;

using Forma.Blazor.Components.DataView.Interop;
using Forma.Blazor.Components.Virtualization;
using Forma.Framework.Css;
using Forma.Framework.Icons;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

/// <summary>A view over a data view drawing each item as a card, its thumbnail, its name and what the caller places beneath, packed across the width; at its compact density, the thumbnail and the name alone.</summary>
/// <typeparam name="TItem">The item a card shows.</typeparam>
/// <param name="iconProvider">The registered icon provider, which draws the check a selected card shows where the cards' subtree gives none.</param>
public sealed partial class FormaDataCards<TItem>(IIconProvider? iconProvider = null) : FormaElementBase, IDataViewViewport, IDataViewPositions<TItem>
    where TItem : notnull
{
    private const string ViewKey = "cards";

    // The most columns a screen holds: an 8K screen, 7,680 pixels across, at the browser's smallest zoom, a quarter, packed with cards
    // no wider than the smallest target, 24 pixels.
    private const int MaximumColumnCount = 1_280;

    // What the cards are given that is not their own: the host's attributes, which never change how a card is drawn.
    private static readonly string[] _parametersLeftOut = [nameof(Id), nameof(Class), nameof(Style)];

    /// <summary>The information drawn beneath an item's name, given the item.</summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>The item's depiction the card opens with, given the item.</summary>
    [Parameter] public RenderFragment<TItem>? ThumbnailTemplate { get; set; }

    /// <summary>The item's actions, drawn in a bar at the card's end, given the item.</summary>
    [Parameter] public RenderFragment<TItem>? ActionsTemplate { get; set; }

    /// <summary>The narrowest a card packs to.</summary>
    [Parameter] public CssLength CardSize { get; set; } = CssLength.FromRem(9);

    /// <summary>Whether each card draws its thumbnail and name alone, the compact density.</summary>
    [Parameter] public bool Dense { get; set; }

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    [CascadingParameter] private IIconProvider? IconProvider { get; set; }

    private readonly ParameterRevision _parameterRevision = new(_parametersLeftOut);
    private readonly ItemMark _checkMark = new(Glyph.Check, null, iconProvider);
    private int _markRevision;
    private DataViewRegistration _dataViewRegistration = default!;
    private CollectionName _collectionName = CollectionName.None;
    private DataViewRows<TItem> _rows = default!;
    private GridColumns _gridColumns = default!;
    private DotNetObjectReference<FormaDataCards<TItem>>? _selfReference;
    private FormaVirtualize<DataViewRow<TItem>>? _virtualizer;
    private ElementReference _rulerElement;
    private bool _isRulerAttached;
    private bool _areColumnsKnown;
    private bool _isRefreshWanted;

    // The layout revision the cards last drew, which an announcement of the selection alone leaves where it was.
    private int _drawnLayoutRevision;
    private int _initialRowIndex;

    internal bool HasSelection
        => View.EnableCheckedSelection || View.EnableItemSelection;

    /// <summary>The check a selected card shows on its thumbnail where no box draws its selection.</summary>
    internal RenderFragment CheckMark
        => _checkMark.Content;

    // What every card is drawn by: it changes when the data view or the cards' own parameters changed in a way a card draws differently for.
    private int CardRevision
        => View.Revision + _parameterRevision.Value + _markRevision;

    private bool IsActive
        => View.ActiveViewKey == ViewKey;

    private bool IsVirtualizing
        => View.IsVirtualizing;

    private string PlaceholderStyle
        => string.Create(CultureInfo.InvariantCulture, $"block-size: {View.ItemHeight}px");

    /// <inheritdoc />
    public ValueTask ScrollToItemAsync(int index, CancellationToken cancellationToken)
        => _rows.ScrollToAsync(index, cancellationToken);

    /// <inheritdoc />
    public ValueTask RefreshAsync()
    {
        _rows.Reset();
        _rows.Update();

        return _virtualizer is { } virtualizer ? new ValueTask(virtualizer.RefreshDataAsync()) : ValueTask.CompletedTask;
    }

    /// <summary>Lays the cards out in rows of <paramref name="count"/>, the columns the width holds at the card size.</summary>
    /// <param name="count">How many columns the pack lays out.</param>
    /// <remarks>A count no pack lays out, below one or past the columns any screen holds, is refused and logged.</remarks>
    [JSInvokable]
    public Task HandleGridColumnsAsync(int count)
    {
        if (count is < 1 or > MaximumColumnCount)
        {
            DataViewLog.ColumnsRefused(Context.Logger, Context.RuntimeId);

            return Task.CompletedTask;
        }

        _rows.ColumnCount = count;
        _isRefreshWanted |= _rows.Update() && _virtualizer is not null;

        // The rows open on the initial item once the columns that place it are known.
        if (!_areColumnsKnown)
        {
            _areColumnsKnown = true;
            _initialRowIndex = _rows.GetRowIndex(View.InitialItemIndex);
        }

        return InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    int? IDataViewPositions<TItem>.GetEdgePosition(bool isLast)
        => _rows.GetEdgePosition(isLast);

    /// <inheritdoc />
    ValueTask<IReadOnlyList<TItem>> IDataViewPositions<TItem>.ReadAsync(int from, int to, CancellationToken cancellationToken)
        => _rows.ReadAsync(from, to, cancellationToken);

    /// <inheritdoc />
    ValueTask IDataViewPositions<TItem>.ScrollToPositionAsync(int position, CancellationToken cancellationToken)
        => ScrollToItemAsync(position, cancellationToken);

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        _parameterRevision.Observe(parameters);

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataCards<TItem>)} must be declared inside a {nameof(FormaDataView<TItem>)}.");
        }

        _rows = new DataViewRows<TItem>(View, () => _virtualizer, InvokeAsync, StateHasChanged);
        _gridColumns = new GridColumns(Context.JS);
        _dataViewRegistration = new DataViewRegistration(ViewKey, () => L["Cards"], Glyph.GridView, this);
        Interaction.RegisterView(_dataViewRegistration);
        View.Subscribe(HandleViewChangedAsync);
        _drawnLayoutRevision = View.LayoutRevision;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(CardSize.Value, nameof(CardSize));

        _collectionName = CollectionName.From(AdditionalAttributes);

        if (_checkMark.Update(IconProvider))
        {
            _markRevision++;
        }

        _isRefreshWanted |= IsVirtualizing && _rows.Update() && _virtualizer is not null;
    }

    /// <inheritdoc />
    protected override bool ShouldRender()
    {
        _drawnLayoutRevision = View.LayoutRevision;

        return true;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The ruler is measured while it shows, and let go once another view or paging takes it off the page.
        var showsRuler = IsActive && IsVirtualizing && View.HasLoaded;

        if (showsRuler && !_isRulerAttached)
        {
            _selfReference ??= DotNetObjectReference.Create(this);

            // Claimed before the await, so a render arriving mid-call measures no second ruler.
            _isRulerAttached = true;
            _isRulerAttached = await _gridColumns.AttachAsync(_rulerElement, _selfReference);
        }
        else if (!showsRuler && _isRulerAttached)
        {
            await _gridColumns.DetachAsync();
            _isRulerAttached = false;
            _virtualizer = null;
        }

        if (_isRefreshWanted && _virtualizer is { } virtualizer)
        {
            _isRefreshWanted = false;
            // The virtualization fetches the rows and leaves drawing them to its host.
            await virtualizer.RefreshDataAsync();
            StateHasChanged();
        }
    }

    internal string? GetCardClass(TItem item)
    {
        var builder = new CssClassBuilder();
        builder.Add("forma-data-card");
        builder.Add(View.ItemClass?.Invoke(item));

        builder.Add("forma-data-card-selected", HasSelection && View.IsSelected(item));
        builder.Add("forma-data-card-pressable", View.RespondsToPress(item));

        // A disabled item is muted whether or not a selection is on, and a selection mutes an item its maximum blocks besides.
        builder.Add("forma-data-card-disabled", HasSelection ? View.IsMuted(item) : View.IsDisabled(item));

        return builder.ToStringOrNull();
    }

    // An item that cannot be selected says nothing of it, so it is never announced as an unselected choice.
    internal string? GetAriaSelected(TItem item)
        => HasSelection && View.IsSelectable(item) ? View.IsSelected(item) ? "true" : "false" : null;

    private string GetGroupNameId(int index)
        => $"{ElementId}-group-{index}";

    // Only virtualizing cards read the focus, for the rows they pin, and they draw again only when those change.
    internal EventCallback<FocusEventArgs> GetFocusHandler(TItem item)
        => IsVirtualizing ? NonRenderingHandler.Create<FocusEventArgs>(() => HandleFocusIn(item), DispatchExceptionAsync) : default;

    private void HandleFocusIn(TItem item)
    {
        if (_rows.NoteFocus(item))
        {
            StateHasChanged();
        }
    }

    // A fold, a new count or a new grouping lays the rows out again, and the rows on screen are fetched again after the render; a change of
    // the selection alone draws nothing of the cards' own, the cards whose state it changed drawing themselves.
    private Task HandleViewChangedAsync()
    {
        if (View.LayoutRevision == _drawnLayoutRevision)
        {
            return Task.CompletedTask;
        }

        _isRefreshWanted |= IsVirtualizing && _rows.Update() && _virtualizer is not null;

        return InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Add("forma-data-cards")
            .Add("forma-data-cards-dense", Dense);
    }

    /// <inheritdoc />
    protected override void BuildRootStyle(CssStyleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add("--forma-data-cards-size", CardSize);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        View.Unsubscribe(HandleViewChangedAsync);
        Interaction.UnregisterView(_dataViewRegistration);
        await _gridColumns.DisposeAsync();
        _selfReference?.Dispose();
        await base.DisposeAsyncCore();
    }
}
