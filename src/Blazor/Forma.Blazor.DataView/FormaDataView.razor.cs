namespace Forma.Blazor.Components.DataView;

using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Text.Json;

using Forma.Blazor.Components.DataView.Interop;
using Forma.Blazor.Components.Feedback;
using Forma.Blazor.Components.Navigation;
using Forma.Framework.Css;
using Forma.Framework.Culture.Browser.Interop;
using Forma.Framework.Events;
using Forma.Framework.Input.Interop;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

/// <summary>The collection component: an engine that manages a set of items and the state around them, sorted, paged, selected and kept in the address, handing what is on screen to the view that presents it.</summary>
/// <typeparam name="TItem">The item the data view manages.</typeparam>
public sealed partial class FormaDataView<TItem> : FormaElementBase, IDataView<TItem>, IDataViewInteraction<TItem>, IDataViewSwitcher, IDataViewSorter<TItem>, IDataViewFooter
    where TItem : notnull
{
    private const string DescendingOrder = "desc";

    // What the host gives that never changes how an item is drawn: the content around the views, the nodes that start open, the
    // selection the host holds and reads, and the callbacks.
    private static readonly string[] _parametersLeftOut =
    [
        nameof(ChildContent), nameof(Status), nameof(EmptyContent), nameof(LoadingContent), nameof(InitialOpenKeys),
        nameof(SelectedItems), nameof(SelectedItemsChanged), nameof(OnSelectionRejected), nameof(OnItemClick),
        nameof(ViewChanged), nameof(CurrentItemChanged), nameof(OnCurrentItemChanging), nameof(PageChanged), nameof(TotalItemCountChanged),
        nameof(Id), nameof(Class), nameof(Style),
    ];

    private static readonly TimeSpan LoadingAnnouncementDelay = TimeSpan.FromSeconds(1);

    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private InputRouter InputRouter { get; set; } = default!;
    [Inject] private TimeProvider Clock { get; set; } = default!;

    private readonly StateNotifier _stateNotifier = new();
    private readonly ParameterRevision _parameterRevision = new(_parametersLeftOut);
    private int _stateRevision;
    private readonly ItemTokenTable<TItem> _itemTokens = new();
    private ItemRounds _itemRounds = default!;
    private readonly List<DataViewRegistration> _registrations = [];
    private readonly ParameterState<string?> _viewParameter = new();
    private readonly ParameterState<TItem?> _currentItemParameter = new();
    private readonly Dictionary<object, NodeState> _nodes = [];
    private readonly Dictionary<object, TItem?> _parents = [];
    private TItem? _currentItem;
    private HashSet<object>? _pendingOpenKeys;
    private bool _revealsCurrent;
    private bool _isRevealing;
    private int _currentChangeCount;
    private object? _loadedParentKey;
    private object? _loadedSortToken;
    private string? _activeViewKey;
    private readonly ParameterState<IReadOnlyList<TItem>?> _selectedItemsParameter = new();
    private readonly ParameterState<int> _pageParameter = new();
    private readonly ParameterState<DataViewGrouping<TItem>?> _groupByParameter = new();
    private readonly HashSet<object?> _foldedGroupKeys = [];

    private ItemKeyComparer<TItem> _keyComparer = default!;
    private Func<TItem, object>? _keyedBy;
    private HashSet<TItem> _selectedSet = [];
    private IReadOnlyList<TItem> _items = [];
    private List<DataViewGroup<TItem>> _groups = [];
    private int? _totalItemCount;
    private bool _hasLoaded;
    private bool _isBusy;
    private string? _announcement;
    private bool _isLoadingAnnounced;
    private bool _hasSettled;
    private int? _settledCount;
    private int _page = 1;
    private object? _loadedSource;
    private int _loadedPage;
    private int _loadedPageSize;
    private bool _loadedPagination;
    private DataViewGrouping<TItem>? _loadedGrouping;
    private CancellationTokenSource? _loadCancellation;

    // Canceled when a newer range or move reads the items it reaches, and when the data view goes.
    private CancellationTokenSource? _rangeCancellation;
    private string? _sortName;
    private DataViewSort<TItem>? _sort;
    private DataViewSortDirection _sortDirection;
    private string? _requestedSortName;
    private DataViewSortDirection _requestedSortDirection;
    private bool _isAddressRead;
    private ElementReference _regionElement;
    private SelectionInteraction _selectionInteraction = default!;
    private HeightReservation _heightReservation = default!;
    private DotNetObjectReference<FormaDataView<TItem>>? _selfReference;
    private bool _isSelectionAttached;
    private bool _hasSelectionAnswered;
    private bool _isAttachedToSelect;
    private bool _isAttachedToMove;
    private bool _isAttachedToSeek;
    private bool _isAttachedToGather;
    private bool _isAttachedToCheckOnPress;
    private bool _isAttachedToCheckOnHold;
    private bool _isSelecting;
    private bool _selectingParameter;

    // Which markers the views drew the items with last: either selection's, or the items' own where they take the focus.
    private (bool Checked, bool Pointer, bool Focus)? _drawnMarkers;

    // Whether the selection the host handed over selects other items than the data view drew, which every view's items draw again.
    private bool _isSelectionAdopted;

    // The items a selection the host handed over holds outside the set, null until the set is read for them, and whether the selection
    // was handed over since.
    private HashSet<TItem>? _outsideSelection;
    private bool _isOutsideSelectionStale;

    // The list of the selected items the data view last reported, which a host binding the selection hands back.
    private IReadOnlyList<TItem>? _reportedSelection;

    // How many times the data view announced a change, a change of the selection alone apart.
    private int _layoutRevision;

    private int _orderVersion;
    private SelectionBounds _selectionBounds;
    private int _readCount;
    private int? _positionCount;
    private bool _hasMore;

    // Whether the source said, as it last answered, that it holds positions past the slice.
    private bool _isMoreReported;

    // Whether the region is held at a full page's height.
    private bool _isPageHeightHeld;

    private Task? _appendTask;
    private bool _isLoadingMore;
    private bool _isAppendFailed;

    // Whether the source failed the last load, so the views show that the items couldn't be loaded where they would draw them.
    private bool _isLoadFailed;

    // Canceled as the data view is disposed, for a read no load or range owns.
    private readonly CancellationTokenSource _disposal = new();

    // Completed once the items are in, none is on its way and the selection behavior has attached, which a host's focus waits for; a load
    // or an append starting replaces a completed one.
    private TaskCompletionSource _settledSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _focusRequest;

    /// <summary>The items to show, sorted, counted and paged by the data view itself.</summary>
    /// <remarks>A new queryable is a new set, which the data view reads again.</remarks>
    [Parameter] public IQueryable<TItem>? Items { get; set; }

    /// <summary>The provider the items are read from, a slice at a time.</summary>
    [Parameter] public DataViewItemsProvider<TItem>? ItemsProvider { get; set; }

    /// <summary>Reads the key that identifies an item across reloads.</summary>
    [Parameter] public Func<TItem, object> ItemKey { get; set; } = item => item;

    /// <summary>The key of the view to show, where null shows the first declared.</summary>
    [Parameter] public string? View { get; set; }

    /// <summary>Raised with the key of the view the reader switched to.</summary>
    [Parameter] public EventCallback<string?> ViewChanged { get; set; }

    /// <summary>The name an item goes by, where null uses the item's own text.</summary>
    [Parameter] public Func<TItem, string>? ItemName { get; set; }

    /// <summary>Reads the key of an item's parent, as <see cref="ItemKey"/> reads it on the parent, which gives the set its hierarchy; a null key marks a root.</summary>
    [Parameter] public Expression<Func<TItem, object?>>? ParentKey { get; set; }

    /// <summary>Whether an item has children, where null lets a node open until its children come back empty.</summary>
    /// <remarks>An item with children opens in the tree and, activated in another view, becomes the current node.</remarks>
    [Parameter] public Func<TItem, bool>? HasChildren { get; set; }

    /// <summary>Whether an item is disabled: drawn muted, and neither selected nor activated by any gesture or method.</summary>
    [Parameter] public Func<TItem, bool>? IsItemDisabled { get; set; }

    /// <summary>Why an item is disabled, which a disabled item names in its description and shows as its tooltip on hover, focus and tap.</summary>
    [Parameter] public Func<TItem, string?>? ItemDisabledReason { get; set; }

    /// <summary>Whether an item can be selected, where null lets every item that is not disabled be.</summary>
    /// <remarks>An item that cannot be selected keeps every other state: it activates, takes the focus and is drawn as it is.</remarks>
    [Parameter] public Func<TItem, bool>? CanSelectItem { get; set; }

    /// <summary>Whether an item can be activated, where null lets every item that is not disabled be.</summary>
    [Parameter] public Func<TItem, bool>? CanActivateItem { get; set; }

    /// <summary>Whether an item can take the focus, where null lets every item take it.</summary>
    /// <remarks>An item that cannot take the focus draws no marker, so the keys pass over it and the tab stop never rests on it.</remarks>
    [Parameter] public Func<TItem, bool>? CanFocusItem { get; set; }

    /// <summary>The node whose children the views without a tree show, where null shows the roots.</summary>
    [Parameter] public TItem? CurrentItem { get; set; }

    /// <summary>Raised with the node the reader moved into, or null for the roots.</summary>
    [Parameter] public EventCallback<TItem?> CurrentItemChanged { get; set; }

    /// <summary>Raised before a move into a node changes anything, with the change, which the handler can refuse.</summary>
    [Parameter] public EventCallback<DataViewCurrentItemChange<TItem>> OnCurrentItemChanging { get; set; }

    /// <summary>The keys of the nodes that start open, as <see cref="ItemKey"/> reads them.</summary>
    /// <remarks>A named node opens once, as the level holding it first loads, so only the branches on the way to it are asked for, and a node the reader closes stays closed.</remarks>
    [Parameter] public IReadOnlyCollection<object>? InitialOpenKeys { get; set; }

    /// <summary>The views that present the items; one of them shows.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = default!;

    /// <summary>The class an item's row, card or node carries, from its item.</summary>
    [Parameter] public Func<TItem, string?>? ItemClass { get; set; }

    /// <summary>The sort the data view opens in, where the address names none, before any view has drawn.</summary>
    [Parameter] public DataViewSortOption<TItem>? DefaultSort { get; set; }

    /// <summary>Whether a sort always applies, so a header turns a sort's direction rather than clearing it and a cleared sort returns to <see cref="DefaultSort"/>.</summary>
    [Parameter] public bool RequiresSort { get; set; }

    /// <summary>The attributes and event handlers the caller gives the element a view draws for an item, its row, card, list item or node.</summary>
    /// <remarks>The view's own attributes win over the caller's, so the item keeps its identity, focus, selection and accessibility; the caller's class goes through <see cref="ItemClass"/>.</remarks>
    [Parameter] public Func<TItem, IReadOnlyDictionary<string, object>?>? ItemAttributes { get; set; }

    /// <summary>What shows in place of the items when the source answers with none, where null shows the library's own sentence.</summary>
    [Parameter] public RenderFragment? EmptyContent { get; set; }

    /// <summary>What shows in place of the items while the source has not answered yet, where null shows the library's busy indicator.</summary>
    [Parameter] public RenderFragment? LoadingContent { get; set; }

    /// <summary>Content shown in the footer, beside the page navigation.</summary>
    [Parameter] public RenderFragment? Status { get; set; }

    /// <summary>Who arranges the views and the footer: the data view, or the host inside it.</summary>
    [Parameter] public DataViewLayout Layout { get; set; }

    /// <summary>Which items' own controls Tab reaches: every item's, or the active item's alone.</summary>
    /// <remarks>The active item is the one holding the focus, or else the one holding the collection's tab stop; Shift+F10 and the Menu key on an item press the control inside it that carries <c>data-item-actions</c>, whatever the order.</remarks>
    [Parameter] public DataViewTabOrder TabOrder { get; set; }

    /// <summary>Whether the items are shown a page at a time, or all in one scroll region.</summary>
    [Parameter] public bool EnablePagination { get; set; } = true;

    /// <summary>How many items a page holds.</summary>
    [Parameter] public int PageSize { get; set; }

    /// <summary>How the next page arrives: through the paginator, or appended after the items from a Load More action, and also as the reader reaches their end.</summary>
    [Parameter] public DataViewAppendMode AppendMode { get; set; }

    /// <summary>The page showing, counted from one.</summary>
    [Parameter] public int Page { get; set; } = 1;

    /// <summary>Raised with the page the reader moved to.</summary>
    [Parameter] public EventCallback<int> PageChanged { get; set; }

    /// <summary>Which parts of the page navigation are shown.</summary>
    [Parameter] public PaginationOptions PaginationOptions { get; set; } = PaginationOptions.Default;

    /// <summary>Where the sort and the page are written in the address, where null keeps them in memory.</summary>
    [Parameter] public DataViewAddressOptions? AddressOptions { get; set; }

    /// <summary>Raised with the size of the whole set whenever the source reports a different one.</summary>
    [Parameter] public EventCallback<int?> TotalItemCountChanged { get; set; }

    /// <summary>Whether a view renders only the items near the scroll viewport while <see cref="EnablePagination"/> is off.</summary>
    [Parameter] public bool Virtualize { get; set; }

    /// <summary>The height of the unit a view virtualizes by, in pixels.</summary>
    [Parameter] public float ItemHeight { get; set; } = 32;

    /// <summary>How many units a view renders beyond each edge of the viewport while virtualizing.</summary>
    [Parameter] public int OverscanCount { get; set; } = 3;

    /// <summary>Where the viewport holds when items arrive at an edge while virtualizing.</summary>
    [Parameter] public VirtualizeAnchorMode AnchorMode { get; set; } = VirtualizeAnchorMode.Start;

    /// <summary>The index of the item the data view opens on while virtualizing, applied once.</summary>
    [Parameter] public int InitialItemIndex { get; set; }

    /// <summary>The grouping the items fold under, each group a heading over its members; null shows the items ungrouped.</summary>
    [Parameter] public DataViewGrouping<TItem>? GroupBy { get; set; }

    /// <summary>Whether every item has a box to check, with a master control over them.</summary>
    [Parameter] public bool EnableCheckedSelection { get; set; }

    /// <summary>Whether items are selected through pointer and keyboard gestures on themselves.</summary>
    [Parameter] public bool EnableItemSelection { get; set; }

    /// <summary>Whether the items take the focus where neither selection draws markers: one tab stop the arrows move from item to item, Enter and a press activating the item.</summary>
    [Parameter] public bool EnableItemFocus { get; set; }

    /// <summary>The items selected.</summary>
    [Parameter] public IReadOnlyList<TItem> SelectedItems { get; set; } = [];

    /// <summary>Raised with the items selected whenever the selection changes.</summary>
    [Parameter] public EventCallback<IReadOnlyList<TItem>> SelectedItemsChanged { get; set; }

    /// <summary>Whether the reader is selecting, which a narrow view draws its items' boxes for.</summary>
    /// <remarks>The view's Select and a host's own command start it until a command stops it; an item checked, as a hold on it checks it, does while any is.</remarks>
    [Parameter] public bool Selecting { get; set; }

    /// <summary>Raised as the reader starts or stops selecting.</summary>
    [Parameter] public EventCallback<bool> SelectingChanged { get; set; }

    /// <summary>The commands a narrow view's menu offers on the selected items, beside Select, each enabled where it can act on them.</summary>
    [Parameter] public IReadOnlyList<DataViewCommand<TItem>> SelectionCommands { get; set; } = [];

    /// <summary>Raised with a command the reader ran from a narrow view's menu and the selected items it acts on.</summary>
    [Parameter] public EventCallback<DataViewCommandInvocation<TItem>> OnSelectionCommand { get; set; }

    /// <summary>The checked selection's bounds and the caption of its master control.</summary>
    [Parameter] public CheckedSelectionOptions CheckedSelectionOptions { get; set; } = CheckedSelectionOptions.Default;

    /// <summary>Raised when a selection attempt is blocked by <see cref="CheckedSelectionOptions.Minimum"/> or <see cref="CheckedSelectionOptions.Maximum"/>.</summary>
    [Parameter] public EventCallback<SelectionRejected> OnSelectionRejected { get; set; }

    /// <summary>Raised when an item is activated.</summary>
    [Parameter] public EventCallback<TItem> OnItemClick { get; set; }

    /// <inheritdoc />
    IReadOnlyList<TItem> IDataView<TItem>.Items
        => _items;

    /// <inheritdoc />
    public IReadOnlyList<DataViewRegistration> Views
        => _registrations;

    /// <inheritdoc />
    public string? ActiveViewKey
        => _activeViewKey is { } key && _registrations.Any(registration => registration.Key == key && !registration.IsCompanion)
            ? key
            : _registrations.FirstOrDefault(registration => !registration.IsCompanion)?.Key;

    /// <inheritdoc />
    public bool HasHierarchy
        => ParentKey is not null || (ItemsProvider is not null && HasChildren is not null);

    /// <inheritdoc />
    TItem? IDataView<TItem>.CurrentItem
        => _currentItem;

    /// <inheritdoc />
    public IReadOnlyList<TItem> Roots
        => GetLoadedChildren(RootsKey);

    /// <inheritdoc />
    public bool AreRootsLoaded
        => _nodes.TryGetValue(RootsKey, out var node) && node.Children is not null;

    /// <inheritdoc />
    public bool IsLoadingRoots
        => _nodes.TryGetValue(RootsKey, out var node) && node.IsLoading;

    /// <inheritdoc />
    public IReadOnlyList<TItem> GetChildren(TItem parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return GetLoadedChildren(ItemKey(parent));
    }

    /// <inheritdoc />
    public bool AreChildrenLoaded(TItem parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return _nodes.TryGetValue(ItemKey(parent), out var node) && node.Children is not null;
    }

    /// <inheritdoc />
    public bool IsLoadingChildren(TItem parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return _nodes.TryGetValue(ItemKey(parent), out var node) && node.IsLoading;
    }

    /// <inheritdoc />
    public bool TryGetParent(TItem node, out TItem? parent)
    {
        ArgumentNullException.ThrowIfNull(node);

        return _parents.TryGetValue(ItemKey(node), out parent);
    }

    private List<TItem> GetLoadedChildren(object key)
        => _nodes.TryGetValue(key, out var node) ? node.Children ?? [] : [];

    /// <inheritdoc />
    public bool CanOpen(TItem node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (HasChildren is { } hasChildren)
        {
            return hasChildren(node);
        }

        // Unasked, a node is presumed to open; answered with no children, it is a leaf.
        return !_nodes.TryGetValue(GetNodeKey(node), out var state) || state.Children is not { Count: 0 };
    }

    /// <inheritdoc />
    public bool IsOpen(TItem node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return _nodes.TryGetValue(GetNodeKey(node), out var state) && state.IsOpen;
    }

    /// <inheritdoc />
    Func<TItem, string> IDataView<TItem>.ItemName
        => ItemName ?? GetItemText;

    /// <inheritdoc />
    bool IDataView<TItem>.NamesItems
        => ItemName is not null;

    /// <inheritdoc />
    public IReadOnlyList<DataViewGroup<TItem>> Groups
        => _groups;

    // The groups are the ones read from the items on screen, which a new grouping replaces only once its items arrive.
    /// <inheritdoc />
    public bool IsGrouped
        => _groups.Count > 0;

    /// <inheritdoc />
    public bool IsFolded(DataViewGroup<TItem> group)
    {
        ArgumentNullException.ThrowIfNull(group);

        return _foldedGroupKeys.Contains(group.Key);
    }

    /// <inheritdoc />
    public int Revision
        => _parameterRevision.Value + _stateRevision;

    /// <inheritdoc />
    public int LayoutRevision
        => _parameterRevision.Value + _layoutRevision;

    /// <inheritdoc />
    public bool HasLoaded
        => _hasLoaded;

    /// <inheritdoc />
    public bool IsBusy
        => _isBusy;

    /// <inheritdoc />
    public bool IsAttaching
        => RendererInfo.IsInteractive && !_hasSelectionAnswered;

    /// <inheritdoc />
    public int? TotalItemCount
        => _totalItemCount;

    /// <inheritdoc />
    public string? SortName
        => _sortName;

    /// <inheritdoc />
    public DataViewSortDirection SortDirection
        => _sortDirection;

    /// <inheritdoc />
    public string? RequestedSortName
        => _requestedSortName;

    /// <inheritdoc />
    public DataViewSortDirection RequestedSortDirection
        => _requestedSortDirection;

    /// <inheritdoc />
    public bool IsAllSelected
        => MasterReachesSet
            ? _totalItemCount is > 0 && !_isOutsideSelectionStale && SelectedMemberCount >= _totalItemCount && SelectableItems.All(IsSelected)
            : SelectableItems.Any() && SelectableItems.All(IsSelected);

    /// <inheritdoc />
    public bool IsPartiallySelected
        => (MasterReachesSet ? _selectedSet.Count : PageSelectedCount) > 0 && !IsAllSelected;

    /// <inheritdoc />
    public bool IsMasterControlDisabled
        => MasterReachesSet
            ? _selectedSet.Count == 0 && !CanSelectAll
            : PageSelectedCount == 0 && (!SelectableItems.Any() || !CanSelectPage);

    /// <inheritdoc />
    public bool HasMasterControl
        => CheckedSelectionOptions.SelectAllMode != SelectAllMode.None && !_selectionBounds.IsSingle && (!IsVirtualizing || HoldsSet);

    /// <inheritdoc />
    public bool HasMasterMenu
        => HasMasterControl && CheckedSelectionOptions.SelectAllMode == SelectAllMode.FromMenu && !MasterReachesSet;

    /// <inheritdoc />
    public int SelectedCount
        => _selectedSet.Count;

    /// <inheritdoc />
    public bool IsSelecting
        => _isSelecting || _selectedSet.Count > 0;

    /// <inheritdoc />
    public bool HasViewMenu
        => EnableCheckedSelection || SelectionCommands.Count > 0;

    /// <inheritdoc />
    public bool CanRunCommand(DataViewCommand<TItem> command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return !command.IsDisabled
            && _selectedSet.Count > 0
            && (command.TakesMany || _selectedSet.Count == 1)
            && (command.AppliesTo is not { } appliesTo || _selectedSet.All(appliesTo));
    }

    /// <inheritdoc />
    public string? GetCommandDisabledReason(DataViewCommand<TItem> command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.IsDisabled)
        {
            return command.DisabledReason;
        }

        if (_selectedSet.Count == 0)
        {
            return L["Select an item first."].Value;
        }

        if (!command.TakesMany && _selectedSet.Count > 1)
        {
            return L["{Title} acts on one item at a time.", command.Title].Value;
        }

        return command.AppliesTo is { } appliesTo && !_selectedSet.All(appliesTo)
            ? L["{Title} can't act on some of the selected items.", command.Title].Value
            : null;
    }

    /// <inheritdoc />
    public bool HoldsSet
        => Items is not null;

    /// <inheritdoc />
    public bool CanOfferSet
        => HoldsSet && _totalItemCount is { } total && total > _items.Count;

    /// <inheritdoc />
    IEqualityComparer<TItem> IDataView<TItem>.ItemComparer
        => _keyComparer;

    /// <inheritdoc />
    RenderFragment IDataView<TItem>.LoadingContent
        => LoadingContent ?? RenderDefaultLoading;

    /// <inheritdoc />
    RenderFragment IDataView<TItem>.EmptyContent
        => _isLoadFailed ? RenderLoadFailed : EmptyContent ?? RenderDefaultEmpty;

    /// <summary>Whether <see cref="CheckedSelectionOptions.Maximum"/> has been reached.</summary>
    public bool IsMaximumSelectionReached
        => !_selectionBounds.CanAdd(_selectedSet.Count);

    /// <summary>Whether the selection meets <see cref="CheckedSelectionOptions.Minimum"/>.</summary>
    public bool IsMinimumSelectionSatisfied
        => _selectionBounds.Minimum is null || _selectedSet.Count >= _selectionBounds.Minimum.Value;

    // Selecting every item is offered only where the whole set fits within the maximum.
    private bool CanSelectAll
        => _selectionBounds.CanSelectAll(_totalItemCount ?? _items.Count);

    private int PageSelectedCount
        => _items.Count(IsSelected);

    // The master control's state follows what it reaches: the whole set in direct mode, or where nothing pages and so no page exists to select; the items on screen otherwise.
    private bool MasterReachesSet
        => CheckedSelectionOptions.SelectAllMode == SelectAllMode.Direct || IsVirtualizing;

    /// <inheritdoc />
    /// <remarks>A view virtualizes where paging is off or the pages are appended; appended, it lays out the items loaded.</remarks>
    public bool IsVirtualizing
        => Virtualize && (!EnablePagination || IsAppending);

    /// <inheritdoc />
    public int? ItemCount
        => _isLoadFailed ? 0 : IsAppending ? _hasLoaded ? _items.Count : null : _totalItemCount;

    /// <inheritdoc />
    public RenderFragment? MoreContent
        => IsAppending && _hasLoaded ? RenderMore : null;

    // The pages arrive one after another, appended to the items rather than taking their place.
    private bool IsAppending
        => EnablePagination && AppendMode != DataViewAppendMode.Off;


    // Either kind of selection draws a marker on every item, which the keys move among.
    private bool HasMarkers
        => EnableItemSelection || EnableCheckedSelection || EnableItemFocus;

    /// <inheritdoc />
    public bool FocusesItems
        => EnableItemFocus && !EnableItemSelection && !EnableCheckedSelection;

    // Where an item draws a box, under checked selection alone, a press can check it rather than activate the item; the behavior reads
    // whether the item pressed draws one, so a selection turning on or off changes nothing it holds.
    private bool ChecksOnPress
        => !EnableItemSelection && CheckedSelectionOptions.ChecksOnPress;

    // Selecting the page adds what is not yet selected on it to what is selected, on this page or another.
    private bool CanSelectPage
        => _selectionBounds.CanSelectAll(_selectedSet.Count + SelectableItems.Count(item => !IsSelected(item)));

    // The items on screen that can be selected, which the master control reaches.
    private IEnumerable<TItem> SelectableItems
        => _items.Where(IsSelectable);

    private bool ShowsPaginator
        => EnablePagination && !IsAppending && PagedCount is { } total && total > PageSize;

    // A full page's height is held while another page is known to exist, by the count, the source's word or a page before this one, so a
    // short last page keeps it; a set known to fit one page, or one its source says nothing about, takes its natural height.
    private bool HoldsPageHeight
        => EnablePagination && !Virtualize && !IsAppending && (ShowsPaginator || _isMoreReported || _page > 1);

    // The pages are cut in the source's positions, where its slices leave some out.
    private int? PagedCount
        => _positionCount ?? _totalItemCount;

    // The offer to select the whole set, once the page is selected and the set holds more than it.
    private bool OffersSet
        => EnableCheckedSelection
            && CheckedSelectionOptions.SelectAllMode == SelectAllMode.FromPager
            && !_selectionBounds.IsSingle
            && CanOfferSet
            && IsAllSelected
            && _totalItemCount is { } total
            && _selectedSet.Count < total;

    /// <inheritdoc />
    bool IDataViewFooter.HasContent
        => Status is not null || ShowsPaginator || OffersSet || IsAppending;

    /// <inheritdoc />
    bool IDataViewFooter.ShowsPaginator
        => ShowsPaginator;

    /// <inheritdoc />
    int IDataViewFooter.PagedCount
        => PagedCount ?? 0;

    /// <inheritdoc />
    int IDataViewFooter.CurrentPage
        => _page;

    /// <inheritdoc />
    RenderFragment? IDataViewFooter.StatusContent
        => Status ?? (IsAppending && _items.Count > 0 ? RenderAppendStatus : null);

    /// <inheritdoc />
    bool IDataViewFooter.OffersSet
        => OffersSet;

    /// <inheritdoc />
    int IDataViewFooter.SetCount
        => TotalItemCount ?? 0;

    /// <inheritdoc />
    Task IDataViewFooter.MoveToPageAsync(int page)
        => HandlePageChangedAsync(page);

    // The JSON of a range naming every item the view holds a token for once: a bracket each side, and each token at most eleven characters and a comma.
    private long RangeTokensLength
        => 2 + (12L * _itemTokens.Count);

    // A page can be named past any index a set holds, as an address names one; its start holds at the last index there is.
    private int StartIndex
        => EnablePagination && !IsAppending ? (int)Math.Min(int.MaxValue, (long)(_page - 1) * PageSize) : 0;

    private int? SliceSize
        => EnablePagination ? PageSize : null;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        _parameterRevision.Observe(parameters);

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _selectionInteraction = new SelectionInteraction(Context.JS);
        _heightReservation = new HeightReservation(Context.JS);
        _itemRounds = new ItemRounds(Clock, RendererInfo.IsInteractive);
        _pendingOpenKeys = InitialOpenKeys is { Count: > 0 } keys ? [.. keys] : null;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(ChildContent);
        ArgumentNullException.ThrowIfNull(ItemKey);
        ArgumentNullException.ThrowIfNull(PaginationOptions);
        ArgumentNullException.ThrowIfNull(CheckedSelectionOptions);
        ArgumentNullException.ThrowIfNull(SelectionCommands);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ItemHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(OverscanCount);
        ArgumentOutOfRangeException.ThrowIfNegative(InitialItemIndex);

        // The host's start or stop holds until the reader's own changes it, as the selection emptying does.
        if (Selecting != _selectingParameter)
        {
            _selectingParameter = Selecting;
            _isSelecting = Selecting;
        }

        // Every group opens again under a new grouping, whose keys mean something else.
        if (_groupByParameter.Update(GroupBy))
        {
            _foldedGroupKeys.Clear();
        }

        if (EnablePagination)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(PageSize, 0);
        }

        if (Items is null == ItemsProvider is null)
        {
            throw new InvalidOperationException(
                $"{nameof(FormaDataView<TItem>)} requires exactly one of {nameof(Items)} or {nameof(ItemsProvider)}.");
        }

        _selectionBounds = new SelectionBounds(CheckedSelectionOptions.Minimum, CheckedSelectionOptions.Maximum);
        _selectionBounds.Validate();

        // The selection is kept by key, so an item re-fetched as an equal copy is still the item that was selected. A key given as a
        // method is a new delegate at each draw, equal to the last.
        var keyChanged = !Equals(_keyedBy, ItemKey);
        if (keyChanged)
        {
            _keyedBy = ItemKey;
            _keyComparer = new ItemKeyComparer<TItem>(ItemKey);
        }

        // The set is rebuilt only when the host hands over a different list; a host that leaves the selection unbound keeps handing over
        // the list it began with, so the selection made since stays, and the list the data view reported, which a host binding the
        // selection hands back, is the selection already.
        if ((_selectedItemsParameter.Update(SelectedItems) || keyChanged) && (keyChanged || !ReferenceEquals(SelectedItems, _reportedSelection)))
        {
            HashSet<TItem> adoptedItems = new(SelectedItems, _keyComparer);
            var previousSelection = _selectedSet;
            var isAdopted = !adoptedItems.SetEquals(previousSelection);
            _isSelectionAdopted |= isAdopted;
            _selectedSet = adoptedItems;

            // The items an adopted selection holds outside the set are unknown until the set is read.
            if (isAdopted)
            {
                _outsideSelection = null;
                _isOutsideSelectionStale = true;
            }

            if (isAdopted)
            {
                RedrawSelectionChanges(previousSelection, default);
            }
        }

        // The address speaks first, once; after that a page the host sets is the page shown.
        if (_pageParameter.Update(Page))
        {
            _page = Math.Max(1, Page);
        }

        if (_viewParameter.Update(View))
        {
            _activeViewKey = View;
        }

        if (_currentItemParameter.Update(CurrentItem))
        {
            _currentChangeCount++;
            SetCurrentItem(CurrentItem);
        }

        if (!_isAddressRead)
        {
            _isAddressRead = true;
            ReadAddress();
            ApplyDefaultSort();
        }
    }

    // The default sort applies before the first load, so the first answer comes sorted whatever view draws it; a sort the address names
    // wins, applied at once where it is the default's own and otherwise left for a view that knows it.
    private void ApplyDefaultSort()
    {
        if (DefaultSort is not { } defaultSort || _sortName is not null)
        {
            return;
        }

        if (_requestedSortName is null)
        {
            (_sortName, _sort, _sortDirection) = (defaultSort.Name, defaultSort.Sort, defaultSort.InitialDirection);
        }
        else if (string.Equals(_requestedSortName, defaultSort.Name, StringComparison.Ordinal))
        {
            (_sortName, _sort, _sortDirection) = (defaultSort.Name, defaultSort.Sort, _requestedSortDirection);
            _requestedSortName = null;
        }
    }

    // Whether the sort applied is the default as it opens, which the address leaves out.
    private bool IsDefaultSortApplied
        => DefaultSort is { } defaultSort
            && string.Equals(_sortName, defaultSort.Name, StringComparison.Ordinal)
            && _sortDirection == defaultSort.InitialDirection;

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        // Turning paging off moves to the first page, so turning it back on starts there.
        if (!EnablePagination && _page > 1)
        {
            await MoveToPageAsync(1);
        }

        var source = (object?)Items ?? ItemsProvider;

        if (!IsLoadedSource(source)
            || _loadedPage != _page
            || _loadedPageSize != PageSize
            || _loadedPagination != EnablePagination
            || !ReferenceEquals(_loadedGrouping, GroupBy)
            || !Equals(_loadedParentKey, GetNodeKey(_currentItem)))
        {
            await LoadAsync();
        }
        else if (_drawnMarkers is { } drawn && drawn != (EnableCheckedSelection, EnableItemSelection, EnableItemFocus))
        {
            // A selection turned on or off changes which element of every item carries the focus, which each view draws again.
            await NotifyStateAsync();
        }
        else if (_isSelectionAdopted)
        {
            // What reads the selection beside its items, the master box and the view's menu among it, is told of a selection the host hands over.
            await NotifySelectionAsync();
        }

        _isSelectionAdopted = false;
        _drawnMarkers = (EnableCheckedSelection, EnableItemSelection, EnableItemFocus);
        await CountOutsideSelectionAsync();
        await RevealCurrentAsync();
    }

    // Whether the source is the one the items came from: a queryable by reference alone, and a provider as delegates compare, so a
    // provider given as a method, a new delegate at each draw, is the one it was.
    private bool IsLoadedSource(object? source)
        => source is Delegate provider ? provider.Equals(_loadedSource) : ReferenceEquals(source, _loadedSource);

    // A master box reaching the set checks only once every member of it is selected, so the set is read for the items a selection the
    // host handed over holds outside it; a selection the data view made holds only the items it showed.
    private async Task CountOutsideSelectionAsync()
    {
        if (!_isOutsideSelectionStale || IsDisposed)
        {
            return;
        }

        _isOutsideSelectionStale = false;

        if (!HoldsSet || !HasMasterControl || !MasterReachesSet || _selectedSet.Count == 0)
        {
            return;
        }

        var selection = _selectedSet;
        var token = _disposal.Token;
        DataViewPage<TItem> wholeSlice;

        try
        {
            wholeSlice = await LoadSliceCoreAsync(0, null, token, isOrdered: false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }

        // A selection handed over while the set was read is counted by its own read.
        if (!ReferenceEquals(selection, _selectedSet) || _isOutsideSelectionStale)
        {
            return;
        }

        // Each member of the set strikes its item off a copy of the selection, which holds the items outside the set once every member has.
        HashSet<TItem> outside = new(selection, _keyComparer);

        foreach (var item in wholeSlice.Items)
        {
            if (outside.Remove(item) && outside.Count == 0)
            {
                break;
            }
        }

        _outsideSelection = outside;
        await NotifySelectionAsync();
    }

    // How many members of the set the selection holds, every selected item while none is known to stand outside it.
    private int SelectedMemberCount
        => _outsideSelection is { Count: > 0 } outside ? _selectedSet.Count(item => !outside.Contains(item)) : _selectedSet.Count;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The views register while the data view first renders, so whatever reads them, the switch above all, is told once they have; the
        // items a view drew had read them already.
        if (firstRender && _registrations.Count > 0)
        {
            await NotifyStateAsync(isCounted: false);
        }

        // The behavior answers every press on an item: under item selection a press selects and a double press activates, and
        // otherwise a press activates, or checks the item's box where a press checks, as Enter on an item's marker activates either
        // way; the keys move among the markers either kind of selection draws, or the items themselves where they take the focus,
        // selecting under item selection alone. A change of selection since it attached lets it go, so it
        // attaches again as the selection now is.
        if (_selectionInteraction.IsAttached && (_isAttachedToSelect != EnableItemSelection || _isAttachedToMove != HasMarkers || _isAttachedToSeek != (ActivePositions is not null) || _isAttachedToGather != GathersControls))
        {
            await _selectionInteraction.DetachAsync();
            _isSelectionAttached = false;
        }
        else
        {
            // A press or a hold checking or activating changes nothing else, so the behavior keeps the focus and the tab stop it holds.
            if (_selectionInteraction.IsAttached && _isAttachedToCheckOnPress != ChecksOnPress)
            {
                _isAttachedToCheckOnPress = ChecksOnPress;
                await _selectionInteraction.SetChecksOnPressAsync(ChecksOnPress);
            }

            if (_selectionInteraction.IsAttached && _isAttachedToCheckOnHold != EnableCheckedSelection)
            {
                _isAttachedToCheckOnHold = EnableCheckedSelection;
                await _selectionInteraction.SetChecksOnHoldAsync(EnableCheckedSelection);
            }
        }

        if (!_isSelectionAttached)
        {
            // Claimed before the await so a render arriving mid-call cannot re-enter and attach a second listener to the same region.
            _isSelectionAttached = true;
            _isAttachedToSelect = EnableItemSelection;
            _isAttachedToMove = HasMarkers;
            _isAttachedToSeek = ActivePositions is not null;
            _isAttachedToGather = GathersControls;
            _isAttachedToCheckOnPress = ChecksOnPress;
            _isAttachedToCheckOnHold = EnableCheckedSelection;
            _selfReference ??= DotNetObjectReference.Create(this);

            // The keys are routes the script declares itself, so the host's policy reaches the router before they do.
            await InputRouter.ConfigureAsync();
            _isSelectionAttached = await _selectionInteraction.AttachAsync(_regionElement, _selfReference, ItemSelector, ItemAttribute, ControlSelector, _isAttachedToSelect, _isAttachedToMove, PositionAttribute, _isAttachedToSeek, ItemRootSelector, ItemActionsSelector, _isAttachedToGather, _isAttachedToCheckOnPress, EmptyStateSelector, _isAttachedToCheckOnHold, SwipedAttribute);

            // The region stays busy until the behavior's first attach has answered, and the views are told, a tree's disabled meanwhile.
            if (!_hasSelectionAnswered)
            {
                _hasSelectionAnswered = true;

                // A press on an item does something only once the behavior answers, so every item drawn meanwhile draws again.
                _itemRounds.Redraw(_itemRounds.ItemKeys);
                await NotifyStateAsync(isCounted: false);
            }
        }

        if (HoldsPageHeight)
        {
            if (!_heightReservation.IsAttached)
            {
                await _heightReservation.AttachAsync(_regionElement);
            }

            _isPageHeightHeld = true;
            await _heightReservation.ReserveAsync(PageSize);
        }
        else if (_isPageHeightHeld)
        {
            // The set no longer runs past one page, as a filter or a deletion leaves it, so the height held is let go.
            _isPageHeightHeld = false;
            await _heightReservation.ReleaseAsync();
        }

        if (_hasLoaded && !_isBusy && !_isLoadingMore && _hasSelectionAnswered)
        {
            _settledSignal.TrySetResult();
        }
    }

    /// <summary>Reads the items being shown again.</summary>
    public Task RefreshDataAsync()
        => LoadAsync(asksNodesAgain: true);

    /// <summary>Folds the group keyed <paramref name="key"/> away under its heading, its items hidden until it opens again.</summary>
    /// <param name="key">The group's key.</param>
    public Task FoldGroupAsync(object? key)
        => _foldedGroupKeys.Add(key) ? NotifyStateAsync(isCounted: false) : Task.CompletedTask;

    /// <summary>Opens the group keyed <paramref name="key"/> again, its items shown under its heading.</summary>
    /// <param name="key">The group's key.</param>
    public Task UnfoldGroupAsync(object? key)
        => _foldedGroupKeys.Remove(key) ? NotifyStateAsync(isCounted: false) : Task.CompletedTask;

    /// <summary>Brings the item at <paramref name="index"/> on screen: a paged data view moves to its page, a virtualizing view scrolls it to the start of its viewport.</summary>
    /// <param name="index">The index of the item in the whole set.</param>
    /// <param name="cancellationToken">Canceled when the scroll is no longer wanted.</param>
    public async Task ScrollToItemAsync(int index, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);

        if (EnablePagination)
        {
            await HandlePageChangedAsync(index / PageSize + 1);
            return;
        }

        if (ActiveViewport is { } viewport)
        {
            try
            {
                await viewport.ScrollToItemAsync(index, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A newer scroll replaced this one.
            }
        }
    }

    /// <summary>Brings the item keyed <paramref name="key"/> on screen and gives it the focus, once the items on their way have arrived.</summary>
    /// <remarks>
    /// The item is looked for on the page shown, among the pages appended, or among the items a virtualizing view draws, which an item scrolled
    /// to by <see cref="ScrollToItemAsync"/> becomes; an item drawn without a marker, where the items take no focus, is scrolled to alone. A
    /// newer call replaces one still waiting.
    /// </remarks>
    /// <param name="key">The item's key, as <see cref="ItemKey"/> gives it.</param>
    /// <param name="cancellationToken">Canceled when the focus is no longer wanted.</param>
    /// <returns>Whether the item took the focus.</returns>
    public async Task<bool> FocusItemAsync(object key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        var request = ++_focusRequest;

        if (!RendererInfo.IsInteractive)
        {
            return false;
        }

        await _settledSignal.Task.WaitAsync(cancellationToken);

        if (IsDisposed || request != _focusRequest)
        {
            return false;
        }

        var index = IndexOfKey(key);

        // A view drawing the items the data view holds draws every one of them, so a key among neither names nothing on screen.
        if (index < 0 && !IsVirtualizing && !_itemTokens.TryGetToken(key, out _))
        {
            return false;
        }

        if (index >= 0 && ActivePositions is { } positions)
        {
            try
            {
                await positions.ScrollToPositionAsync(index, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A newer scroll replaced this one, so the item it was bringing on screen takes no focus.
                return false;
            }
        }

        return request == _focusRequest && await _selectionInteraction.RevealItemAsync(_itemTokens.GetToken(key));
    }

    private int IndexOfKey(object key)
    {
        for (var index = 0; index < _items.Count; index++)
        {
            if (Equals(ItemKey(_items[index]), key))
            {
                return index;
            }
        }

        return -1;
    }

    // A load or an append starting holds a host's focus until the items it brings arrive.
    private void HoldFocusRequests()
    {
        if (_settledSignal.Task.IsCompleted)
        {
            _settledSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <inheritdoc />
    /// <remarks>While the data view appends, a slice is read from the items loaded.</remarks>
    public ValueTask<DataViewPage<TItem>> LoadSliceAsync(int startIndex, int count, CancellationToken cancellationToken)
        => IsAppending
            ? ValueTask.FromResult(new DataViewPage<TItem>([.. _items.Skip(startIndex).Take(count)], _items.Count))
            : LoadSliceCoreAsync(startIndex, count, cancellationToken);

    /// <inheritdoc />
    public Task LoadMoreAsync()
    {
        if (IsDisposed || !IsAppending || !_hasLoaded || (!_hasMore && !_isAppendFailed))
        {
            return Task.CompletedTask;
        }

        // The action and the reader reaching the end share one request for the page they ask for, while it is on its way.
        if (_appendTask is { IsCompleted: false } pending)
        {
            return pending;
        }

        return _appendTask = AppendAsync();
    }

    // Appends the next page of the run the last load started; a new run cancels it, so its late answer adds nothing, and a failure keeps
    // the items shown and offers the page again.
    private async Task AppendAsync()
    {
        var run = _loadCancellation;
        var token = run?.Token ?? CancellationToken.None;
        _isAppendFailed = false;
        _isLoadingMore = true;
        HoldFocusRequests();
        await NotifyStateAsync();

        try
        {
            await ReadOnAsync(run, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            DataViewLog.AppendFailed(Context.Logger, exception, Context.RuntimeId);

            if (ReferenceEquals(_loadCancellation, run))
            {
                _isAppendFailed = true;
            }
        }
        finally
        {
            if (ReferenceEquals(_loadCancellation, run))
            {
                _isLoadingMore = false;
            }
        }

        if (!ReferenceEquals(_loadCancellation, run))
        {
            return;
        }

        if (IsVirtualizing && ActiveViewport is { } viewport)
        {
            await viewport.RefreshAsync();
        }

        AnnounceSettled();
        await NotifyStateAsync();
    }

    // Reads the next page, and on past a page that read positions it left out whole, so an empty page never ends the run while the
    // source holds more; a page that read nothing ends it.
    private async Task ReadOnAsync(CancellationTokenSource? run, CancellationToken token)
    {
        do
        {
            var page = await LoadSliceCoreAsync(_readCount, PageSize, token, includesGroupSizes: GroupBy is not null);

            if (token.IsCancellationRequested || !ReferenceEquals(_loadCancellation, run))
            {
                return;
            }

            _items = [.. _items, .. page.Items];
            TakeProgress(page, append: true);
            _groups = CreateGroups(_items, page.GroupSizes);
            await SetTotalItemCountAsync(page.TotalCount);

            if (page.Items.Count > 0)
            {
                return;
            }
        }
        while (_hasMore);
    }

    // Takes how far into the source a page read and whether more follows.
    private void TakeProgress(DataViewPage<TItem> page, bool append)
    {
        var pageReadCount = page.ReadCount ?? page.Items.Count;
        _readCount = (int)Math.Min(int.MaxValue, (long)(append ? _readCount : StartIndex) + pageReadCount);
        _positionCount = page.PositionCount;
        var total = page.PositionCount ?? page.TotalCount;
        _hasMore = pageReadCount > 0 && (page.HasMore ?? (total is { } count ? _readCount < count : pageReadCount >= PageSize));
        _isMoreReported = page.HasMore is true;
    }

    // The action after the items, which reads the next page, or offers it again where the last attempt failed, and stands hidden once
    // neither is left to do.
    private void RenderMore(RenderTreeBuilder builder)
    {
        builder.OpenComponent<FormaDataViewMore>(0);
        builder.AddComponentParameter(1, nameof(FormaDataViewMore.HasMore), _hasMore || _isAppendFailed);
        builder.AddComponentParameter(2, nameof(FormaDataViewMore.Busy), _isLoadingMore);
        builder.AddComponentParameter(3, nameof(FormaDataViewMore.IsFailed), _isAppendFailed);
        builder.AddComponentParameter(4, nameof(FormaDataViewMore.IsAutomatic), AppendMode == DataViewAppendMode.Automatic);
        builder.AddComponentParameter(5, nameof(FormaDataViewMore.OnLoadMore), EventCallback.Factory.Create(this, LoadMoreAsync));
        builder.AddComponentParameter(6, nameof(FormaDataViewMore.ItemCount), _items.Count);
        builder.AddComponentParameter(7, nameof(FormaDataViewMore.OnPress), EventCallback.Factory.Create(this, PressMoreAsync));
        builder.CloseComponent();
    }

    // A press of the action reads the next page and hands the focus on from the action to the first item it brought, or to the last item
    // where the page that ended the run brought none; a page that failed leaves the focus on the action offering it again.
    private async Task PressMoreAsync()
    {
        var run = _loadCancellation;
        var itemCount = _items.Count;
        await LoadMoreAsync();

        if (IsDisposed || _isAppendFailed || !ReferenceEquals(_loadCancellation, run) || _items.Count == 0 || (_items.Count == itemCount && _hasMore))
        {
            return;
        }

        var request = ++_focusRequest;
        var key = ItemKey(_items[Math.Min(itemCount, _items.Count - 1)]);
        await _settledSignal.Task;

        if (!IsDisposed && request == _focusRequest)
        {
            await _selectionInteraction.RevealItemAsync(_itemTokens.GetToken(key), LoadMoreSelector);
        }
    }

    // What the footer's status says while the data view appends: how many items show, of how many where the source counts what shows.
    private void RenderAppendStatus(RenderTreeBuilder builder)
        => builder.AddContent(0, _totalItemCount is { } total
            ? L["Showing {Shown} of {Total}", _items.Count, total].Value
            : L["[$ plural; one: Showing # item; other: Showing # items; $]", _items.Count].Value);

    /// <inheritdoc />
    public async Task SortByAsync(string name, DataViewSort<TItem> sort, DataViewSortDirection direction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(sort);

        // The sort the address asked for opens on the page the address names; any other starts at the first page.
        var isRequested = string.Equals(name, _requestedSortName, StringComparison.Ordinal) && direction == _requestedSortDirection;
        _sortName = name;
        _sort = sort;
        _sortDirection = direction;
        _requestedSortName = null;
        WriteAddress();

        if (!isRequested)
        {
            await MoveToPageAsync(1);
        }

        await LoadAsync();
    }

    /// <inheritdoc />
    public async Task ClearSortAsync()
    {
        // A data view that requires a sort returns to its default rather than to the source's order, and keeps its sort without one.
        if (RequiresSort)
        {
            if (DefaultSort is { } defaultSort)
            {
                await SortByAsync(defaultSort.Name, defaultSort.Sort, defaultSort.InitialDirection);
            }

            return;
        }

        _sortName = null;
        _sort = null;
        _sortDirection = DataViewSortDirection.Ascending;
        _requestedSortName = null;
        WriteAddress();

        await LoadAsync();
    }

    /// <inheritdoc />
    public async Task SelectAllAsync()
    {
        if (Items is null)
        {
            await SelectPageAsync();
            return;
        }

        if (!CanSelectAll)
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        if (IsDisposed)
        {
            return;
        }

        var token = _disposal.Token;
        DataViewPage<TItem> wholeSlice;

        try
        {
            wholeSlice = await LoadSliceCoreAsync(0, null, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The data view has gone, and there is no selection left to make.
            return;
        }

        var selectable = CreateSelection(wholeSlice.Items.Where(IsSelectable));

        if (!_selectionBounds.CanSelectAll(selectable.Count))
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        await ReplaceSelectionAsync(selectable);
    }

    /// <inheritdoc />
    public async Task SelectPageAsync()
    {
        if (!CanSelectPage)
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        var updatedSelection = CreateSelection(_selectedSet);
        updatedSelection.UnionWith(_items.Where(IsSelectable));
        await ReplaceSelectionAsync(updatedSelection);
    }

    /// <inheritdoc />
    public Task ClearSelectionAsync()
        => _selectedSet.Count == 0 ? Task.CompletedTask : ReplaceSelectionAsync(CreateSelection([]));

    /// <inheritdoc />
    public Task RunSelectionCommandAsync(DataViewCommand<TItem> command)
    {
        ArgumentNullException.ThrowIfNull(command);

        // A command the menu shows disabled, or one that stopped being able to act since the menu opened, runs on nothing.
        return CanRunCommand(command)
            ? OnSelectionCommand.InvokeAsync(new DataViewCommandInvocation<TItem> { Command = command, Items = [.. _selectedSet] })
            : Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task SetSelectingAsync(bool isSelecting)
    {
        var wasSelecting = IsSelecting;
        _isSelecting = isSelecting;

        // Stopping clears the selection, whose emptying reports the end of selecting.
        if (!isSelecting && _selectedSet.Count > 0)
        {
            await ReplaceSelectionAsync(CreateSelection([]));
            return;
        }

        if (wasSelecting != IsSelecting)
        {
            await SelectingChanged.InvokeAsync(IsSelecting);
            StateHasChanged();
            await NotifySelectionAsync();
        }
    }

    /// <summary>Clears the items on screen from the selection.</summary>
    /// <remarks>Clearing the page passes the selection's minimum, as clearing the whole selection does.</remarks>
    public Task ClearPageAsync()
    {
        if (PageSelectedCount == 0)
        {
            return Task.CompletedTask;
        }

        var updatedSelection = CreateSelection(_selectedSet);
        updatedSelection.ExceptWith(_items);

        return ReplaceSelectionAsync(updatedSelection);
    }

    /// <summary>Adds those of <paramref name="items"/> that can be selected to the selection, subject to the selection bounds.</summary>
    /// <param name="items">The items to select.</param>
    public async Task SelectAsync(IEnumerable<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var updatedSelection = CreateSelection(_selectedSet);
        updatedSelection.UnionWith(items.Where(IsSelectable));

        if (!_selectionBounds.CanSelectAll(updatedSelection.Count))
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        await ReplaceSelectionAsync(updatedSelection);
    }

    /// <summary>Removes <paramref name="items"/> from the selection, subject to the selection bounds.</summary>
    /// <param name="items">The items to clear.</param>
    public async Task DeselectAsync(IEnumerable<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var updatedSelection = CreateSelection(_selectedSet);
        updatedSelection.ExceptWith(items);

        if (updatedSelection.Count > 0 && _selectionBounds.Minimum is { } minimum && updatedSelection.Count < minimum)
        {
            await RejectSelectionAsync(SelectionBoundary.Minimum);
            return;
        }

        await ReplaceSelectionAsync(updatedSelection);
    }

    /// <inheritdoc />
    public void RegisterView(DataViewRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        // A view registering under a key takes it over from the one registered there before.
        _registrations.RemoveAll(existing => existing.Key == registration.Key);
        _registrations.Add(registration);
    }

    /// <inheritdoc />
    public void UnregisterView(DataViewRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        _registrations.Remove(registration);
        _itemTokens.EndPasses(registration.Viewport);
    }

    /// <inheritdoc />
    public async Task SwitchViewAsync(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!_registrations.Any(registration => registration.Key == key))
        {
            throw new ArgumentException($"No view is registered under '{key}'.", nameof(key));
        }

        if (key == ActiveViewKey)
        {
            return;
        }

        // A move still waiting for its item was the last view's, and the next view draws other items at its position.
        await _selectionInteraction.CancelSeekAsync();
        _activeViewKey = key;
        WriteAddress();
        await ViewChanged.InvokeAsync(key);
        await NotifyStateAsync();
    }

    // A companion view stands beside the active view, so the region lays them out across rather than down; a host arranging the
    // views itself is given the region whole.
    private string RegionClass
        => Layout == DataViewLayout.Host ? "forma-data-view-region forma-data-view-region-host"
            : _registrations.Any(registration => registration.IsCompanion) ? "forma-data-view-region forma-data-view-region-companions"
            : "forma-data-view-region";

    // The viewport of the view showing, which the engine scrolls and asks to fetch again.
    private IDataViewViewport? ActiveViewport
        => _registrations.FirstOrDefault(registration => registration.Key == ActiveViewKey)?.Viewport;

    // A virtualizing view reaches items beyond the ones it draws, by their positions in its order.
    private IDataViewPositions<TItem>? ActivePositions
        => IsVirtualizing ? ActiveViewport as IDataViewPositions<TItem> : null;

    /// <inheritdoc />
    public void BeginItemPass(IDataViewViewport view)
        => _itemTokens.BeginPass(view);

    /// <inheritdoc />
    public bool IsSelected(TItem item)
        => _selectedSet.Contains(item);

    /// <inheritdoc />
    public bool IsDisabled(TItem item)
        => IsItemDisabled?.Invoke(item) ?? false;

    private string? GetDisabledReason(TItem item)
        => IsDisabled(item) && ItemDisabledReason?.Invoke(item) is { } reason && !string.IsNullOrWhiteSpace(reason) ? reason : null;

    /// <inheritdoc />
    public string? GetDisabledReasonId(TItem item)
        => GetDisabledReason(item) is null ? null : DisabledReasons.GetTooltipId($"{ElementId}-item-{(_itemTokens.TryGetToken(ItemKey(item), out var token) ? token : GetItemToken(item))}");

    /// <inheritdoc />
    public string? GetItemDescribedBy(TItem item)
    {
        var describedBy = ItemAttributes?.Invoke(item)?.GetValueOrDefault("aria-describedby")?.ToString();

        if (GetDisabledReasonId(item) is not { } reasonId)
        {
            return describedBy;
        }

        return string.IsNullOrWhiteSpace(describedBy) ? reasonId : $"{describedBy} {reasonId}";
    }

    /// <inheritdoc />
    public RenderFragment? RenderDisabledReasonTooltip(TItem item)
    {
        if (GetDisabledReason(item) is not { } reason)
        {
            return null;
        }

        var tooltipId = GetDisabledReasonId(item);

        return builder =>
        {
            builder.OpenComponent<FormaTooltip>(0);
            builder.AddComponentParameter(1, nameof(FormaTooltip.Id), tooltipId);
            builder.AddComponentParameter(2, nameof(FormaTooltip.Text), reason);
            builder.CloseComponent();
        };
    }

    /// <inheritdoc />
    public bool IsSelectable(TItem item)
        => !IsDisabled(item) && (CanSelectItem?.Invoke(item) ?? true);

    /// <inheritdoc />
    public bool CanActivate(TItem item)
        => !IsDisabled(item) && (CanActivateItem?.Invoke(item) ?? true);

    /// <inheritdoc />
    public bool RespondsToPress(TItem item)
    {
        // Only the selection behavior answers a press, so an item drawn statically, or before the behavior attached, answers none.
        if (!RendererInfo.IsInteractive || !_hasSelectionAnswered || IsDisabled(item))
        {
            return false;
        }

        var pressSelects = EnableItemSelection || (ChecksOnPress && EnableCheckedSelection);
        var pressOpens = HasHierarchy && HasChildren is { } hasChildren && hasChildren(item);
        return (pressSelects && IsSelectable(item)) || (CanActivate(item) && (pressOpens || OnItemClick.HasDelegate));
    }

    /// <inheritdoc />
    public bool CanFocus(TItem item)
        => CanFocusItem?.Invoke(item) ?? true;

    /// <inheritdoc />
    public bool IsMuted(TItem item)
        => IsDisabled(item) || (IsSelectable(item) && !CanInteractWith(item));

    /// <inheritdoc />
    public bool CanInteractWith(TItem item)
        => EnableCheckedSelection ? CanToggle(item) : CanSelect(item);

    /// <inheritdoc />
    public int GetItemToken(TItem item)
        => _itemTokens.GetToken(ItemKey(item), item);

    /// <inheritdoc />
    public int GetItemToken(TItem item, IDataViewViewport view)
        => _itemTokens.GetToken(ItemKey(item), item, view);

    /// <inheritdoc />
    public bool TryGetItem(int token, [MaybeNullWhen(false)] out TItem item)
        => _itemTokens.TryGetItem(token, out item);

    /// <inheritdoc />
    public void RegisterItem(IDataViewItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        _itemRounds.Register(item);
    }

    /// <inheritdoc />
    public void UnregisterItem(IDataViewItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        _itemRounds.Unregister(item);
    }

    /// <inheritdoc />
    public bool TryJoinRound(IDataViewItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return _itemRounds.TryJoin(item);
    }

    /// <inheritdoc />
    public Task ToggleGroupAsync(DataViewGroup<TItem> group)
    {
        ArgumentNullException.ThrowIfNull(group);

        return IsFolded(group) ? UnfoldGroupAsync(group.Key) : FoldGroupAsync(group.Key);
    }

    /// <inheritdoc />
    public Task LoadRootsAsync()
        => LoadChildrenCoreAsync(default);

    /// <inheritdoc />
    public Task LoadChildrenAsync(TItem parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return LoadChildrenCoreAsync(parent);
    }

    // The source is asked once for a node's children, or the roots for none, and the answer kept until the source or the sort changes.
    private async Task LoadChildrenCoreAsync(TItem? parent)
    {
        if (IsDisposed)
        {
            return;
        }

        var token = _disposal.Token;
        var key = GetNodeKey(parent);

        if (!_nodes.TryGetValue(key, out var node))
        {
            node = new NodeState();
            _nodes[key] = node;
        }

        if ((node.Children is not null && !node.IsStale) || node.IsLoading)
        {
            return;
        }

        // Children read again, as a refresh reads an open node's, are new instances of the items its nodes draw, which is counted.
        var isReread = node.Children is not null;
        node.Item = parent;
        node.IsLoading = true;
        await NotifyStateAsync(isCounted: false);
        List<TItem> children;

        try
        {
            var answer = await AskForChildrenAsync(parent, token);
            children = node.Children = [.. answer.Items];
            node.IsStale = false;
            RecordParent(answer.Items, parent);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The data view has gone, and the answer has nowhere to show.
            return;
        }
        finally
        {
            node.IsLoading = false;
        }

        await NotifyStateAsync(isCounted: isReread);

        // An answer for a state a new source replaced is asked for again, and opens what it holds then.
        if (_nodes.TryGetValue(key, out var liveNode) && ReferenceEquals(liveNode, node))
        {
            await OpenNamedNodesAsync(children);
        }

        await RevealCurrentAsync();
    }

    // The nodes the host named open as the level holding them first loads, each once, so only the branches on the way to them are asked for.
    private Task OpenNamedNodesAsync(IReadOnlyList<TItem> children)
    {
        if (_pendingOpenKeys is not { Count: > 0 } keys)
        {
            return Task.CompletedTask;
        }

        List<Task> loads = [];

        foreach (var child in children)
        {
            if (keys.Remove(ItemKey(child)) && CanOpen(child))
            {
                GetNodeState(child).IsOpen = true;
                loads.Add(LoadChildrenCoreAsync(child));
            }
        }

        return Task.WhenAll(loads);
    }

    // The current node shows in the tree once the data view knows the ancestors that reach it from a root, which then open from the top down.
    private async Task RevealCurrentAsync()
    {
        if (!_revealsCurrent || _isRevealing)
        {
            return;
        }

        List<TItem> ancestors = [];
        HashSet<object> visitedKeys = [];
        var step = _currentItem;

        while (step is not null)
        {
            // A path not yet loaded waits for the level holding it, and a source whose parents run in a circle reaches no root at all.
            if (!visitedKeys.Add(ItemKey(step)))
            {
                _revealsCurrent = false;
                return;
            }

            if (!_parents.TryGetValue(ItemKey(step), out var parent))
            {
                return;
            }

            if (parent is not null)
            {
                ancestors.Add(parent);
            }

            step = parent;
        }

        _revealsCurrent = false;
        _isRevealing = true;

        try
        {
            for (var index = ancestors.Count - 1; index >= 0; index--)
            {
                if (!IsOpen(ancestors[index]))
                {
                    await OpenNodeAsync(ancestors[index]);
                }
            }
        }
        finally
        {
            _isRevealing = false;
        }

        // A node that became current while the last one was being revealed is revealed in turn.
        await RevealCurrentAsync();
    }

    /// <inheritdoc />
    public async Task OpenNodeAsync(TItem node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!CanOpen(node))
        {
            return;
        }

        GetNodeState(node).IsOpen = true;
        await LoadChildrenCoreAsync(node);
        await NotifyStateAsync(isCounted: false);
    }

    /// <inheritdoc />
    public Task CloseNodeAsync(TItem node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!_nodes.TryGetValue(GetNodeKey(node), out var state) || !state.IsOpen)
        {
            return Task.CompletedTask;
        }

        // A node the reader closes outranks a reveal still waiting for the path to the current node.
        state.IsOpen = false;
        _revealsCurrent = false;

        return NotifyStateAsync(isCounted: false);
    }

    /// <inheritdoc />
    public async Task MakeCurrentAsync(TItem? item)
    {
        // The one place the current node changes, which refuses a node that cannot be activated, and one the host refuses, before anything changes.
        if (Equals(GetNodeKey(item), GetNodeKey(_currentItem)) || (item is not null && !CanActivate(item)))
        {
            return;
        }

        // A move made, or a node the host set, while the host was still answering supersedes the change it answered.
        var changeCount = ++_currentChangeCount;

        if (OnCurrentItemChanging.HasDelegate)
        {
            var change = new DataViewCurrentItemChange<TItem>(item, _currentItem);
            await OnCurrentItemChanging.InvokeAsync(change);

            if (change.IsRefused || changeCount != _currentChangeCount)
            {
                return;
            }
        }

        SetCurrentItem(item);
        await CurrentItemChanged.InvokeAsync(item);
        await RevealCurrentAsync();

        // A node's children are a set of their own, which starts on its first page.
        await MoveToPageAsync(1);
        await LoadAsync();
    }

    // A node that becomes current is revealed in the tree, as far as the data view knows the way to it.
    private void SetCurrentItem(TItem? item)
    {
        if (!Equals(GetNodeKey(item), GetNodeKey(_currentItem)))
        {
            _revealsCurrent = item is not null;
        }

        _currentItem = item;
    }

    /// <inheritdoc />
    public Task SelectItemAsync(TItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return SelectAloneAsync(item);
    }

    /// <inheritdoc />
    public async Task ToggleSelectionAsync(TItem item, bool isSelected)
    {
        if (isSelected == IsSelected(item) || (isSelected && !IsSelectable(item)))
        {
            return;
        }

        // Checking a second item of a selection that holds one at most chooses it in place of the first, in one change.
        if (isSelected && _selectionBounds.IsSingle)
        {
            await ReplaceSelectionAsync(CreateSelection([item]));
            return;
        }

        if (!CanToggle(item))
        {
            await RejectSelectionAsync(isSelected ? SelectionBoundary.Maximum : SelectionBoundary.Minimum);
            return;
        }

        var updatedSelection = CreateSelection(_selectedSet);

        if (isSelected)
        {
            updatedSelection.Add(item);
        }
        else
        {
            updatedSelection.Remove(item);
        }

        await ReplaceSelectionAsync(updatedSelection);
    }

    /// <inheritdoc />
    public Task ToggleMasterAsync()
        => CheckedSelectionOptions.SelectAllMode switch
        {
            SelectAllMode.None => Task.CompletedTask,
            _ when MasterReachesSet => _selectedSet.Count > 0 ? ClearSelectionAsync() : SelectAllAsync(),
            _ => PageSelectedCount > 0 ? ClearPageAsync() : SelectPageAsync(),
        };

    /// <inheritdoc />
    public Task ActivateAsync(TItem item)
    {
        if (!CanActivate(item))
        {
            return Task.CompletedTask;
        }

        return HasHierarchy && HasChildren is { } hasChildren && hasChildren(item)
            ? MakeCurrentAsync(item)
            : OnItemClick.InvokeAsync(item);
    }

    /// <inheritdoc />
    public void Subscribe(Func<Task> callback)
        => _stateNotifier.Subscribe(callback);

    /// <inheritdoc />
    public void Unsubscribe(Func<Task> callback)
        => _stateNotifier.Unsubscribe(callback);

    /// <summary>Replaces or toggles the selection with a single item.</summary>
    /// <param name="itemToken">The token of the item the gesture landed on.</param>
    /// <param name="isAdditive">Whether the gesture toggles the item rather than replacing the selection with it.</param>
    [JSInvokable]
    public Task HandleSelectAsync(int itemToken, bool isAdditive)
        => RunOnRendererAsync(() => SelectTokenAsync(itemToken, isAdditive));

    private async Task SelectTokenAsync(int itemToken, bool isAdditive)
    {
        if (!_itemTokens.TryGetItem(itemToken, out var item))
        {
            return;
        }

        if (isAdditive)
        {
            await ToggleSelectionAsync(item, !IsSelected(item));
            return;
        }

        await SelectAloneAsync(item);
    }

    // A plain press selects the item alone, subject to the bounds; one landing on an item that cannot be selected leaves the selection as it is.
    private async Task SelectAloneAsync(TItem item)
    {
        if (!IsSelectable(item))
        {
            return;
        }

        if (!CanSelect(item))
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        await ReplaceSelectionAsync(CreateSelection([item]));
    }

    /// <summary>Activates the item an activating press or Enter on its marker landed on.</summary>
    /// <param name="itemToken">The token of the item.</param>
    [JSInvokable]
    public Task HandleActivateAsync(int itemToken)
        => RunOnRendererAsync(() => _itemTokens.TryGetItem(itemToken, out var item) ? ActivateAsync(item) : Task.CompletedTask);

    /// <summary>Checks or unchecks the box of the item a checking press landed on, or activates the item where it cannot be selected.</summary>
    /// <param name="itemToken">The token of the item.</param>
    /// <remarks>A selected item that cannot be selected is unchecked, as its box unchecks it; a disabled one is left as it is.</remarks>
    [JSInvokable]
    public Task HandleCheckAsync(int itemToken)
        => RunOnRendererAsync(() => CheckTokenAsync(itemToken));

    private Task CheckTokenAsync(int itemToken)
    {
        if (!_itemTokens.TryGetItem(itemToken, out var item))
        {
            return Task.CompletedTask;
        }

        return IsSelectable(item) || (IsSelected(item) && !IsDisabled(item))
            ? ToggleSelectionAsync(item, !IsSelected(item))
            : ActivateAsync(item);
    }

    /// <summary>Checks the item a finger or a pen held, which starts selecting where nothing was checked.</summary>
    /// <param name="itemToken">The token of the item held.</param>
    /// <remarks>A token naming no item the view holds, or an item that can't be selected or is checked already, changes nothing.</remarks>
    [JSInvokable]
    public Task HandleHoldAsync(int itemToken)
        => RunOnRendererAsync(() => EnableCheckedSelection && _itemTokens.TryGetItem(itemToken, out var item) && IsSelectable(item) && !IsSelected(item)
            ? ToggleSelectionAsync(item, true)
            : Task.CompletedTask);

    /// <summary>Replaces or extends the selection with a contiguous range of items.</summary>
    /// <param name="itemTokens">The tokens of the items in the range, as the transfer carries them.</param>
    /// <param name="isAdditive">Whether the range extends the selection rather than replacing it.</param>
    /// <remarks>A gesture carrying no list of tokens is refused and logged; a token naming no item the view holds names nothing to select.</remarks>
    [JSInvokable]
    public Task HandleRangeSelectAsync(JSTransfer itemTokens, bool isAdditive)
        => RunOnRendererAsync(() => SelectTokenRangeAsync(itemTokens, isAdditive));

    private async Task SelectTokenRangeAsync(JSTransfer itemTokens, bool isAdditive)
    {
        if (itemTokens is null)
        {
            DataViewLog.RangeRefused(Context.Logger, Context.RuntimeId);
            return;
        }

        JsonElement tokens;

        try
        {
            tokens = await itemTokens.ReadJsonAsync(RangeTokensLength);
        }
        catch (JSTransferException ex)
        {
            DataViewLog.RangeLost(Context.Logger, ex, Context.RuntimeId);
            return;
        }

        if (tokens.ValueKind is not JsonValueKind.Array)
        {
            DataViewLog.RangeRefused(Context.Logger, Context.RuntimeId);
            return;
        }

        List<TItem> range = [];

        foreach (var token in tokens.EnumerateArray())
        {
            if (token.TryGetInt32(out var itemToken) && _itemTokens.TryGetItem(itemToken, out var item))
            {
                range.Add(item);
            }
        }

        await SelectRangeAsync(range, isAdditive, range.Count > 0 ? range[^1] : default);
    }

    /// <summary>Replaces or extends the selection with the items the active view reaches between two positions in its order.</summary>
    /// <param name="fromPosition">The position of the range's anchor.</param>
    /// <param name="toPosition">The position of the item the gesture landed on.</param>
    /// <param name="isAdditive">Whether the range extends the selection rather than replacing it.</param>
    /// <remarks>A range from or to a position below the first is refused and logged; one reaching past the set selects the items in it.</remarks>
    [JSInvokable]
    public Task HandleRangeSelectByPositionAsync(int fromPosition, int toPosition, bool isAdditive)
        => RunOnRendererAsync(() => SelectPositionRangeAsync(fromPosition, toPosition, isAdditive));

    private async Task SelectPositionRangeAsync(int fromPosition, int toPosition, bool isAdditive)
    {
        if (ActivePositions is not { } positions)
        {
            return;
        }

        if (fromPosition < 0 || toPosition < 0)
        {
            DataViewLog.RangeRefused(Context.Logger, Context.RuntimeId);
            return;
        }

        if (positions.GetEdgePosition(isLast: true) is not { } lastPosition)
        {
            return;
        }

        var first = Math.Min(fromPosition, toPosition);
        var last = Math.Min(Math.Max(fromPosition, toPosition), lastPosition);

        // Where every item can be selected and no group is folded, a range selects as many items as it spans, so one the maximum
        // cannot hold is refused unread.
        if (first <= last && !_selectionBounds.IsSingle && CanSelectItem is null && IsItemDisabled is null && _foldedGroupKeys.Count == 0 && !_selectionBounds.CanSelectAll(last - first + 1))
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        var order = _orderVersion;
        var cancellation = await BeginRangeReadAsync();
        var token = cancellation.Token;
        IReadOnlyList<TItem> range;

        try
        {
            range = await positions.ReadAsync(first, last, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }

        // The positions were read against the order as it stood; a new one leaves them naming other items, as a newer range does.
        if (order == _orderVersion && !token.IsCancellationRequested && range.Count > 0)
        {
            await SelectRangeAsync(range, isAdditive, toPosition >= fromPosition ? range[^1] : range[0]);
        }
    }

    // A range or a move reads the items it reaches for itself alone, so a newer one ends the read before it.
    private async Task<CancellationTokenSource> BeginRangeReadAsync()
    {
        if (_rangeCancellation is { } supersededCancellation)
        {
            await supersededCancellation.CancelAsync();
            supersededCancellation.Dispose();
        }

        return _rangeCancellation = new CancellationTokenSource();
    }

    /// <summary>Moves to the first or the last item the active view reaches.</summary>
    /// <remarks>The move selects by its mode, the view scrolls the item into range, and the selection behavior lands the focus on it once it is drawn.</remarks>
    /// <param name="request">The request the behavior names the move by.</param>
    /// <param name="isLast">Whether the move reaches the last item rather than the first.</param>
    /// <param name="mode">How the move selects: <c>select</c> the item alone, <c>extend</c> the range from the anchor, or <c>focus</c> the item alone.</param>
    /// <param name="anchorPosition">The position of the range's anchor, for a move that extends.</param>
    /// <remarks>A mode the behavior doesn't name, or an anchor below the first position, is logged and left unused, so the move lands the focus alone.</remarks>
    [JSInvokable]
    public Task HandleSeekAsync(int request, bool isLast, string mode, int? anchorPosition)
        => RunOnRendererAsync(() => SeekEdgeAsync(request, isLast, mode, anchorPosition));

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

    private async Task SeekEdgeAsync(int request, bool isLast, string mode, int? anchorPosition)
    {
        var order = _orderVersion;
        var view = ActiveViewKey;

        // A move the order or the view changed under is let go, so it never takes the focus back afterward.
        bool IsCurrent()
        {
            return order == _orderVersion && view == ActiveViewKey;
        }

        // Every way out answers the behavior, landing the focus or letting the move go, so a move that failed never holds its end.
        var isLanded = false;

        try
        {
            if (ActivePositions is not { } positions || positions.GetEdgePosition(isLast) is not { } position)
            {
                return;
            }

            if (mode is not (SeekSelect or SeekExtend or SeekFocus) || (mode == SeekExtend && anchorPosition < 0))
            {
                DataViewLog.SeekRefused(Context.Logger, Context.RuntimeId);
                mode = SeekFocus;
            }

            var cancellation = await BeginRangeReadAsync();
            var token = cancellation.Token;

            // A move a newer one replaced is let go as one the order changed under is.
            bool IsWanted()
            {
                return IsCurrent() && !token.IsCancellationRequested;
            }

            if (mode == SeekSelect && await positions.ReadAsync(position, position, token) is [var item] && IsWanted())
            {
                await SelectAloneAsync(item);
            }
            else if (mode == SeekExtend && anchorPosition is { } anchor)
            {
                var range = await positions.ReadAsync(Math.Min(anchor, position), Math.Max(anchor, position), token);

                if (IsWanted() && range.Count > 0)
                {
                    await SelectRangeAsync(range, isAdditive: false, position >= anchor ? range[^1] : range[0]);
                }
            }

            if (IsWanted())
            {
                await positions.ScrollToPositionAsync(position, token);
            }

            if (IsWanted())
            {
                isLanded = true;
                await _selectionInteraction.FocusItemAsync(request, position);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer move or scroll replaced this one's read or its scroll.
        }
        finally
        {
            if (!isLanded)
            {
                await _selectionInteraction.CancelSeekAsync();
            }
        }
    }

    // A range select is a whole-set replacement, so it is judged as a master select-all is, over the items in it that can be selected;
    // where the selection holds one item at most, the range chooses the item it reached, and one that cannot be chosen leaves the selection.
    private async Task SelectRangeAsync(IReadOnlyList<TItem> range, bool isAdditive, TItem? reachedItem)
    {
        if (_selectionBounds.IsSingle)
        {
            if (reachedItem is not null && IsSelectable(reachedItem) && !(_selectedSet.Count == 1 && IsSelected(reachedItem)))
            {
                await ReplaceSelectionAsync(CreateSelection([reachedItem]));
            }

            return;
        }

        var updatedSelection = CreateSelection(isAdditive ? _selectedSet : []);
        updatedSelection.UnionWith(range.Where(IsSelectable));

        if (!_selectionBounds.CanSelectAll(updatedSelection.Count))
        {
            await RejectSelectionAsync(SelectionBoundary.Maximum);
            return;
        }

        await ReplaceSelectionAsync(updatedSelection, reachedItem);
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Add("forma-data-view")
            .Add("forma-data-view-busy", _isBusy || IsAttaching)
            .Add("forma-data-view-selecting", IsSelecting);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _disposal.CancelAsync();
        _disposal.Dispose();

        // A page or a load asked for once the data view has gone finds no run to join.
        if (_loadCancellation is not null)
        {
            await _loadCancellation.CancelAsync();
            _loadCancellation.Dispose();
            _loadCancellation = null;
        }

        if (_rangeCancellation is not null)
        {
            await _rangeCancellation.CancelAsync();
            _rangeCancellation.Dispose();
            _rangeCancellation = null;
        }

        await _selectionInteraction.DisposeAsync();
        await _heightReservation.DisposeAsync();
        _selfReference?.Dispose();

        // A host's focus still waiting for the items ends with nothing to focus.
        _settledSignal.TrySetResult();
        await base.DisposeAsyncCore();
    }

    private void RenderDefaultEmpty(RenderTreeBuilder builder)
        => builder.AddContent(0, L["No items."]);

    private void RenderLoadFailed(RenderTreeBuilder builder)
        => builder.AddContent(0, L["The items could not be loaded."]);

    // The part each round of items draws again in; it has no parameters, so the data view drawing again passes it nothing.
    private static void RenderRoundHost(RenderTreeBuilder builder)
    {
        builder.OpenComponent<FormaDataViewRoundHost>(0);
        builder.CloseComponent();
    }

    private void RenderDefaultLoading(RenderTreeBuilder builder)
    {
        builder.OpenComponent<FormaSpinner>(0);
        builder.AddComponentParameter(1, nameof(FormaSpinner.Label), L["Loading"].Value);
        builder.CloseComponent();
    }

    // A selected item can be cleared, and an unselected one added while it can be selected and the maximum allows, or chosen in place
    // of the last where the selection holds one item at most.
    private bool CanSelect(TItem item)
        => IsSelected(item) || (IsSelectable(item) && (_selectionBounds.IsSingle || _selectionBounds.CanAdd(_selectedSet.Count)));

    // A box keeps both bounds, checking stopping at the maximum and unchecking at the minimum; a plain press or a range replaces
    // the whole selection and passes the minimum.
    private bool CanToggle(TItem item)
        => IsSelected(item)
            ? _selectionBounds.CanRemove(_selectedSet.Count)
            : CanSelect(item);

    private HashSet<TItem> CreateSelection(IEnumerable<TItem> items)
        => new(items, _keyComparer);

    private static string GetItemText(TItem item)
        => item.ToString() ?? string.Empty;

    // The roots stand under no node, so they are kept under a key of their own.
    private static readonly object RootsKey = new();

    private object GetNodeKey(TItem? node)
        => node is null ? RootsKey : ItemKey(node);

    private NodeState GetNodeState(TItem node)
    {
        var key = GetNodeKey(node);

        if (!_nodes.TryGetValue(key, out var state))
        {
            state = new NodeState();
            _nodes[key] = state;
        }

        return state;
    }

    private void RecordParent(IReadOnlyList<TItem> children, TItem? parent)
    {
        foreach (var child in children)
        {
            _parents[ItemKey(child)] = parent;
        }
    }

    // A node's children come sorted as the data view is, whole and ungrouped, since the tree shows a level at a time.
    private async ValueTask<DataViewPage<TItem>> AskForChildrenAsync(TItem? parent, CancellationToken cancellationToken)
    {
        var request = new DataViewRequest<TItem>(0, null, parent, null, _sort, _sortDirection, cancellationToken)
        {
            Kind = DataViewRequestKind.Children,
        };

        if (ItemsProvider is { } provider)
        {
            return await provider(request);
        }

        var query = request.ApplySorting(FilterChildren(Items!, parent));
        var items = await GetExecutor(query).ToArrayAsync(query, cancellationToken);

        return new DataViewPage<TItem>(items, items.Length);
    }

    // The items naming parent as theirs, compared in the store on the member the parent key reads, so a store-backed set filters where it stands.
    private IQueryable<TItem> FilterChildren(IQueryable<TItem> source, TItem? parent)
    {
        if (ParentKey is not { } parentKey)
        {
            return source;
        }

        var body = parentKey.Body;

        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
        {
            body = conversion.Operand;
        }

        var key = parent is null ? null : ItemKey(parent);

        // A member that cannot be null names no root, so the roots are the items whose parent is nowhere in the set.
        if (key is null && body.Type.IsValueType && Nullable.GetUnderlyingType(body.Type) is null)
        {
            return source.Where(Expression.Lambda<Func<TItem, bool>>(Expression.Constant(false), parentKey.Parameters[0]));
        }

        // The key is typed as the parent's own; a nullable member takes it converted, so an int key compares with an int? parent.
        Expression constant = Expression.Constant(key, key is null ? body.Type : key.GetType());

        if (constant.Type != body.Type)
        {
            constant = Expression.Convert(constant, body.Type);
        }

        var comparison = Expression.Equal(body, constant);

        return source.Where(Expression.Lambda<Func<TItem, bool>>(comparison, parentKey.Parameters[0]));
    }

    /// <summary>What the data view keeps of a node the tree has opened or asked about: the node, its children once answered and whether they came, or were coming, from a source since replaced, and whether it is open or still loading.</summary>
    private sealed class NodeState
    {
        public TItem? Item { get; set; }

        public List<TItem>? Children { get; set; }

        public bool IsStale { get; set; }

        public bool IsOpen { get; set; }

        public bool IsLoading { get; set; }
    }

    // The roots and every open node, the nodes a tree shows, are asked for their children again from the source as it now is; a closed node asks when it opens.
    private async Task RefreshStaleNodesAsync()
    {
        var shownNodes = _nodes.Where(pair => pair.Value.IsStale && (ReferenceEquals(pair.Key, RootsKey) || pair.Value.IsOpen)).ToList();

        foreach (var (key, node) in shownNodes)
        {
            await LoadChildrenCoreAsync(ReferenceEquals(key, RootsKey) ? default : node.Item);
        }
    }

    /// <summary>The attribute an element carries to be an item, whatever the view draws it as, its value the item's token.</summary>
    internal const string ItemAttribute = "data-item";

    // The selection interaction reads a click and a key against the item the marker sits in, which every view marks the same way.
    private const string ItemSelector = "[" + ItemAttribute + "]";

    /// <summary>The attribute a part of an item carries when it holds the item's own controls, its box's cell or a card's actions, whose presses are those controls' own.</summary>
    internal const string ControlAttribute = "data-item-control";

    // The attribute an item a virtualizing view draws carries its position in the view's order in.
    private const string PositionAttribute = "data-item-position";

    private const string SeekSelect = "select";

    private const string SeekExtend = "extend";

    private const string SeekFocus = "focus";

    private const string ControlSelector = "[" + ControlAttribute + "]";

    /// <summary>The attribute the element a view draws for an item carries, its row, card, list item or node, whose controls are the item's.</summary>
    internal const string ItemRootAttribute = "data-item-root";

    private const string ItemRootSelector = "[" + ItemRootAttribute + "]";

    // The attribute a host gives the control inside an item that opens the item's actions.
    private const string ItemActionsSelector = "[data-item-actions]";

    // The attribute an item a swipe has shown the actions of carries, which a narrow view's stylesheet draws them for.
    private const string SwipedAttribute = "data-swiped";

    // The attribute the element a view draws its empty state in carries, whose first control takes a focus the last item lost.
    private const string EmptyStateAttribute = "data-empty-state";

    private const string EmptyStateSelector = "[" + EmptyStateAttribute + "]";

    // The attribute the Load More action's element carries, which a press of the action hands the focus on from.
    private const string LoadMoreSelector = "[data-load-more]";

    private bool GathersControls
        => TabOrder == DataViewTabOrder.ActiveItem;

    // The items arrive with each group's members standing together, so a group is a run of one key.
    // A virtualizing view fetches the items as it scrolls, so its groups are the whole set's, known by their sizes alone.
    private List<DataViewGroup<TItem>> CreateGroups(IReadOnlyList<DataViewGroupSize>? sizes)
        => GroupBy is { } grouping && sizes is not null
            ? [.. sizes.Where(size => size.Count > 0).Select(size => grouping.CreateGroup(size.Key, [], Context.CultureState) with { Count = size.Count })]
            : [];

    // The groups of the items shown, each counting its whole group where the source says how many each holds.
    private List<DataViewGroup<TItem>> CreateGroups(IReadOnlyList<TItem> items, IReadOnlyList<DataViewGroupSize>? sizes)
    {
        var groups = CreateGroups(items);

        if (sizes is null)
        {
            return groups;
        }

        return [.. groups.Select(group => sizes.FirstOrDefault(size => Equals(size.Key, group.Key)) is { } size ? group with { Count = size.Count } : group)];
    }

    private List<DataViewGroup<TItem>> CreateGroups(IReadOnlyList<TItem> items)
    {
        if (GroupBy is not { } grouping || items.Count == 0)
        {
            return [];
        }

        List<DataViewGroup<TItem>> groups = [];
        List<TItem> members = [];
        var key = grouping.GetKey(items[0]);

        foreach (var item in items)
        {
            var itemKey = grouping.GetKey(item);

            if (!Equals(itemKey, key))
            {
                groups.Add(grouping.CreateGroup(key, members, Context.CultureState));
                members = [];
                key = itemKey;
            }

            members.Add(item);
        }

        groups.Add(grouping.CreateGroup(key, members, Context.CultureState));

        return groups;
    }

    private async Task ReplaceSelectionAsync(HashSet<TItem> updatedSelection, TItem? reachedItem = default)
    {
        // Selecting a check started ends once nothing is checked; selecting a command started lasts until a command stops it.
        var wasSelecting = IsSelecting;
        var previousSelection = _selectedSet;
        _selectedSet = updatedSelection;
        RedrawSelectionChanges(previousSelection, reachedItem);
        IReadOnlyList<TItem> reportedItems = [.. updatedSelection];
        _reportedSelection = reportedItems;
        await SelectedItemsChanged.InvokeAsync(reportedItems);

        if (wasSelecting != IsSelecting)
        {
            await SelectingChanged.InvokeAsync(IsSelecting);
            StateHasChanged();
        }

        await NotifySelectionAsync();
    }

    // Only the items whose selection changed draw again, nearest the item the gesture reached first, so the items in front of the reader
    // change first; a selection reaching or leaving one of its bounds changes whether every item's control can act, and draws them all.
    private void RedrawSelectionChanges(HashSet<TItem> previousSelection, TItem? reachedItem)
    {
        if (IsBoundCrossed(previousSelection.Count, _selectedSet.Count))
        {
            _itemRounds.Redraw(OrderFromReach(_itemRounds.ItemKeys, reachedItem));
            return;
        }

        var changedItems = previousSelection.Where(item => !_selectedSet.Contains(item)).Concat(_selectedSet.Where(item => !previousSelection.Contains(item)));
        _itemRounds.Redraw(OrderFromReach(changedItems.Select(ItemKey), reachedItem));
    }

    // Whether an item's control can act differs between the two counts: checking more stops at the maximum, beside a choice of
    // one, which a new choice replaces, and unchecking a box stops at the minimum.
    private bool IsBoundCrossed(int previousCount, int count)
        => (!_selectionBounds.IsSingle && _selectionBounds.CanAdd(previousCount) != _selectionBounds.CanAdd(count))
            || (EnableCheckedSelection && _selectionBounds.CanRemove(previousCount) != _selectionBounds.CanRemove(count));

    // The keys of the items a component draws, nearest the item reached first, or in the order shown where none was; keys one round
    // draws whole keep the order they came in. A key no component draws is left out, since no component can draw it again.
    private List<object> OrderFromReach(IEnumerable<object> keys, TItem? reachedItem)
    {
        var keyCount = 0;
        List<object> orderedKeys = [];

        foreach (var key in keys)
        {
            keyCount++;

            if (_itemRounds.IsDrawn(key))
            {
                orderedKeys.Add(key);
            }
        }

        if (keyCount <= ItemRounds.RoundSize)
        {
            return orderedKeys;
        }

        Dictionary<object, int> positions = [];

        for (var position = 0; position < _items.Count; position++)
        {
            positions.TryAdd(ItemKey(_items[position]), position);
        }

        var reachedPosition = reachedItem is not null && positions.TryGetValue(ItemKey(reachedItem), out var reached) ? reached : 0;

        return [.. orderedKeys.OrderBy(key => positions.TryGetValue(key, out var keyPosition) ? Math.Abs(keyPosition - reachedPosition) : int.MaxValue)];
    }

    private Task RejectSelectionAsync(SelectionBoundary boundary)
        => OnSelectionRejected.HasDelegate
            ? OnSelectionRejected.InvokeAsync(new SelectionRejected
            {
                Boundary = boundary,
                Limit = (boundary == SelectionBoundary.Minimum ? _selectionBounds.Minimum : _selectionBounds.Maximum).GetValueOrDefault(),
            })
            : Task.CompletedTask;

    // A host binding the page draws the data view again with it while PageChanged runs, which loads the page; it isn't asked for twice.
    private async Task HandlePageChangedAsync(int page)
    {
        var order = _orderVersion;
        await MoveToPageAsync(page);

        if (order == _orderVersion)
        {
            await LoadAsync();
        }
    }

    private async Task MoveToPageAsync(int page)
    {
        if (_page == page)
        {
            return;
        }

        _page = page;
        WriteAddress();
        await PageChanged.InvokeAsync(page);
    }

    private async Task LoadAsync(bool asksNodesAgain = false)
    {
        if (IsDisposed)
        {
            return;
        }

        // Every load may order the items anew, so a position read against the last order names nothing now.
        _orderVersion++;
        if (_loadCancellation is { } supersededCancellation)
        {
            await supersededCancellation.CancelAsync();
            supersededCancellation.Dispose();
        }

        var cancellation = _loadCancellation = new CancellationTokenSource();
        var source = (object?)Items ?? ItemsProvider;
        _isBusy = true;
        HoldFocusRequests();
        _ = AnnounceLoadingAsync(cancellation);
        _loadedPage = _page;
        _loadedPageSize = PageSize;
        _loadedPagination = EnablePagination;
        _loadedGrouping = GroupBy;
        _loadedParentKey = GetNodeKey(_currentItem);

        // The children a tree keeps were sorted and read from the source as it was, so a refresh, a new source or a new sort asks
        // again; the nodes the reader opened stay open, and their children go on showing until the answer comes. A fresh state per
        // node leaves an answer still on its way from the source as it was nowhere to land, and the node it was for is asked again.
        object sortToken = (_sortName, _sortDirection);
        var areNodesStale = asksNodesAgain || !IsLoadedSource(source) || !Equals(_loadedSortToken, sortToken);

        if (areNodesStale)
        {
            foreach (var (key, node) in _nodes.ToList())
            {
                _nodes[key] = new NodeState { Item = node.Item, Children = node.Children, IsStale = node.Children is not null || node.IsLoading, IsOpen = node.IsOpen };
            }

            _loadedSortToken = sortToken;
        }

        _loadedSource = source;

        // The source's own failure shows as the error state; one in what the data view does with its answer, a host's callback among
        // it, reaches the renderer.
        var isReadingSource = true;

        try
        {
            // A virtualizing view fetches its own slices, so the engine asks for the count alone, with the size of each group where it groups;
            // an appending one lays out the pages loaded, so the engine reads the first.
            var isCounting = IsVirtualizing && !IsAppending;
            var page = isCounting
                ? await LoadSliceCoreAsync(0, 0, cancellation.Token, includesGroupSizes: GroupBy is not null)
                : await LoadSliceCoreAsync(StartIndex, SliceSize, cancellation.Token, includesGroupSizes: GroupBy is not null);
            isReadingSource = false;

            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            // A page that counts its groups only where it can is asked for their sizes too; the virtualizing count asks and requires them.
            if (isCounting && GroupBy is not null && ItemsProvider is not null && page.GroupSizes is null)
            {
                throw new InvalidOperationException(
                    $"A grouped data view that virtualizes asks its {nameof(ItemsProvider)} for the size of each group; answer a request whose {nameof(DataViewRequest<>.IncludesGroupSizes)} is set with {nameof(DataViewPage<>.GroupSizes)}.");
            }

            _items = page.Items;
            TakeProgress(page, append: false);
            _isLoadFailed = false;
            _isAppendFailed = false;
            _isLoadingMore = false;
            _groups = IsVirtualizing && !IsAppending ? CreateGroups(page.GroupSizes) : CreateGroups(_items, page.GroupSizes);
            _hasLoaded = true;
            await SetTotalItemCountAsync(page.TotalCount);

            // A first page that read positions it left out whole reads on, so the run never opens empty while the source holds more.
            if (IsAppending && _items.Count == 0 && _hasMore)
            {
                await ReadOnAsync(cancellation, cancellation.Token);

                if (cancellation.IsCancellationRequested)
                {
                    return;
                }
            }

            // A virtualizing view fetches its own slices, so it is asked to fetch them again.
            if (IsVirtualizing && ActiveViewport is { } viewport)
            {
                await viewport.RefreshAsync();
            }

            // A page past the last, because the rows on it went away, gives way to the last page that exists; one whose positions the
            // source read and left out whole is a page, and stays, as does one its source counts items on and answers none of.
            if (EnablePagination && !IsAppending && _page > 1 && _items.Count == 0 && (page.ReadCount ?? 0) == 0 && PagedCount is { } total
                && (int)Math.Max(1, ((long)total + PageSize - 1) / PageSize) is var lastPage && lastPage < _page)
            {
                await MoveToPageAsync(lastPage);
                await LoadAsync(asksNodesAgain: areNodesStale);
                return;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception) when (isReadingSource && exception is not OutOfMemoryException)
        {
            // A source that fails, as a database or a service down does, ends nothing: the view says so in place of the items, and a
            // refresh asks again.
            DataViewLog.LoadFailed(Context.Logger, exception, Context.RuntimeId);

            if (!ReferenceEquals(_loadCancellation, cancellation))
            {
                return;
            }

            await ShowLoadFailedAsync();
        }
        finally
        {
            if (ReferenceEquals(_loadCancellation, cancellation))
            {
                _isBusy = false;
            }
        }

        AnnounceSettled();
        await NotifyStateAsync();

        // The nodes a load found stale are asked again by the load that completes, its own or one that replaced it.
        await RefreshStaleNodesAsync();
    }

    // A load still answering after a moment is announced as loading; a quicker one says nothing until it settles.
    private async Task AnnounceLoadingAsync(CancellationTokenSource cancellation)
    {
        // The wait runs on the clock alone and the check after it finds whether its load still answers, so the load replacing it starts on the renderer.
        await Task.Delay(LoadingAnnouncementDelay, Clock);

        if (IsDisposed || !_isBusy || !ReferenceEquals(_loadCancellation, cancellation))
        {
            return;
        }

        _isLoadingAnnounced = true;
        _announcement = L["Loading"].Value;
        StateHasChanged();
    }

    // A load whose source failed holds no items, and the views show its message in their place.
    private async Task ShowLoadFailedAsync()
    {
        _items = [];
        _groups = CreateGroups(_items, null);
        _readCount = 0;
        _positionCount = null;
        _hasMore = false;
        _isMoreReported = false;
        _isAppendFailed = false;
        _isLoadingMore = false;
        _isLoadFailed = true;
        _hasLoaded = true;
        await SetTotalItemCountAsync(null);
    }

    // A settled load announces the count when it changed, or after loading was announced, and a failed one that it failed; the first
    // quiet load says nothing.
    private void AnnounceSettled()
    {
        if (_isLoadFailed)
        {
            _announcement = L["The items could not be loaded."].Value;
        }
        else if (_isLoadingAnnounced || (_hasSettled && _settledCount != _totalItemCount))
        {
            _announcement = _totalItemCount is { } count
                ? L["[$ plural; one: # item; other: # items; $]", count].Value
                : L["Loaded"].Value;
        }

        _isLoadingAnnounced = false;
        _hasSettled = true;
        _settledCount = _totalItemCount;
    }

    private async ValueTask<DataViewPage<TItem>> FetchSliceAsync(int startIndex, int? count, bool includesGroupSizes, bool isOrdered, CancellationToken cancellationToken)
    {
        // The views without a tree show the current node's children, which over a set means the items naming it as parent; a slice read
        // for its members alone skips the grouping's and the sort's order.
        var request = new DataViewRequest<TItem>(startIndex, count, _currentItem, isOrdered ? GroupBy : null, isOrdered ? _sort : null, _sortDirection, cancellationToken)
        {
            Kind = DataViewRequestKind.Content,
            IncludesGroupSizes = includesGroupSizes,
        };

        if (ItemsProvider is { } provider)
        {
            return await provider(request);
        }

        var children = FilterChildren(Items!, _currentItem);
        var query = request.ApplySorting(children);
        var executor = GetExecutor(query);
        var total = await executor.CountAsync(query, cancellationToken);
        // A slice from the first item skips nothing, so an unordered read asks no query provider to skip rows it hasn't ordered.
        var slice = startIndex > 0 ? query.Skip(startIndex) : query;

        if (count is { } sliceSize)
        {
            slice = slice.Take(sliceSize);
        }

        var items = await executor.ToArrayAsync(slice, cancellationToken);
        var groupSizes = includesGroupSizes ? await executor.ToArrayAsync(request.CountGroups(children), cancellationToken) : null;

        return new DataViewPage<TItem>(items, total) { GroupSizes = groupSizes };
    }

    // Every slice is a set of the current node's children, so each item in it is remembered under that node.
    private async ValueTask<DataViewPage<TItem>> LoadSliceCoreAsync(int startIndex, int? count, CancellationToken cancellationToken, bool includesGroupSizes = false, bool isOrdered = true)
    {
        var page = await FetchSliceAsync(startIndex, count, includesGroupSizes, isOrdered, cancellationToken);

        // The content at the roots can list more than the roots, every file beside a tree of folders, so only a node's content names a parent.
        if (HasHierarchy && _currentItem is not null && !cancellationToken.IsCancellationRequested)
        {
            RecordParent(page.Items, _currentItem);
        }

        return page;
    }

    // The host's executor answers for the queryables it supports; every other one is enumerated where it stands.
    private IDataViewQueryExecutor GetExecutor(IQueryable<TItem> query)
        => Services.GetService<IDataViewQueryExecutor>() is { } executor && executor.Supports(query)
            ? executor
            : InMemoryQueryExecutor.Instance;

    private async Task SetTotalItemCountAsync(int? totalItemCount)
    {
        if (_totalItemCount == totalItemCount)
        {
            return;
        }

        _totalItemCount = totalItemCount;
        await TotalItemCountChanged.InvokeAsync(totalItemCount);
    }

    // A change of one item's own state, its selection, its being open or loading its children, or a group's folding, isn't counted in the
    // revision, since each item is drawn by its own state and only the items that changed draw again, and neither are the views
    // registering as the data view first renders, since the items drawn then read them; any other change counts.
    private async Task NotifyStateAsync(bool isCounted = true)
    {
        if (isCounted)
        {
            _stateRevision++;
        }

        _layoutRevision++;
        await _stateNotifier.NotifyAsync();
        StateHasChanged();
    }

    // A change of the selection alone is announced without a new layout revision, since the items whose state it changed draw themselves
    // and a view draws nothing of it; what shows the selection beside them, the master box, the view's menu and the footer, draws as it
    // is told, and the data view draws its own root again only where whether the reader is selecting changed.
    private Task NotifySelectionAsync()
        => _stateNotifier.NotifyAsync();

    private void ReadAddress()
    {
        if (AddressOptions is not { } options)
        {
            return;
        }

        var query = QueryHelpers.ParseQuery(ReadLocation().Query);

        if (query.TryGetValue(options.GetParameterName(options.PageName), out var pageValue)
            && int.TryParse(pageValue, out var page)
            && page > 0)
        {
            _page = page;
        }

        if (query.TryGetValue(options.GetParameterName(options.ViewName), out var viewValue)
            && !string.IsNullOrWhiteSpace(viewValue))
        {
            _activeViewKey = viewValue;
        }

        if (query.TryGetValue(options.GetParameterName(options.SortName), out var sortValue)
            && !string.IsNullOrWhiteSpace(sortValue))
        {
            _requestedSortName = sortValue;
            _requestedSortDirection = query.TryGetValue(options.GetParameterName(options.OrderName), out var orderValue)
                && string.Equals(orderValue, DescendingOrder, StringComparison.OrdinalIgnoreCase)
                ? DataViewSortDirection.Descending
                : DataViewSortDirection.Ascending;
        }
    }

    // The page's address the browser shows: the one the reader asked for where the server renders the page for it at another, as a
    // status page a request re-executed.
    private Uri ReadLocation()
        => (RendererInfo.IsInteractive ? null : Services.GetService<IRequestedAddressSource>()?.GetRequestedUri()) ?? new Uri(Navigation.Uri);

    // Written in place of the current history entry, so stepping back leaves the page.
    private void WriteAddress()
    {
        if (AddressOptions is not { } options)
        {
            return;
        }

        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [options.GetParameterName(options.PageName)] = EnablePagination && _page > 1 ? _page : null,
            [options.GetParameterName(options.SortName)] = IsDefaultSortApplied ? null : _sortName,
            [options.GetParameterName(options.OrderName)] = _sortName is not null && !IsDefaultSortApplied && _sortDirection == DataViewSortDirection.Descending ? DescendingOrder : null,
            [options.GetParameterName(options.ViewName)] = ActiveViewKey is { } view && view != _registrations.First(registration => !registration.IsCompanion).Key ? view : null,
        };

        var uri = Navigation.GetUriWithQueryParameters(parameters);

        if (!string.Equals(uri, Navigation.Uri, StringComparison.Ordinal))
        {
            Navigation.NavigateTo(uri, replace: true);
        }
    }
}
