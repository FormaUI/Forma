namespace Forma.Blazor.Components.Menus;

using Forma.Blazor.Components.Buttons;
using Forma.Blazor.Components.Feedback;
using Forma.Blazor.Components.Interaction;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.Css;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;

using Microsoft.AspNetCore.Components;

/// <summary>A trigger button that opens an anchored menu of commands.</summary>
public sealed partial class FormaDropDownMenu : FormaElementBase, IDisableable
{
    private const string OpenFirstAction = "menu.open-first";
    private const string OpenLastAction = "menu.open-last";
    private const string NextAction = "menu.next";
    private const string PreviousAction = "menu.previous";
    private const string FirstAction = "menu.first";
    private const string LastAction = "menu.last";
    private const string FindAction = "menu.find";

    // The items an opening's focus lands on: each the keys reach, which a disabled item showing its reason is too.
    private const string ItemSelector = "[role^=\"menuitem\"]:not(:disabled):not([tabindex=\"-1\"])";

    // Every item of the menu's element, each read by the runtime identity its element carries.
    private const string ItemRoleSelector = "[role^=\"menuitem\"]";
    private const string ItemKeyAttribute = "data-rid";

    // The trigger fills an anchor given a width.
    private static readonly CssLength FullInlineSize = CssLength.FromPercent(100);

    private static readonly InputProfile TriggerProfile = new()
    {
        InputRoutes =
        [
            new InputRoute(OpenFirstAction, new KeyBinding("ArrowDown")),
            new InputRoute(OpenLastAction, new KeyBinding("ArrowUp")),
        ],
    };

    /// <summary>The content of the trigger button.</summary>
    [Parameter, EditorRequired] public RenderFragment Trigger { get; set; } = default!;

    /// <summary>The non-interactive content above the items, such as the name of what the menu acts on.</summary>
    [Parameter] public RenderFragment? HeaderContent { get; set; }

    /// <summary>The menu's items, groups and dividers.</summary>
    /// <remarks>A menu of hundreds of items draws them through <see cref="Collections.FormaItemRuns{TItem}"/>, which inserts them a run at a time, since Blazor's renderer walks every item already in the menu as it inserts each one.</remarks>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = default!;

    /// <summary>The appearance of the trigger button.</summary>
    [Parameter] public ButtonOptions TriggerOptions { get; set; } = ButtonOptions.Default;

    /// <summary>How wide the trigger stands, where null fits its content.</summary>
    [Parameter] public CssLength? Width { get; set; }

    /// <summary>The inline edge of the trigger the menu lines up with.</summary>
    [Parameter] public PopoverAlignment Alignment { get; set; }

    /// <summary>Whether the menu's trigger is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the menu's trigger is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    [CascadingParameter] private ControlReadiness CascadedReadiness { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    [Inject] private TypeAhead TypeAhead { get; set; } = default!;

    private readonly List<FormaDropDownMenuItem> _items = [];
    private readonly Dictionary<string, FormaDropDownMenuItem> _itemsByKey = [];
    private FormaDropDownMenuItem? _focusedItem;
    private DocumentOrder _documentOrder = default!;
    private ElementLabels _elementLabels = default!;
    private IReadOnlyList<InputRoute>? _menuRoutes;

    // The popover's content, made again once the host gives new parameters.
    private RenderFragment? _menuContent;

    private ElementReference _anchorElement;
    private ElementReference _menuElement;
    private FormaButton TriggerButton { get; set; } = default!;

    // The open menu's keys, a label typed moving to the item it names.
    private IReadOnlyList<InputRoute> MenuRoutes
        => _menuRoutes ??=
        [
            new InputRoute(NextAction, new KeyBinding("ArrowDown")),
            new InputRoute(PreviousAction, new KeyBinding("ArrowUp")),
            new InputRoute(FirstAction, new KeyBinding("Home")),
            new InputRoute(LastAction, new KeyBinding("End")),
            new InputRoute(FindAction, TypeAhead.Binding),
        ];

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;
    private FormaPopover Popover { get; set; } = default!;
    private InputRegistration _trigger = default!;
    private bool _hasTriggerAnswered;

    /// <inheritdoc />
    public override ElementReference RootElement
        => TriggerButton is null ? default : TriggerButton.RootElement;

    // The trigger's arrows are the router's, so it is unavailable, keeping its focus, until the registration carrying them has first
    // answered, and while the owner the menu stands in, such as a toolbar, cascades it as still attaching.
    private ControlReadiness TriggerReadiness
        => CascadedReadiness is ControlReadiness.Attaching || (RendererInfo.IsInteractive && !_hasTriggerAnswered)
            ? ControlReadiness.Attaching
            : ControlReadiness.Ready;

    // A trigger still attaching ignores its presses and keys.
    private bool IsTriggerUnavailable
        => Disabled || TriggerReadiness is ControlReadiness.Attaching;

    private string PopoverId
        => $"{ElementId}-popover";

    private bool IsOpen
        => Popover is { IsOpen: true };

    private string? AnchorStyle
        => Width is { } width ? $"inline-size: {width}" : null;

    private string AriaExpanded
        => IsOpen ? "true" : "false";

