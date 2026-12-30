namespace Forma.Framework.Browser.Interop.Behaviors;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>A popover kept positioned against its anchor for as long as it is open.</summary>
public sealed class AnchoredPopover(IJSEnvironment js)
    : JSInterop(js, "./_content/forma/browser/scripts/behaviors/AnchoredPopover.js")
{
    private bool _isOpen;
    private Task? _transition;

    /// <summary>Opens or closes the popover to match <paramref name="isOpen"/>.</summary>
    /// <param name="isOpen">Whether the popover is open.</param>
    /// <param name="popover">The popover element.</param>
    /// <param name="anchor">The element the popover is positioned against.</param>
    /// <param name="trigger">The element focus returns to on close.</param>
    /// <param name="onOpened">The callback run once the popover is positioned.</param>
    /// <param name="keepsFocus">Whether Tab moves between the popover's own controls.</param>
    /// <param name="alignment">The inline edge of the anchor the popover lines up with.</param>
    /// <param name="focus">Where the focus lands as the popover opens, in the browser as it shows, so no key comes before it.</param>
    /// <param name="focusSelector">The selector naming the controls an opening's focus lands on, where null names every focusable control the popover holds.</param>
    public async ValueTask SyncAsync(bool isOpen, ElementReference popover, ElementReference anchor, ElementReference trigger, Func<ValueTask>? onOpened = null, bool keepsFocus = false, PopoverAlignment alignment = PopoverAlignment.Auto, PopoverFocus focus = PopoverFocus.None, string? focusSelector = null)
    {
        // Waiting for a sync still attaching keeps one open from attaching twice.
        if (_transition is { } transition)
        {
            await transition;
        }

        if (isOpen == _isOpen)
        {
            return;
        }

        // Set before the transition starts, so an open that fails, at once or later, has the last word.
        _isOpen = isOpen;
        var nextTransition = isOpen ? OpenAsync(popover, anchor, trigger, onOpened, keepsFocus, alignment, focus, focusSelector) : DetachAsync().AsTask();
        _transition = nextTransition;

        try
        {
            await nextTransition;
        }
        finally
        {
            _transition = null;
        }
    }

    /// <summary>Imports the popover's script ahead of its first opening, so the opening crosses without waiting on the import, and reports whether it loaded.</summary>
    public ValueTask<bool> TryLoadAsync()
        => TryLoadCoreAsync();

    /// <summary>Hides the popover.</summary>
    /// <param name="returnsFocus">Whether focus inside the popover returns to the trigger.</param>
    public ValueTask<bool> CloseAsync(bool returnsFocus)
        => InvokeAsync("close", returnsFocus);

    private async Task OpenAsync(ElementReference popover, ElementReference anchor, ElementReference trigger, Func<ValueTask>? onOpened, bool keepsFocus, PopoverAlignment alignment, PopoverFocus focus, string? focusSelector)
    {
        // The popover opens in the attach's own call. A failed attach or opening leaves the popover closed, with nothing attached, so the
        // next sync opens it again.
        _isOpen = await AttachCoreAsync(popover, new AttachOptions
        {
            Anchor = anchor,
            KeepsFocus = keepsFocus,
            Align = alignment switch { PopoverAlignment.Start => "start", PopoverAlignment.End => "end", _ => "auto" },
            FocusSelector = focusSelector,
            Opening = new OpeningOptions { Trigger = trigger, Focus = focus switch { PopoverFocus.First => "first", PopoverFocus.Last => "last", _ => null } },
        });

        if (_isOpen && onOpened is not null)
        {
            await onOpened();
        }
    }

    /// <summary>The options the script attaches with.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record AttachOptions
    {
        public required ElementReference Anchor { get; init; }

        public required bool KeepsFocus { get; init; }

        public required string Align { get; init; }

        public required string? FocusSelector { get; init; }

        public required OpeningOptions Opening { get; init; }
    }

    /// <summary>The opening the script shows the popover with as it attaches: the trigger focus returns to, and where the focus lands.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record OpeningOptions
    {
        public required ElementReference Trigger { get; init; }

        public required string? Focus { get; init; }
    }
}
