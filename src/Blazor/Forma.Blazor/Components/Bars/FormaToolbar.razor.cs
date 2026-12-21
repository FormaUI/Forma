namespace Forma.Blazor.Components.Bars;

using Forma.Blazor.Components.Buttons;
using Forma.Blazor.Components.Layout;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Css;
using Forma.Framework.Icons;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Toolbar;

using Microsoft.AspNetCore.Components;

/// <summary>A toolbar of items and groups of items.</summary>
public sealed partial class FormaToolbar : FormaElementBase, IDisableable
{
    private static readonly ButtonOptions MenuTriggerOptions =
        new() { Variant = ButtonVariant.Ghost, Size = ButtonSize.Mini };

    /// <summary>The owner every toolbar action is qualified under, which names an action <c>toolbar.{command}</c>.</summary>
    private const string ActionOwner = "toolbar";

    private InputRegistration _inputRegistration = default!;
    private IReadOnlyList<(string Command, string Shortcut)> _shortcuts = [];
    private IReadOnlyList<(string Command, string Shortcut)> _answeredShortcuts = [];

    // The target the shortcuts' registration last answered for, and whether the toolbar was hidden, since either changes what it binds.
    private (ElementReference? Target, bool Hidden) _answeredScope;
    private InputProfile? _shortcutProfile;

    // The keys the page's router binds each shortcut's action to on the target, by command, once the shortcuts' registration has answered.
    private IReadOnlyDictionary<string, string> _routedShortcuts = new Dictionary<string, string>();
    private static readonly FocusInteractionOptions RovingOptions = new() { RovingOrientation = FocusOrientation.Horizontal };

    private DomInteraction<FocusInteractionOptions>? _rovingFocus;

    // The arrows between the controls are the roving focus's, so the controls are unavailable, keeping their focus, until its attach has
    // first answered.
    private bool _hasRovingAnswered;

    /// <summary>The accessible name of the toolbar.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>The items the toolbar renders.</summary>
    [Parameter] public IReadOnlyList<ToolbarItem> Items { get; set; } = [];

    /// <summary>Whether every control in the toolbar is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the toolbar is disabled, which each of its items shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Whether an item with an icon also shows its label.</summary>
    [Parameter] public bool ShowLabels { get; set; }

    /// <summary>The callback invoked with the command an item raised.</summary>
    [Parameter] public EventCallback<string> OnCommand { get; set; }

    /// <summary>The element the actions' shortcuts answer on while it or a descendant has focus, where null leaves the shortcuts unbound.</summary>
    [Parameter] public ElementReference? Target { get; set; }

    /// <summary>The content pinned past the end of the row.</summary>
    [Parameter] public RenderFragment? TrailingContent { get; set; }

    /// <summary>Whether the items scroll behind arrows, rather than wrap, once they outgrow the width.</summary>
    [Parameter] public bool Scrollable { get; set; } = true;

    /// <summary>The options of the command bar that scrolls the items.</summary>
    [Parameter] public FreezePaneOptions CommandBarOptions { get; set; } = FreezePaneOptions.Arrows;

    /// <summary>Whether the toolbar is hidden while it stays mounted.</summary>
    [Parameter] public bool Hidden { get; set; }

    /// <summary>Whether the toolbar animates between hidden and shown.</summary>
    [Parameter] public bool Animated { get; set; }

    /// <summary>The states the host currently reports active, by id.</summary>
    [Parameter] public IReadOnlySet<string> ActiveStates { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private FormaCommandBar CommandBar { get; set; } = default!;

    /// <inheritdoc />
    public override ElementReference RootElement
        => Scrollable && CommandBar is not null ? CommandBar.RootElement : base.RootElement;

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    [Inject] private InputRouterOptions InputRouterOptions { get; set; } = default!;

    /// <summary>Every action that carries a shortcut, with the shortcut it carries.</summary>
    private IReadOnlyList<(string Command, string Shortcut)> Shortcuts
        => [.. Actions.Where(action => action.ShortcutAriaKeys is not null)
                      .Select(action => (action.Command, action.ShortcutAriaKeys!))];

    private IEnumerable<ToolbarAction> Actions
        => Items.SelectMany(GetLeaves).OfType<ToolbarAction>();

    // The target the shortcuts answer on and whether the toolbar is hidden, which decide what the shortcuts' registration binds.
    private (ElementReference? Target, bool Hidden) CurrentScope
        => (Target, Hidden);

    /// <inheritdoc />
    protected override void OnInitialized()
        => _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);
        ArgumentNullException.ThrowIfNull(CommandBarOptions);

