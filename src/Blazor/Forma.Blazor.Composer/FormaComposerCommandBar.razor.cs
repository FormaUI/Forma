namespace Forma.Blazor.Components.Composer;

using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Icons;
using Forma.Framework.Input;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Toolbar;

using Microsoft.AspNetCore.Components;

/// <summary>An editor's command bar, which lays its items on a <see cref="Bars.FormaToolbar"/>.</summary>
public sealed partial class FormaComposerCommandBar : FormaComponentBase, IDisableable
{
    /// <summary>The accessible name of the bar.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>The items laid out on the bar, in the reader's language.</summary>
    [Parameter] public IReadOnlyList<ToolbarItem> Items { get; set; } = [];

    /// <summary>Whether the bar opens with the undo and redo commands.</summary>
    [Parameter] public bool ShowHistory { get; set; }

    /// <summary>Whether every control on the bar is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the bar's commands are disabled, which each shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>The key bindings each action's shortcut is read from.</summary>
    [Parameter] public ComposerKeyBindingCatalog KeyBindings { get; set; } = ComposerKeyBindingCatalog.Empty;

    /// <summary>Callback invoked with the command an item raised.</summary>
    [Parameter] public EventCallback<string> OnCommand { get; set; }

    /// <summary>The content rendered after the items, such as an overflow toggle.</summary>
    [Parameter] public RenderFragment? TrailingContent { get; set; }

    /// <summary>The toggles and options the bar's plugin reports as active.</summary>
    [Parameter] public IReadOnlyCollection<string> PluginStates { get; set; } = [];

    /// <summary>The context of the composer the bar belongs to.</summary>
    [CascadingParameter] public ComposerContext? Composer { get; set; }

    // The keys the input router binds the composer's commands to, which the bar names in place of the catalog's once the composer has them.
    [CascadingParameter] private ComposerKeyShortcuts? KeyShortcuts { get; set; }

    // The composer the bar belongs to, which counts a document its host bound among the states to undo to.
    [CascadingParameter] private FormaComposer? Owner { get; set; }

    [Inject] private InputRouterOptions InputRouterOptions { get; set; } = default!;

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaComposer);

    private bool CanUndo
        => Owner?.CanUndo ?? Composer?.History.CanUndo ?? false;

    private bool CanRedo
        => Owner?.CanRedo ?? Composer?.History.CanRedo ?? false;

    /// <summary>The items the bar renders: the history group where shown, then the items with their shortcuts.</summary>
    private IReadOnlyList<ToolbarItem> RenderedItems
    {
        get
        {
            List<ToolbarItem> items = [];

            if (ShowHistory)
            {
                items.Add(new ToolbarGroup
                {
                    Id = "history",
                    Title = L["History"],
                    Items =
                    [
                        BuildHistoryCommand("undo", "Undo", Glyph.Undo, ComposerCommands.Undo, isDisabled: !CanUndo),
                        BuildHistoryCommand("redo", "Redo", Glyph.Redo, ComposerCommands.Redo, isDisabled: !CanRedo),
                    ],
                });
            }

            items.AddRange(Items.Select(Patch));

            return items;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
        => ArgumentException.ThrowIfNullOrWhiteSpace(Label);

    private ToolbarCommand BuildHistoryCommand(string id, string title, Glyph icon, string command, bool isDisabled)
    {
        var shortcut = KeyBindings.FindByCommand(command);

        return new ToolbarCommand
        {
            Id = id,
            Title = L[title],
            Icon = icon,
            Command = command,
            IsDisabled = isDisabled,
            ShortcutDisplay = GetShortcutDisplay(command, shortcut),
            ShortcutAriaKeys = GetAriaKeyShortcuts(command, shortcut),
        };
    }

    // The shortcut a command's tooltip shows, its reachable keys written as a tooltip writes them.
    private string? GetShortcutDisplay(string command, ComposerKeyBinding? shortcut)
        => GetReachableKeys(command, shortcut) is { } keys ? AriaKeyShortcuts.FormatShortcuts(keys) : null;

    // The keys a command is named by, its reachable keys.
    private string? GetAriaKeyShortcuts(string command, ComposerKeyBinding? shortcut)
        => GetReachableKeys(command, shortcut) is { Length: > 0 } keys ? keys : null;

    // The keys that reach a command: those the input router binds it to, where the composer has them, else the catalog's binding, but for
    // those a host's preemptive route takes first, as the shortcuts dialog leaves them out.
    private string? GetReachableKeys(string command, ComposerKeyBinding? shortcut)
        => shortcut is null
            ? null
            : string.Join(' ', (KeyShortcuts?.Find(command) ?? shortcut.AriaKeyShortcuts).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(keys => !InputRouterOptions.IsShortcutPreempted(keys)));

    // Adds each action's current shortcut.
    private ToolbarItem Patch(ToolbarItem item) => item switch
    {
        ToolbarGroup group => group with { Items = [.. group.Items.Select(Patch)] },
        ToolbarAction action => action with
        {
            ShortcutDisplay = GetShortcutDisplay(action.Command, KeyBindings.FindByCommand(action.Command)),
            ShortcutAriaKeys = GetAriaKeyShortcuts(action.Command, KeyBindings.FindByCommand(action.Command)),
        },
        _ => item,
    };

    // The composer's own toggles.
    private const string MaximizeToggleId = "maximize";
    private const string SelectionBarToggleId = "selection-bar";

    /// <summary>The states the toolbar shows as active: the selection's styles, the composer's chrome and the plugin states.</summary>
    private IReadOnlySet<string> ActiveStates
    {
        get
        {
            var states = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (Composer?.Selection.ActiveStyles is { } styles)
            {
                states.UnionWith(styles);
            }

            if (Composer?.IsMaximized ?? false)
            {
                states.Add(MaximizeToggleId);
            }

            if (Composer?.IsSelectionBarShown ?? true)
            {
                states.Add(SelectionBarToggleId);
            }

            states.UnionWith(PluginStates);

            return states;
        }
    }
}
