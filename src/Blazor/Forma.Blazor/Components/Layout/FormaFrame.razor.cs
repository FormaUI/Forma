namespace Forma.Blazor.Components.Layout;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Browser.Interop.Components;
using Forma.Framework.Css;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>A raised backdrop with a box of its own that the reader can move, resize and maximize within its bounds.</summary>
/// <remarks>
/// The frame stands in its layout until it is given a placement or maximized; then it stands in the viewport within its
/// bounds, moved by its drag region and the arrow keys and resized at its edges and with Shift and the arrow keys. Under a
/// cascaded <see cref="FrameBox.Parent"/>, it drives the box of the parent that presents it.
/// </remarks>
public sealed partial class FormaFrame : FormaElementBase
{
    /// <summary>The class the resize handles carry, one per edge and corner.</summary>
    public const string HandleClass = "forma-frame-handle";

    /// <summary>The class the drag region carries.</summary>
    public const string DragRegionClass = "forma-frame-drag-region";

    /// <summary>How far one arrow press moves or resizes the frame, in CSS pixels: one spacing step of four.</summary>
    private const double StepPixels = 16;

    private static readonly string[] Edges = ["n", "s", "e", "w", "ne", "nw", "se", "sw"];

    // The actions the arrow keys on the drag region move and resize the frame by, in the order the drag region names their keys, and the
    // keys each set is bound to by default.
    private static readonly string[] MoveActions = ["frame.move-up", "frame.move-down", "frame.move-left", "frame.move-right"];
    private static readonly string[] ResizeActions = ["frame.resize-up", "frame.resize-down", "frame.resize-left", "frame.resize-right"];
    private const string DefaultMoveKeys = "ArrowUp ArrowDown ArrowLeft ArrowRight";
    private const string DefaultResizeKeys = "Shift+ArrowUp Shift+ArrowDown Shift+ArrowLeft Shift+ArrowRight";

    private Frame _frame = default!;
    private DotNetObjectReference<FormaFrame> _selfReference = default!;
    private FrameAttachment? _attachment;

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    [Inject] private InputRouterOptions InputRouterOptions { get; set; } = default!;

    // Whether the frame's script has attached, which takes the drag region's arrow keys.
    private bool _hasAttachAnswered;

    // The keys the drag region names for moving and resizing the frame, as the page's router binds them once the script has attached.
    private (string Move, string Resize) _keyShortcuts = (DefaultMoveKeys, DefaultResizeKeys);

    /// <summary>The name the drag region announces the frame by, where <see langword="null"/> is "the frame".</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>The region a drag moves the frame by, which takes the arrow keys while focused.</summary>
    [Parameter] public RenderFragment? DragRegion { get; set; }

    /// <summary>The content the frame holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Where the frame stands and how large it is, where <see langword="null"/> stands it in its layout.</summary>
    [Parameter] public FramePlacement? Placement { get; set; }

    /// <summary>Raised when the reader moves or resizes the frame, and once when it is first measured.</summary>
    [Parameter] public EventCallback<FramePlacement> PlacementChanged { get; set; }

    /// <summary>Whether the frame fills its bounds.</summary>
    [Parameter] public bool Maximized { get; set; }

    /// <summary>Whether the frame is held at its placement and size.</summary>
    [Parameter] public bool Locked { get; set; }

    // The parent that presents the frame cascades Parent; the frame cascades Self to what it holds.
    [CascadingParameter] private FrameBox Box { get; set; }

    /// <summary>What the reader may do to the frame, how far, and where it is held.</summary>
    [Parameter] public FrameOptions Options { get; set; } = FrameOptions.Default;

    /// <summary>Whether the frame is hidden.</summary>
    [Parameter] public bool Hidden { get; set; }

    /// <summary>Whether the frame is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    // The frame has a box to move once it stands in the viewport, or while it drives the parent that presents it.
    private bool IsInteractive
        => Box is FrameBox.Parent || Placement is not null || Maximized;

