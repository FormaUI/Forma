namespace Forma.Framework.Browser.Interop;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.JavaScript.Interop;

using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

/// <summary>An owner's side of the browser: its registrations, its receiver, and the calls made for it, under its own log and identity.</summary>
internal sealed class DomSession
{
    private readonly IJSEnvironment _js;
    private readonly DomBridge? _sharedBridge;
    private readonly List<IDomRegistration> _registrations = [];
    private readonly Dictionary<string, Func<int, JsonElement, Task>> _stateTargets = [];
    private readonly Dictionary<string, DomTextEdits> _editTargets = [];
    private readonly Dictionary<string, DomTextSuggestions> _suggestionTargets = [];
    private readonly HashSet<DomRoot> _reachedRoots = [];
    private DomBridge? _ownBridge;
    private DotNetObjectReference<DomReceiver>? _receiver;
    private int _lastToken;

    /// <summary>Creates the session of the owner whose environment is <paramref name="js"/>, importing through <paramref name="bridge"/>.</summary>
    public DomSession(IJSEnvironment js, DomBridge? bridge)
    {
        ArgumentNullException.ThrowIfNull(js);

        _js = js;
        _sharedBridge = bridge;
    }

    /// <summary>The text form of <see cref="RuntimeId"/>.</summary>
    public string RuntimeKey
        => _js.RuntimeId.ToString();

    /// <summary>The owner's runtime identity.</summary>
    public Guid RuntimeId
        => _js.RuntimeId;

    /// <summary>The owner's logger.</summary>
    public ILogger Logger
        => _js.Logger;

    /// <summary>What a value the browser sends the owner accepts where its receiver names no maximum of its own.</summary>
    public JSTransferOptions TransferOptions
        => _js.TransferOptions;

    /// <summary>Whether the session has been released.</summary>
    public bool IsReleased { get; private set; }

    /// <summary>The bridge the owner imports through.</summary>
    public DomBridge Bridge
        => _sharedBridge ?? (_ownBridge ??= new DomBridge(_js, inputRouter: null));

    /// <summary>Canceled as the connection after the current one comes up, ending every call made over the current one that the browser hasn't answered.</summary>
    public CancellationToken Connection
        => Bridge.Connection;

    /// <summary>Whether a call made over the connection whose token is <paramref name="connection"/> was cut short by the connection after it coming up.</summary>
    public bool IsCutShort(CancellationToken connection)
        => Bridge.IsCutShort(connection);

    /// <summary>The reference to the owner's receiver.</summary>
    public DotNetObjectReference<DomReceiver> Receiver
        => _receiver ??= DotNetObjectReference.Create(new DomReceiver(this));

    /// <summary>Mints a token for a new registration, unique within the owner.</summary>
    public string CreateToken()
        => (++_lastToken).ToString(CultureInfo.InvariantCulture);

    /// <summary>Takes <paramref name="registration"/> into the session, returning whether the session took it.</summary>
    public bool Add(IDomRegistration registration)
    {
        if (IsReleased)
        {
            return false;
        }

        _registrations.Add(registration);

        return true;
    }

    /// <summary>Routes the state the browser delivers under <paramref name="token"/> to <paramref name="deliverAsync"/>.</summary>
    public void AddStateTarget(string token, Func<int, JsonElement, Task> deliverAsync)
        => _stateTargets[token] = deliverAsync;

    /// <summary>Routes the edits the browser delivers under <paramref name="token"/> to <paramref name="edits"/>.</summary>
    public void AddEditTarget(string token, DomTextEdits edits)
        => _editTargets[token] = edits;

    /// <summary>Gets the text field's edits the browser delivers under <paramref name="token"/>.</summary>
    public bool TryGetEditTarget(string token, [NotNullWhen(true)] out DomTextEdits? edits)
        => _editTargets.TryGetValue(token, out edits);

    /// <summary>Routes the searches and session ends the browser delivers under <paramref name="token"/> to <paramref name="suggestions"/>.</summary>
    public void AddSuggestionTarget(string token, DomTextSuggestions suggestions)
        => _suggestionTargets[token] = suggestions;

    /// <summary>Gets the text field's suggestions the browser delivers under <paramref name="token"/>.</summary>
    public bool TryGetSuggestionTarget(string token, [NotNullWhen(true)] out DomTextSuggestions? suggestions)
        => _suggestionTargets.TryGetValue(token, out suggestions);

