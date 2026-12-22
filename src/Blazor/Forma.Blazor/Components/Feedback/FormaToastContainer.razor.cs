namespace Forma.Blazor.Components.Feedback;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Buttons;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Css;
using Forma.Framework.Feedback;
using Forma.Framework.Icons;

using Microsoft.AspNetCore.Components;

/// <summary>The live region that renders and auto-dismisses toasts raised through <see cref="IToastService"/>, each with the action it offers.</summary>
/// <remarks>
/// A toast with a duration leaves once it passes, and a toast with an action stays until it is dismissed or its action is
/// used, which removes it before the action goes to its address or runs. A toast the reader dismisses or acts on hands the
/// focus to the toast after it, else the one before it, so a reader working through the toasts stays among them. The container
/// stands in the browser's top layer, shown there again as each toast arrives, so a toast stands above a modal dialog opened since.
/// </remarks>
public sealed partial class FormaToastContainer : FormaElementBase
{
    private readonly Dictionary<string, ITimer> _timers = [];
    private readonly Dictionary<string, FormaButton> _actionButtons = [];
    private readonly Dictionary<string, FormaCloseButton> _closeButtons = [];

    // The toasts the container has stood in the top layer for, so a toast that arrives shows it there again.
    private readonly HashSet<string> _raisedToastIds = [];
    private DomInteraction<TopLayerOptions>? _topLayer;
    private bool _isTopLayerClaimed;
    private int _topLayerRevision;

    [Inject] private IToastService ToastService { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        ToastService.Subscribe(HandleChangeAsync);

        // A toast shown before the container was there leaves on time as one shown after does.
        ScheduleAutoRemoval();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var toastIds = ToastService.Toasts.Select(toast => toast.Id).ToList();
        var hasArrival = toastIds.Any(id => !_raisedToastIds.Contains(id));
        _raisedToastIds.IntersectWith(toastIds);
        _raisedToastIds.UnionWith(toastIds);

        // Claimed before the await, so a render arriving while the container attaches cannot attach it twice.
        if (!_isTopLayerClaimed)
        {
            _isTopLayerClaimed = true;
            _topLayer = await Context.DomEngine.GetElement(RootElement).TopLayer.AttachAsync(new TopLayerOptions { Revision = _topLayerRevision });
        }
        else if (hasArrival && _topLayer is { } topLayer)
        {
            _topLayerRevision++;
            await topLayer.SyncAsync(RootElement, new TopLayerOptions { Revision = _topLayerRevision });
        }
    }

    private static Glyph GetMarker(ToastType type)
        => type switch
        {
            ToastType.Success => Glyph.CircleCheck,
            ToastType.Error => Glyph.CircleCross,
            ToastType.Warning => Glyph.Warning,
            _ => Glyph.CircleInfo
        };

    private Task HandleChangeAsync()
    {
        return InvokeAsync(() =>
        {
            ForgetRemovedToasts();
            ScheduleAutoRemoval();
            StateHasChanged();
        });
    }

    private async Task DismissAsync(ToastMessage toast)
    {
        await FocusHeirAsync(toast);
        await ToastService.RemoveAsync(toast.Id);
    }

    // The toast leaves first, as a used action is done with it; a link's own navigation follows the press.
    private async Task UseAsync(ToastMessage toast, ToastAction action)
    {
        await DismissAsync(toast);

        if (action.Run is { } run)
        {
            await run();
        }
    }

    // Focuses the first control of the toast after `toast`, else the one before it, where there is another.
    private async Task FocusHeirAsync(ToastMessage toast)
    {
        var toasts = ToastService.Toasts;
        var index = toasts.ToList().FindIndex(shown => shown.Id == toast.Id);

        if (index < 0 || toasts.Count < 2)
        {
            return;
        }

        var heir = toasts[index + 1 < toasts.Count ? index + 1 : index - 1];
        var control = _actionButtons.TryGetValue(heir.Id, out var action)
            ? action.RootElement
            : _closeButtons.TryGetValue(heir.Id, out var close) ? close.RootElement : default;

        if (control.Context is not null)
        {
            await control.FocusAsync();
        }
    }

    private void ScheduleAutoRemoval()
    {
        foreach (var toast in ToastService.Toasts)
        {
            if (toast.Duration is not { } duration || _timers.ContainsKey(toast.Id))
            {
                continue;
            }

            var id = toast.Id;
            var timer = Clock.CreateTimer(_ => _ = RemoveOnTimeAsync(id), null, duration, Timeout.InfiniteTimeSpan);

            _timers[id] = timer;
        }
    }

    // The timer elapses on the clock's thread, so the toast leaves on the renderer, its removal failing as the container's own, as one from an event does.
    [SuppressMessage("Design", "CA1031", Justification = "The removal failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task RemoveOnTimeAsync(string id)
    {
        try
        {
            await InvokeAsync(async () =>
            {
                DisposeTimer(id);
                await ToastService.RemoveAsync(id);
            });
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    // Disposes the timers of toasts no longer shown and lets go of their controls.
    private void ForgetRemovedToasts()
    {
        var activeIds = ToastService.Toasts.Select(t => t.Id).ToHashSet();

        foreach (var id in _timers.Keys.Where(id => !activeIds.Contains(id)).ToList())
        {
            DisposeTimer(id);
        }

        foreach (var id in _actionButtons.Keys.Concat(_closeButtons.Keys).Where(id => !activeIds.Contains(id)).ToList())
        {
            _actionButtons.Remove(id);
            _closeButtons.Remove(id);
        }
    }

    private void DisposeTimer(string id)
    {
        if (_timers.Remove(id, out var timer))
        {
            timer.Dispose();
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-toast-container");

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        ToastService.Unsubscribe(HandleChangeAsync);

        foreach (var timer in _timers.Values)
        {
            await timer.DisposeAsync();
        }

        _timers.Clear();

        if (_topLayer is not null)
        {
            await _topLayer.DisposeAsync();
        }

        await base.DisposeAsyncCore();
    }
}
