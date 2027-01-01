namespace Forma.Framework.Input.Interop;

using System.Globalization;

using Forma.Framework.Input.Click;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>An input registration a component holds on one of its elements, in step with the profile and the hold the component last gave it.</summary>
/// <remarks>Each sync records what the component wants and joins the settle underway, starting one where none is; a settle carries on until what is registered matches the latest sync, so every sync returns once it does, a profile or an element that changed while a registration was in flight is applied once it lands, and a registration that lands unwanted is released at once. The parent and the elements counted as inside are given only when a registration is made, so a change to either releases the registration and makes it again. A registration the router refused is asked for again on the next sync. Disposal lets a settle underway finish before it releases what the settle registered and the reference the router calls back through goes, without waiting for it, so a runtime that never answers the settle, as a web view being torn down answers none, can't hold disposal open.</remarks>
public sealed class InputRegistration : IAsyncDisposable
{
    private readonly InputRouter _router;
    private readonly IJSEnvironment _js;
    private readonly Func<string, InputInfo, Task>? _onAction;
    private readonly Func<DismissBehavior, DismissReason, Task>? _onDismiss;
    private readonly DotNetObjectReference<InputRegistration> _selfReference;
    private InputScope? _scope;
    private InputProfile? _registeredProfile;
    private string? _registeredElementId;
    private Placement? _registeredPlacement;
    private Request? _request;
    private Task? _settle;
    private bool _isDisposed;

    /// <summary>Creates a registration made through <paramref name="router"/> for the owner whose environment is <paramref name="js"/>, performing actions through <paramref name="onAction"/> and dismissals through <paramref name="onDismiss"/>.</summary>
    /// <remarks>What the registration refuses of what the browser sends it is logged under the owner's logger and identity.</remarks>
    public InputRegistration(InputRouter router, IJSEnvironment js, Func<string, InputInfo, Task>? onAction = null, Func<DismissBehavior, DismissReason, Task>? onDismiss = null)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(js);