        foreach (var item in Items.SelectMany(GetLeaves))
        {
            if (item is ToolbarGroup nestedGroup)
            {
                throw new ArgumentException($"Toolbar group '{nestedGroup.Id}' is nested inside another group; groups do not nest.", nameof(Items));
            }

            if (item is ToolbarMenu { Options.Count: 0 } menu)
            {
                throw new ArgumentException($"Toolbar menu '{menu.Id}' must offer at least one option.", nameof(Items));
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await RoveAsync(firstRender);

        // The profile is made again only when the shortcuts change, so the registration updates only then.
        var shortcuts = Shortcuts;

        if (_shortcutProfile is null || !shortcuts.SequenceEqual(_shortcuts))
        {
            _shortcuts = shortcuts;
            _shortcutProfile = new InputProfile { InputRoutes = ToRoutes(shortcuts) };
        }

        // Target lies outside the toolbar, so hiding the toolbar releases its shortcuts here.
        var syncedShortcuts = _shortcuts;
        var syncedScope = CurrentScope;
        await _inputRegistration.SyncAsync(Target ?? default, _shortcutProfile, shouldRegister: !Hidden);

        if ((!ReferenceEquals(_answeredShortcuts, syncedShortcuts) || !_answeredScope.Equals(syncedScope)) && IsSyncedWith(syncedShortcuts, syncedScope))
        {
            var routedShortcuts = await ReadRoutedShortcutsAsync(syncedShortcuts);

            if (IsSyncedWith(syncedShortcuts, syncedScope))
            {
                _routedShortcuts = routedShortcuts;
                _answeredShortcuts = syncedShortcuts;
                _answeredScope = syncedScope;
                StateHasChanged();
            }
        }
    }

    // Runs the command of the action whose shortcut the router matched.
    private Task HandleActionAsync(string action, InputInfo input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var command = Actions.Select(candidate => candidate.Command).FirstOrDefault(candidate => GetAction(candidate) == action);

        return command is null ? Task.CompletedTask : HandleCommandAsync(command);
    }

    /// <summary>Runs a command one of the toolbar's available actions carries.</summary>
    public async Task HandleCommandAsync(string command)
    {
        if (Disabled)
        {
            return;
        }

        var action = Actions.FirstOrDefault(a => a.Command == command);

        if (action is null || IsUnavailable(action))
        {
            return;
        }

        await OnCommand.InvokeAsync(command);
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-toolbar");

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _inputRegistration.DisposeAsync();
        await base.DisposeAsyncCore();
    }

    /// <summary>Makes the root one Tab stop whose arrow keys move among the controls.</summary>
    private async Task RoveAsync(bool firstRender)
    {
        if (firstRender)
        {
            _rovingFocus = await Context.DomEngine.GetElement(RootElement).Focus.AttachAsync(RovingOptions);
            _hasRovingAnswered = true;
            StateHasChanged();
        }

        if (_rovingFocus is { } rovingFocus)
        {
            await rovingFocus.SyncAsync(RootElement, RovingOptions);
        }
    }

    /// <summary>The items a top-level item contributes: a group's own items, or the item itself.</summary>
    private static IEnumerable<ToolbarItem> GetLeaves(ToolbarItem item)
        => item is ToolbarGroup group ? group.Items : [item];

    private static string GetAction(string command)
        => InputRoute.Qualify(ActionOwner, command);

    // The keys the page's router binds each shortcut's action to on the target, the host's bindings in force, by command; none where the
    // shortcuts answer nowhere or the router couldn't say.
    private async Task<IReadOnlyDictionary<string, string>> ReadRoutedShortcutsAsync(IReadOnlyList<(string Command, string Shortcut)> shortcuts)
    {
        var routedShortcuts = new Dictionary<string, string>(StringComparer.Ordinal);

        if (Target is not { } target || Hidden || shortcuts.Count == 0)
        {
            return routedShortcuts;
        }

        var keys = await InputRouter.GetKeyShortcutsAsync(target, [.. shortcuts.Select(shortcut => GetAction(shortcut.Command))]);

        for (var index = 0; keys is not null && index < shortcuts.Count; index++)
        {
            routedShortcuts.TryAdd(shortcuts[index].Command, keys[index]);
        }

        return routedShortcuts;
    }

    // The shortcut an action's tooltip shows: its own text where it declares no keys or its reachable keys are those it declares, else
    // its reachable keys written as a tooltip writes them.
    private string? GetShortcutDisplay(ToolbarAction action)
        => GetReachableKeys(action) is not { } keys || keys == action.ShortcutAriaKeys
            ? action.ShortcutDisplay
            : AriaKeyShortcuts.FormatShortcuts(keys);

    // The keys an action's shortcut is named by, its reachable keys.
    private string? GetShortcutAriaKeys(ToolbarAction action)
        => GetReachableKeys(action) is { Length: > 0 } keys ? keys : null;

    // The keys that reach an action's shortcut: those the router binds its action to once the registration has answered, else its own,
    // but for those a host's preemptive route takes first.
    private string? GetReachableKeys(ToolbarAction action)
        => action.ShortcutAriaKeys is not { } declared
            ? null
            : string.Join(' ', _routedShortcuts.GetValueOrDefault(action.Command, declared).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(keys => !InputRouterOptions.IsShortcutPreempted(keys)));

    /// <summary>The input routes that bind each shortcut to its qualified action.</summary>
    private static IReadOnlyList<InputRoute> ToRoutes(IReadOnlyList<(string Command, string Shortcut)> shortcuts)
        => [.. shortcuts
            .Select(entry => (Action: GetAction(entry.Command), Binding: ParseShortcut(entry.Shortcut)))
            .Where(entry => entry.Binding is not null)
            .Select(entry => new InputRoute(entry.Action, entry.Binding!))];

    /// <summary>Parses a shortcut written as aria-keyshortcuts, such as "Control+Shift+B", into a key binding.</summary>
    /// <remarks>Control and Meta both stand for the platform's shortcut key.</remarks>
    private static KeyBinding? ParseShortcut(string shortcut)
    {
        var parts = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 0)
        {
            return null;
        }

        var modifiers = parts[..^1];

        return new KeyBinding(parts[^1])
        {
            Modifiers = new ModifierRequirement
            {
                Primary = modifiers.Any(m => m.Equals("Control", StringComparison.OrdinalIgnoreCase) || m.Equals("Meta", StringComparison.OrdinalIgnoreCase)),
                Alt = modifiers.Any(m => m.Equals("Alt", StringComparison.OrdinalIgnoreCase)),
                Shift = modifiers.Any(m => m.Equals("Shift", StringComparison.OrdinalIgnoreCase)),
            },
        };
    }