    /// <summary>Starts bringing every text field's edits back in step with its field, as the connection comes back.</summary>
    public void BeginResync()
    {
        foreach (var edits in _editTargets.Values.ToList())
        {
            _ = edits.ResyncAsync();
        }
    }

    /// <summary>Drops a registration released on its own.</summary>
    public void Remove(IDomRegistration registration)
    {
        _registrations.Remove(registration);
        _stateTargets.Remove(registration.Token);
        _editTargets.Remove(registration.Token);
        _suggestionTargets.Remove(registration.Token);
    }

    /// <summary>The owner's established observations, each by its token and current generation.</summary>
    public DomObservedOwner? DescribeObservations()
    {
        var observations = _registrations
            .Where(registration => registration.Root == DomRoots.Watcher && registration.IsActive)
            .Select(registration => new DomObservedRegistration { Token = registration.Token, Generation = registration.Generation })
            .ToList();

        return observations.Count == 0 ? null : new DomObservedOwner { RuntimeKey = RuntimeKey, Registrations = observations };
    }

    /// <summary>Delivers a state the browser measured to the registration holding <paramref name="token"/>.</summary>
    public async Task DeliverAsync(string token, int generation, JSTransfer state)
    {
        if (!_stateTargets.TryGetValue(token, out var deliverAsync))
        {
            await state.DiscardAsync();
            return;
        }

        JsonElement value;

        try
        {
            value = await state.ReadJsonAsync(_js.TransferOptions.MaximumLength);
        }
        catch (JSTransferException ex)
        {
            DomLog.StateLost(_js.Logger, ex, token, generation, _js.RuntimeId);
            return;
        }

        await deliverAsync(generation, value);
    }

    /// <summary>Invokes <paramref name="identifier"/> on <paramref name="root"/> and reads what it answers as a <typeparamref name="TResult"/>, where <see langword="default"/> means the call did not run or its answer was refused.</summary>
    /// <param name="root">The entry the call is made through.</param>
    /// <param name="identifier">The entry's export.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TResult"/>.</param>
    /// <param name="operation">What the call does, as diagnostics name it.</param>
    /// <param name="isWanted">Whether the call is still wanted once the entry has been imported.</param>
    /// <param name="createsState">Whether the call can leave state in the browser that the owner's release has to reach.</param>
    /// <param name="args">The export's arguments.</param>
    public async Task<TResult?> TryInvokeAsync<TResult>(DomRoot root, string identifier, JsonTypeInfo<TResult> typeInfo, string operation, Func<bool> isWanted, bool createsState, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        var connection = Connection;
        var module = await TryImportAsync(root, operation, connection);

        if (module is null || IsReleased || !isWanted())
        {
            return default;
        }

        if (createsState)
        {
            _reachedRoots.Add(root);
            _sharedBridge?.Track(this);
        }

        return ReadAnswer(await TryInvokeCoreAsync(module, root, identifier, operation, args, connection), typeInfo, operation, root);
    }

    /// <summary>Releases every registration, then what the browser holds for the owner, in one call.</summary>
    public async ValueTask ReleaseAsync()
    {
        if (IsReleased)
        {
            return;
        }

        IsReleased = true;
        _sharedBridge?.Untrack(this);
        ReleaseRegistrations(_ => true);

        try
        {
            if (_reachedRoots.Count > 0)
            {
                var root = _reachedRoots.Contains(DomRoots.Engine) ? DomRoots.Engine : DomRoots.Watcher;
                await TryReleaseAsync(root, "release", "release", [RuntimeKey]);
            }
        }
        finally
        {
            _reachedRoots.Clear();
            _receiver?.Dispose();

            if (_ownBridge is not null)
            {
                await _ownBridge.DisposeAsync();
            }
        }
    }

    /// <summary>Releases the registrations made through the engine, then what the browser holds for the owner's engine, in one call.</summary>
    public async ValueTask ReleaseEngineAsync()
    {
        if (IsReleased)
        {
            return;
        }

        ReleaseRegistrations(registration => registration.Root == DomRoots.Engine);

        if (_reachedRoots.Remove(DomRoots.Engine))
        {
            await TryReleaseAsync(DomRoots.Engine, "releaseEngine", "releaseEngine", [RuntimeKey]);
        }
    }

