namespace Forma.Blazor.Components;

using Forma.Framework.Browser.Interop;
using Forma.Framework.Culture;
using Forma.Framework.Input.Interop;
using Forma.Framework.JavaScript.Interop;
using Forma.Framework.Localization;

using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

/// <summary>A component's context: its identity, its cultures, its strings, its log, its JS environment, and the watcher and engine its browser work goes through.</summary>
/// <remarks>The context owns the watcher and the engine it makes, and its disposal releases them together, in one call to the browser.</remarks>
public sealed class ComponentContext : IComponentContext, IAsyncDisposable
{
    private readonly Lazy<IStringLocale> _locale;
    private readonly Lazy<ILogger> _logger;
    private readonly Lazy<IJSEnvironment> _js;
    private readonly Func<DomBridge?> _domBridge;
    private readonly Func<InputRouter?> _inputRouter;
    private DomWatcher? _domWatcher;
    private DomEngine? _domEngine;
    private Task? _inputRouterConfiguration;

    /// <summary>Creates a context over the user scope's culture state, from the functions that create its JS runtime, strings and log, that find the bridge its watcher shares imports through, that read the transfer's options, and that find the user scope's input router.</summary>
    public ComponentContext(ICultureState cultureState, Func<IJSRuntime> jsRuntime, Func<IStringLocale> locale, Func<ILogger> logger, Func<DomBridge?>? domBridge = null, Func<JSTransferOptions>? transferOptions = null, Func<InputRouter?>? inputRouter = null)
    {
        ArgumentNullException.ThrowIfNull(cultureState);
        ArgumentNullException.ThrowIfNull(jsRuntime);
        ArgumentNullException.ThrowIfNull(locale);
        ArgumentNullException.ThrowIfNull(logger);

        CultureState = cultureState;
        _locale = new(locale);
        _logger = new(logger);
        _js = new(() => new JSEnvironment(jsRuntime(), Logger, RuntimeId, transferOptions?.Invoke()));
        _domBridge = domBridge ?? (static () => null);
        _inputRouter = inputRouter ?? (static () => null);
    }

    /// <inheritdoc />
    public Guid RuntimeId { get; } = Guid.CreateVersion7();

    /// <inheritdoc />
    public ICultureState CultureState { get; }

    /// <inheritdoc />
    public IStringLocale Locale
        => _locale.Value;

    /// <inheritdoc />
    public ILogger Logger
        => _logger.Value;

    /// <inheritdoc />
    public IJSEnvironment JS
        => _js.Value;

    /// <inheritdoc />
    /// <exception cref="ObjectDisposedException">The context has been disposed.</exception>
    public DomWatcher DomWatcher
    {
        get
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            return _domWatcher ??= new DomWatcher(JS, _domBridge());
        }
    }

    /// <inheritdoc />
    /// <exception cref="ObjectDisposedException">The context has been disposed.</exception>
    public DomEngine DomEngine
    {
        get
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);

            return _domEngine ??= new DomEngine(DomWatcher);
        }
    }

    /// <summary>Whether the context has been disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Has the user scope's input router carry the host's policy and routes to the page, as the component is first given its parameters in an interactive render.</summary>
    /// <remarks>The router carries them once for the user scope and shares that one push, so a host's route answers on every interactive page that renders a Forma component, one where none registers with the router among them. The component's first call sends them, and every later call answers that call's outcome.</remarks>
    internal Task ConfigureInputRouterAsync()
        => _inputRouterConfiguration ??= _inputRouter() is { } inputRouter ? inputRouter.ConfigureAsync() : Task.CompletedTask;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;

        // The watcher's release reaches the engine borrowing it too.
        if (_domWatcher is not null)
        {
            await _domWatcher.DisposeAsync();
        }
    }
}