    private string? AriaControls
        => IsOpen ? PopoverId : null;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _trigger = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);
        _documentOrder = new DocumentOrder(Context.JS);
        _elementLabels = new ElementLabels(Context.JS);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
        => _menuContent = null;

    // The trigger's keys route on the trigger, and the menu's on the popover.
    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _trigger.SyncAsync(TriggerButton.RootElement, TriggerProfile);

        if (!_hasTriggerAnswered)
        {
            _hasTriggerAnswered = true;
            StateHasChanged();
        }
    }

    internal void RegisterItem(FormaDropDownMenuItem item)
    {
        _items.Add(item);
        _itemsByKey[item.RuntimeKey] = item;
    }

    internal void UnregisterItem(FormaDropDownMenuItem item)
    {
        _items.Remove(item);
        _itemsByKey.Remove(item.RuntimeKey);

        if (_focusedItem == item)
        {
            _focusedItem = null;
        }
    }

    // The item holding the focus, whatever moved it there, a press or the browser landing it as the menu opened, so the keys move on
    // from where the reader is.
    internal void SetFocusedItem(FormaDropDownMenuItem item)
        => _focusedItem = item;

    /// <summary>Closes the menu and returns focus to the trigger.</summary>
    internal Task RequestActivateAsync()
        => Popover.CloseAsync();

    private Task HandleActionAsync(string action, InputInfo input)
    {
        return action switch
        {
            OpenFirstAction when !IsOpen => OpenAsync(atLastItem: false),
            OpenLastAction when !IsOpen => OpenAsync(atLastItem: true),
            NextAction => MoveFocusAsync(1),
            PreviousAction => MoveFocusAsync(-1),
            FirstAction => FocusEndAsync(atLastItem: false),
            LastAction => FocusEndAsync(atLastItem: true),
            FindAction when input is InputKeyInfo key => FindAsync(key),
            _ => Task.CompletedTask,
        };
    }

    private Task HandleMenuActionAsync(InputAction action)
        => HandleActionAsync(action.Action, action.Input);

    private Task ToggleAsync()
    {
        if (IsTriggerUnavailable)
        {
            return Task.CompletedTask;
        }

        return Popover.ToggleAsync(TriggerButton.RootElement, PopoverFocus.First);
    }

    // The browser lands the focus on the first or the last enabled item as the menu shows, so no key comes before it.
    private Task OpenAsync(bool atLastItem)
        => IsTriggerUnavailable ? Task.CompletedTask : Popover.OpenAsync(TriggerButton.RootElement, atLastItem ? PopoverFocus.Last : PopoverFocus.First);

    private async Task FocusEndAsync(bool atLastItem)
    {
        var items = await GetItemsAsync();

        await FocusAsync(atLastItem ? FindEnabled(items, items.Count - 1, -1) : FindEnabled(items, 0, 1));
    }

    private async Task MoveFocusAsync(int delta)
    {
        var items = await GetItemsAsync();
        var index = _focusedItem is null ? -1 : items.IndexOf(_focusedItem);
        var start = index < 0 ? (delta > 0 ? 0 : items.Count - 1) : index + delta;

        await FocusAsync(FindEnabled(items, start, delta));
    }

    // The item whose label the typed characters begin takes the focus, its label read as the page shows it, the labels of all the items
    // read in one query of the menu's element in the order the page holds them.
    private async Task FindAsync(InputKeyInfo key)
    {
        if (await _elementLabels.ReadAsync(_menuElement, ItemRoleSelector, ItemKeyAttribute) is not { } elementLabels)
        {
            return;
        }

        List<(FormaDropDownMenuItem Item, string Label)> labeledItems = [];

        foreach (var elementLabel in elementLabels)
        {
            if (_itemsByKey.TryGetValue(elementLabel.Key, out var item))
            {
                labeledItems.Add((item, elementLabel.Label));
            }
        }

        var current = _focusedItem is null ? -1 : labeledItems.FindIndex(labeledItem => labeledItem.Item == _focusedItem);

        if (TypeAhead.Find(key, [.. labeledItems.Select(labeledItem => labeledItem.Label)], current, Context.CultureState.Culture, index => labeledItems[index].Item.IsReachable) is { } index)
        {
            await FocusAsync(labeledItems[index].Item);
        }
    }

    // The order is read at each move, since the page can reorder the items it keeps, in one query of the menu's element; an item the page
    // doesn't hold follows the ones it does, and every item keeps the order it registered in where the browser can't be asked.
    private async Task<List<FormaDropDownMenuItem>> GetItemsAsync()
    {
        if (await _documentOrder.ReadAsync(_menuElement, ItemRoleSelector, ItemKeyAttribute) is not { } keys)
        {
            return [.. _items];
        }

        List<FormaDropDownMenuItem> orderedItems = [];
        HashSet<FormaDropDownMenuItem> placedItems = [];

        foreach (var key in keys)
        {
            if (_itemsByKey.TryGetValue(key, out var item) && placedItems.Add(item))
            {
                orderedItems.Add(item);
            }
        }

        orderedItems.AddRange(_items.Where(item => !placedItems.Contains(item)));

        return orderedItems;
    }

    /// <summary>Finds the first enabled item at or past <paramref name="start"/> in the direction of <paramref name="step"/>, wrapping around the ends.</summary>
    private static FormaDropDownMenuItem? FindEnabled(List<FormaDropDownMenuItem> items, int start, int step)
    {
        for (var visitedCount = 0; visitedCount < items.Count; visitedCount++)
        {
            var index = ((start + visitedCount * step) % items.Count + items.Count) % items.Count;

            if (items[index].IsReachable)
            {
                return items[index];
            }
        }

        return null;
    }

    // A click can close the menu while the focus waits on the browser, taking its items out of the page, so only an item of
    // the open menu takes it.
    private async Task FocusAsync(FormaDropDownMenuItem? item)
    {
        if (item is null || !IsOpen || !_items.Contains(item))
        {
            return;
        }

        _focusedItem = item;
        await item.FocusAsync();
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-dropdown-menu-trigger");

    /// <inheritdoc />
    protected override void BuildRootStyle(CssStyleBuilder builder)
        => builder.Add("inline-size", FullInlineSize, Width is not null);

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _trigger.DisposeAsync();
        await _documentOrder.DisposeAsync();
        await _elementLabels.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