    private IEnumerable<Row> Rows
        => Items.Select(item => item is ToolbarGroup group
            ? new Row(group.Id, group, group.Items)
            : new Row(item.Id, null, [item]));

    /// <summary>The option the menu shows as chosen.</summary>
    private ToolbarOption? GetActiveOption(ToolbarMenu menu)
        => menu.Options.FirstOrDefault(IsOptionActive);

    /// <summary>Whether the menu chooses among swatches.</summary>
    /// <remarks>A swatch menu with an icon shows the icon alone while no swatch is chosen.</remarks>
    private static bool OffersSwatches(ToolbarMenu menu)
        => menu.Options.Any(option => option.Swatch is not null);

    /// <summary>Whether a toggle is on, because it says so itself or because the host reports its id active.</summary>
    private bool IsToggleActive(ToolbarAction action)
        => action is ToolbarToggle toggle && (toggle.IsActive || ActiveStates.Contains(toggle.Id));

    /// <summary>Whether a menu option is the chosen one, because it says so itself or because the host reports its id active.</summary>
    private bool IsOptionActive(ToolbarOption option)
        => option.IsActive || ActiveStates.Contains(option.Id);

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    // The reason a disabled item shows: the toolbar's own where the whole toolbar is disabled, else the item's.
    private string? GetDisabledReason(ToolbarItem item)
        => Disabled ? DisabledReason : item.DisabledReason;