    private bool IsHeld
        => Maximized || Locked;

    private bool IsMovable
        => IsInteractive && Options.Movable && !IsHeld;

    private bool ShowsHandles
        => IsInteractive && Options.Resizable && !IsHeld;

    // The drag region takes the arrow keys once the script that answers them has attached, and is drawn as a static render draws it until then.
    private bool TakesArrowKeys
        => IsInteractive && _hasAttachAnswered && !IsHeld && (Options.Movable || Options.Resizable);

    private bool IsPlaced
        => Box is FrameBox.Self && Placement is not null;

    private string Name
        => Label ?? L["the frame"];

    private Dictionary<string, object>? DragRegionAttributes
    {
        get
        {
            if (!TakesArrowKeys)
            {
                return null;
            }

            var moveKeys = Options.Movable ? _keyShortcuts.Move : string.Empty;
            var resizeKeys = Options.Resizable ? _keyShortcuts.Resize : string.Empty;
            var keys = $"{moveKeys} {resizeKeys}";

            var attributes = new Dictionary<string, object>
            {
                ["tabindex"] = "0",
                ["role"] = "group",
                ["aria-label"] = FormatDragRegionLabel(moveKeys, resizeKeys),
            };

            // A host that unbinds every key the region takes leaves it naming none.
            if (!string.IsNullOrWhiteSpace(keys))
            {
                attributes["aria-keyshortcuts"] = keys.Trim();
            }

            return attributes;
        }
    }

    // The name the drag region announces: how the arrow keys move and resize the frame where they are its keys, else the keys the router
    // binds its actions to, written as a tooltip writes them, and the frame's name alone where no key moves or resizes it.
    private string FormatDragRegionLabel(string moveKeys, string resizeKeys)
    {
        if (moveKeys == (Options.Movable ? DefaultMoveKeys : string.Empty) && resizeKeys == (Options.Resizable ? DefaultResizeKeys : string.Empty))
        {
            return (Options.Movable, Options.Resizable) switch
            {
                (true, true) => L["Move {Name} with the arrow keys; hold Shift to resize it", Name],
                (true, false) => L["Move {Name} with the arrow keys", Name],
                _ => L["Resize {Name} with Shift and the arrow keys", Name],
            };
        }

        return (AriaKeyShortcuts.FormatShortcuts(moveKeys), AriaKeyShortcuts.FormatShortcuts(resizeKeys)) switch
        {
            ({ } move, { } resize) => L["Move {Name} with {MoveKeys}; resize it with {ResizeKeys}", Name, move, resize],
            ({ } move, null) => L["Move {Name} with {Keys}", Name, move],
            (null, { } resize) => L["Resize {Name} with {Keys}", Name, resize],
            _ => Name,
        };
    }

