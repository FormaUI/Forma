namespace Forma.Framework.Input.Interop;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Input.Drop;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Input.Pointer;
using Forma.Framework.Input.Wheel;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

/// <summary>The circuit's input router, which carries the host's policy and routes to the script and registers the scopes components own.</summary>
/// <remarks>
/// The host's policy and routes go through the entry the input interop's startup module publishes to the page as Blazor starts, which
/// the runtime calls at once and the page runs as it receives the call, so a push made as the first Forma component's interactive
/// render begins reaches the router before that render reaches the page: the Server's circuit sends the call ahead of the render's
/// batch on its one connection, which keeps their order, and WebAssembly and a web view run or send it before the render they are in
/// goes on. A scope's registration goes through the imported module. The browser holds each registration, the host's routes among them,
/// under a key of the router's, as <see cref="JSAttachments"/> sets out, so one a dropped connection cut short is made again over the
/// connection that came up without leaving two, and a push of the policy it cut short is made again in full.
/// </remarks>
public sealed class InputRouter : IAsyncDisposable, IDisposable
{
    // The name the router's host entry has on the page, which the input interop's startup module publishes.
    private const string PageEntry = "Forma.InputRouter";

    private const string ModulePath = "./_content/forma/input/scripts/InputRouter.js";

    private readonly JSEnvironment _environment;
    private readonly JSModule _module;
    private readonly JSAttachments _attachments;
    private readonly Guid _hostKey = Guid.CreateVersion7();
    private int _hostGeneration;
    private readonly InputRouterOptions _options;
    private readonly IInputActionHandler? _hostHandler;
    private DotNetObjectReference<InputRouter>? _selfReference;
    private (Task<bool> Push, CancellationToken Connection)? _configuration;
    private InputScope? _hostScope;

    /// <summary>Creates the router for one circuit, carrying <paramref name="options"/> and performing host routes through <paramref name="hostHandler"/>.</summary>
    public InputRouter(IJSRuntime js, ILogger<InputRouter> logger, InputRouterOptions options, IInputActionHandler? hostHandler = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        _environment = new JSEnvironment(js, logger, Guid.CreateVersion7());
        _module = new JSModule(_environment, ModulePath);
        _attachments = new JSAttachments(_environment, ModulePath);
        _options = options;
        _hostHandler = hostHandler;
    }

    /// <summary>Registers <paramref name="profile"/> on <paramref name="element"/>'s scope, inside <paramref name="parent"/> and with the <paramref name="within"/> elements counted as inside it, held active from the start while <paramref name="isActive"/>, for <paramref name="owner"/> to receive actions through <c>HandleInputActionAsync</c> and dismissals through <c>HandleDismissAsync</c>.</summary>
    /// <remarks>The registration is sent behind the host's policy and routes, without waiting for the script to answer them, so a scope registered as its page first becomes interactive answers its keys as soon as the script has it, and a scope registered active is active in the same call. A registration a dropped connection cut short is made again once the policy and routes it cut short have been answered. A scope that landed where the policy and routes didn't is released, and the registration answers null.</remarks>
    public async ValueTask<InputScope?> RegisterAsync<TOwner>(ElementReference element, InputProfile profile, DotNetObjectReference<TOwner>? owner = null, ElementReference? parent = null, IReadOnlyList<ElementReference>? within = null, bool isActive = false)
        where TOwner : class
    {
        ArgumentNullException.ThrowIfNull(profile);

        var configuration = ConfigureAsync();
        var key = Guid.CreateVersion7();
        // A registration a dropped connection cut short is made again behind the policy and routes, which its scope is resolved with.
        var handle = await _attachments.TryAttachAsync(key, 1, "register", static () => true, ConfigureAsync, [element, profile, owner, new ScopePlacement { Parent = parent, Within = within ?? [] }, isActive]);
        var scope = handle is null ? null : new InputScope(handle, _environment, isActive, new(_attachments, key, 1));
        var isConfigured = false;

        try
        {
            isConfigured = await configuration;
        }
        finally
        {
            if (!isConfigured && scope is not null)
            {
                await scope.DisposeAsync();
            }
        }

        return isConfigured ? scope : null;
    }