    /// <summary>Whether an action cannot be run, because it is disabled outright or the state it needs is absent.</summary>
    private bool IsUnavailable(ToolbarAction action)
        => action.IsDisabled || (action.RequiresState is { } state && !ActiveStates.Contains(state));

    private bool IsRovingAttaching
        => RendererInfo.IsInteractive && !_hasRovingAnswered;

    // The readiness the toolbar cascades to a menu's trigger.
    private ControlReadiness RovingReadiness
        => IsRovingAttaching ? ControlReadiness.Attaching : ControlReadiness.Ready;

    // An action's shortcut is a key the router carries, so its button is unavailable, keeping its focus, until the registration carrying
    // the shortcut has answered, an action the host adds later among them, as well as until the arrows between the controls have attached.
    private ControlReadiness GetReadiness(ToolbarAction action)
        => IsRovingAttaching || IsShortcutAttaching(action) ? ControlReadiness.Attaching : ControlReadiness.Ready;

    // The command bar's arrows stay out of the roving focus, which already scrolls the command it reaches into view.
    private FreezePaneOptions RovedCommandBarOptions
        => CommandBarOptions with { KeepsArrowsInTabOrder = false };

    private bool IsShortcutAttaching(ToolbarAction action)
        => action.ShortcutAriaKeys is { } shortcut && RendererInfo.IsInteractive && Target is not null && !Hidden
            && (!_answeredScope.Equals(CurrentScope) || !_answeredShortcuts.Contains((action.Command, shortcut)));

    // Whether the shortcuts, the target and the toolbar's being hidden are still those a registration was synced with.
    private bool IsSyncedWith(IReadOnlyList<(string Command, string Shortcut)> shortcuts, (ElementReference? Target, bool Hidden) scope)
        => ReferenceEquals(_shortcuts, shortcuts) && CurrentScope.Equals(scope);

    private string GetTooltip(ToolbarItem item)
    {
        var action = item as ToolbarAction;
        var label = item.Tooltip ?? (action is not null ? GetEffectiveTitle(action) : item.Title);

        return action is not null && GetShortcutDisplay(action) is { } shortcut
            ? $"{label} ({shortcut})"
            : label;
    }

    /// <summary>The label an action currently shows: a toggle's <see cref="ToolbarToggle.AlternateTitle"/> while it is on, otherwise its own title.</summary>
    private string GetEffectiveTitle(ToolbarAction action)
        => action is ToolbarToggle { AlternateTitle: { } alternateTitle } && IsToggleActive(action) ? alternateTitle : action.Title;

    /// <summary>The icon an action currently shows: a toggle's <see cref="ToolbarToggle.AlternateIcon"/> while it is on, otherwise its own icon.</summary>
    private Icon? GetEffectiveIcon(ToolbarAction action)
        => action is ToolbarToggle { AlternateIcon: { } alternateIcon } && IsToggleActive(action) ? alternateIcon : action.Icon;

    /// <summary>The hover text for an action, where null means its visible label already says it.</summary>
    private string? GetActionTitle(ToolbarAction action, bool showsLabel)
    {
        var tooltip = GetTooltip(action);

        return showsLabel && tooltip == GetEffectiveTitle(action) ? null : tooltip;
    }

    // A custom item's component, rendered by its type with its parameters, keyed so a reordered toolbar keeps each one's state.
    private static RenderFragment RenderCustomItem(ToolbarCustomItem customItem)
        => builder =>
        {
            builder.OpenComponent(0, customItem.Component);
            builder.SetKey(customItem.Id);

            foreach (var (name, value) in customItem.Parameters ?? new Dictionary<string, object>())
            {
                builder.AddComponentParameter(1, name, value);
            }

            builder.CloseComponent();
        };

    /// <summary>One rendered run of items: a group and its contents, or a single ungrouped item.</summary>
    private sealed record Row(string Key, ToolbarGroup? Group, IReadOnlyList<ToolbarItem> Items);
}