    /// <summary>Detaches a registration from the browser through <paramref name="root"/>'s entry.</summary>
    /// <remarks>
    /// A detach, as a release, goes through the entry only once its import has landed: what the browser holds through a root was reached through
    /// a landed import, and a call waiting on an import still under way checks once it lands whether it is still wanted. A runtime that never
    /// answers an import, as a web view being torn down answers none, can't hold the detach open.
    /// </remarks>
    /// <param name="root">The entry the registration was made through.</param>
    /// <param name="operation">What the call does, as diagnostics name it.</param>
    /// <param name="args">The detach's arguments.</param>
    public Task TryDetachAsync(DomRoot root, string operation, params object?[] args)
        => IsReleased ? Task.CompletedTask : TryReleaseAsync(root, "detach", operation, args);

    private void ReleaseRegistrations(Func<IDomRegistration, bool> predicate)
    {
        foreach (var registration in _registrations.Where(predicate).ToList())
        {
            registration.Release();
            Remove(registration);
        }
    }

    // Reaches the browser only through an import that has landed, as everything the browser holds through the root did. A release the browser
    // hadn't answered as its connection went may never have reached it, so it is sent again over the next, which releasing twice leaves as it is.
    private async Task TryReleaseAsync(DomRoot root, string identifier, string operation, object?[] args)
    {
        while (true)
        {
            IJSObjectReference? module;
            var connection = Connection;

            try
            {
                if (!Bridge.TryGetImported(root, out module))
                {
                    return;
                }
            }
            catch (ObjectDisposedException)
            {
                DomLog.BridgeReleased(_js.Logger, operation, root.Name, _js.RuntimeId);
                return;
            }

            var answer = await TryInvokeCoreAsync(module, root, identifier, operation, args, connection);

            if (answer.ValueKind is not JsonValueKind.Undefined || !IsCutShort(connection))
            {
                return;
            }
        }
    }

    private async Task<IJSObjectReference?> TryImportAsync(DomRoot root, string operation, CancellationToken connection)
    {
        try
        {
            return await _js.Connection.WaitAsync(Bridge.ImportAsync(root), connection);
        }
        catch (JSDisconnectedException)
        {
            DomLog.CircuitDropped(_js.Logger, operation, root.Name, _js.RuntimeId);
        }
        catch (OperationCanceledException)
        {
            DomLog.CallCanceled(_js.Logger, operation, root.Name, _js.RuntimeId);
        }
        catch (JSException ex)
        {
            DomLog.ImportFailed(_js.Logger, ex, root.Name, operation, _js.RuntimeId);
        }
        catch (ObjectDisposedException)
        {
            DomLog.BridgeReleased(_js.Logger, operation, root.Name, _js.RuntimeId);
        }

        return null;
    }

    // A call that didn't run answers no JSON at all, which a browser's answer always is.
    private TResult? ReadAnswer<TResult>(JsonElement answer, JsonTypeInfo<TResult> typeInfo, string operation, DomRoot root)
    {
        if (answer.ValueKind is JsonValueKind.Undefined)
        {
            return default;
        }

        try
        {
            return JSTransfer.Deserialize(answer, typeInfo);
        }
        catch (JSTransferException ex)
        {
            DomLog.AnswerRefused(_js.Logger, ex, operation, root.Name, _js.RuntimeId);
            return default;
        }
    }

    // What the browser answers is read as JSON alone, so a value that isn't what the call reads is refused as browser input rather than failing the call.
    private async Task<JsonElement> TryInvokeCoreAsync(IJSObjectReference module, DomRoot root, string identifier, string operation, object?[] args, CancellationToken connection)
    {
        try
        {
            return await _js.Connection.WaitAsync(module.InvokeAsync<JsonElement>(identifier, args).AsTask(), connection);
        }
        catch (JSDisconnectedException)
        {
            DomLog.CircuitDropped(_js.Logger, operation, root.Name, _js.RuntimeId);
        }
        catch (OperationCanceledException)
        {
            DomLog.CallCanceled(_js.Logger, operation, root.Name, _js.RuntimeId);
        }
        catch (JSException ex)
        {
            DomLog.CallFailed(_js.Logger, ex, operation, root.Name, _js.RuntimeId);
        }
        catch (ObjectDisposedException)
        {
            DomLog.BridgeReleased(_js.Logger, operation, root.Name, _js.RuntimeId);
        }

        return default;
    }
}
