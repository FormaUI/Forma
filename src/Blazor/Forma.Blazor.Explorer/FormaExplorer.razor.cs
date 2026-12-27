namespace Forma.Blazor.Components.Explorer;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Blazor.Components.DataView;
using Forma.Blazor.Components.Feedback;
using Forma.Blazor.Components.Files;
using Forma.Blazor.Components.Inputs;
using Forma.Framework.Catalog;
using Forma.Framework.Catalog.Navigation;
using Forma.Framework.Catalog.Queries;
using Forma.Framework.Catalog.Requests;
using Forma.Framework.Css;
using Forma.Framework.Events;
using Forma.Framework.Explorer;
using Forma.Framework.Explorer.Actions;
using Forma.Framework.Explorer.Content;
using Forma.Framework.Explorer.Content.Queries;
using Forma.Framework.Explorer.Items;
using Forma.Framework.Explorer.Navigation;
using Forma.Framework.Explorer.Selection;
using Forma.Framework.Files;
using Forma.Framework.Icons;
using Forma.Framework.Resources;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

/// <summary>A file manager for what is already on the server: thumbnail, details and list views, folders, navigation, drag-and-drop organization, upload, preview, rename, and delete.</summary>
public sealed partial class FormaExplorer : FormaElementBase, IExplorerView, IExplorerInteraction, IExplorerSelectionView
{
    private const int DefaultPageSize = 24;

    // A name box takes a name no longer than the explorer confirms.
    private static readonly TextBoxOptions NameBoxOptions = new() { MaxLength = ExplorerPendingNamedAction.MaxNameLength };

    private static readonly DialogOptions DialogOptions = new()
    {
        ShowCancelAction = false,
        ShowConfirmAction = false
    };


    /// <summary>The currently active folder, or null for every item.</summary>
    [Parameter] public ICatalogFolderItem? CurrentFolder { get; set; }

    /// <summary>The active page, 1-based.</summary>
    [Parameter] public int CurrentPage { get; set; } = 1;

    /// <summary>The items to display, held in full.</summary>
    [Parameter] public IReadOnlyList<ICatalogItem>? Items { get; set; }

    /// <summary>The provider the items are read from, a slice at a time.</summary>
    [Parameter] public ICatalogProvider? ItemsProvider { get; set; }

    /// <summary>The folders the sidebar's tree shows and items are moved between.</summary>
    [Parameter] public IReadOnlyList<ICatalogItem>? Folders { get; set; }

    private bool ShowsSidebar
        => Options.ShowSidebar && Folders is { Count: > 0 };

    /// <summary>The total count of items the whole library holds, where null counts the supplied items.</summary>
    [Parameter] public int? TotalCount { get; set; }

    /// <summary>The total bytes the whole library holds, where null measures the supplied items.</summary>
    [Parameter] public long? TotalBytes { get; set; }

    /// <summary>The constraints the explorer keeps.</summary>
    [Parameter] public CatalogConstraints Constraints { get; set; } = CatalogConstraints.None;

    /// <summary>Raised when a constraint stops an operation.</summary>
    [Parameter] public EventCallback<CatalogRejection> OnRejected { get; set; }

    /// <summary>How the explorer presents itself and moves through the collection.</summary>
    [Parameter] public ExplorerOptions Options { get; set; } = ExplorerOptions.Default;

    /// <summary>Which operations the explorer offers on the items it lists.</summary>
    [Parameter] public ExplorerItemOptions ItemOptions { get; set; } = ExplorerItemOptions.Default;

    /// <summary>Raised when items, files and folders together, are deleted.</summary>
    [Parameter] public EventCallback<CatalogDeleteRequest> OnDelete { get; set; }

    /// <summary>Raised when items, files and folders together, are dropped onto a target folder.</summary>
    [Parameter] public EventCallback<CatalogDropRequest> OnDrop { get; set; }

    /// <summary>Raised when a file is activated, by a press or by Enter, in place of opening its preview.</summary>
    [Parameter] public EventCallback<ICatalogItem> OnFileActivated { get; set; }

    /// <summary>Raised when the active folder changes.</summary>
    [Parameter] public EventCallback<ICatalogFolderItem?> OnFolderChanged { get; set; }

    /// <summary>Raised when a request is made to create a new folder.</summary>
    [Parameter] public EventCallback<CatalogFolderCreateRequest> OnFolderCreate { get; set; }

    /// <summary>Raised when the page changes.</summary>
    [Parameter] public EventCallback<int> OnPageChanged { get; set; }

    /// <summary>Raised when the refresh action is clicked.</summary>
    [Parameter] public EventCallback OnRefresh { get; set; }

    /// <summary>Raised when an item rename is confirmed.</summary>
    [Parameter] public EventCallback<CatalogRenameRequest> OnRename { get; set; }

    /// <summary>Raised when new files have been uploaded.</summary>
    [Parameter] public EventCallback<IReadOnlyList<ResourceInfo>> OnUploaded { get; set; }

    /// <summary>The number of items shown per page.</summary>
    [Parameter] public int PageSize { get; set; } = DefaultPageSize;

    /// <summary>The search box's placeholder text.</summary>
    [Parameter] public string? SearchPlaceholder { get; set; }

    /// <summary>The currently selected items.</summary>
    [Parameter] public IReadOnlyList<ICatalogItem> SelectedItems { get; set; } = [];

    /// <summary>Raised when the selected items change.</summary>
    [Parameter] public EventCallback<IReadOnlyList<ICatalogItem>> SelectedItemsChanged { get; set; }

    /// <summary>Active sort direction.</summary>
    [Parameter] public CatalogSortDirection SortDirection { get; set; } = CatalogSortDirection.Ascending;

    /// <summary>Active sort field.</summary>
    [Parameter] public CatalogSortField SortField { get; set; } = CatalogSortField.Name;

    /// <summary>File store used to persist uploads.</summary>
    [Parameter] public IFileStore? Store { get; set; }

    /// <summary>Active view presentation mode.</summary>
    [Parameter] public ExplorerViewMode ViewMode { get; set; } = ExplorerViewMode.Thumbnails;

    /// <summary>Raised when the view mode changes.</summary>
    [Parameter] public EventCallback<ExplorerViewMode> ViewModeChanged { get; set; }

    /// <summary>The field the shown items are grouped by.</summary>
    [Parameter] public ExplorerGroupField GroupField { get; set; }

    /// <summary>Raised when the reader changes what the items are grouped by.</summary>
    [Parameter] public EventCallback<ExplorerGroupField> GroupFieldChanged { get; set; }

    /// <summary>Raised when the reader adds or removes a details column.</summary>
    [Parameter] public EventCallback<ExplorerDetailsColumns> DetailsColumnsChanged { get; set; }

    /// <summary>Raised when the reader shows or hides the details column header.</summary>
    [Parameter] public EventCallback<bool> DetailsHeaderVisibleChanged { get; set; }