        _router = router;
        _js = js;
        _onAction = onAction;
        _onDismiss = onDismiss;
        _selfReference = DotNetObjectReference.Create(this);
    }

    /// <summary>Whether the element is registered.</summary>
    public bool IsRegistered
        => _scope is not null;

    /// <summary>Whether the registration is held active.</summary>
    public bool IsActive
        => _scope is { IsActive: true };

    /// <summary>The keys <paramref name="profile"/>'s routes take in, as a text field or an input scope names them in its <c>data-forma-route-keys</c> attribute.</summary>
    /// <remarks>
    /// A text field takes what the reader types from the start, and an input scope's content looks ready from the start, so the
    /// router holds each key the element names, pressed before its registration answers, and raises it on its target once it has.
    /// A key bound with a modifier other than Shift is left to the target, and so is a key bound as it is released.
    /// </remarks>
    /// <param name="profile">The profile the field or the scope registers with first.</param>
    public static string? GetRouteKeys(InputProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var keys = profile.InputRoutes
            .SelectMany(route => route.Bindings)
            .OfType<KeyBinding>()
            .Where(binding => !binding.MatchesRelease && binding.Modifiers is { Primary: false, Control: not true, Meta: not true, Alt: not true })
            .Select(binding => binding.Key)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return keys.Count > 0 ? string.Join(' ', keys) : null;
    }

    /// <summary>The buttons of the clicks <paramref name="profile"/>'s routes take in, as an input scope or a world map names them in its <c>data-forma-route-clicks</c> attribute.</summary>
    /// <remarks>
    /// What an input scope or a world map draws looks ready from the start, so the router holds each click on it the component
    /// names, made before its registration answers, and raises it on its target once it has, as it holds the keys
    /// <see cref="GetRouteKeys"/> names. A click bound with a modifier other than Shift is left to the target, and so is a double
    /// click. A binding of any button takes the primary one, the only button a click is raised for.
    /// </remarks>
    /// <param name="profile">The profile the component registers with first.</param>
    public static string? GetRouteClicks(InputProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var buttons = profile.InputRoutes
            .SelectMany(route => route.Bindings)
            .OfType<ClickBinding>()
            .Where(binding => !binding.IsDouble && binding.Modifiers is { Primary: false, Control: not true, Meta: not true, Alt: not true })
            .Select(binding => binding.Button ?? 0)
            .Distinct()
            .ToList();

        return buttons.Count > 0 ? string.Join(' ', buttons.Select(button => button.ToString(CultureInfo.InvariantCulture))) : null;
    }

    /// <summary>Brings the registration in step with what its owner wants: <paramref name="element"/> registered with <paramref name="profile"/> while <paramref name="shouldRegister"/>, inside <paramref name="parent"/> with the <paramref name="within"/> elements counted as inside it, and held active while <paramref name="isActive"/>.</summary>
    public async Task SyncAsync(ElementReference element, InputProfile profile, bool shouldRegister = true, bool isActive = false, ElementReference? parent = null, IReadOnlyList<ElementReference>? within = null)
    {
        ArgumentNullException.ThrowIfNull(profile);

        _request = new Request(element, profile, shouldRegister && !_isDisposed, isActive, parent, within);

        if (_settle is not { IsCompleted: false })
        {
            _settle = SettleAsync();
        }

        await _settle;
    }

    /// <summary>Performs an action the router resolved to the element.</summary>
    /// <remarks>An action no route of the registration names, or one carrying an input that can't be read, is refused and logged rather than performed.</remarks>
    [JSInvokable]
    public Task HandleInputActionAsync(string action, InputInfo input)
    {
        // A profile being updated names its routes before the router takes it.
        if ((!InputRouter.IsDeclared(_registeredProfile?.InputRoutes, action) && !InputRouter.IsDeclared(_request?.Profile.InputRoutes, action)) || !InputRouter.IsWellFormed(input))
        {
            InputInteropLog.ActionRefused(_js.Logger, _js.RuntimeId);

            return Task.CompletedTask;
        }

        return _onAction?.Invoke(action, input) ?? Task.CompletedTask;
    }

    /// <summary>Performs a dismissal the router delivered to the element.</summary>
    /// <remarks>A dismissal naming a behavior or a reason the router doesn't have is refused and logged rather than performed.</remarks>
    [JSInvokable]
    public Task HandleDismissAsync(DismissBehavior action, DismissReason reason)
    {
        if (!Enum.IsDefined(action) || !Enum.IsDefined(reason))
        {
            InputInteropLog.DismissalRefused(_js.Logger, _js.RuntimeId);

            return Task.CompletedTask;
        }

        return _onDismiss?.Invoke(action, reason) ?? Task.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (_isDisposed)
        {
            return ValueTask.CompletedTask;
        }

        _isDisposed = true;

        if (_request is { } request)
        {
            _request = request with { ShouldRegister = false };
        }

        var settle = _settle;
        var ending = EndAsync(settle);

        return settle is { IsCompleted: false } ? ValueTask.CompletedTask : new ValueTask(ending);
    }

    private async Task SettleAsync()
    {
        while (_request is { } request)
        {
            // An unrendered @ref arrives as a reference with no id, which nothing can be registered on.
            if (!request.ShouldRegister || request.Element.Id is not { Length: > 0 })
            {
                await ReleaseAsync();
            }
            else if (_scope is { } scope && _registeredElementId == request.Element.Id && _registeredPlacement == Placement.Of(request))
            {
                await KeepInStepAsync(scope, request);
            }
            else
            {
                await ReleaseAsync();
                await RegisterAsync(request);
            }

            if (ReferenceEquals(_request, request))
            {
                return;
            }
        }
    }

    private async Task RegisterAsync(Request request)
    {
        // Registered active in the same call where it is to be held, so it is active as soon as it is registered.
        var scope = await _router.RegisterAsync(request.Element, request.Profile, _selfReference, request.Parent, request.Within, request.IsActive);

        if (scope is null)
        {
            return;
        }

        _scope = scope;
        _registeredProfile = request.Profile;
        _registeredElementId = request.Element.Id;
        _registeredPlacement = Placement.Of(request);
    }

    private async Task KeepInStepAsync(InputScope scope, Request request)
    {
        if (!ReferenceEquals(_registeredProfile, request.Profile) && await scope.UpdateAsync(request.Profile))
        {
            _registeredProfile = request.Profile;
        }

        if (request.IsActive && !scope.IsActive)
        {
            await scope.ActivateAsync();
        }
        else if (!request.IsActive && scope.IsActive)
        {
            await scope.ReleaseAsync();
        }
    }

    // A settle underway finishes before the registration it made is released and the reference the router calls back through goes.
    private async Task EndAsync(Task? settle)
    {
        try
        {
            if (settle is not null)
            {
                await Task.WhenAny(settle);
            }

            await ReleaseAsync();
        }
        finally
        {
            _selfReference.Dispose();
        }
    }

    private async Task ReleaseAsync()
    {
        _registeredProfile = null;
        _registeredElementId = null;
        _registeredPlacement = null;

        if (_scope is { } scope)
        {
            _scope = null;
            await scope.DisposeAsync();
        }
    }

    /// <summary>What the owner asked for last.</summary>
    private sealed record Request(ElementReference Element, InputProfile Profile, bool ShouldRegister, bool IsActive, ElementReference? Parent, IReadOnlyList<ElementReference>? Within);

    /// <summary>A registration's parent and the elements counted as inside it, by their ids.</summary>
    private sealed record Placement(string? ParentId, string WithinIds)
    {
        public static Placement Of(Request request)
            => new(request.Parent?.Id, string.Join('\n', (request.Within ?? []).Select(element => element.Id)));
    }
}