    /// <summary>Imports the router's script ahead of a first registration, so the registration crosses without waiting on the import, and reports whether it loaded.</summary>
    public ValueTask<bool> TryLoadAsync()
        => _attachments.TryLoadAsync();

    /// <summary>Carries the host's policy and routes to the script, returning whether the script has them.</summary>
    /// <remarks>One push is held for the circuit, so concurrent callers share it; a push that failed is dropped and made again by the next call. The policy and the routes are both sent before the call returns, the routes behind the policy, without waiting for the script to answer either, so a push made in the middle of a render reaches the page ahead of it.</remarks>
    public async Task<bool> ConfigureAsync()
    {
        while (true)
        {
            if (_configuration is not { } configuration)
            {
                var connection = _environment.Connection.Token;
                configuration = (PushAsync(), connection);
                _configuration = configuration;
            }

            var isConfigured = await configuration.Push;

            if (!isConfigured && ReferenceEquals(_configuration?.Push, configuration.Push))
            {
                _configuration = null;
            }

            // A push a dropped connection cut short is made again over the connection that came up, whichever caller awaited it.
            if (isConfigured || !_environment.Connection.IsCutShort(configuration.Connection))
            {
                return isConfigured;
            }
        }
    }

    /// <summary>Reads the keys each of <paramref name="actions"/> is bound to on <paramref name="element"/>'s scope, as the page's router holds them with the host's bindings in force, in <c>aria-keyshortcuts</c> notation.</summary>
    /// <param name="element">The scope's root.</param>
    /// <param name="actions">The actions asked about.</param>
    /// <returns>The keys of each action in the order asked, an empty text for an action no key raises there, or <see langword="null"/> where the page couldn't answer or answered something else.</returns>
    /// <remarks>The host's policy is sent first, since its bindings decide which keys are in force.</remarks>
    public async ValueTask<IReadOnlyList<string>?> GetKeyShortcutsAsync(ElementReference element, IReadOnlyList<string> actions)
    {
        ArgumentNullException.ThrowIfNull(actions);

        if (!await ConfigureAsync())
        {
            return null;
        }

        var shortcuts = await _module.TryReadAsync("keyShortcuts", InputJsonContext.Default.StringArray, element, actions);

        return shortcuts is not null && shortcuts.Length == actions.Count && shortcuts.All(keys => keys is not null) ? shortcuts : null;
    }

    /// <summary>Performs a host route's action through the host's handler.</summary>
    /// <remarks>An action no host route names, or one carrying an input that can't be read, is refused and logged rather than performed.</remarks>
    [JSInvokable]
    public Task HandleInputActionAsync(string action, InputInfo input)
    {
        if ((!IsDeclared(_options.Routes, action) && !IsDeclared(_options.PreemptiveRoutes, action)) || !IsWellFormed(input))
        {
            InputInteropLog.HostActionRefused(_environment.Logger, _environment.RuntimeId);

            return Task.CompletedTask;
        }

        return _hostHandler?.HandleAsync(action, input) ?? Task.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_hostScope is { } hostScope)
            {
                await hostScope.DisposeAsync();
            }