    [Inject] private IDebounceable SearchDebouncer { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    private readonly ExplorerHistory _history = new();

    private readonly ExplorerUploadPanel _uploadPanel = new();

    private readonly ParameterStateTracker _paramStateTracker = new();

    private string? _rejectionMessage;

    private readonly ExplorerPreview _preview = new();

    private readonly ExplorerItemManager _itemManager = new();

    // A dialog's name box is a field of the dialog's own form, outside any form the explorer stands in.
    private readonly EditContext _dialogForm = new(new object());

    // The items selected, folders first, as the data view reports them and the host hands them over; the data view holds what may be
    // selected and how many.
    private IReadOnlyList<ICatalogItem> _selectedItems = [];

    private HashSet<string> _selectedKeys = [with(StringComparer.Ordinal)];

    private bool _isSelectionModeActive;

    // Where each selected file was selected, by its key, null being the top level; a file the host selected has none.
    private readonly Dictionary<string, ICatalogFolderItem?> _selectionLocations = [with(StringComparer.Ordinal)];

    // The location the reader is in, which a move the data view makes sets and a folder the host gives replaces.
    private ICatalogFolderItem? _currentFolder;

    private const double MinSidebarWidth = 10;

    private const double MaxSidebarWidth = 28;

    private double _sidebarWidth = 18;

    private bool _isResizingSidebar;

    private ExplorerViewMode _viewMode = ExplorerViewMode.Thumbnails;

    private ExplorerDetailsColumns _detailsColumns;

    private bool _showsDetailsHeader = true;

    private ExplorerGroupField _groupField;

    private CatalogCollectionView _collection = default!;

    // The kinds an upload may add, where null is the kinds the explorer lists.
    private CatalogResourceFilter? _uploadFilter;

    // The file chooser's options, made for the filter of the kinds an upload may add.
    private (CatalogResourceFilter? Filter, FilePickerOptions Options) _uploadPicker = (null, new());

    // The groups of the browsing sequence under way, defined against the moment it started.
    private CatalogGrouping? _grouping;

    // What the data view groups by, made for each grouped field so a new grouping opens every group, and reading the sequence's groups.
    private DataViewGrouping<ICatalogItem>? _dataViewGrouping;

    private ExplorerGroupField _dataViewGroupingField;

    // The grouped field, direction and culture the groups were defined for.
    private (ExplorerGroupField Field, CatalogSortDirection Direction, CultureInfo UICulture)? _groupingBasis;

    // The key an item goes by across reloads, the same delegate on every render.
    private static readonly Func<ICatalogItem, object> ItemKeyOf = static item => item.Key;

    // The name an item goes by in the data view's views and their accessible names, the same delegate on every render.
    private static readonly Func<ICatalogItem, string> ItemNameOf = static item => item.Name;

    // A disabled item is drawn muted and cannot be chosen, the same delegate on every render.
    private static readonly Func<ICatalogItem, bool> IsItemDisabled = static item => item.IsDisabled;

    // Why a disabled item is disabled, which it shows as its tooltip, the same delegate on every render.
    private static readonly Func<ICatalogItem, string?> ItemDisabledReason = static item => item.DisabledReason;

    // The classes an item's row carries for its state.
    private static readonly Func<ICatalogItem, string?> GetItemClass = static item => item.GetStateClasses();

    // An invisible item keeps its place undrawn, so the focus passes over it.
    private static readonly Func<ICatalogItem, bool> CanFocusItem = static item => item.Visibility != CatalogItemVisibility.Invisible;

    // The boxes the selection mode draws, which a press checks as Enter opens the item, made again for a new selection limit.
    private CheckedSelectionOptions? _checkedSelectionOptions;

    // The sort the data view opens in, made again for a field, a direction or a culture the host gives anew.
    private DataViewSortOption<ICatalogItem>? _defaultSort;

    private (CatalogSortField Field, CatalogSortDirection Direction, CultureInfo UICulture)? _defaultSortBasis;

    // Whether an item is a folder holding folders, the children the sidebar's tree opens on, made once and reading the folders in force.
    private Func<ICatalogItem, bool> _holdsFolders = default!;

    // Whether an item can be chosen, made once and reading the accepted kinds in force.
    private Func<ICatalogItem, bool> _canChoose = default!;

    // The folders that start open in the sidebar, every one holding folders, made again for a new set of folders.
    private (CatalogFolderTree Tree, IReadOnlyCollection<object> Keys)? _openFolderKeys;

    // What the data view reads the content from, and the provider it is handed, which reads the items, the provider and the folders the
    // explorer is given, so the data view is refreshed when they change.
    private ExplorerDataViewSource _source = default!;

    private DataViewItemsProvider<ICatalogItem> _contentProvider = default!;

    private (IReadOnlyList<ICatalogItem>? Items, ICatalogProvider? Provider, IReadOnlyList<ICatalogItem>? Folders) _contentBasis;

    // Whether the items, the provider or the folders changed since the data view last read them.
    private bool _isContentReplaced;

    // The files of the items the explorer holds, kept while the items are.
    private CatalogListProvider? _heldProvider;

    private IReadOnlyList<ICatalogItem>? _heldItems;

    // Whether the move under way steps through the history rather than visiting, and whether it reached the folder it stepped to.
    private bool _isHistoryMove;

    private bool _hasHistoryMoveLanded;

    // The grouping, the sort and the kinds listed the content was last asked in, which the host can change as well as the reader.
    private (ExplorerGroupField GroupField, CatalogSortField SortField, CatalogSortDirection Direction, CatalogResourceFilter? Filter)? _queriedBasis;

    private IReadOnlyList<ExplorerItemAction>? _actions;

    private CatalogFolderTree? _folderTree;

    private IReadOnlyList<ICatalogFolderItem>? _breadcrumbs;

    /// <summary>The folder list indexed as a tree.</summary>
    private CatalogFolderTree FolderTree
        => _folderTree ??= new CatalogFolderTree(Folders);

    // Every folder holding folders starts open, as the explorer's tree always has.
    private IReadOnlyCollection<object> OpenFolderKeys
    {
        get
        {
            if (_openFolderKeys is not { } open || !ReferenceEquals(open.Tree, FolderTree))
            {
                open = (FolderTree, [.. FolderTree.GetExpandableFolders().Select(folder => (object)folder.Key)]);
                _openFolderKeys = open;
            }

            return open.Keys;
        }
    }

    // An item is dragged where it may be moved, and a folder's row takes a drop where items may land in it, named by its key; the row
    // standing for every item takes a drop on the root and names none.
    private Dictionary<string, object>? GetItemAttributes(ICatalogItem item)
    {
        if (item.Key == FormaExplorerSidebar.AllMediaKey)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["data-drop-target"] = "true" };
        }

        var allowedCapabilities = item.GetCapabilities(ItemOptions);
        Dictionary<string, object> attributes = new(StringComparer.Ordinal)
        {
            ["draggable"] = allowedCapabilities.HasFlag(CatalogItemCapabilities.Drag) ? "true" : "false",
            ["ondragstart"] = EventCallback.Factory.Create(this, () => _itemManager.BeginDrag(item)),
        };

        if (item is ICatalogFolderItem folder)
        {
            attributes["data-drop-key"] = folder.Key;

            if (allowedCapabilities.HasFlag(CatalogItemCapabilities.Drop))
            {
                attributes["data-drop-target"] = "true";
            }
        }

