namespace Forma.Blazor.Components.Feedback;

using Forma.Blazor.Components.Interaction;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Behaviors;
using Forma.Framework.Css;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;

using Microsoft.AspNetCore.Components;

/// <summary>An anchored popover in the browser's top layer.</summary>
/// <remarks>
/// While open, the popover is an active scope of the input router, which dismisses it on Escape and on a press away and
/// answers its content's routes. The trigger counts as inside the scope, so a press on it toggles the popover. A press away
/// passes through to what was pressed and leaves focus where it is; any other dismissal returns focus to the trigger.
/// </remarks>
public sealed partial class FormaPopover : FormaElementBase
{
    /// <summary>The element the popover hangs from.</summary>
    [Parameter, EditorRequired] public ElementReference Anchor { get; set; }

    /// <summary>Whether Tab moves between the popover's own controls instead of leaving it.</summary>
    [Parameter] public bool KeepsFocus { get; set; }

    /// <summary>The inline edge of the anchor the popover lines up with.</summary>
    [Parameter] public PopoverAlignment Alignment { get; set; }

    /// <summary>Whether closing returns focus to the trigger when focus is inside the popover.</summary>
    [Parameter] public bool ReturnsFocus { get; set; } = true;

    /// <summary>Whether a press away from the popover and its trigger dismisses it.</summary>
    [Parameter] public bool PressAway { get; set; } = true;

    /// <summary>The popover's content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The callback invoked with the open state whenever the popover opens or closes.</summary>
    [Parameter] public EventCallback<bool> OnOpenChanged { get; set; }

    /// <summary>The callback invoked once the popover is open and positioned.</summary>
    [Parameter] public EventCallback OnOpened { get; set; }

    /// <summary>The selector naming the controls an opening's focus lands on, where null names every focusable control the popover holds.</summary>
    [Parameter] public string? FocusSelector { get; set; }

    /// <summary>The routes the popover's content answers while it is open.</summary>
    [Parameter] public IReadOnlyList<InputRoute> InputRoutes { get; set; } = [];

    /// <summary>The callback invoked with each action the router resolves to the popover.</summary>
    [Parameter] public EventCallback<InputAction> OnInputAction { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    private AnchoredPopover _popup = default!;
    private InputRegistration _inputRegistration = default!;
    private InputProfile _inputProfile = default!;
    private ElementReference _trigger;
    private PopoverFocus _openingFocus;
    private bool _isClosing;
    private DrawnPopover? _drawn;
    private Task<bool[]>? _loading;

    /// <summary>What the popover drew: whether it was open, its content, its root, and what its render placed and registered it by.</summary>
    private readonly record struct DrawnPopover(
        bool IsOpen,
        RenderFragment? Content,
        string? RootClass,
        string? RootStyle,
        string? Id,
        IReadOnlyDictionary<string, object>? Attributes,
        InputProfile Profile,
        string? AnchorId,
        bool KeepsFocus,
        PopoverAlignment Alignment,
        string? FocusSelector)
    {
        // The content, the host's attributes and the profile are compared by reference, since a fragment made anew can draw something new
        // however alike it is.
        public bool IsSame(DrawnPopover other)
            => IsOpen == other.IsOpen
                && ReferenceEquals(Content, other.Content)
                && string.Equals(RootClass, other.RootClass, StringComparison.Ordinal)
                && string.Equals(RootStyle, other.RootStyle, StringComparison.Ordinal)
                && string.Equals(Id, other.Id, StringComparison.Ordinal)
                && ReferenceEquals(Attributes, other.Attributes)
                && ReferenceEquals(Profile, other.Profile)
                && string.Equals(AnchorId, other.AnchorId, StringComparison.Ordinal)
                && KeepsFocus == other.KeepsFocus
                && Alignment == other.Alignment
                && string.Equals(FocusSelector, other.FocusSelector, StringComparison.Ordinal);
    }

    /// <summary>Whether the popover is open.</summary>
    public bool IsOpen { get; private set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _popup = new AnchoredPopover(Context.JS);
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleInputActionAsync, HandleDismissAsync);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var profile = new InputProfile
        {
            Escape = DismissBehavior.Dismiss,
            PressAway = PressAway ? PressAwayBehavior.PassThrough : PressAwayBehavior.Ignore,
            InputRoutes = InputRoutes,
        };

        // The registration pushes a profile again only when it is another instance, so one is kept until a parameter changes it.
        if (_inputProfile != profile)
        {
            _inputProfile = profile;
        }
    }

    /// <summary>Opens the popover from the trigger.</summary>
    /// <param name="trigger">The element focus returns to on close.</param>
    public Task OpenAsync(ElementReference trigger)
        => OpenAsync(trigger, PopoverFocus.None);