    // The element the frame is held within, once the host's reference to it has been captured.
    private ElementReference? BoundsElement
        => Options.Bounds.Element is { Id: not null } element ? element : null;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _frame = new Frame(Context.JS);
        _selfReference = DotNetObjectReference.Create(this);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Options.MinResizeSize is { } minimum && Options.MaxResizeSize is { } maximum && (minimum.Width > maximum.Width || minimum.Height > maximum.Height))
        {
            throw new ArgumentOutOfRangeException(nameof(Options), maximum, $"{nameof(FrameOptions.MaxResizeSize)} cannot be smaller than {nameof(FrameOptions.MinResizeSize)}.");
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var attachment = new FrameAttachment(IsInteractive, Box, BoundsElement);

        if (_attachment == attachment)
        {
            return;
        }

        _attachment = attachment;
        _hasAttachAnswered = false;
        await _frame.DetachAsync();

        if (!IsInteractive)
        {
            return;
        }

        var box = Box is FrameBox.Parent ? "parent" : "self";
        var isAttached = await _frame.AttachAsync(RootElement, _selfReference, box, DragRegionClass, HandleClass, StepPixels, BoundsElement);

        // An attach a later one superseded answers for an attachment no longer the frame's.
        if (_attachment != attachment)
        {
            return;
        }

        if (isAttached && !Maximized)
        {
            await _frame.MeasureAsync();
        }

        if (isAttached)
        {
            _keyShortcuts = await ReadKeyShortcutsAsync();
        }

        if (isAttached && !IsDisposed)
        {
            _hasAttachAnswered = true;
            StateHasChanged();
        }
    }

    // The keys the page's router binds the drag region's actions to, the host's bindings in force, or the defaults where it couldn't say.
    private async Task<(string Move, string Resize)> ReadKeyShortcutsAsync()
    {
        var shortcuts = await InputRouter.GetKeyShortcutsAsync(RootElement, [.. MoveActions, .. ResizeActions]);

        return shortcuts is null
            ? (GetReachableKeys([DefaultMoveKeys]), GetReachableKeys([DefaultResizeKeys]))
            : (GetReachableKeys(shortcuts.Take(MoveActions.Length)), GetReachableKeys(shortcuts.Skip(MoveActions.Length)));
    }

    // The keys of the actions in turn but those a host's preemptive route takes first, since pressing one does the host's action.
    private string GetReachableKeys(IEnumerable<string> keys)
        => string.Join(' ', keys.SelectMany(shortcuts => shortcuts.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(shortcut => !InputRouterOptions.IsShortcutPreempted(shortcut)));

    /// <summary>Takes the box's placement as the browser reports it.</summary>
    /// <remarks>A placement no box can take, at a distance or of a size past any number or of a negative size, is refused and logged.</remarks>
    [JSInvokable]
    public Task ReportPlacementAsync(double left, double top, double width, double height)
        => RunOnRendererAsync(async () =>
        {
            if (!double.IsFinite(left) || !double.IsFinite(top) || !double.IsFinite(width) || !double.IsFinite(height) || width < 0 || height < 0)
            {
                FrameLog.PlacementRefused(Context.Logger, Context.RuntimeId);

                return;
            }

            var placement = new FramePlacement(left, top, width, height);

            if (Box is FrameBox.Self)
            {
                if (placement == Placement)
                {
                    return;
                }

                Placement = placement;
                StateHasChanged();
            }

            await PlacementChanged.InvokeAsync(placement);
        });

    // The browser's script discards what a handler answers, so a host's failure in a callback a handler runs goes to the
    // renderer as an event's does.
    [SuppressMessage("Design", "CA1031", Justification = "A host's callback failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task RunOnRendererAsync(Func<Task> handle)
    {
        try
        {
            await InvokeAsync(handle);
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-frame")
            .Add("has-placement", IsPlaced)
            .Add("is-maximized", Maximized)
            .Add("is-locked", Locked)
            .Add("is-movable", IsMovable)
            .Add("is-disabled", Disabled);

    // The placement is written as physical left and top, as the pointer's viewport coordinates are.
    /// <inheritdoc />
    protected override void BuildRootStyle(CssStyleBuilder builder)
    {
        if (IsPlaced && !Maximized)
        {
            var placement = Placement!;
            builder
                .Add("left", CssLength.FromPx(placement.Left))
                .Add("top", CssLength.FromPx(placement.Top))
                .Add("width", CssLength.FromPx(placement.Width))
                .Add("height", CssLength.FromPx(placement.Height));
        }

        if (Options.MinResizeSize is { } minimum)
        {
            builder
                .Add("min-width", CssLength.FromPx(minimum.Width))
                .Add("min-height", CssLength.FromPx(minimum.Height));
        }

        if (Options.MaxResizeSize is { } maximum)
        {
            builder
                .Add("max-width", CssLength.FromPx(maximum.Width))
                .Add("max-height", CssLength.FromPx(maximum.Height));
        }
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _frame.DisposeAsync();
        _selfReference.Dispose();
        await base.DisposeAsyncCore();
    }
}
