namespace Forma.Blazor.Components.Layout;

using Forma.Blazor.Components.Interaction;
using Forma.Framework.Css;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;

using Microsoft.AspNetCore.Components;

/// <summary>A tabbed panel showing one <see cref="FormaTab"/> at a time.</summary>
/// <remarks>The arrow keys, Home and End move focus along the strip, wrapping at either end, and Enter or Space selects the focused tab.</remarks>
public sealed partial class FormaTabs : FormaElementBase
{
    private static readonly TabStripNavigation Navigation = new("tabs");
    private static readonly InputProfile LeftToRightProfile = Navigation.CreateProfile(isRightToLeft: false);
    private static readonly InputProfile RightToLeftProfile = Navigation.CreateProfile(isRightToLeft: true);

    private readonly List<FormaTab> _tabs = [];
    private readonly Dictionary<FormaTab, ElementReference> _tabButtons = [];
    private ElementReference _tabList;
    private InputRegistration _inputRegistration = default!;
    private readonly HashSet<FormaTab> _placedTabs = [];
    private FormaTab? _focusedTab;
    private FormaTab? _lastPlacedTab;
    private bool _hasStripAnswered;
    private FormaTab? ActiveTab { get; set; }

    private bool AreTabsDisabled
        => !RendererInfo.IsInteractive;

    // The arrows between the tabs are the router's, so in an interactive render the tabs are unavailable, keeping their focus, until the
    // registration carrying them has first answered.
    private bool AreTabsAttaching
        => RendererInfo.IsInteractive && !_hasStripAnswered;

    private string? TabAriaDisabled
        => AreTabsAttaching ? "true" : null;

    /// <summary>The one tab in the tab order: the tab the arrows last moved to, else the active tab, else the first.</summary>
    private FormaTab? FocusableTab
        => _focusedTab ?? _tabs.FirstOrDefault(IsActive) ?? _tabs.FirstOrDefault();

    // The marker drawn ahead of the content, which starts each pass over the content's tabs.
    private RenderFragment BeginPassMarker
        => builder =>
        {
            builder.OpenComponent<TabPass>(0);
            builder.AddComponentParameter(1, nameof(TabPass.Owner), this);
            builder.CloseComponent();
        };

    private FreezePaneOptions StripOptions
        => FreezePaneOptions.Arrows with
        {
            ScrollBackLabel = L["Scroll Tabs Back"],
            ScrollForwardLabel = L["Scroll Tabs Forward"],
            CurrentSelector = "[role=tab][aria-selected=true]",
        };

    /// <summary>The <see cref="FormaTab"/> children this panel switches between.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = default!;

    /// <summary>The identifier of the active tab, where <see langword="null"/> leaves the panel to track the active tab itself.</summary>
    [Parameter] public string? ActiveTabId { get; set; }

    /// <summary>Raised with the identifier of the tab the reader selects.</summary>
    [Parameter] public EventCallback<string> ActiveTabIdChanged { get; set; }

    /// <summary>The accessible name of the tab strip.</summary>
    [Parameter] public string? Label { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
        => _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleStripActionAsync);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // A caller can begin selecting by identifier after its tabs have already registered.
        foreach (var tab in _tabs)
        {
            RequireTabId(tab);
        }
    }

    internal void RegisterTab(FormaTab tab)
    {
        ArgumentNullException.ThrowIfNull(tab);

        RequireTabId(tab);
        _tabs.Add(tab);
        if (_tabs.Count == 1)
        {
            ActiveTab = tab;
        }

        StateHasChanged();
    }

    // The tab list is the scope, so an arrow inside a panel is the panel's rather than the strip's.
    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _inputRegistration.SyncAsync(_tabList, Context.CultureState.IsRightToLeft ? RightToLeftProfile : LeftToRightProfile);

        if (!_hasStripAnswered)
        {
            _hasStripAnswered = true;
            StateHasChanged();
        }
    }

    // Moves focus to the tab the action names, counted from the focused one, without selecting it.
    private async Task HandleStripActionAsync(string action, InputInfo input)
    {
        if (FocusableTab is not { } focusableTab || Navigation.FindTarget(action, _tabs.IndexOf(focusableTab), _tabs.Count) is not { } target)
        {
            return;
        }

        var tab = _tabs[target];
        _focusedTab = tab;
        StateHasChanged();

        if (_tabButtons.TryGetValue(tab, out var button))
        {
            await Context.TryFocusAsync(button);
        }
    }

    internal void UpdateTab()
        => StateHasChanged();

    /// <summary>Starts a pass over the content, whose tabs then take their places in the order they are given their parameters.</summary>
    internal void BeginPass()
        => _lastPlacedTab = null;

    /// <summary>Places <paramref name="tab"/> after the tab placed before it in this pass, where it stands before that tab or takes its first place.</summary>
    /// <remarks>A tab the pass doesn't reach, as one inside a component that isn't drawn again, keeps its place.</remarks>
    internal void PlaceTab(FormaTab tab)
    {
        if (tab == _lastPlacedTab)
        {
            return;
        }

        var index = _tabs.IndexOf(tab);
        var lastIndex = _lastPlacedTab is null ? -1 : _tabs.IndexOf(_lastPlacedTab);
        var wasPlaced = !_placedTabs.Add(tab);
        _lastPlacedTab = tab;

        // A tab placed before keeps its place while it stands after the last one; a new tab takes the place after it.
        var place = index < lastIndex ? lastIndex : lastIndex + 1;
        if (index < 0 || (wasPlaced && index > lastIndex) || place == index)
        {
            return;
        }

        _tabs.RemoveAt(index);
        _tabs.Insert(place, tab);
        StateHasChanged();
    }

    internal void UnregisterTab(FormaTab tab)
    {
        _tabs.Remove(tab);
        _placedTabs.Remove(tab);
        _tabButtons.Remove(tab);
        if (_lastPlacedTab == tab)
        {
            _lastPlacedTab = null;
        }

        if (_focusedTab == tab)
        {
            _focusedTab = null;
        }
        if (ActiveTab == tab)
        {
            ActiveTab = _tabs.FirstOrDefault();
        }

        StateHasChanged();
    }

    internal bool IsActive(FormaTab tab)
        => ActiveTabId is null ? tab == ActiveTab : tab.EffectiveTabId == ActiveTabId;

    private void RequireTabId(FormaTab tab)
    {
        if (tab.TabId is null && (ActiveTabId is not null || ActiveTabIdChanged.HasDelegate))
        {
            throw new InvalidOperationException(
                $"{nameof(FormaTab)} \"{tab.Title}\" must set {nameof(FormaTab.TabId)}, because its {nameof(FormaTabs)} selects by identifier.");
        }
    }

    // A tab's ids are derived from the tabbed panel's own, so the tabs of two tabbed panels that share identifiers keep ids of their own.
    internal string GetTabElementId(FormaTab tab) => $"{ElementId}-tab-{tab.EffectiveTabId}";

    internal string GetPanelElementId(FormaTab tab) => tab.Id ?? $"{ElementId}-panel-{tab.EffectiveTabId}";

    // A controlled caller applies the selection itself through ActiveTabId; a tab still attaching ignores its press.
    private async Task SelectTabAsync(FormaTab tab)
    {
        if (AreTabsAttaching)
        {
            return;
        }

        _focusedTab = tab;

        if (ActiveTabId is null)
        {
            ActiveTab = tab;
        }

        await ActiveTabIdChanged.InvokeAsync(tab.EffectiveTabId);
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-tabs");

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _inputRegistration.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