    /// <summary>Opens the popover from the trigger, the focus landing where <paramref name="focus"/> says as it shows.</summary>
    /// <param name="trigger">The element focus returns to on close.</param>
    /// <param name="focus">Where the focus lands, among the controls <see cref="FocusSelector"/> names.</param>
    /// <remarks>The browser lands the focus as the popover shows, so no key the reader presses next comes before it.</remarks>
    public async Task OpenAsync(ElementReference trigger, PopoverFocus focus)
    {
        if (IsOpen)
        {
            return;
        }

        _trigger = trigger;
        _openingFocus = focus;
        await SetOpenAsync(true);
    }

    /// <summary>Closes the popover.</summary>
    public Task CloseAsync()
        => CloseAsync(ReturnsFocus);

    /// <summary>Opens the popover from the trigger, or closes it when it is open.</summary>
    /// <param name="trigger">The element focus returns to on close.</param>
    public Task ToggleAsync(ElementReference trigger)
        => ToggleAsync(trigger, PopoverFocus.None);

    /// <summary>Opens the popover from the trigger, the focus landing where <paramref name="focus"/> says, or closes it when it is open.</summary>
    /// <param name="trigger">The element focus returns to on close.</param>
    /// <param name="focus">Where the focus lands as the popover opens.</param>
    public Task ToggleAsync(ElementReference trigger, PopoverFocus focus)
        => IsOpen ? CloseAsync() : OpenAsync(trigger, focus);

    private Task HandleInputActionAsync(string action, InputInfo input)
        => OnInputAction.InvokeAsync(new InputAction(action, input));

    private Task HandleDismissAsync(DismissBehavior action, DismissReason reason)
        => action is DismissBehavior.Ignore
            ? Task.CompletedTask
            : CloseAsync(ReturnsFocus && reason is not DismissReason.PressAway);

    private async Task CloseAsync(bool returnsFocus)
    {
        if (!IsOpen || _isClosing)
        {
            return;
        }

        // Until the open state changes, the popup is the close's: a second close returns at once, a render leaves the placement as it
        // is, and an opening that answers raises no OnOpened.
        _isClosing = true;

        try
        {
            // The scope goes before the content does, so nothing is routed to a popover on its way out.
            await _inputRegistration.SyncAsync(RootElement, _inputProfile, shouldRegister: false);

            // Focus is moved while the content is still in the document, so where it is can be seen.
            await _popup.CloseAsync(returnsFocus);
        }
        finally
        {
            _isClosing = false;
        }

        await SetOpenAsync(false);
    }

    private async Task SetOpenAsync(bool isOpen)
    {
        IsOpen = isOpen;
        StateHasChanged();
        await OnOpenChanged.InvokeAsync(isOpen);
    }

    // The popover draws again only where what it draws changed: whether it is open, its content, its root and what it is placed and
    // registered by, so an owner that draws again for its own state and hands it the content it holds draws none of the content again;
    // content made anew draws every time.
    /// <inheritdoc />
    protected override bool ShouldRender()
    {
        var drawn = new DrawnPopover(IsOpen, ChildContent, RootClass, RootStyle, Id, AdditionalAttributes, _inputProfile, Anchor.Id, KeepsFocus, Alignment, FocusSelector);

        if (_drawn is { } last && last.IsSame(drawn))
        {
            return false;
        }

        _drawn = drawn;

        return true;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The scripts an opening calls load as the popover first renders, so a first opening waits on no import.
        _loading ??= Task.WhenAll(InputRouter.TryLoadAsync().AsTask(), _popup.TryLoadAsync().AsTask());

        // Each call goes out once the loads have answered, and a load that threw is reported by the render that waits on it.
        var loaded = await _loading;

        // The scope's call leaves before the placement's, without waiting for its answer, and the browser carries them out in that
        // order, so the scope is in place before the focus moves into the content and a key typed as it moves is routed to the popover.
        // Where the router's script didn't load, the scope's call waits on an import of its own, so the placement waits for its answer.
        var registering = _inputRegistration.SyncAsync(RootElement, _inputProfile, shouldRegister: IsOpen, isActive: IsOpen, within: [_trigger]);
        var placing = PlaceAsync(loaded is [true, _] ? Task.CompletedTask : registering);

        await Task.WhenAll(registering, placing);
    }

    private async Task PlaceAsync(Task ahead)
    {
        await ahead;

        if (!_isClosing)
        {
            await _popup.SyncAsync(IsOpen, RootElement, Anchor, _trigger, AnnounceOpenedAsync, KeepsFocus, Alignment, _openingFocus, FocusSelector);
        }
    }

    // OnOpened is raised for a popover still open with no close begun, since an opening that answers once a close began is the close's.
    private async ValueTask AnnounceOpenedAsync()
    {
        if (IsOpen && !_isClosing)
        {
            await OnOpened.InvokeAsync();
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-popover")
            .Add("forma-popover-open", IsOpen);

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _inputRegistration.DisposeAsync();
        await _popup.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
