namespace Forma.Blazor.Components.DataView;

using System.Globalization;

using Forma.Blazor.Components.DataView.Interop;
using Forma.Blazor.Components.Layout;
using Forma.Framework.Browser.Interop.Behaviors;

using Forma.Framework.Css;
using Forma.Framework.Icons;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;

/// <summary>A view over a data view drawing its items as rows with aligned columns and headers, sorted by a header, edited a row at a time.</summary>
/// <typeparam name="TItem">The item a row shows.</typeparam>
public sealed partial class FormaDataGrid<TItem> : FormaElementBase, IDataViewViewport, IDataViewPositions<TItem>
    where TItem : notnull
{
    private const string ViewKey = "grid";

    // The width below which a grid holding the parts of a narrow row draws them, in rems, the list's and the cards' own: a thumbnail,
    // a name and a detail beside the selection and actions targets come to 33rem, and the rest keeps a name from meeting its detail.
    private const double NarrowWidthRems = 36;

    // What the grid is given that never changes how a row is drawn: the columns, which are judged by themselves, the header, the
    // callbacks of an edit, and the host's own attributes.
    private static readonly string[] _parametersLeftOut =
    [
        nameof(Columns), nameof(ShowHeader), nameof(CloneForEdit), nameof(OnRowSave), nameof(OnRowCancel), nameof(Id), nameof(Class), nameof(Style),
    ];

    private readonly List<FormaColumnBase<TItem>> _columns = [];
    private readonly ParameterRevision _parameterRevision = new(_parametersLeftOut);
    private DataViewRegistration _dataViewRegistration = default!;
    private string _rowSignature = string.Empty;
    private int _rowRevision;
    private readonly Dictionary<FormaColumnBase<TItem>, FormaDataGridColumnHeader<TItem>> _headers = [];
    private readonly RowEditSession<TItem> _editSession = new();
    private readonly Dictionary<string, double> _wantedWidths = [with(StringComparer.Ordinal)];
    private readonly HashSet<string> _droppedColumnKeys = [with(StringComparer.Ordinal)];
    private readonly Dictionary<string, bool> _columnChoices = [with(StringComparer.Ordinal)];
    private ColumnFit _columnFit = default!;
    private DotNetObjectReference<FormaDataGrid<TItem>>? _selfReference;
    private bool _isColumnFitAttached;
    private double _availableWidth;
    private double? _frozenExtent;
    private bool _isNarrow;
    private double _rootFontSize;

    private bool _isCollectingColumns;
    private bool _isInitialSortApplied;

    /// <summary>The data view the grid presents.</summary>
    internal IDataView<TItem> DataView
        => View;

    /// <summary>What the grid asks of the data view.</summary>
    internal IDataViewInteraction<TItem> DataViewInteraction
        => Interaction;

    /// <summary>The columns, declared with the grid's own column components in the order they render.</summary>
    [Parameter, EditorRequired] public RenderFragment Columns { get; set; } = default!;

    /// <summary>Whether the header row shows.</summary>
    [Parameter] public bool ShowHeader { get; set; } = true;

    /// <summary>Whether the rows stand on the small target step.</summary>
    [Parameter] public bool Dense { get; set; }

    /// <summary>Whether one row at a time can be edited in place by the columns that offer an editor.</summary>
    [Parameter] public bool EnableInlineEditing { get; set; }

    /// <summary>Produces the detached copy an edit writes to.</summary>
    [Parameter] public Func<TItem, TItem>? CloneForEdit { get; set; }

    /// <summary>Raised with the edited copy once it passes validation.</summary>
    [Parameter] public EventCallback<TItem> OnRowSave { get; set; }

    /// <summary>Raised with the untouched row when an edit is abandoned.</summary>
    [Parameter] public EventCallback<TItem> OnRowCancel { get; set; }

    /// <summary>The item's thumbnail, which a narrow row draws at its start.</summary>
    [Parameter] public RenderFragment<TItem>? ThumbnailTemplate { get; set; }

    /// <summary>The item's detail, which a narrow row draws beneath its name, on a line or two.</summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>The item's own actions, which a narrow row shows at its end.</summary>
    [Parameter] public RenderFragment<TItem>? ActionsTemplate { get; set; }

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;


    /// <summary>The row being edited.</summary>
    public TItem? EditingItem
        => _editSession.Item;

    /// <inheritdoc />
    /// <remarks>The grid's root element is the table its table part draws.</remarks>
    public override ElementReference RootElement
    {
        get => Table?.RootElement ?? default;
        protected set
        {
        }
    }

    private FormaDataGridTable<TItem>? Table { get; set; }

    private DataViewRows<TItem> _rows = default!;
    private bool _isRefreshWanted;

    // The layout revision the grid last drew, which an announcement of the selection alone leaves where it was.
    private int _drawnLayoutRevision;

    private bool IsVirtualizing
        => View.IsVirtualizing;

    /// <summary>Whether the grid is the view showing.</summary>
    internal bool IsActive
        => View.ActiveViewKey == ViewKey;

    /// <summary>Whether the grid holds the parts a narrow row is drawn from.</summary>
    internal bool HasNarrowParts
        => ThumbnailTemplate is not null || ItemTemplate is not null || ActionsTemplate is not null;

    /// <summary>Whether the grid draws its items as narrow rows: it holds their parts, and its width is under 36rem or too narrow for the columns it never drops.</summary>
    internal bool IsNarrow
        => _isNarrow && HasNarrowParts;

    /// <summary>The columns collected in the current render, in the order written.</summary>
    internal IReadOnlyList<FormaColumnBase<TItem>> CollectedColumns
        => _columns;

    /// <summary>The columns drawn: the visible ones the width holds, in the order written.</summary>
    internal IEnumerable<FormaColumnBase<TItem>> ShownColumns
        => _columns.Where(IsShown);

    /// <summary>The columns the width may drop, listed in the columns menu: the visible, unfrozen ones below the highest priority.</summary>
    internal IEnumerable<FormaColumnBase<TItem>> DroppableColumns
        => _columns.Where(IsDroppable);

    /// <summary>Whether the header holds the columns menu, which it does once any column can be dropped.</summary>
    internal bool HasColumnsMenu
        => DroppableColumns.Any();

    /// <summary>Whether any column stays at the start while the rest scroll.</summary>
    internal bool HasFrozenColumns
        => _columns.Any(column => column.Visible && column.Frozen);

    /// <summary>The attribute a header cell names its column by, which the fit measures it under.</summary>
    internal const string ColumnAttribute = "data-column";

    // The keys the selection column and the menu column measure under, beside the columns' own.
    private const string SelectionColumnKey = "selection";
    private const string MenuColumnKey = "menu";

    // The widest a table or a column is taken to be: an 8K screen, 7,680 pixels across, at the browser's smallest zoom, a quarter.
    private const double MaximumWidth = 7_680 / 0.25;
    private const string MeasuringClass = "forma-data-grid-measuring";

    private FreezePaneOptions PaneOptions
        => new()
        {
            Navigation = ScrollNavigation.Arrows,
            ScrollsCrossAxis = true,
            ScrollBackLabel = L["Scroll Columns Back"],
            ScrollForwardLabel = L["Scroll Columns Forward"],
            FrozenEdgeLabel = L["Resize Frozen Columns"],
        };

    /// <summary>Whether the grid draws the selection column, for the boxes or the markers.</summary>
    internal bool HasSelectionColumn
        => View.EnableCheckedSelection || View.EnableItemSelection;

    /// <summary>The class of the selection column's cells: the box's column, widened for the menu beside the master control, or the collapsed one carrying the markers alone.</summary>
    internal string SelectionColumnClass
        => View.EnableCheckedSelection
            ? View.CheckedSelectionOptions.SelectAllMode == SelectAllMode.FromMenu
                ? "forma-data-grid-select-column forma-data-grid-select-column-menu"
                : "forma-data-grid-select-column"
            : "forma-data-grid-select-column forma-data-grid-select-column-marker";

    /// <summary>How many cells a row has: the columns drawn, with the selection column and the menu column where they are.</summary>
    internal int ColumnCount
        => ShownColumns.Count() + (HasSelectionColumn ? 1 : 0) + (HasColumnsMenu ? 1 : 0);

    /// <summary>Whether <paramref name="column"/> is drawn: visible, and not dropped by the width or the reader.</summary>
    internal bool IsShown(FormaColumnBase<TItem> column)
        => column.Visible && !_droppedColumnKeys.Contains(column.ColumnKey);

    /// <summary>The class the selection column's cells carry, frozen with the frozen columns where there are any.</summary>
    internal string SelectionCellClass
        => HasFrozenColumns ? $"{SelectionColumnClass} {FormaFreezePane.FrozenClass}" : SelectionColumnClass;

    /// <summary>The style a header cell of <paramref name="column"/> carries: its declared width, and its place in the frozen region.</summary>
    internal string? GetHeaderStyle(FormaColumnBase<TItem> column)
    {
        var builder = new CssStyleBuilder();

        if (column.Width is { } width)
        {
            builder.Add("inline-size", width);
        }

        AddFrozenStyle(builder, column);

        return builder.ToStringOrNull();
    }

    /// <summary>The style a cell of <paramref name="column"/> carries: its place in the frozen region.</summary>
    internal string? GetCellStyle(FormaColumnBase<TItem> column)
    {
        var builder = new CssStyleBuilder();
        AddFrozenStyle(builder, column);

        return builder.ToStringOrNull();
    }

    /// <summary>Takes the width the table has and the widths its columns want, and decides again which fit.</summary>
    /// <param name="report">The width the table has and the widths its columns want.</param>
    /// <remarks>
    /// A report naming no column, or carrying a width past any number or below none, is refused and logged. The width of a column the grid
    /// doesn't hold is left out, and a width wider than any screen is taken at the widest a screen shows, each logged.
    /// </remarks>
    [JSInvokable]
    public Task HandleColumnFitAsync(ColumnFitReport report)
    {
        if (report is null || !IsFit(report))
        {
            DataViewLog.ColumnFitRefused(Context.Logger, Context.RuntimeId);

            return Task.CompletedTask;
        }

        var widthsChanged = false;
        var holdsEveryColumn = true;
        var availableWidth = Math.Min(report.AvailableWidth, MaximumWidth);
        var isWidthCapped = report.AvailableWidth > MaximumWidth;

        // A narrow grid draws no columns to measure, so it keeps the widths they wanted when it turned narrow.
        if (!IsNarrow)
        {
            foreach (var column in report.Columns)
            {
                // A width is kept only for a column the grid holds, so the widths kept never outnumber its columns.
                if (!HoldsColumn(column.Key))
                {
                    holdsEveryColumn = false;
                    continue;
                }

                var width = Math.Min(column.Width, MaximumWidth);
                isWidthCapped |= column.Width > MaximumWidth;
                widthsChanged |= !_wantedWidths.TryGetValue(column.Key, out var wantedWidth) || wantedWidth != width;
                _wantedWidths[column.Key] = width;
            }
        }

        if (!holdsEveryColumn)
        {
            DataViewLog.ColumnWidthRefused(Context.Logger, Context.RuntimeId);
        }

        if (isWidthCapped)
        {
            DataViewLog.ColumnWidthCapped(Context.Logger, Context.RuntimeId);
        }

        _rootFontSize = report.RootFontSize;

        // A reader's choice holds until the grid is given a different width.
        if (Math.Abs(availableWidth - _availableWidth) >= 1)
        {
            _availableWidth = availableWidth;
            _columnChoices.Clear();
        }

        // The frozen columns are placed by the widths, so a change of width moves them even where the fit stands.
        var frozenColumnsMoved = widthsChanged && HasFrozenColumns;

        var narrowRowsChanged = FitNarrowRows();
        var columnsChanged = FitColumns();

        return narrowRowsChanged || columnsChanged || frozenColumnsMoved ? InvokeAsync(StateHasChanged) : Task.CompletedTask;
    }

    // A grid holding the parts of a narrow row gives way by priority as a grid without them does, and draws its narrow rows below
    // 36rem of its own width, as the list and the cards do, or where the columns it never drops no longer fit beside one another;
    // a narrow grid draws no columns, so it keeps the widths they wanted while it drew them.
    private bool FitNarrowRows()
    {
        var wasNarrow = _isNarrow;
        _isNarrow = _availableWidth > 0 && (_availableWidth < NarrowWidthRems * _rootFontSize || GetKeptColumnsWidth() > _availableWidth);

        return _isNarrow != wasNarrow && HasNarrowParts;
    }

    // The width the columns the grid never drops want, with the selection and menu columns beside them.
    private double GetKeptColumnsWidth()
        => GetWantedWidth(SelectionColumnKey) + GetWantedWidth(MenuColumnKey)
            + _columns.Where(column => column.Visible && !IsDroppable(column)).Sum(column => GetWantedWidth(column.ColumnKey));

    /// <summary>Shows a column the width dropped, or drops one it shows.</summary>
    /// <remarks>The reader's choice holds until the grid is given a different width.</remarks>
    /// <param name="column">The column chosen in the columns menu.</param>
    public Task ToggleColumnAsync(FormaColumnBase<TItem> column)
    {
        ArgumentNullException.ThrowIfNull(column);

        _columnChoices[column.ColumnKey] = !IsShown(column);
        FitColumns();

        return InvokeAsync(StateHasChanged);
    }

    // A fit the table can be laid out by: a width it has, and every column named with a width it wants.
    private static bool IsFit(ColumnFitReport report)
        => report.Columns is { } columns && IsWidth(report.AvailableWidth) && columns.All(column => column is { Key: not null } && IsWidth(column.Width))
            && double.IsFinite(report.RootFontSize) && report.RootFontSize > 0;

    private static bool IsWidth(double width)
        => double.IsFinite(width) && width >= 0;

    private bool HoldsColumn(string key)
        => key is SelectionColumnKey or MenuColumnKey || _columns.Exists(column => string.Equals(column.ColumnKey, key, StringComparison.Ordinal));

    // The frozen edge the reader drags sets how far the frozen region reaches; the last frozen column takes up the difference. The edge
    // moves within the viewport the browser reports, so an extent past any screen is taken at the widest a screen shows.
    private void HandleFrozenExtentChanged(double extent)
    {
        if (!IsWidth(extent))
        {
            DataViewLog.FrozenExtentRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        if (extent > MaximumWidth)
        {
            DataViewLog.FrozenExtentCapped(Context.Logger, Context.RuntimeId);
        }

        _frozenExtent = Math.Min(extent, MaximumWidth);
    }

    private bool IsDroppable(FormaColumnBase<TItem> column)
        => column.Visible && !column.Frozen && column.Priority < TopPriority;

    private int TopPriority
        => _columns.Where(column => column.Visible).Select(column => column.Priority).DefaultIfEmpty(0).Max();

    // A column the width has not measured yet counts as nothing wide, so it is drawn and measured before it can be dropped.
    private double GetWantedWidth(string key)
        => _wantedWidths.GetValueOrDefault(key);

    // Decides which columns fit the width: a column the reader chose is shown or dropped as chosen and counts for nothing, since the pane
    // scrolls sideways for a chosen one; of the rest, the lowest priorities leave, the last written first among equals, until they fit.
    private bool FitColumns()
    {
        var droppedKeys = new HashSet<string>(StringComparer.Ordinal);

        if (_availableWidth > 0)
        {
            var total = GetWantedWidth(SelectionColumnKey) + GetWantedWidth(MenuColumnKey)
                + _columns.Where(column => column.Visible && !_columnChoices.ContainsKey(column.ColumnKey)).Sum(column => GetWantedWidth(column.ColumnKey));

            foreach (var column in DroppableColumns)
            {
                if (_columnChoices.TryGetValue(column.ColumnKey, out var isShown) && !isShown)
                {
                    droppedKeys.Add(column.ColumnKey);
                }
            }

            var candidates = DroppableColumns
                .Select((column, index) => (column, index))
                .Where(candidate => !_columnChoices.ContainsKey(candidate.column.ColumnKey))
                .OrderBy(candidate => candidate.column.Priority)
                .ThenByDescending(candidate => candidate.index);

            foreach (var (column, _) in candidates)
            {
                if (total <= _availableWidth)
                {
                    break;
                }

                droppedKeys.Add(column.ColumnKey);
                total -= GetWantedWidth(column.ColumnKey);
            }
        }

        if (droppedKeys.SetEquals(_droppedColumnKeys))
        {
            return false;
        }

        _droppedColumnKeys.Clear();
        _droppedColumnKeys.UnionWith(droppedKeys);

        return true;
    }

    // A frozen column sticks at its distance from the start: the widths of the frozen columns before it, the selection column's among them.
    private void AddFrozenStyle(CssStyleBuilder builder, FormaColumnBase<TItem> column)
    {
        if (!column.Frozen || !HasFrozenColumns)
        {
            return;
        }

        var offset = HasSelectionColumn ? GetWantedWidth(SelectionColumnKey) : 0;
        FormaColumnBase<TItem>? lastFrozenColumn = null;

        foreach (var frozenColumn in ShownColumns.Where(shown => shown.Frozen))
        {
            if (frozenColumn == column)
            {
                break;
            }

            offset += GetWantedWidth(frozenColumn.ColumnKey);
        }

        foreach (var frozenColumn in ShownColumns.Where(shown => shown.Frozen))
        {
            lastFrozenColumn = frozenColumn;
        }

        builder.Add("--forma-freeze-pane-frozen-offset", CssLength.FromPx(offset));

        // The reader's extent is honored by the last frozen column, which takes what the columns before it leave.
        if (lastFrozenColumn == column && _frozenExtent is { } extent && extent > offset)
        {
            builder.Add("inline-size", CssLength.FromPx(extent - offset));
        }
    }

    /// <summary>The height a placeholder row holds while its item loads.</summary>
    internal string PlaceholderStyle
        => string.Create(CultureInfo.InvariantCulture, $"block-size: {View.ItemHeight}px");

    /// <summary>Whether a caption with a text stands in for the header's master checkbox.</summary>
    internal bool HasMasterCaption
        => View.CheckedSelectionOptions.Caption is { } caption && (caption.SelectAllText is not null || caption.DeselectAllText is not null);

    internal bool MasterCaptionInteractive
        => View.CheckedSelectionOptions.Caption is { SelectAllText: not null, DeselectAllText: not null };

    internal string? MasterCaptionText
        => View.CheckedSelectionOptions.Caption switch
        {
            null => null,
            { SelectAllText: not null, DeselectAllText: not null } caption
                => View.IsPartiallySelected || View.IsAllSelected ? caption.DeselectAllText : caption.SelectAllText,
            { SelectAllText: not null } caption => caption.SelectAllText,
            { DeselectAllText: not null } caption => caption.DeselectAllText,
            _ => null,
        };

    // The caption the toggle would show in its other state.
    internal string? MasterCaptionAlternateText
        => MasterCaptionInteractive
            ? View.IsPartiallySelected || View.IsAllSelected ? View.CheckedSelectionOptions.Caption!.SelectAllText : View.CheckedSelectionOptions.Caption!.DeselectAllText
            : null;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataGrid<TItem>)} must be declared inside a {nameof(FormaDataView<TItem>)}.");
        }

        _dataViewRegistration = new DataViewRegistration(ViewKey, () => L["Grid"], Glyph.DetailsView, this);
        Interaction.RegisterView(_dataViewRegistration);
        _rows = new DataViewRows<TItem>(View, () => Table?.Virtualizer, InvokeAsync, StateHasChanged);
        _columnFit = new ColumnFit(Context.JS);
        View.Subscribe(HandleViewChangedAsync);
        _drawnLayoutRevision = View.LayoutRevision;
    }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        _parameterRevision.Observe(parameters);

        return base.SetParametersAsync(parameters);
    }

    /// <summary>What every row is drawn by, which changes when the data view, the grid's own parameters or a shown column changed in a way a row draws differently for.</summary>
    /// <returns>A number that is the same until then.</returns>
    internal int GetRowRevision()
    {
        var shownColumnSignatures = ShownColumns.Select(column => $"{column.ColumnKey}:{column.Revision}:{GetCellClass(column)}:{GetCellStyle(column)}");
        var signature = string.Join('|', [View.Revision, _parameterRevision.Value, HasSelectionColumn, HasColumnsMenu, SelectionCellClass, IsNarrow, .. shownColumnSignatures]);

        if (signature != _rowSignature)
        {
            _rowSignature = signature;
            _rowRevision++;
        }

        return _rowRevision;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Columns);

        if (EnableInlineEditing && CloneForEdit is null)
        {
            throw new InvalidOperationException(
                $"{nameof(EnableInlineEditing)} requires {nameof(CloneForEdit)}; an edit needs a copy to write to.");
        }

        // Editors write through to the draft by reference, which a value type copies on every read.
        if (EnableInlineEditing && typeof(TItem).IsValueType)
        {
            throw new InvalidOperationException(
                $"{nameof(EnableInlineEditing)} requires a reference type, but {typeof(TItem)} is a value type.");
        }

        _editSession.KeySelector = View.ItemKey;
        _isRefreshWanted |= IsVirtualizing && _rows.Update() && Table?.Virtualizer is not null;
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
        // A sort the address names by a column's name is only known once the columns have registered, which the first render does.
        if (!_isInitialSortApplied)
        {
            _isInitialSortApplied = true;
            await ApplyInitialSortAsync();
        }

        // Only a grid that can drop or freeze a column attaches the fit.
        if (!_isColumnFitAttached && (HasColumnsMenu || HasFrozenColumns) && Table is { } table)
        {
            // Claimed before the await so a render arriving mid-call cannot attach a second observer to the same table.
            _isColumnFitAttached = true;
            _selfReference ??= DotNetObjectReference.Create(this);
            _isColumnFitAttached = await _columnFit.AttachAsync(table.RootElement, ColumnAttribute, MeasuringClass, _selfReference);
        }

        if (_isRefreshWanted && Table?.Virtualizer is { } virtualizer)
        {
            _isRefreshWanted = false;
            // The virtualization fetches the rows and leaves drawing them to its host.
            await virtualizer.RefreshDataAsync();
            StateHasChanged();
        }
    }

    /// <summary>Whether <paramref name="item"/> is the row being edited.</summary>
    /// <param name="item">The row to judge.</param>
    public bool IsEditing(TItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return _editSession.IsEditing(item);
    }

    /// <summary>Starts editing <paramref name="item"/>, replacing any edit already in progress.</summary>
    /// <param name="item">The row to edit.</param>
    public void BeginEdit(TItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!EnableInlineEditing)
        {
            throw new InvalidOperationException($"{nameof(BeginEdit)} requires {nameof(EnableInlineEditing)}.");
        }

        _editSession.BeginEditing(item, CloneForEdit!(item));
        StateHasChanged();
    }

    /// <summary>Validates the edit and, once it passes, ends it and reports the edited copy.</summary>
    /// <returns>Whether the edit was accepted.</returns>
    public async Task<bool> SaveEditAsync()
    {
        if (_editSession is not { Draft: { } draft, EditContext: { } editContext })
        {
            return false;
        }

        if (!await editContext.ValidateAsync())
        {
            return false;
        }

        _editSession.EndEditing();
        StateHasChanged();
        await OnRowSave.InvokeAsync(draft);

        return true;
    }

    /// <summary>Abandons the edit, discarding the draft.</summary>
    public async Task CancelEditAsync()
    {
        if (_editSession.Item is not { } item)
        {
            return;
        }

        _editSession.EndEditing();
        StateHasChanged();
        await OnRowCancel.InvokeAsync(item);
    }

    /// <summary>Sorts by <paramref name="column"/> in <paramref name="direction"/>, as pressing its header does.</summary>
    /// <param name="column">The column to sort by.</param>
    /// <param name="direction">The direction to sort in.</param>
    public Task SortByColumnAsync(FormaColumnBase<TItem> column, DataViewSortDirection direction)
    {
        ArgumentNullException.ThrowIfNull(column);

        if (!column.IsSortable || column.SortBy is not { } sort)
        {
            throw new InvalidOperationException($"The column '{column.EffectiveTitle}' is not sortable.");
        }

        return Interaction.SortByAsync(column.SortName!, sort, direction);
    }

    /// <summary>Opens <paramref name="column"/>'s options surface.</summary>
    /// <param name="column">The column whose options open.</param>
    public Task ShowColumnOptionsAsync(FormaColumnBase<TItem> column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return _headers.TryGetValue(column, out var header) ? header.ShowOptionsAsync() : Task.CompletedTask;
    }

    /// <summary>Closes whichever column's options surface is open.</summary>
    public async Task HideColumnOptionsAsync()
    {
        foreach (var header in _headers.Values)
        {
            await header.HideOptionsAsync();
        }
    }

    /// <summary>Whether the data view is sorted by <paramref name="column"/>.</summary>
    /// <param name="column">The column to judge.</param>
    public bool IsSortedBy(FormaColumnBase<TItem> column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return column.IsSortable && View.SortName is { } name && string.Equals(name, column.SortName, StringComparison.Ordinal);
    }

    /// <summary>Registers a column for the current render, in the order the columns are written.</summary>
    /// <param name="column">The column registering.</param>
    internal void AddColumn(FormaColumnBase<TItem> column)
    {
        if (_isCollectingColumns)
        {
            _columns.Add(column);
        }
        else
        {
            // A column whose parameters changed after the pass re-renders the table so its header and cells follow.
            StateHasChanged();
        }
    }

    internal void RegisterHeader(FormaColumnBase<TItem> column, FormaDataGridColumnHeader<TItem> header)
        => _headers[column] = header;

    internal void UnregisterHeader(FormaColumnBase<TItem> column, FormaDataGridColumnHeader<TItem> header)
    {
        if (_headers.TryGetValue(column, out var registeredHeader) && ReferenceEquals(registeredHeader, header))
        {
            _headers.Remove(column);
        }
    }

    internal int GetColumnIndex(FormaColumnBase<TItem> column)
        => _columns.IndexOf(column);

    // Cycles a header press: the column's first direction, then the other, then the source's own order, or the first direction again where
    // the data view requires a sort.
    internal Task SortByColumnCoreAsync(FormaColumnBase<TItem> column)
    {
        if (column.SortBy is not { } sort)
        {
            return Task.CompletedTask;
        }

        if (!IsSortedBy(column))
        {
            return Interaction.SortByAsync(column.SortName!, sort, column.InitialSortDirection);
        }

        if (View.SortDirection == column.InitialSortDirection)
        {
            return Interaction.SortByAsync(column.SortName!, sort, column.InitialSortDirection.Reverse());
        }

        return View.RequiresSort ? Interaction.SortByAsync(column.SortName!, sort, column.InitialSortDirection) : Interaction.ClearSortAsync();
    }

    internal string? GetRowClass(TItem item)
    {
        var builder = new CssClassBuilder();
        builder.Add("forma-data-grid-row");
        builder.Add(View.ItemClass?.Invoke(item));

        builder.Add("forma-data-grid-row-selected", HasSelectionColumn && View.IsSelected(item));

        // A disabled item is muted whether or not a selection is on, and a selection mutes an item its maximum blocks besides.
        builder.Add("forma-data-grid-row-disabled", HasSelectionColumn ? View.IsMuted(item) : View.IsDisabled(item));

        builder.Add("forma-data-grid-row-editing", _editSession.IsEditing(item));

        return builder.ToStringOrNull();
    }

    internal string? GetCellClass(FormaColumnBase<TItem> column)
    {
        var builder = new CssClassBuilder();
        builder.Add("forma-data-grid-cell");
        builder.Add(GetAlignClass(column));
        AddFrozenClass(builder, column);
        builder.Add(column.Class);

        return builder.ToStringOrNull();
    }

    // With a frozen region, a frozen cell sticks and every other cell is a stop the pane's arrows step between.
    private void AddFrozenClass(CssClassBuilder builder, FormaColumnBase<TItem> column)
    {
        if (!HasFrozenColumns)
        {
            return;
        }

        builder.Add(column.Frozen ? FormaFreezePane.FrozenClass : FormaFreezePane.StopClass);
    }

    private static string? GetAlignClass(FormaColumnBase<TItem> column)
        => column.Align switch
        {
            ColumnAlign.Center => "forma-data-grid-align-center",
            ColumnAlign.End => "forma-data-grid-align-end",
            _ => null,
        };

    internal string? GetHeaderClass(FormaColumnBase<TItem> column)
    {
        var builder = new CssClassBuilder();
        builder.Add("forma-data-grid-header-cell");
        builder.Add(GetAlignClass(column));
        builder.Add("forma-data-grid-header-cell-sortable", column.IsSortable && column.SortBy is not null);
        builder.Add("forma-data-grid-header-cell-sorted", IsSortedBy(column));
        AddFrozenClass(builder, column);
        builder.Add(column.Class);

        return builder.ToStringOrNull();
    }

    internal string? GetAriaSort(FormaColumnBase<TItem> column)
    {
        if (!column.IsSortable || column.SortBy is null)
        {
            return null;
        }

        if (!IsSortedBy(column))
        {
            return "none";
        }

        return View.SortDirection == DataViewSortDirection.Ascending ? "ascending" : "descending";
    }

    // Runs as the table part starts rendering, after every column declared before it has registered, and refuses two sortable columns naming one sort.
    internal void FinishCollectingColumns()
    {
        _isCollectingColumns = false;

        if (_columns.Where(column => column.IsSortable).GroupBy(column => column.SortName, StringComparer.Ordinal).FirstOrDefault(named => named.Count() > 1) is { } repeatedGroup)
        {
            throw new InvalidOperationException($"Two sortable columns of one {nameof(FormaDataGrid<>)} name the sort '{repeatedGroup.Key}'; give one a {nameof(FormaColumnBase<>.SortName)} of its own.");
        }
    }

    private void StartCollectingColumns()
    {
        _columns.Clear();
        _isCollectingColumns = true;
    }

    // The address names the sort it asked for by the column's name; a name no column carries is left for a sort menu beside the grid to apply.
    private async Task ApplyInitialSortAsync()
    {
        if (View.RequestedSortName is { } requestedName)
        {
            var requestedColumn = _columns.FirstOrDefault(column => column.IsSortable && column.SortBy is not null && string.Equals(column.SortName, requestedName, StringComparison.Ordinal));

            if (requestedColumn is { SortBy: { } requestedSort })
            {
                await Interaction.SortByAsync(requestedColumn.SortName!, requestedSort, View.RequestedSortDirection);
            }
        }
    }

    /// <summary>Compares virtualized rows by the group whose heading they are or the item they open on.</summary>
    internal IEqualityComparer<DataViewRow<TItem>> RowComparer
        => _rows.Comparer;

    /// <summary>The row the grid opens on: the one holding the data view's initial item.</summary>
    internal int InitialRowIndex
        => _rows.GetRowIndex(View.InitialItemIndex);

    internal ValueTask<ItemsProviderResult<DataViewRow<TItem>>> ProvideVirtualizedRowsAsync(ItemsProviderRequest request)
        => _rows.ProvideAsync(request);

    /// <summary>The stable key a virtualizing grid draws a row under.</summary>
    internal object GetRowKey(DataViewRow<TItem> row)
        => _rows.GetRowKey(row);

    /// <summary>The keys of the rows the virtualizer keeps drawn wherever the grid scrolls.</summary>
    internal HashSet<object> GetPinnedKeys()
        => _rows.GetPinnedKeys();

    /// <summary>The handler a row's marker takes the focus through: only a virtualizing grid reads the focus, for the rows it pins,
    /// and it draws again only when those change.</summary>
    internal EventCallback<FocusEventArgs> GetRowFocusHandler(TItem item)
        => IsVirtualizing ? NonRenderingHandler.Create<FocusEventArgs>(() => HandleRowFocusIn(item), DispatchExceptionAsync) : default;

    // The focus lands inside the row component rather than here, so the table that hands the pinned keys on is drawn again from here.
    private void HandleRowFocusIn(TItem item)
    {
        if (_rows.NoteFocus(item))
        {
            StateHasChanged();
        }
    }

    /// <inheritdoc />
    public ValueTask ScrollToItemAsync(int index, CancellationToken cancellationToken)
        => _rows.ScrollToAsync(index, cancellationToken);

    /// <inheritdoc />
    public ValueTask RefreshAsync()
    {
        _rows.Reset();
        _rows.Update();

        return Table?.Virtualizer is { } virtualizer
            ? new ValueTask(virtualizer.RefreshDataAsync())
            : ValueTask.CompletedTask;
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

    // A fold, a new count or a new grouping lays the virtualized rows out again, and the rows on screen are fetched again after the render; a
    // change of the selection alone draws nothing of the grid's own, the rows whose state it changed and the master box drawing themselves.
    private Task HandleViewChangedAsync()
    {
        if (View.LayoutRevision == _drawnLayoutRevision)
        {
            return Task.CompletedTask;
        }

        _isRefreshWanted |= IsVirtualizing && _rows.Update() && Table?.Virtualizer is not null;

        return InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Add("forma-data-grid")
            .Add("forma-data-grid-dense", Dense)
            .Add("forma-data-grid-headerless", !ShowHeader || (IsNarrow && !View.HasViewMenu))
            .Add("forma-data-grid-narrow", IsNarrow);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        View.Unsubscribe(HandleViewChangedAsync);
        Interaction.UnregisterView(_dataViewRegistration);
        await _columnFit.DisposeAsync();
        _selfReference?.Dispose();
        await base.DisposeAsyncCore();
    }
}