        return attributes;
    }

    private IReadOnlyList<ICatalogFolderItem> Breadcrumbs
        => _breadcrumbs ??= _currentFolder is { } current ? BuildBreadcrumbs(FolderTree, current) : [];

    private static List<ICatalogFolderItem> BuildBreadcrumbs(CatalogFolderTree tree, ICatalogFolderItem currentFolder)
    {
        var path = new List<ICatalogFolderItem>();
        var visitedKeys = new HashSet<string>(StringComparer.Ordinal);
        var item = tree.Find(currentFolder.Key) ?? currentFolder;

        // A host can supply a cyclic parent chain, so each folder is walked at most once.
        while (item is not null && visitedKeys.Add(item.Key))
        {
            path.Insert(0, item);
            item = tree.GetParent(item);
        }

        return path;
    }

    private bool CanGoBack => _history.CanGoBack;

    private bool CanGoForward => _history.CanGoForward;

    private bool CanGoUp => _currentFolder is not null;

    // The deletion awaiting confirmation, files and folders together.
    private ExplorerBatchAction<ICatalogItem>? PendingDeletion
        => _itemManager.PendingAction is ExplorerBatchAction<ICatalogItem> { IsActive: true } deletion ? deletion : null;

    private bool DeletesFoldersAlone
        => PendingDeletion is { } deletion && deletion.Targets.All(target => target is ICatalogFolderItem);

    private string DeleteDialogTitle
        => DeletesFoldersAlone ? L["Delete Folder"].Value : L["Delete Media"].Value;

    private string DeleteConfirmMessage
    {
        get
        {
            if (PendingDeletion is not { } deletion)
            {
                return string.Empty;
            }

            var count = deletion.Targets.Count;

            return (count, DeletesFoldersAlone) switch
            {
                (1, true) => L["Are you sure you want to delete folder \"{Name}\"?", deletion.Targets[0].Name],
                (1, false) => L["Are you sure you want to delete \"{Name}\"?", deletion.Targets[0].Name],
                (_, true) => L["[$ plural; one: Are you sure you want to delete # folder?; other: Are you sure you want to delete # folders?; $]", count],
                _ => L["[$ plural; one: Are you sure you want to delete # item?; other: Are you sure you want to delete # items?; $]", count],
            };
        }
    }

    private ExplorerRenameAction<ICatalogItem>? PendingRename
        => _itemManager.PendingAction as ExplorerRenameAction<ICatalogItem>;

    private string RenameDialogTitle
        => PendingRename?.Target is ICatalogFolderItem ? L["Rename Folder"].Value : L["Rename Media"].Value;

    private string NameTooLongMessage
        => L["A name can't be longer than {Count} characters.", ExplorerPendingNamedAction.MaxNameLength].Value;

    private string RenameDialogFieldLabel
        => PendingRename?.Target is ICatalogFolderItem ? L["Folder Name"].Value : L["New Name"].Value;

    private bool IsProviderMode
        => ItemsProvider is not null;

    /// <summary>How many items match the current search and sort, where null means the provider cannot say.</summary>
    /// <remarks>
    /// Pages are cut in the store's own positions, so paging reads the provider's reported total; appended slices
    /// are counted against how many items the whole query lists, which only a provider that guarantees it gives.
    /// </remarks>
    private int? MatchingCount
        => ContentView?.TotalItemCount;

    // The content the data view holds, which it reads from the source once it has drawn.
    private IDataView<ICatalogItem>? ContentView
        => DataView;

    // The data view the explorer arranges, which announces what it holds as it changes, the explorer's own parts drawing from it.
    // It is heard from as it is captured, before the source's first answer can arrive, which may come before the page has taken
    // the first render in.
    private FormaDataView<ICatalogItem>? DataView
    {
        get;
        set
        {
            if (ReferenceEquals(field, value))
            {
                return;
            }

            field?.Unsubscribe(HandleContentChangedAsync);
            field = value;
            field?.Subscribe(HandleContentChangedAsync);
        }
    }

    private DataViewAppendMode AppendMode
        => Options.InfiniteScroll switch
        {
            ExplorerInfiniteScrollMode.Automatic => DataViewAppendMode.Automatic,
            ExplorerInfiniteScrollMode.Manual => DataViewAppendMode.Manual,
            _ => DataViewAppendMode.Off,
        };

    /// <summary>The items on screen.</summary>
    private IReadOnlyList<ICatalogItem> VisibleItems
        => ContentView?.Items ?? [];

    /// <summary>The groups of the browsing sequence under way, defined again when the grouped field, the direction or the culture changes.</summary>
    private CatalogGrouping? Grouping
    {
        get
        {
            if (_groupingBasis != (_groupField, _collection.SortDirection, Context.CultureState.UICulture))
            {
                StartSequence();
            }

            return _grouping;
        }
    }

    // A browsing sequence defines its groups once, so a slice read after midnight lands in the groups of the first.
    private void StartSequence()
    {
        _grouping = ExplorerGrouping.Define(
            _groupField,
            _collection.SortDirection,
            GetKindLabel,
            Context.CultureState.UICulture,
            Clock.GetUtcNow(),
            Clock.LocalTimeZone,
            Context.CultureState.Culture.DateTimeFormat.FirstDayOfWeek);
        _groupingBasis = (_groupField, _collection.SortDirection, Context.CultureState.UICulture);
    }

    private string GetKindLabel(CatalogItemKind kind)
        => ExplorerItemLocalization.GetKindLabel(L, kind);

    // The data view's sort is the one the explorer sorts by, which opens as the host sets it and always applies.
    private DataViewSortOption<ICatalogItem> DefaultSort
    {
        get
        {
            var basis = (SortField, SortDirection, Context.CultureState.UICulture);

            if (_defaultSort is null || _defaultSortBasis != basis)
            {
                _defaultSortBasis = basis;
                _defaultSort = new DataViewSortOption<ICatalogItem>(
                    ExplorerDataViewSorts.GetName(SortField),
                    ExplorerSortPresentation.GetFieldLabel(L, SortField),
                    ExplorerDataViewSorts.GetSort(SortField))
                {
                    InitialDirection = ExplorerDataViewSorts.ToDataViewDirection(SortDirection),
                };
            }

            return _defaultSort;
        }
    }

    private CheckedSelectionOptions CheckedSelectionOptions
    {
        get
        {
            int? maximum = Options.MaxSelection > 0 ? Options.MaxSelection : null;

            if (_checkedSelectionOptions is not { } options || options.Maximum != maximum)
            {
                _checkedSelectionOptions = options = new CheckedSelectionOptions { ChecksOnPress = true, Maximum = maximum, SelectAllMode = SelectAllMode.None };
            }

            return options;
        }
    }

    // The grouping the data view groups by, none while the explorer is ungrouped.
    private DataViewGrouping<ICatalogItem>? DataViewGrouping
    {
        get
        {
            if (Grouping is null)
            {
                return null;
            }

            if (_dataViewGrouping is null || _dataViewGroupingField != _groupField)
            {
                _dataViewGroupingField = _groupField;
                _dataViewGrouping = DataViewGrouping<ICatalogItem>.By(item => GetGroupKey(item), GetGroupName);
            }

            return _dataViewGrouping;
        }
    }

    // The key of the group an item stands in, among the sequence's groups.
    private string GetGroupKey(ICatalogItem item)
        => _grouping?.GetGroup(item).Key ?? string.Empty;

    // The heading of the group the key names, a kind group by its kind's label and every other by its band.
    private string GetGroupName(string key)
        => _grouping?.Groups.FirstOrDefault(group => group.Key == key) is CatalogKindGroup kindGroup
            ? GetKindLabel(kindGroup.Kind)
            : Enum.TryParse<ExplorerGroupBand>(key, out var band) ? ExplorerGroupPresentation.GetLabel(L, band, null) : key;

    // Kind groups stand in the order of their labels in the reader's culture, so the content is asked for again in the new order.
    private Task HandleCultureChangedAsync()
        => IsDisposed || _groupField != ExplorerGroupField.Kind
            ? Task.CompletedTask
            : InvokeAsync(RestartContentAsync);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        CheckParameters();
        Context.CultureState.Subscribe(HandleCultureChangedAsync);
        _source = new ExplorerDataViewSource(() => FolderTree, GetFileProvider, CreateContentQuery, () => _collection.Filter);
        _holdsFolders = item => item is ICatalogFolderItem folder && FolderTree.GetListedChildren(folder.Key).Count > 0;
        _canChoose = CanChoose;

        _collection = new CatalogCollectionView(item => GetKindLabel(item.GetKind()), () => Context.CultureState.UICulture)
        {
            PageNumber = CurrentPage,
            SortField = SortField,
            SortDirection = SortDirection,
        };

        _viewMode = ViewMode;
        _groupField = GroupField;
        _detailsColumns = Options.DetailsColumns;
        _showsDetailsHeader = Options.ShowDetailsHeader;

        _paramStateTracker.Track(() => Constraints.AcceptedResourceKinds, accepted => _collection.Filter = CatalogResourceFilter.Parse(accepted));
        _paramStateTracker.Track(() => Constraints.AcceptedUploadKinds, accepted => _uploadFilter = CatalogResourceFilter.Parse(accepted));
        _paramStateTracker.Track(() => CurrentFolder, folder => _currentFolder = folder);
        _paramStateTracker.Track(() => CurrentPage, page => _collection.PageNumber = page);
        _paramStateTracker.Track(() => ViewMode, mode => _viewMode = mode);
        _paramStateTracker.Track(() => GroupField, field => _groupField = field);
        _paramStateTracker.Track(() => Options.DetailsColumns, columns => _detailsColumns = columns);
        _paramStateTracker.Track(() => Options.ShowDetailsHeader, shows => _showsDetailsHeader = shows);
        _paramStateTracker.Track(() => SortField, field => _collection.SortField = field);
        _paramStateTracker.Track(() => SortDirection, direction => _collection.SortDirection = direction);
        _paramStateTracker.Track(() => Items, _ => StartSequence());

        // Resynced only when the host supplies a different list, so an unrelated parent render cannot discard the selection.
        _paramStateTracker.Track(() => SelectedItems, AdoptSelection);

        // Seeded once, so leaving selection mode afterwards is the reader's to decide.
        _isSelectionModeActive = Options.SelectOnOpen;

        _itemManager.OnChanged = () => _ = InvokeAsync(StateHasChanged);
        _itemManager.OnDrop = (target, folder) => RunAsync(() => HandleDropOnFolderAsync(target, folder));
        _itemManager.OnRequestNewFolder = () => RunAsync(() => OpenFolderDialogAsync(_currentFolder));
        _itemManager.OnRenameConfirmed = (target, newName) => RunAsync(() => ApplyRenameAsync(target, newName));
        _itemManager.OnCreateFolderConfirmed = (parent, name) => RunAsync(() => ApplyCreateFolderAsync(parent, name));
        _itemManager.OnDeleteConfirmed = targets => RunAsync(() => ApplyDeleteAsync(targets));
        _itemManager.OnRefused = (item, capability) => _ = HandleRefusedAsync(item, capability);
        _itemManager.OnToggleUpload = () => Run(_uploadPanel.Toggle);
        _itemManager.SelectedItems = () => _selectedItems;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        CheckParameters();

        _folderTree = null;
        _breadcrumbs = null;

        _paramStateTracker.Apply();

        // A new list, provider or set of folders is read again by the data view, keeping what the reader did.
        if (_contentProvider is null)
        {
            _contentProvider = _source.ProvideAsync;
        }
        else if (!ReferenceEquals(_contentBasis.Items, Items) || !ReferenceEquals(_contentBasis.Provider, ItemsProvider) || !ReferenceEquals(_contentBasis.Folders, Folders))
        {
            _isContentReplaced = true;
        }

        _contentBasis = (Items, ItemsProvider, Folders);


        _itemManager.Actions = Actions;
        _itemManager.ItemOptions = ItemOptions;
    }

    // The parameters are checked as they are set, and the first ones also as the explorer is initialized, which reads them.
    private void CheckParameters()
    {
        if (Items is null == ItemsProvider is null)
        {
            throw new InvalidOperationException(
                $"{nameof(FormaExplorer)} requires exactly one of {nameof(Items)} or {nameof(ItemsProvider)}.");
        }

        if (TotalCount is { } totalCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(totalCount, nameof(TotalCount));
        }

        if (TotalBytes is { } totalBytes)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(totalBytes, nameof(TotalBytes));
        }

        ArgumentNullException.ThrowIfNull(Constraints);
        ArgumentNullException.ThrowIfNull(Options);
        ArgumentNullException.ThrowIfNull(ItemOptions);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PageSize);
        ArgumentNullException.ThrowIfNull(SelectedItems);

        // An item stands in the selection once, as it stands on screen once.
        var selectedKeys = new HashSet<string>(StringComparer.Ordinal);

        if (SelectedItems.FirstOrDefault(item => !selectedKeys.Add(item.Key)) is { } repeatedItem)
        {
            throw new ArgumentException($"{nameof(SelectedItems)} holds the item '{repeatedItem.Key}' more than once, where each item is selected once.", nameof(SelectedItems));
        }
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        var isContentReplaced = _isContentReplaced;
        _isContentReplaced = false;

        // A grouping, a sort or kinds listed that the host sets order or narrow the store's answer anew, so the content starts again; the
        // first parameters are the ones the data view first asks in. Starting again reads the content anew, which new items, a new provider
        // or new folders otherwise have the data view read.
        if (_queriedBasis is null)
        {
            _queriedBasis = QueryBasis;
        }
        else if (_queriedBasis != QueryBasis)
        {
            await RestartContentAsync();
        }
        else if (isContentReplaced && DataView is { } view)
        {
            await view.RefreshDataAsync();
        }
    }

    private Task HandleContentChangedAsync()
        => InvokeAsync(StateHasChanged);

    // The files of the location, the host's provider's or the items the explorer holds.
    private ICatalogProvider GetFileProvider()
    {
        if (ItemsProvider is { } provider)
        {
            return provider;
        }

        var items = Items ?? [];

        if (_heldProvider is null || !ReferenceEquals(_heldItems, items))
        {
            _heldItems = items;
            _heldProvider = new CatalogListProvider(items, item => GetKindLabel(item.GetKind()), () => Context.CultureState.UICulture);
        }

        return _heldProvider;
    }

    // The query for a location's content, read as the data view asks, so it carries the search, the sort and the groups in force.
    private CatalogQuery CreateContentQuery(DataViewRequest<ICatalogItem> request, string? folderKey)
    {
        AdoptSort(request.Sort, request.SortDirection);

        return new(folderKey, request.StartIndex, request.Count ?? int.MaxValue, string.IsNullOrWhiteSpace(_collection.SearchQuery) ? null : _collection.SearchQuery, _collection.SortField, _collection.SortDirection)
        {
            Filter = _collection.Filter,
            Grouping = Grouping,
            IncludesGroupSizes = Grouping is not null,
        };
    }

    // A sort the reader chose from a header reaches the explorer with the request it makes, a browsing sequence of its own whose groups
    // follow its direction.
    private void AdoptSort(DataViewSort<ICatalogItem>? sort, DataViewSortDirection direction)
    {
        var catalogDirection = ExplorerDataViewSorts.ToCatalogDirection(direction);

        if (ExplorerDataViewSorts.GetField(sort) is not { } field || (field == _collection.SortField && catalogDirection == _collection.SortDirection))
        {
            return;
        }

        _collection.SortField = field;
        _collection.SortDirection = catalogDirection;
        _queriedBasis = QueryBasis;
        StartSequence();
        _ = InvokeAsync(StateHasChanged);
    }

    // Whether the data view sorts as the explorer does, which a sort the explorer chose has yet to reach.
    private bool IsSortedAsExplorer(FormaDataView<ICatalogItem> view)
        => string.Equals(view.SortName, ExplorerDataViewSorts.GetName(_collection.SortField), StringComparison.Ordinal)
            && view.SortDirection == ExplorerDataViewSorts.ToDataViewDirection(_collection.SortDirection);

    private (ExplorerGroupField GroupField, CatalogSortField SortField, CatalogSortDirection Direction, CatalogResourceFilter? Filter) QueryBasis
        => (_groupField, _collection.SortField, _collection.SortDirection, _collection.Filter);

    /// <summary>Reads the items shown again.</summary>
    private Task RefreshProviderAsync()
    {
        StartSequence();

        return DataView?.RefreshDataAsync() ?? Task.CompletedTask;
    }

    // A new search, sort or grouping starts a browsing sequence of its own on the first page; a move back to the first page reads it
    // there, and a data view on that page already reads it again.
    private Task RestartContentAsync()
    {
        _queriedBasis = QueryBasis;
        StartSequence();

        // A sort the explorer chose becomes the data view's, which a grid's header shows, and which reads the first page again itself.
        if (DataView is { } view && !IsSortedAsExplorer(view))
        {
            _collection.PageNumber = 1;

            return view.SortByAsync(ExplorerDataViewSorts.GetName(_collection.SortField), ExplorerDataViewSorts.GetSort(_collection.SortField), ExplorerDataViewSorts.ToDataViewDirection(_collection.SortDirection));
        }

        // A new grouping, or a page other than the first, reaches the data view as it renders, which reads the items again itself.
        if (_collection.PageNumber != 1 || !ReferenceEquals(DataViewGrouping, DataView?.GroupBy))
        {
            _collection.PageNumber = 1;
            StateHasChanged();

            return Task.CompletedTask;
        }

        return DataView?.RefreshDataAsync() ?? Task.CompletedTask;
    }

    private int RootFolderCount
        => FolderTree.GetChildren(null).Count;

    private int KnownItemCount
        => TotalCount ?? Items?.Count ?? MatchingCount ?? 0;

    private int ListedItemCount
        => TotalCount ?? Items?.Count(item => item.Visibility != CatalogItemVisibility.Hidden) ?? MatchingCount ?? 0;

    // The largest file an upload takes: the catalog's ceiling, or the uploader's own where the catalog sets none.
    private long MaxFileBytes
        => Constraints.MaxFileBytes > 0 ? Constraints.MaxFileBytes : FileUploaderOptions.Default.MaxFileSize;

    private FileUploaderOptions UploaderOptions
        => FileUploaderOptions.Default with { MaxFileSize = MaxFileBytes };

    private long KnownByteCount
        => TotalBytes ?? Items?.Sum(item => item.Resource?.Size ?? 0) ?? 0;

    // A top-level folder counts as one, so the root itself is zero.
    private int GetDepth(ICatalogFolderItem? folder)
    {
        var visitedKeys = new HashSet<string>(StringComparer.Ordinal);
        var depth = 0;
        var walkedFolder = folder;

        while (walkedFolder is not null && visitedKeys.Add(walkedFolder.Key))
        {
            depth++;
            walkedFolder = FolderTree.GetParent(walkedFolder);
        }

        return depth;
    }

    // How many levels the folder's own subtree spans, the folder itself counting as one.
    private int GetHeight(ICatalogFolderItem folder)
        => GetHeight(folder, [with(StringComparer.Ordinal)]);

    // A folder met again beneath itself, as two folders naming each other their parent meet, adds no level.
    private int GetHeight(ICatalogFolderItem folder, HashSet<string> pathKeys)
    {
        if (!pathKeys.Add(folder.Key))
        {
            return 0;
        }

        var tallestChildHeight = 0;

        foreach (var child in FolderTree.GetChildren(folder.Key))
        {
            tallestChildHeight = Math.Max(tallestChildHeight, GetHeight(child, pathKeys));
        }

        pathKeys.Remove(folder.Key);

        return tallestChildHeight + 1;
    }

    private async Task RejectAsync(CatalogRejectionReason reason, long? limit, string message)
    {
        _rejectionMessage = message;

        await OnRejected.InvokeAsync(new CatalogRejection(reason, limit, message));
    }

    private async Task<bool> EnsureFolderHasRoomAsync(ICatalogFolderItem? folder, int addedItemCount)
    {
        if (Constraints.MaxFolderItemCount <= 0 || folder is null || (folder.Count ?? 0) + addedItemCount <= Constraints.MaxFolderItemCount)
        {
            return true;
        }

        await RejectAsync(
            CatalogRejectionReason.FolderItemCount,
            Constraints.MaxFolderItemCount,
            L["[$ plural; one: A folder holds at most # item.; other: A folder holds at most # items.; $]", Constraints.MaxFolderItemCount].Value);

        return false;
    }

    private async Task<bool> EnsureExplorerHasRoomAsync(int addedItemCount, long bytes)
    {
        if (Constraints.MaxItemCount > 0 && KnownItemCount + addedItemCount > Constraints.MaxItemCount)
        {
            await RejectAsync(
                CatalogRejectionReason.ItemCount,
                Constraints.MaxItemCount,
                L["[$ plural; one: This explorer holds at most # item.; other: This explorer holds at most # items.; $]", Constraints.MaxItemCount].Value);

            return false;
        }

        if (Constraints.MaxTotalBytes > 0 && KnownByteCount + bytes > Constraints.MaxTotalBytes)
        {
            await RejectAsync(
                CatalogRejectionReason.TotalBytes,
                Constraints.MaxTotalBytes,
                L["This explorer holds at most {Size}.", ResourceFormatter.FromByteCount(Constraints.MaxTotalBytes, Context.CultureState.Culture)].Value);

            return false;
        }

        return true;
    }

    private async Task<bool> EnsureFolderFitsAsync(ICatalogFolderItem? parent, int height, int addedItemCount = 1)
    {
        if (Constraints.MaxFolderDepth > 0 && GetDepth(parent) + height > Constraints.MaxFolderDepth)
        {
            await RejectAsync(
                CatalogRejectionReason.FolderDepth,
                Constraints.MaxFolderDepth,
                L["[$ plural; one: Folders cannot nest more than # level deep.; other: Folders cannot nest more than # levels deep.; $]", Constraints.MaxFolderDepth].Value);

            return false;
        }

        if (parent is null && Constraints.MaxFolderRootCount > 0 && RootFolderCount + addedItemCount > Constraints.MaxFolderRootCount)
        {
            await RejectAsync(
                CatalogRejectionReason.FolderRootCount,
                Constraints.MaxFolderRootCount,
                L["[$ plural; one: This explorer holds at most # top-level folder.; other: This explorer holds at most # top-level folders.; $]", Constraints.MaxFolderRootCount].Value);

            return false;
        }

        if (parent is not null && Constraints.MaxSubfolderCount > 0 && FolderTree.GetChildren(parent.Key).Count + addedItemCount > Constraints.MaxSubfolderCount)
        {
            await RejectAsync(
                CatalogRejectionReason.SubfolderCount,
                Constraints.MaxSubfolderCount,
                L["[$ plural; one: A folder holds at most # folder inside it.; other: A folder holds at most # folders inside it.; $]", Constraints.MaxSubfolderCount].Value);

            return false;
        }

        return true;
    }

    private IReadOnlyList<ExplorerItemAction> Actions
        => _actions ??= BuildActions();

    ExplorerOptions IExplorerConfigurationView.Options => Options;

    bool IExplorerConfigurationView.ShowsSidebar => ShowsSidebar;

    ICatalogFolderItem? IExplorerLocationView.CurrentFolder => _currentFolder;

    IReadOnlyList<ICatalogFolderItem> IExplorerLocationView.Breadcrumbs => Breadcrumbs;

    CatalogFolderTree IExplorerLocationView.FolderTree => FolderTree;

    bool IExplorerLocationView.CanGoBack => CanGoBack;

    bool IExplorerLocationView.CanGoForward => CanGoForward;

    bool IExplorerLocationView.CanGoUp => CanGoUp;

    CatalogSortField IExplorerContentView.SortField => _collection.SortField;

    CatalogSortDirection IExplorerContentView.SortDirection => _collection.SortDirection;

    ExplorerViewMode IExplorerContentView.ViewMode => _viewMode;

    ExplorerDetailsColumns IExplorerContentView.DetailsColumns => _detailsColumns;

    bool IExplorerContentView.ShowsDetailsHeader => _showsDetailsHeader;

    ExplorerGroupField IExplorerContentView.GroupField => _groupField;

    IExplorerSelectionView IExplorerView.Selection => this;

    bool IExplorerSelectionView.IsSelectionModeActive => _isSelectionModeActive;

    int IExplorerSelectionView.Count => _selectedItems.Count;

    IReadOnlyList<ICatalogItem> IExplorerSelectionView.Items => _selectedItems;

    bool IExplorerSelectionView.IsSelected(ICatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return _selectedKeys.Contains(item.Key);
    }

    bool IExplorerView.CanSelect(ICatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return !item.IsDisabled && CanChoose(item);
    }

    IReadOnlyList<ICatalogFolderItem>? IExplorerView.GetSelectedItemLocation(ICatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item is ICatalogFolderItem folder)
        {
            return FolderTree.GetParent(folder) is { } parent ? BuildBreadcrumbs(FolderTree, parent) : [];
        }

        if (!_selectionLocations.TryGetValue(item.Key, out var location))
        {
            return null;
        }

        return location is null ? [] : BuildBreadcrumbs(FolderTree, location);
    }

    IExplorerItemView IExplorerView.Item => _itemManager;

    IReadOnlyList<ICatalogItem> IExplorerContentView.VisibleItems => VisibleItems;

    bool IExplorerContentView.IsFetching => ContentView?.IsBusy ?? true;

    int? IExplorerContentView.MatchingCount => MatchingCount;

    string IExplorerSearchView.SearchQuery => _collection.SearchQuery;

    string? IExplorerSearchView.SearchPlaceholder => SearchPlaceholder;

    // A cascaded call's implicit render lands on the descendant that wired it, so this component's render is
    // requested explicitly, through the renderer, since a caller can still be dispatching its own event.
    private void Run(Action action)
    {
        action();
        _ = InvokeAsync(StateHasChanged);
    }

    private async Task RunAsync(Func<Task> action)
    {
        await action();
        await InvokeAsync(StateHasChanged);
    }

    // The data view decides what a change of the selection may do, so a change asked of the explorer goes through it.
    Task IExplorerSelectionInteraction.ToggleSelectionAsync(ICatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return DataView is { } view ? view.ToggleSelectionAsync(item, !_selectedKeys.Contains(item.Key)) : Task.CompletedTask;
    }

    Task IExplorerSelectionInteraction.DeselectAsync(ICatalogItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return DataView is { } view && _selectedKeys.Contains(item.Key) ? view.ToggleSelectionAsync(item, false) : Task.CompletedTask;
    }

    Task IExplorerContentInteraction.SortByAsync(CatalogSortField field)
        => RunAsync(() => HandleSortFieldChangedAsync(field));

    Task IExplorerContentInteraction.ChangeViewModeAsync(ExplorerViewMode mode)
        => RunAsync(() => HandleViewModeChangedAsync(mode));

    Task IExplorerContentInteraction.GroupByAsync(ExplorerGroupField field)
        => RunAsync(() => HandleGroupFieldChangedAsync(field));

    Task IExplorerContentInteraction.ToggleDetailsColumnAsync(ExplorerDetailsColumns column)
        => RunAsync(() => HandleDetailsColumnToggledAsync(column));

    Task IExplorerContentInteraction.SetDetailsHeaderVisibleAsync(bool isVisible)
        => RunAsync(() => HandleDetailsHeaderVisibleChangedAsync(isVisible));

    Task IExplorerSearchInteraction.SetSearchQueryAsync(string query)
        => RunAsync(() => HandleSearchQueryChangedAsync(query));

    Task IExplorerLocationInteraction.GoBackAsync()
        => RunAsync(HandleBackAsync);

    Task IExplorerLocationInteraction.GoForwardAsync()
        => RunAsync(HandleForwardAsync);

    Task IExplorerLocationInteraction.GoUpAsync()
        => RunAsync(HandleUpAsync);

    Task IExplorerLocationInteraction.SelectFolderAsync(ICatalogFolderItem? folder)
        => RunAsync(() => HandleFolderSelectedAsync(folder));

    Task IExplorerContentInteraction.SetSortDirectionAsync(CatalogSortDirection direction)
        => RunAsync(() => HandleSortDirectionChangedAsync(direction));

    Task IExplorerSelectionInteraction.ToggleSelectionModeAsync()
        => RunAsync(ToggleSelectModeAsync);

    Task IExplorerSelectionInteraction.ClearSelectionAsync()
        => RunAsync(ClearSelectionAsync);

    Task IExplorerContentInteraction.RefreshAsync()
        => RunAsync(HandleRefreshAsync);

    private List<ExplorerItemAction> BuildActions()
        =>
        [
            new()
            {
                Id = "preview",
                Icon = Glyph.Inspect,
                Label = () => L["Preview"].Value,
                Requires = CatalogItemCapabilities.View,
                InvokeAsync = item =>
                {
                    if (item.Resource is { } resource)
                    {
                        OpenPreview(resource);
                        StateHasChanged();
                    }

                    return Task.CompletedTask;
                }
            },
            new()
            {
                Id = "rename",
                Icon = Glyph.Pen,
                Label = () => L["Rename"].Value,
                Requires = CatalogItemCapabilities.Rename,
                InvokeAsync = item => { _itemManager.RequestRename(item); return Task.CompletedTask; }
            },
            new()
            {
                Id = "delete",
                Icon = Glyph.Delete,
                Label = () => L["Delete"].Value,
                Requires = CatalogItemCapabilities.Delete,
                InvokeAsync = item => { _itemManager.RequestDelete(item); return Task.CompletedTask; },
                IsDestructive = true
            }
        ];

    /// <summary>Takes the items as the selection and reports it.</summary>
    private async Task SetSelectionAsync(IEnumerable<ICatalogItem> items)
    {
        var before = _selectedKeys;
        HoldSelection(items);
        PlaceSelection(before);

        await SelectedItemsChanged.InvokeAsync(_selectedItems);

        StateHasChanged();
    }

    // The host's own selection is adopted without being reported back, a file it adds standing in no location the explorer knows.
    private void AdoptSelection(IReadOnlyList<ICatalogItem> selectedItems)
    {
        HoldSelection(selectedItems);
        PlaceSelection(_selectedKeys);
    }

    // The selection is held folders first, as the content lists them.
    private void HoldSelection(IEnumerable<ICatalogItem> items)
    {
        IReadOnlyList<ICatalogItem> heldItems = [.. items];
        _selectedItems = [.. heldItems.Where(item => item is ICatalogFolderItem), .. heldItems.Where(item => item is not ICatalogFolderItem)];
        _selectedKeys = [with(StringComparer.Ordinal), .. _selectedItems.Select(item => item.Key)];
    }

    // A file the reader adds to the selection stands in the location it was added in, and one taken out has no location.
    private void PlaceSelection(HashSet<string> before)
    {
        foreach (var item in _selectedItems)
        {
            if (item is not ICatalogFolderItem && !before.Contains(item.Key))
            {
                _selectionLocations[item.Key] = _currentFolder;
            }
        }

        foreach (var key in _selectionLocations.Keys.Where(key => !_selectedKeys.Contains(key)).ToList())
        {
            _selectionLocations.Remove(key);
        }
    }

    // The data view reports the selection it holds, files and folders together, within the bounds it keeps.
    private Task HandleViewSelectionChangedAsync(IReadOnlyList<ICatalogItem> items)
        => SetSelectionAsync(items);

    // An item the data view activates, by a press or by Enter, opens: a folder is entered, and a file goes to the host where it asks
    // for one, or is previewed where it may be viewed.
    private Task OpenItemAsync(ICatalogItem item)
    {
        if (item is ICatalogFolderItem folder)
        {
            return MoveToFolderAsync(folder);
        }

        if (OnFileActivated.HasDelegate)
        {
            return OnFileActivated.InvokeAsync(item);
        }

        if (item.Resource is { } resource && item.Permits(ItemOptions, CatalogItemCapabilities.View))
        {
            OpenPreview(resource);
        }

        return Task.CompletedTask;
    }

    // A file can be chosen, and a folder where the accepted kinds take folders, so a folder they don't take is still entered.
    private bool CanChoose(ICatalogItem item)
        => item is not ICatalogFolderItem || _collection.Filter?.AcceptsFolders != false;

    private async Task ToggleSelectModeAsync()
    {
        _isSelectionModeActive = !_isSelectionModeActive;

        if (!_isSelectionModeActive)
        {
            await ClearSelectionAsync();
        }
    }

    private Task ClearSelectionAsync()
        => SetSelectionAsync([]);

    private string SidebarSizeStyle
        => new CssStyleBuilder().Add("--forma-explorer-sidebar-size", CssLength.FromRem(_sidebarWidth)).ToString();

    private string BodyCssClass
        => _isResizingSidebar ? "forma-explorer-body is-resizing" : "forma-explorer-body";

    private async Task HandleRefreshAsync()
    {
        await OnRefresh.InvokeAsync();
        await RefreshProviderAsync();
    }

    private async Task HandleBackAsync()
    {
        if (CanGoBack)
        {
            _history.GoBack();

            if (!await MoveThroughHistoryAsync())
            {
                _history.GoForward();
            }
        }
    }

    // A step back or forward moves into the folder at the history's cursor without visiting it, and reports whether it got there.
    private async Task<bool> MoveThroughHistoryAsync()
    {
        _isHistoryMove = true;
        _hasHistoryMoveLanded = false;

        try
        {
            await MoveToFolderAsync(FolderTree.Find(_history.CurrentSource));
        }
        finally
        {
            _isHistoryMove = false;
        }

        return _hasHistoryMoveLanded;
    }

    // Every move goes through the data view's change of location, which the explorer accepts or refuses before anything changes.
    private Task MoveToFolderAsync(ICatalogFolderItem? folder)
        => DataView is { } view ? view.MakeCurrentAsync(folder) : Task.CompletedTask;

    // A file, or a folder the reader may not open, is refused before the location changes.
    private void HandleCurrentItemChanging(DataViewCurrentItemChange<ICatalogItem> change)
    {
        if (change.Item is { } item && (item is not ICatalogFolderItem folder || !folder.Permits(ItemOptions, CatalogItemCapabilities.Open)))
        {
            change.Refuse();
        }
    }

    // A move that succeeded becomes the location, records the visit unless it stepped through the history, starts the location's
    // sequence, and clears the selection, which a picker keeps across locations instead.
    private async Task HandleCurrentItemChangedAsync(ICatalogItem? item)
    {
        var folder = item as ICatalogFolderItem;
        _currentFolder = folder;
        _breadcrumbs = null;

        if (_isHistoryMove)
        {
            _hasHistoryMoveLanded = true;
        }
        else
        {
            _history.Visit(folder?.Key);
        }

        _collection.PageNumber = 1;
        StartSequence();

        if (!Options.SelectOnOpen)
        {
            await ClearSelectionAsync();
        }

        await OnFolderChanged.InvokeAsync(folder);
    }

    private Task ApplyCreateFolderAsync(ICatalogFolderItem? parent, string name)
        => OnFolderCreate.InvokeAsync(new CatalogFolderCreateRequest(parent, name));

    // Files and folders are deleted as one request, a folder taking the selected folders beneath it with it; the selection keeps what the
    // host reports it failed to delete.
    private async Task ApplyDeleteAsync(IReadOnlyList<ICatalogItem> targets)
    {
        var request = new CatalogDeleteRequest(WithoutNestedFolders(targets));
        HashSet<string> deletedKeys = [with(StringComparer.Ordinal), .. targets.Select(target => target.Key)];

        // Read before the host answers, while the tree still holds the folders deleted.
        var landing = GetFolderOutside(_currentFolder, deletedKeys);
        await OnDelete.InvokeAsync(request);

        if (!request.IsFailed)
        {
            await SetSelectionAsync(_selectedItems.Where(item => !deletedKeys.Contains(item.Key)));

            // A deletion taking the current folder, or a folder above it, leaves the explorer in the folder that held it.
            if (!ReferenceEquals(landing, _currentFolder))
            {
                await MoveToFolderAsync(landing);
            }
        }

        await RefreshProviderAsync();
    }

    // The folder nearest the one given that none of the keys names, nor any folder above it, where null is the top level.
    private ICatalogFolderItem? GetFolderOutside(ICatalogFolderItem? folder, HashSet<string> keys)
    {
        var landing = folder;
        var visitedKeys = new HashSet<string>(StringComparer.Ordinal);

        for (var step = folder; step is not null && visitedKeys.Add(step.Key); step = FolderTree.GetParent(step))
        {
            if (keys.Contains(step.Key))
            {
                landing = FolderTree.GetParent(step);
            }
        }

        return landing;
    }

    // A folder selected beneath another selected folder goes with it, so it is asked for once, through the folder above it.
    private IReadOnlyList<ICatalogItem> WithoutNestedFolders(IReadOnlyList<ICatalogItem> items)
    {
        HashSet<string> folderKeys = [.. items.OfType<ICatalogFolderItem>().Select(folder => folder.Key)];

        return [.. items.Where(item => item is not ICatalogFolderItem folder || !HasAncestorAmong(folder, folderKeys))];
    }

    private bool HasAncestorAmong(ICatalogFolderItem folder, HashSet<string> folderKeys)
    {
        var visitedKeys = new HashSet<string>(StringComparer.Ordinal) { folder.Key };

        for (var parent = FolderTree.GetParent(folder); parent is not null && visitedKeys.Add(parent.Key); parent = FolderTree.GetParent(parent))
        {
            if (folderKeys.Contains(parent.Key))
            {
                return true;
            }
        }

        return false;
    }

    // An operation refused whole for an item whose capabilities leave it out says which item and why, and acts on nothing.
    private Task RefuseAsync(ICatalogItem item, CatalogItemCapabilities capability)
        => RejectAsync(
            CatalogRejectionReason.NotPermitted,
            null,
            capability == CatalogItemCapabilities.Delete
                ? L["\"{Name}\" can't be deleted.", item.Name].Value
                : L["\"{Name}\" can't be moved.", item.Name].Value);

    // The item manager raises a refusal without awaiting it, so its failure is the explorer's own, as one from an event is.
    [SuppressMessage("Design", "CA1031", Justification = "The refusal failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task HandleRefusedAsync(ICatalogItem item, CatalogItemCapabilities capability)
    {
        try
        {
            await RunAsync(() => RefuseAsync(item, capability));
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    private Task HandleFolderSelectedAsync(ICatalogFolderItem? folder)
        => MoveToFolderAsync(folder);

    private async Task HandleForwardAsync()
    {
        if (CanGoForward)
        {
            _history.GoForward();

            if (!await MoveThroughHistoryAsync())
            {
                _history.GoBack();
            }
        }
    }

    // A selected item dragged takes the selection with it, files and folders together, as one request validated whole: every item may
    // move, no folder lands in itself or beneath itself, and the target holds them all; a refusal or a failure the host reports keeps the
    // selection, and a folder already in the target moves nowhere.
    private async Task HandleDropOnFolderAsync(ICatalogItem target, ICatalogFolderItem? targetFolder)
    {
        IReadOnlyList<ICatalogItem> draggedItems = _selectedKeys.Contains(target.Key) && _selectedItems.Count > 1 ? _selectedItems : [target];
        List<ICatalogItem> items = [.. WithoutNestedFolders(draggedItems).Where(item => item is not ICatalogFolderItem folder || folder.ParentKey != targetFolder?.Key)];

        if (items.Count == 0 || !await EnsureDropFitsAsync(items, targetFolder))
        {
            return;
        }

        var request = new CatalogDropRequest(items, targetFolder);
        await OnDrop.InvokeAsync(request);

        // A move takes the resources out of the items they were dragged from, which only a re-read will show.
        if (!request.IsFailed)
        {
            await ClearSelectionAsync();
        }

        await RefreshProviderAsync();
    }

    private async Task<bool> EnsureDropFitsAsync(List<ICatalogItem> items, ICatalogFolderItem? targetFolder)
    {
        if (items.FirstOrDefault(item => !item.Permits(ItemOptions, CatalogItemCapabilities.Move)) is { } immovable)
        {
            await RefuseAsync(immovable, CatalogItemCapabilities.Move);
            return false;
        }

        List<ICatalogFolderItem> folders = [.. items.OfType<ICatalogFolderItem>()];

        // Moving a folder inside its own subtree would leave the tree cyclic and unrenderable.
        if (targetFolder is not null && folders.FirstOrDefault(folder => IsSelfOrDescendant(targetFolder, folder)) is { } cyclic)
        {
            await RejectAsync(CatalogRejectionReason.FolderCycle, null, L["\"{Name}\" can't move into itself or a folder inside it.", cyclic.Name].Value);
            return false;
        }

        return (folders.Count == 0 || await EnsureFolderFitsAsync(targetFolder, folders.Max(GetHeight), folders.Count))
            && await EnsureFolderHasRoomAsync(targetFolder, items.Count - folders.Count);
    }

    private async Task HandlePageChangedAsync(int page)
    {
        _collection.PageNumber = page;

        await OnPageChanged.InvokeAsync(page);
    }

    private bool IsSelfOrDescendant(ICatalogFolderItem candidate, ICatalogFolderItem ancestor)
    {
        var visitedKeys = new HashSet<string>(StringComparer.Ordinal);
        var walkedFolder = candidate;

        while (walkedFolder is not null && visitedKeys.Add(walkedFolder.Key))
        {
            if (walkedFolder.Key == ancestor.Key)
            {
                return true;
            }

            walkedFolder = FolderTree.GetParent(walkedFolder);
        }

        return false;
    }

    // The preview steps among the siblings it opened among, which a refresh of the items on screen leaves in place.
    private void HandlePreviewNavigate(string source)
        => _preview.NavigateTo(source);

    // A file and a folder are renamed alike, the items read again once the host carried the rename out.
    private async Task ApplyRenameAsync(ICatalogItem target, string newName)
    {
        var request = new CatalogRenameRequest(target, newName);
        await OnRename.InvokeAsync(request);

        if (!request.IsFailed)
        {
            await RefreshProviderAsync();
        }
    }

    private async Task HandleSearchQueryChangedAsync(string query)
    {
        _collection.SearchQuery = query;

        // Held items are filtered at once; a provider is asked once the reader pauses, the debouncer resuming off the renderer.
        if (!IsProviderMode)
        {
            await RestartContentAsync();
            return;
        }

        await SearchDebouncer.DebounceAsync(_ => InvokeAsync(RestartContentAsync), Options.SearchDebounceDelay);
    }

    private Task HandleSortDirectionChangedAsync(CatalogSortDirection direction)
    {
        _collection.SortDirection = direction;

        return RestartContentAsync();
    }

    private async Task HandleSortFieldChangedAsync(CatalogSortField field)
    {
        if (_collection.SortField == field)
        {
            _collection.SortDirection = _collection.SortDirection == CatalogSortDirection.Ascending
                ? CatalogSortDirection.Descending
                : CatalogSortDirection.Ascending;
        }
        else
        {
            _collection.SortField = field;
            _collection.SortDirection = CatalogSortDirection.Ascending;
        }

        await RestartContentAsync();
    }

    private async Task HandleUpAsync()
    {
        if (_currentFolder is { } currentFolder)
        {
            await HandleFolderSelectedAsync(FolderTree.GetParent(currentFolder));
        }
    }

    private async Task HandleUploadCompletedAsync(IReadOnlyList<IBrowserFile> files, IReadOnlyList<ResourceInfo> uploadedResources)
    {
        // A set the reader replaced with a newer pick while it uploaded leaves the panel to the newer one.
        if (ReferenceEquals(files, _uploadPanel.PickedFiles) && !_uploadPanel.HasFileLeftOut)
        {
            _uploadPanel.Close();
        }

        await OnUploaded.InvokeAsync(uploadedResources);
        await RefreshProviderAsync();
    }

    private FilePickerOptions UploadPickerOptions
    {
        get
        {
            var filter = _uploadFilter ?? _collection.Filter;

            if (!ReferenceEquals(filter, _uploadPicker.Filter))
            {
                _uploadPicker = (filter, new() { Accept = GetAcceptedFileTypes(filter) });
            }

            return _uploadPicker.Options;
        }
    }

    // The file chooser offers the kinds an upload may add: a glob naming an extension as that extension, a kind of type as every type of
    // it, and a media type as itself. A filter naming a glob of any other shape leaves the chooser offering every file, and the explorer
    // refuses the files the filter doesn't take once they are picked.
    private static string? GetAcceptedFileTypes(CatalogResourceFilter? filter)
    {
        if (filter is null)
        {
            return null;
        }

        List<string> fileTypes = [];

        foreach (var glob in filter.Globs)
        {
            if (!glob.StartsWith("*.", StringComparison.Ordinal) || glob.AsSpan(2).IndexOfAny('*', '?') >= 0)
            {
                return null;
            }

            fileTypes.Add(glob[1..]);
        }

        foreach (var contentType in filter.ContentTypes)
        {
            if (!string.Equals(contentType, "folder", StringComparison.OrdinalIgnoreCase))
            {
                fileTypes.Add(contentType.Contains('/', StringComparison.Ordinal) ? contentType : $"{contentType}/*");
            }
        }

        return fileTypes.Count == 0 ? null : string.Join(',', fileTypes);
    }

    private async Task HandleUploadFilesPickedAsync(IReadOnlyList<IBrowserFile> files)
    {
        _rejectionMessage = null;

        if ((_uploadFilter ?? _collection.Filter) is { } filter
            && files.FirstOrDefault(file => !filter.Accepts(file.Name, file.ContentType)) is { } refusedFile)
        {
            await RejectAsync(
                CatalogRejectionReason.ResourceKind,
                0,
                L["\"{Name}\" is not a kind of file this explorer accepts.", refusedFile.Name].Value);

            return;
        }

        if (files.FirstOrDefault(file => file.Size > MaxFileBytes) is { } largeFile)
        {
            await RejectAsync(
                CatalogRejectionReason.FileBytes,
                MaxFileBytes,
                L["\"{Name}\" is larger than {Size}.", largeFile.Name, ResourceFormatter.FromByteCount(MaxFileBytes, Context.CultureState.Culture)].Value);

            return;
        }

        if (!await EnsureFolderHasRoomAsync(_currentFolder, files.Count)
            || !await EnsureExplorerHasRoomAsync(files.Count, files.Sum(file => file.Size)))
        {
            return;
        }

        _uploadPanel.Pick(files);
    }

    private async Task HandleViewModeChangedAsync(ExplorerViewMode mode)
    {
        _viewMode = mode;

        await ViewModeChanged.InvokeAsync(mode);
    }

    private async Task HandleGroupFieldChangedAsync(ExplorerGroupField field)
    {
        if (_groupField == field)
        {
            return;
        }

        _groupField = field;

        // The store orders by the groups, so the content is asked for again, once, whether or not the host binds the field back.
        await RestartContentAsync();
        await GroupFieldChanged.InvokeAsync(field);
    }

    private async Task HandleDetailsColumnToggledAsync(ExplorerDetailsColumns column)
    {
        _detailsColumns ^= column;

        await DetailsColumnsChanged.InvokeAsync(_detailsColumns);
    }

    private async Task HandleDetailsHeaderVisibleChangedAsync(bool isVisible)
    {
        if (_showsDetailsHeader == isVisible)
        {
            return;
        }

        _showsDetailsHeader = isVisible;

        await DetailsHeaderVisibleChanged.InvokeAsync(isVisible);
    }

    // A null parent is the top level.
    private async Task OpenFolderDialogAsync(ICatalogFolderItem? parent)
    {
        _rejectionMessage = null;

        if (!await EnsureFolderFitsAsync(parent, height: 1))
        {
            return;
        }

        _itemManager.BeginCreateFolder(parent);
    }

    private void OpenPreview(ResourceInfo resource)
    {
        // Captured once so the viewer is not handed a new list on every unrelated render.
        IReadOnlyList<ResourceInfo> siblings =
        [
            .. VisibleItems
                .Where(sibling => sibling.Permits(ItemOptions, CatalogItemCapabilities.View))
                .Select(sibling => sibling.Resource)
                .OfType<ResourceInfo>()
        ];

        _preview.Open(resource, siblings);
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Add("forma-explorer")
            .Add("is-resizable", Options.Resizable)
            .Add("is-dialog", Options.AsDialog);
    }

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        Context.CultureState.Unsubscribe(HandleCultureChangedAsync);
        DataView?.Unsubscribe(HandleContentChangedAsync);
        SearchDebouncer.Cancel();

        return base.DisposeAsyncCore();
    }
}
