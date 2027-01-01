namespace Forma.Blazor.Components.DataView;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Blazor.Components.Inputs;
using Forma.Blazor.Components.Virtualization;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Css;
using Forma.Framework.Icons;
using Forma.Framework.Input;
using Forma.Framework.Input.Click;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Input.Pointer;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

/// <summary>A view over a data view drawing the hierarchy as nodes under their parents, each opened, closed and selected from the keyboard, with a busy state while its children load.</summary>
/// <typeparam name="TItem">The item a node shows.</typeparam>
/// <param name="iconProvider">The registered icon provider, which draws the disclosures the nodes show where the tree's subtree gives none.</param>
public sealed partial class FormaDataTree<TItem>(IIconProvider? iconProvider = null) : FormaElementBase, IDataViewViewport, IDataViewPositions<TItem>
    where TItem : notnull
{
    private const string ViewKey = "tree";

    // What the tree is given that is not its own: the host's attributes, which never change how a node is drawn.
    private static readonly string[] _parametersLeftOut = [nameof(Id), nameof(Class), nameof(Style)];
    private const string NextAction = "tree.next";
    private const string PreviousAction = "tree.previous";
    private const string FirstAction = "tree.first";
    private const string LastAction = "tree.last";
    private const string OpenAction = "tree.open";
    private const string CloseAction = "tree.close";
    private const string ChooseAction = "tree.choose";
    private const string FindAction = "tree.find";

    // The attribute marking the element that takes the focus from a node that went away.
    private const string HeirAttribute = "data-focus-heir";

    /// <summary>What a node shows beside its name, given the item.</summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>The item's depiction drawn before its name, given the item.</summary>
    [Parameter] public RenderFragment<TItem>? ThumbnailTemplate { get; set; }

    /// <summary>Whether the rows tighten to the line of a node's name.</summary>
    [Parameter] public bool Dense { get; set; }

    /// <summary>Whether a chosen node becomes the current node, whose children the other views show, with the tree standing beside them as a sidebar.</summary>
    [Parameter] public bool SelectsCurrent { get; set; }

    /// <summary>The filter admitting the items the tree shows, where null admits every item.</summary>
    [Parameter] public Func<TItem, bool>? NodeFilter { get; set; }

    /// <summary>The item a sidebar shows first among its top-level nodes for the roots, current while they are, which makes them current when chosen.</summary>
    [Parameter] public TItem? RootsItem { get; set; }

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    [CascadingParameter] private IIconProvider? IconProvider { get; set; }

    private CollectionName _collectionName = CollectionName.None;

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    [Inject] private TypeAhead TypeAhead { get; set; } = default!;

    private DataViewRegistration _dataViewRegistration = default!;
    private readonly Dictionary<object, ElementReference> _nodeElements = [];
    private readonly Dictionary<object, FormaCheckBox> _nodeMarkers = [];
    private readonly ParameterRevision _parameterRevision = new(_parametersLeftOut);
    private readonly ItemMark _openMark = new(Glyph.ChevronDown, null, iconProvider);
    private readonly ItemMark _closedMark = new(Glyph.ChevronRight, null, iconProvider);
    private int _markRevision;

    // The layout revision the tree last drew, which an announcement of the selection alone leaves where it was.
    private int _drawnLayoutRevision;
    private InputRegistration _inputRegistration = default!;
    private InputProfile? _inputProfile;
    private bool _profileKeepsFocus;
    private bool _profileIsRightToLeft;
    private bool _hasKeysAnswered;
    private TItem? _focusedNode;

    // The nodes the tree has moved the focus to, in order, whose arrival the browser has yet to report.
    private readonly List<object> _unreportedMoves = [];
    private bool _isCompanion;
    private bool _areRootsRequested;
    private bool _isCircleLogged;
    private object? _tabStopKey;
    private object? _pendingFocusKey;
    private object? _lastFocusedKey;
    private bool _holdsFocus;
    private bool _focusesSelf;
    private object? _heirKey;
    private static readonly FocusInteractionOptions RecoveryOptions = new() { HeirAttribute = HeirAttribute };

    // Each node carries its token, which names the node holding the focus.
    private static readonly FocusWatchOptions FocusOptions = new() { ItemAttribute = "data-tree-node" };

    private DomInteraction<FocusInteractionOptions>? _recovery;
    private Task<IDomObservation<FocusWatchOptions, FocusState>>? _focusWatching;
    private IDomObservation<FocusWatchOptions, FocusState>? _focusState;
    private FormaVirtualize<VisibleNode>? _virtualizer;
    private List<VisibleNode> _visibleRows = [];

    /// <summary>The element each node drew, by the node's key, which the focus is given to.</summary>
    internal Dictionary<object, ElementReference> NodeElements
        => _nodeElements;

    /// <summary>The box each node drew, by the node's key, which the focus is given to where boxes carry it.</summary>
    internal Dictionary<object, FormaCheckBox> NodeMarkers
        => _nodeMarkers;

    // What every node is drawn by: it changes when the data view or the tree's own parameters changed in a way a node draws differently for.
    private int NodeRevision
        => View.Revision + _parameterRevision.Value + _markRevision;

    private bool IsActive
        => _isCompanion || View.ActiveViewKey == ViewKey;

    // The tree is disabled, every node in it, while the keys and presses it routes, or the data view's script acting on its nodes, are still
    // attaching in an interactive render.
    private bool IsAttaching
        => RendererInfo.IsInteractive && (!_hasKeysAnswered || View.IsAttaching);

    // A sidebar's choice is the current node, so its rows carry no marker of the data view's selection.
    internal bool HasSelection
        => !SelectsCurrent && (View.EnableCheckedSelection || View.EnableItemSelection);

    /// <summary>The disclosure an open node shows.</summary>
    internal RenderFragment OpenMark
        => _openMark.Content;

    /// <summary>The disclosure a closed node that can open shows.</summary>
    internal RenderFragment ClosedMark
        => _closedMark.Content;

    // Without a marker to carry the focus, the rows carry it themselves, one of them the tab stop.
    private bool KeepsFocus
        => !HasSelection;

    private bool IsVirtualizing
        => View.IsVirtualizing;

    // The roots stand as a row of their own only where choosing a node makes it current.
    private TItem? RootsRow
        => SelectsCurrent ? RootsItem : default;

    /// <inheritdoc />
    public ValueTask ScrollToItemAsync(int index, CancellationToken cancellationToken)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask RefreshAsync()
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    int? IDataViewPositions<TItem>.GetEdgePosition(bool isLast)
        => GetVisibleNodes() is { Count: > 0 } visible ? isLast ? visible.Count - 1 : 0 : null;

    /// <inheritdoc />
    ValueTask<IReadOnlyList<TItem>> IDataViewPositions<TItem>.ReadAsync(int from, int to, CancellationToken cancellationToken)
    {
        var visibleNodes = GetVisibleNodes();
        var start = Math.Clamp(from, 0, visibleNodes.Count);
        var stop = Math.Clamp(to + 1, start, visibleNodes.Count);

        return ValueTask.FromResult<IReadOnlyList<TItem>>(visibleNodes[start..stop]);
    }

    /// <inheritdoc />
    ValueTask IDataViewPositions<TItem>.ScrollToPositionAsync(int position, CancellationToken cancellationToken)
        => _virtualizer is { } virtualizer ? new ValueTask(virtualizer.ScrollToIndexAsync(position, cancellationToken: cancellationToken)) : ValueTask.CompletedTask;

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
            throw new InvalidOperationException($"{nameof(FormaDataTree<>)} must be declared inside a {nameof(FormaDataView<TItem>)}.");
        }

        _isCompanion = SelectsCurrent;
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);
        _dataViewRegistration = new DataViewRegistration(ViewKey, () => L["Tree"], Glyph.FolderTree, this) { IsCompanion = _isCompanion };
        Interaction.RegisterView(_dataViewRegistration);
        View.Subscribe(HandleViewChangedAsync);
        _drawnLayoutRevision = View.LayoutRevision;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _collectionName = CollectionName.From(AdditionalAttributes);

        var isOpenMarkRemade = _openMark.Update(IconProvider);
        var isClosedMarkRemade = _closedMark.Update(IconProvider);

        if (isOpenMarkRemade || isClosedMarkRemade)
        {
            _markRevision++;
        }

        // Whether the tree stands beside the other views is fixed when it registers.
        if (SelectsCurrent != _isCompanion)
        {
            throw new InvalidOperationException($"{nameof(SelectsCurrent)} cannot change once {nameof(FormaDataTree<TItem>)} has registered.");
        }
    }

    /// <inheritdoc />
    protected override Task OnParametersSetAsync()
        => RendererInfo.IsInteractive ? Task.CompletedTask : LoadRootsAsync();

    // The profile is made again for a focus mode or a reading direction other than the one it was made for.
    private InputProfile GetInputProfile()
    {
        var isRightToLeft = Context.CultureState.IsRightToLeft;

        if (_inputProfile is null || _profileKeepsFocus != KeepsFocus || _profileIsRightToLeft != isRightToLeft)
        {
            _profileKeepsFocus = KeepsFocus;
            _profileIsRightToLeft = isRightToLeft;
            _inputProfile = CreateInputProfile(isRightToLeft);
        }

        return _inputProfile;
    }

    // The inline arrows and type-ahead are the tree's in either mode, the arrows bound by the reading direction; the vertical keys, Home, End, Enter and a press on a row are its own only where its rows carry the focus, and the selection's where a marker does.
    private InputProfile CreateInputProfile(bool isRightToLeft)
    {
        List<InputRoute> routes =
        [
            new InputRoute(OpenAction, new KeyBinding(isRightToLeft ? "ArrowLeft" : "ArrowRight")),
            new InputRoute(CloseAction, new KeyBinding(isRightToLeft ? "ArrowRight" : "ArrowLeft")),
            new InputRoute(FindAction, TypeAhead.Binding),
        ];

        if (KeepsFocus)
        {
            routes.Add(new InputRoute(NextAction, new KeyBinding("ArrowDown")));
            routes.Add(new InputRoute(PreviousAction, new KeyBinding("ArrowUp")));
            routes.Add(new InputRoute(FirstAction, new KeyBinding("Home")));
            routes.Add(new InputRoute(LastAction, new KeyBinding("End")));
            routes.Add(new InputRoute(ChooseAction, new KeyBinding("Enter"), new ClickBinding { Button = 0 }));
        }

        return new InputProfile { InputRoutes = routes, ItemAttribute = FocusOptions.ItemAttribute };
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
        if (firstRender)
        {
            _focusWatching = Context.DomWatcher.GetElement(RootElement).Focus.WatchAsync(HandleFocusStateAsync, FocusOptions);
            _focusState = await _focusWatching;
        }
        else if (_focusState is { } focusState)
        {
            await focusState.SyncAsync(RootElement, FocusOptions);
        }

        // The keys act on the node holding the focus, so they are routed only once the tree knows which node that is; a render landing while
        // the watch is still being made leaves them to the first render's pass.
        if (_focusState is not null)
        {
            await _inputRegistration.SyncAsync(RootElement, GetInputProfile(), shouldRegister: IsActive);

            // Nodes the data view loaded before the tree's keys and presses are routed, as an explorer's sidebar draws its folders, stay
            // disabled until then.
            if (IsActive && !_hasKeysAnswered)
            {
                _hasKeysAnswered = true;
                StateHasChanged();
            }
        }

        // Taken away while its focus and keys were set up, it has no context left to attach the hand-off through.
        if (IsDisposed)
        {
            return;
        }

        // The hand-off watches the tree while it shows, and lets go of a root the tree no longer draws.
        if (firstRender)
        {
            _recovery = await Context.DomEngine.GetElement(RootElement).Focus.AttachAsync(RecoveryOptions, IsActive);
        }

        if (_recovery is { } recovery)
        {
            await recovery.SyncAsync(RootElement, RecoveryOptions, IsActive);
        }

        if (_pendingFocusKey is { } pendingFocusKey && await TryFocusAsync(pendingFocusKey))
        {
            _pendingFocusKey = null;
        }

        if (_focusesSelf)
        {
            _focusesSelf = false;

            try
            {
                await Context.TryFocusAsync(RootElement);
            }
            catch (JSException)
            {
                // The tree left the page before the focus reached it.
            }
        }

        await LoadRootsAsync();
    }

    // The roots are asked for once the tree shows, and again after the source or the sort left the data view with none; a static render
    // runs no step after it renders, so there they are asked for as the tree's parameters are set.
    private async Task LoadRootsAsync()
    {
        if (IsActive && View.HasHierarchy && !View.AreRootsLoaded && !View.IsLoadingRoots && !_areRootsRequested)
        {
            _areRootsRequested = true;

            // A source that fails the roots leaves them to be asked for again.
            try
            {
                await Interaction.LoadRootsAsync();
            }
            finally
            {
                _areRootsRequested = false;
            }
        }
    }

    private IReadOnlyList<TItem> GetRoots()
        => RootsRow is { } roots ? [roots, .. Admit(View.Roots)] : Admit(View.Roots);

    private IReadOnlyList<TItem> GetChildren(TItem parent)
        => Admit(View.GetChildren(parent));

    private IReadOnlyList<TItem> Admit(IReadOnlyList<TItem> nodes)
        => NodeFilter is { } filter ? [.. nodes.Where(filter)] : nodes;

    // A node closed over the focus hands it on, so the toggle waits until the tree knows where the focus is.
    internal async Task ToggleNodeAsync(TItem node)
    {
        if (_focusWatching is { } focusWatching)
        {
            await focusWatching;
        }

        await (View.IsOpen(node) ? Interaction.CloseNodeAsync(node) : Interaction.OpenNodeAsync(node));
    }

    /// <summary>Whether the node opens, which the row standing for the roots never does.</summary>
    internal bool CanOpen(TItem node)
        => !IsRootsRow(node) && View.CanOpen(node);

    // Choosing a node, by a press on its row or Enter, makes it current where the tree drives the other views, and activates it otherwise; a row with a marker leaves both to the selection.
    private Task HandleNodeClickAsync(TItem node)
        => SelectsCurrent ? MakeCurrentAsync(node) : Interaction.ActivateAsync(node);

    // The row standing for the roots makes them current.
    private Task MakeCurrentAsync(TItem node)
        => Interaction.MakeCurrentAsync(IsRootsRow(node) ? default : node);

    // The keys act on the node holding the focus, whether on its row or on its marker: the inline arrows open and close, or step into a node and back out; the vertical keys walk the visible nodes; Enter chooses; a letter jumps to the next node starting with it.
    private async Task HandleActionAsync(string action, InputInfo input)
    {
        // A press acts on the node it landed on, and on none where it landed on none, since the report of the focus it moved can arrive after
        // it; a key acts on the node holding the focus, which the tree moves ahead of the browser's reports.
        if ((input is InputPointerInfo ? GetPressedNode(input) : _focusedNode) is not { } node)
        {
            return;
        }

        switch (action)
        {
            case OpenAction when CanOpen(node) && !View.IsOpen(node):
                await Interaction.OpenNodeAsync(node);
                break;
            case OpenAction when GetChildren(node) is { Count: > 0 } children:
                await MoveToAsync(children[0]);
                break;
            case CloseAction when View.IsOpen(node):
                await Interaction.CloseNodeAsync(node);
                break;
            case CloseAction when View.TryGetParent(node, out var parent) && parent is not null:
                await MoveToAsync(parent);
                break;
            case NextAction:
                await StepAsync(node, 1);
                break;
            case PreviousAction:
                await StepAsync(node, -1);
                break;
            case FirstAction when GetFocusableNodes() is { Count: > 0 } focusable:
                await MoveToAsync(focusable[0]);
                break;
            case LastAction when GetFocusableNodes() is { Count: > 0 } focusable:
                await MoveToAsync(focusable[^1]);
                break;
            case ChooseAction:
                await HandleNodeClickAsync(node);
                break;
            case FindAction when input is InputKeyInfo key:
                await JumpToAsync(node, key);
                break;
            default:
                break;
        }
    }

    // Type-ahead: the visible node that can take the focus whose name starts with what the reader typed, searching on from the focused one.
    private async Task JumpToAsync(TItem from, InputKeyInfo key)
    {
        var visibleNodes = GetVisibleNodes();
        var current = visibleNodes.FindIndex(candidate => IsSame(candidate, from));

        if (TypeAhead.Find(key, [.. visibleNodes.Select(View.ItemName)], current, Context.CultureState.Culture, index => View.CanFocus(visibleNodes[index])) is { } index)
        {
            await MoveToAsync(visibleNodes[index]);
        }
    }

    // The nearest visible node that can take the focus a step away from this one, the ends holding.
    private Task StepAsync(TItem from, int step)
    {
        var visibleNodes = GetVisibleNodes();
        var index = visibleNodes.FindIndex(candidate => IsSame(candidate, from));

        for (var nextIndex = index + step; nextIndex >= 0 && nextIndex < visibleNodes.Count; nextIndex += step)
        {
            if (View.CanFocus(visibleNodes[nextIndex]))
            {
                return MoveToAsync(visibleNodes[nextIndex]);
            }
        }

        return Task.CompletedTask;
    }

    // Moving to a node selects it alone where a marker carries the focus, and makes it current in a sidebar; the focus lands on the marker or the row.
    private async Task MoveToAsync(TItem node)
    {
        // A key pressed before the browser reports the focus this move lands acts from here, as the reader meant it to; a move that
        // stays where the focus is lands nothing for the browser to report.
        if (_focusedNode is not { } from || !IsSame(from, node))
        {
            _unreportedMoves.Add(View.ItemKey(node));
        }

        _focusedNode = node;

        if (HasSelection)
        {
            await Interaction.SelectItemAsync(node);
        }
        else if (SelectsCurrent)
        {
            await MakeCurrentAsync(node);
        }

        await FocusNodeAsync(node);
    }

    private bool IsSame(TItem node, TItem other)
        => Equals(View.ItemKey(node), View.ItemKey(other));

    // The row standing for the roots is current while they are.
    private bool IsCurrent(TItem node)
        => IsRootsRow(node) ? View.CurrentItem is null : View.CurrentItem is { } currentItem && IsSame(currentItem, node);

    private bool IsRootsRow(TItem node)
        => RootsRow is { } roots && IsSame(roots, node);

    // A plain tree's tab stop is the node last focused in it while that node shows, and a sidebar's the current node, the page the reader
    // is on; either falls back to the current node, then the first visible node.
    private void SettleTabStop()
    {
        if (!KeepsFocus || _visibleRows.Count == 0)
        {
            _tabStopKey = null;
            return;
        }

        var focusableNode = _visibleRows.FindAll(row => View.CanFocus(row.Node));

        if (focusableNode.Count == 0)
        {
            _tabStopKey = null;
            return;
        }

        if (!SelectsCurrent && _lastFocusedKey is { } last && focusableNode.Exists(row => Equals(GetRowKey(row), last)))
        {
            _tabStopKey = last;
            return;
        }

        var currentIndex = focusableNode.FindIndex(row => IsCurrent(row.Node));

        _tabStopKey = GetRowKey(focusableNode[Math.Max(currentIndex, 0)]);
    }

    // The nodes this render draws, the focus handed on where the node holding it went away or can no longer take it.
    private void SettleRows()
    {
        var rows = GetVisibleRows();
        HashSet<object> remainingKeys = [.. rows.Where(row => View.CanFocus(row.Node)).Select(GetRowKey)];

        HandFocusOn(rows, remainingKeys);

        if (_pendingFocusKey is { } pendingFocusKey && !remainingKeys.Contains(pendingFocusKey))
        {
            _pendingFocusKey = null;
        }

        // The node Tab returns to moves where the focus would have gone had it stayed on that node, which leaves the page's focus alone.
        if (_lastFocusedKey is { } lastFocusedKey && !remainingKeys.Contains(lastFocusedKey))
        {
            var goneIndex = _visibleRows.FindIndex(row => Equals(GetRowKey(row), lastFocusedKey));
            _lastFocusedKey = goneIndex >= 0 ? FindHeirKey(_visibleRows, goneIndex, remainingKeys) : null;
        }

        if (_heirKey is { } heir && !remainingKeys.Contains(heir))
        {
            _heirKey = null;
        }

        ReleaseHiddenNodes(rows);
        _visibleRows = rows;
        SettleTabStop();
    }

    // The element and the box a node drew are kept while the node shows, so the tree holds no more of them than it shows nodes.
    private void ReleaseHiddenNodes(List<VisibleNode> rows)
    {
        if (_nodeElements.Count <= rows.Count && _nodeMarkers.Count <= rows.Count)
        {
            return;
        }

        HashSet<object> rowKeys = [.. rows.Select(GetRowKey)];

        foreach (var key in _nodeElements.Keys.Where(key => !rowKeys.Contains(key)).ToList())
        {
            _nodeElements.Remove(key);
        }

        foreach (var key in _nodeMarkers.Keys.Where(key => !rowKeys.Contains(key)).ToList())
        {
            _nodeMarkers.Remove(key);
        }
    }

    // When the node holding the focus goes away, the focus moves to the nearest node that remains: an ancestor closed over it, else the
    // next sibling, the previous sibling or the parent of the branch that went, else the tree itself. None of it changes the selection.
    // The render that takes the node away marks the one taking the focus, which the focus behavior focuses as the render lands.
    private void HandFocusOn(List<VisibleNode> rows, HashSet<object> remainingKeys)
    {
        if (_focusedNode is not { } focusedNode || remainingKeys.Contains(View.ItemKey(focusedNode)))
        {
            return;
        }

        var goneIndex = _visibleRows.FindIndex(row => IsSame(row.Node, focusedNode));

        if (goneIndex < 0)
        {
            return;
        }

        _focusedNode = default;
        _unreportedMoves.Clear();

        if (FindHeirKey(_visibleRows, goneIndex, remainingKeys) is { } heir)
        {
            _pendingFocusKey = _heirKey = heir;
        }
        else if (rows.Count == 0)
        {
            _holdsFocus = true;
            _focusesSelf = true;
        }
    }

    // The key of the row taking the focus from the row at gone, found from the top of the branch that went, below the nearest of its
    // ancestors that remains.
    private object? FindHeirKey(List<VisibleNode> previousRows, int goneIndex, HashSet<object> remainingKeys)
    {
        var parent = GetParentRow(previousRows, goneIndex);

        while (parent >= 0 && !remainingKeys.Contains(GetRowKey(previousRows[parent])))
        {
            goneIndex = parent;
            parent = GetParentRow(previousRows, goneIndex);
        }

        return FindHeir(previousRows, goneIndex, parent, remainingKeys) is { } heir ? GetRowKey(previousRows[heir]) : null;
    }

    // The row taking the focus from the branch at this one: its parent where the parent closed over it, else a sibling that remains, the
    // next before the previous, else the parent.
    private int? FindHeir(List<VisibleNode> previousRows, int goneIndex, int parent, HashSet<object> remainingKeys)
    {
        if (parent >= 0 && !View.IsOpen(previousRows[parent].Node))
        {
            return parent;
        }

        var depth = previousRows[goneIndex].Depth;

        for (var index = goneIndex + 1; index < previousRows.Count && previousRows[index].Depth >= depth; index++)
        {
            if (previousRows[index].Depth == depth && remainingKeys.Contains(GetRowKey(previousRows[index])))
            {
                return index;
            }
        }

        for (var index = goneIndex - 1; index >= 0 && previousRows[index].Depth >= depth; index--)
        {
            if (previousRows[index].Depth == depth && remainingKeys.Contains(GetRowKey(previousRows[index])))
            {
                return index;
            }
        }

        return parent >= 0 ? parent : null;
    }

    // A row's parent is the nearest row before it standing a level up.
    private static int GetParentRow(List<VisibleNode> rows, int index)
    {
        for (var candidate = index - 1; candidate >= 0; candidate--)
        {
            if (rows[candidate].Depth < rows[index].Depth)
            {
                return candidate;
            }
        }

        return -1;
    }

    private object GetRowKey(VisibleNode row)
        => View.ItemKey(row.Node);

    // The nodes the virtualizer keeps drawn wherever the tree scrolls: the one holding the focus, the one Tab returns to, a row's or a
    // marker's, and the one a move is bringing the focus to. The selection behavior moves among the markers drawn, so the nodes either
    // side of the marker last focused stay drawn too: an arrow's move takes the focus off one marker before it lands on the next, and
    // the next has to be drawn through the render between.
    private HashSet<object> GetPinnedKeys()
    {
        HashSet<object> keys = [];
        Pin(_focusedNode is { } focused ? View.ItemKey(focused) : null);
        Pin(HasSelection ? _lastFocusedKey : _tabStopKey);
        Pin(_pendingFocusKey);

        if (HasSelection && _lastFocusedKey is { } lastFocusedKey && _visibleRows.FindIndex(row => Equals(GetRowKey(row), lastFocusedKey)) is var index and >= 0)
        {
            Pin(index > 0 ? GetRowKey(_visibleRows[index - 1]) : null);
            Pin(index < _visibleRows.Count - 1 ? GetRowKey(_visibleRows[index + 1]) : null);
        }

        return keys;

        void Pin(object? key)
        {
            if (key is not null)
            {
                keys.Add(key);
            }
        }
    }

    // A marker keeps the tab stop once focused, which the selection behavior leaves on it.
    private void HandleNodeFocusIn(TItem node)
    {
        // A report of a move a later one has passed is out of date; the last move's, or a focus the reader moved, is where the focus is.
        var moveIndex = _unreportedMoves.IndexOf(View.ItemKey(node));

        if (moveIndex >= 0 && moveIndex < _unreportedMoves.Count - 1)
        {
            _unreportedMoves.RemoveRange(0, moveIndex + 1);
            return;
        }

        _unreportedMoves.Clear();
        _focusedNode = node;
        _lastFocusedKey = View.ItemKey(node);
        _holdsFocus = false;
        _heirKey = null;
    }

    // The mark on the element taking the focus from a node that went away: the node's marker where a marker carries the focus, else its row.
    internal string? GetHeirMark(object key, bool marker)
        => marker == HasSelection && Equals(_heirKey, key) ? string.Empty : null;

    internal string? GetNodeTabIndex(object key)
        => KeepsFocus ? Equals(_tabStopKey, key) ? "0" : "-1" : null;

    // What the tree keeps of a node, one bit each, which the tree hands the node as it draws it: whether it is the current node, can open, is
    // open, is loading its children, is the tab stop or a row that is not, and takes the focus when the node holding it goes away, by its row
    // or by its box.
    private int GetTreeState(TItem node)
    {
        var key = View.ItemKey(node);
        var canOpen = CanOpen(node);

        return (IsCurrent(node) ? 1 : 0)
            | (canOpen ? 2 : 0)
            | (canOpen && View.IsOpen(node) ? 4 : 0)
            | (View.IsLoadingChildren(node) ? 8 : 0)
            | (KeepsFocus ? Equals(_tabStopKey, key) ? 16 : 32 : 0)
            | (GetHeirMark(key, marker: false) is not null ? 64 : 0)
            | (GetHeirMark(key, marker: true) is not null ? 128 : 0);
    }

    // A node taking the focus draws the tree again, which pins the node it holds.
    private Task HandleFocusStateAsync(FocusState state)
        => InvokeAsync(() =>
        {
            if (state.IsWithin && state.Item is { } item && int.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out var token) && TryGetVisibleNode(token, out var node))
            {
                HandleNodeFocusIn(node);
            }
            else
            {
                HandleNodeFocusOut();
            }

            StateHasChanged();
        });

    // The node a press landed on, named by the token its row carries.
    private TItem? GetPressedNode(InputInfo input)
        => input.Item is { } item && int.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out var token) && TryGetVisibleNode(token, out var node)
            ? node
            : default;

    private bool TryGetVisibleNode(int token, [MaybeNullWhen(false)] out TItem node)
    {
        if (View.TryGetItem(token, out var item) && _visibleRows.FindIndex(row => IsSame(row.Node, item)) is var index and >= 0)
        {
            node = _visibleRows[index].Node;
            return true;
        }

        node = default;
        return false;
    }

    // A node losing the focus to a move the browser has yet to report leaves the focus where that move sent it.
    private void HandleNodeFocusOut()
    {
        if (_unreportedMoves.Count == 0)
        {
            _focusedNode = default;
        }
    }

    private List<TItem> GetVisibleNodes()
        => GetVisibleRows().ConvertAll(row => row.Node);

    private List<TItem> GetFocusableNodes()
        => GetVisibleNodes().FindAll(View.CanFocus);

    // The nodes a reader can see, from the roots down through every open node, each with its level and its place among its siblings.
    private List<VisibleNode> GetVisibleRows()
    {
        List<VisibleNode> visibleNodes = [];
        Collect(GetRoots(), 1, null);

        return visibleNodes;

        void Collect(IReadOnlyList<TItem> nodes, int depth, NodePath? path)
        {
            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                visibleNodes.Add(new VisibleNode(node, depth, index + 1, nodes.Count, visibleNodes.Count));

                if (CanOpen(node) && View.IsOpen(node))
                {
                    var nodePath = new NodePath(View.ItemKey(node), path);
                    Collect(GetShownChildren(node, nodePath), depth + 1, nodePath);
                }
            }
        }
    }

    // The children an open node shows beneath it: those its source answered, but for the node itself and the nodes above it, which a
    // source whose children run in a circle answers again, and which shown again would never end.
    private IReadOnlyList<TItem> GetShownChildren(TItem node, NodePath path)
    {
        var children = GetChildren(node);

        if (!children.Any(child => path.Holds(View.ItemKey(child))))
        {
            return children;
        }

        if (!_isCircleLogged)
        {
            _isCircleLogged = true;
            DataViewLog.ChildrenCircle(Context.Logger, Context.RuntimeId);
        }

        return [.. children.Where(child => !path.Holds(View.ItemKey(child)))];
    }

    /// <summary>The key of an open node and the keys of the open nodes above it.</summary>
    private sealed record NodePath(object Key, NodePath? Parent)
    {
        public bool Holds(object key)
        {
            for (var step = this; step is not null; step = step.Parent)
            {
                if (Equals(step.Key, key))
                {
                    return true;
                }
            }

            return false;
        }
    }

    // A node's element, or its marker's where a marker carries the focus, answering whether the node had one on the page to ask; one
    // scrolled out of a virtualizing tree has none to focus. A focus a dropped connection cut short was asked, so it isn't asked again.
    private async Task<bool> TryFocusAsync(object key)
    {
        ElementReference? target = HasSelection
            ? _nodeMarkers.TryGetValue(key, out var marker) ? marker.RootElement : null
            : _nodeElements.TryGetValue(key, out var element) ? element : null;

        if (target is not { Id: not null } focusable)
        {
            return false;
        }

        try
        {
            await Context.TryFocusAsync(focusable);

            return true;
        }
        catch (JSException)
        {
            return false;
        }
    }

    // A node a virtualizing tree has scrolled out of its rendered range is scrolled back first, and focused once it is in view.
    private async Task FocusNodeAsync(TItem node)
    {
        var key = View.ItemKey(node);
        _pendingFocusKey = null;

        if (await TryFocusAsync(key))
        {
            return;
        }

        var index = _visibleRows.FindIndex(row => IsSame(row.Node, node));

        // A move whose focus lands nowhere leaves nothing for the browser to report.
        if (!IsVirtualizing || _virtualizer is not { } virtualizer || index < 0)
        {
            if (_unreportedMoves.LastIndexOf(key) is var unreported and >= 0)
            {
                _unreportedMoves.RemoveAt(unreported);
            }

            return;
        }

        _pendingFocusKey = key;

        if (await virtualizer.ScrollToIndexAsync(index) && Equals(_pendingFocusKey, key) && await TryFocusAsync(key))
        {
            _pendingFocusKey = null;
        }
        else if (Equals(_pendingFocusKey, key))
        {
            // The node is drawn where it stands, pinned, and focused once that render is on the page.
            StateHasChanged();
        }
    }

    /// <summary>A node the tree shows: the node, its level, its place among its siblings, and its place among the visible nodes, where the tree virtualizes.</summary>
    private readonly record struct VisibleNode(TItem Node, int Depth, int? Position, int? SetSize, int? Row);

    internal string? GetNodeClass(TItem node)
    {
        var builder = new CssClassBuilder();
        builder.Add("forma-data-tree-node");
        builder.Add(View.ItemClass?.Invoke(node));
        builder.Add("forma-data-tree-node-current", IsCurrent(node));

        builder.Add("forma-data-tree-node-selected", HasSelection && View.IsSelected(node));

        // A press on a row makes its node current where the tree drives the other views, whatever the host's click does.
        builder.Add("forma-data-tree-node-pressable", RendererInfo.IsInteractive && !View.IsDisabled(node) && (SelectsCurrent || View.RespondsToPress(node)));

        // A disabled item is muted whether or not a selection is on, and a selection mutes an item its maximum blocks besides.
        builder.Add("forma-data-tree-node-disabled", HasSelection ? View.IsMuted(node) : View.IsDisabled(node));

        return builder.ToStringOrNull();
    }

    // A node is named by its name alone, its disclosure's label left out of it.
    internal string GetNodeNameId(TItem node)
        => $"{ElementId}-node-{View.GetItemToken(node, this)}";

    private string GetNodeChildrenId(TItem node)
        => $"{ElementId}-children-{View.GetItemToken(node, this)}";

    internal static string GetNodeStyle(int depth)
        => string.Create(CultureInfo.InvariantCulture, $"--forma-data-tree-depth: {depth - 1}");

    // A tree with a selection tells each node's part in it; a sidebar is a single-select tree whose selected node is the current one.
    internal string? GetAriaSelected(TItem node)
        => HasSelection ? View.IsSelectable(node) ? View.IsSelected(node) ? "true" : "false" : null
            : SelectsCurrent ? IsCurrent(node) ? "true" : "false"
            : null;

    // A change of the selection alone draws nothing of the tree's own, the nodes whose state it changed drawing themselves.
    private Task HandleViewChangedAsync()
        => View.LayoutRevision == _drawnLayoutRevision ? Task.CompletedTask : InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Add("forma-data-tree")
            .Add("forma-data-tree-dense", Dense)
            .Add("forma-data-tree-companion", _isCompanion && View.Layout == DataViewLayout.BuiltIn);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        View.Unsubscribe(HandleViewChangedAsync);
        Interaction.UnregisterView(_dataViewRegistration);

        if (_focusState is { } focusState)
        {
            await focusState.DisposeAsync();
        }

        await _inputRegistration.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