            await _attachments.DisposeAsync();
            await _module.DisposeAsync();
        }
        finally
        {
            _selfReference?.Dispose();
        }
    }

    /// <summary>Releases the managed state alone.</summary>
    public void Dispose()
        => _selfReference?.Dispose();

    /// <summary>Whether one of <paramref name="routes"/> names <paramref name="action"/>.</summary>
    internal static bool IsDeclared(IReadOnlyList<InputRoute>? routes, string? action)
        => action is not null && routes is not null && routes.Any(route => route.Action == action);

    /// <summary>Whether <paramref name="input"/>, as the browser described it, is one an action can read: of a known family, with what its family carries, and every coordinate finite.</summary>
    internal static bool IsWellFormed(InputInfo? input)
        => input switch
        {
            null or { Type: null } => false,
            InputKeyInfo key => !string.IsNullOrEmpty(key.Key) && key.Modifiers is not null && double.IsFinite(key.Timestamp),
            InputPointerInfo pointer => pointer.Modifiers is not null && Enum.IsDefined(pointer.PointerType) && double.IsFinite(pointer.ClientX) && double.IsFinite(pointer.ClientY),
            InputWheelInfo wheel => wheel.Modifiers is not null && double.IsFinite(wheel.DeltaX) && double.IsFinite(wheel.DeltaY),
            InputDropInfo drop => drop.Data is not null && drop.Data.All(kind => kind is not null) && double.IsFinite(drop.ClientX) && double.IsFinite(drop.ClientY),
            _ => false,
        };

    private async Task<bool> PushAsync()
    {
        var hasHostRoutes = _options.Routes.Count > 0 || _options.PreemptiveRoutes.Count > 0;

        if (hasHostRoutes && _hostHandler is null)
        {
            throw new InvalidOperationException($"{nameof(InputRouterOptions)} declares host routes, but no {nameof(IInputActionHandler)} is registered to perform them.");
        }

        var configuring = TryInvokeOnPageAsync("configure", _options);

        if (!hasHostRoutes)
        {
            return await configuring;
        }

        _selfReference ??= DotNetObjectReference.Create(this);
        var hostAttachment = new InputScopeAttachment(_attachments, _hostKey, ++_hostGeneration);
        var hostRegistration = TryInvokeReferenceOnPageAsync("registerHost", _hostKey, hostAttachment.Generation, new HostProfile { Routes = _options.Routes, PreemptiveRoutes = _options.PreemptiveRoutes }, _selfReference);
        var isConfigured = await configuring;
        var handle = await hostRegistration;

        // Routes that landed where the policy didn't are released, since the push is made again in full.
        if (!isConfigured)
        {
            if (handle is not null)
            {
                await new InputScope(handle, _environment, isActive: false, hostAttachment).DisposeAsync();
            }

            return false;
        }

        _hostScope = handle is null ? null : new InputScope(handle, _environment, isActive: false, hostAttachment);

        return handle is not null;
    }

    // The call is made before the method first awaits, so calls made one after another leave in that order.
    private async Task<bool> TryInvokeOnPageAsync(string identifier, params object?[] args)
    {
        try
        {
            await _environment.Connection.WaitAsync(_environment.InvokeVoidAsync($"{PageEntry}.{identifier}", args).AsTask());

            return true;
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            LogPageCallFailure($"{PageEntry}.{identifier}", ex);

            return false;
        }
    }

    private async Task<IJSObjectReference?> TryInvokeReferenceOnPageAsync(string identifier, params object?[] args)
    {
        try
        {
            return await _environment.Connection.WaitAsync(_environment.InvokeAsync<IJSObjectReference>($"{PageEntry}.{identifier}", args).AsTask());
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            LogPageCallFailure($"{PageEntry}.{identifier}", ex);

            return null;
        }
    }

    // A call the runtime canceled, as its circuit ended or the call ran out of time, didn't run, nor did one the page couldn't make.
    private static bool IsInteropFailure(Exception ex)
        => ex is JSDisconnectedException or JSException or OperationCanceledException;

    private void LogPageCallFailure(string function, Exception ex)
    {
        if (ex is JSDisconnectedException)
        {
            InputInteropLog.CircuitDroppedWhileConfiguring(_environment.Logger, function, _environment.RuntimeId);
        }
        else if (ex is OperationCanceledException)
        {
            InputInteropLog.ConfigurationCanceled(_environment.Logger, function, _environment.RuntimeId);
        }
        else
        {
            InputInteropLog.ScriptThrewWhileConfiguring(_environment.Logger, ex, function, _environment.RuntimeId);
        }
    }

    /// <summary>Where a scope stands: inside its parent, with the elements counted as inside it.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record ScopePlacement
    {
        public required ElementReference? Parent { get; init; }

        public required IReadOnlyList<ElementReference> Within { get; init; }
    }

    /// <summary>The host's profile: its routes, and those that take an input before any scope does.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record HostProfile
    {
        public required IReadOnlyList<InputRoute> Routes { get; init; }

        public required IReadOnlyList<InputRoute> PreemptiveRoutes { get; init; }
    }
}
