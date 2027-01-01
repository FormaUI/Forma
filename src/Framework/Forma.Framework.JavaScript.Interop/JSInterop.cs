namespace Forma.Framework.JavaScript.Interop;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

/// <summary>A JS module attached to an element.</summary>
/// <remarks>
/// Every attach and detach starts a new generation, so an attach answering after a later attach, a detach or the
/// disposal has superseded it releases the instance it got rather than holding it. The browser holds each instance under
/// the interop's key, as <see cref="JSAttachments"/> sets out, so an attach a dropped connection cut short is made again
/// over the connection that came up and leaves one instance. A call on the attached instance ends as its attachment is
/// released, reporting that it didn't run, so a release never waits behind a call a runtime leaves unanswered, as Blazor
/// Hybrid leaves a reloaded page's; one a dropped connection cut short reports the same, since it may have run.
/// </remarks>
public abstract class JSInterop(IJSEnvironment js, string path) : IAsyncDisposable
{
    private readonly JSModule _module = new(js, path);
    private readonly JSAttachments _attachments = new(js, path);
    private readonly Guid _key = Guid.CreateVersion7();
    private IJSObjectReference? _handle;
    private int _handleGeneration;
    private CancellationTokenSource? _attachment;
    private int _generation;

    /// <summary>Whether the module is currently attached.</summary>
    public bool IsAttached
        => _handle is not null;

    /// <summary>Imports the module ahead of its first attach, so the attach crosses without waiting on the import, and reports whether it loaded, for a wrapper to offer a caller that loads it ahead.</summary>
    protected ValueTask<bool> TryLoadCoreAsync()
        => _attachments.TryLoadAsync();

    /// <summary>Attaches the module and reports whether it attached.</summary>
    protected async ValueTask<bool> AttachCoreAsync(params object?[] args)
    {
        var generation = ++_generation;
        await ReleaseAsync(TakeHandle(), _handleGeneration);
        var handle = await _attachments.TryAttachAsync(_key, generation, "attach", () => generation == _generation, args);

        if (generation != _generation)
        {
            await ReleaseAsync(handle, generation);

            return false;
        }

        _handle = handle;
        _handleGeneration = generation;
        _attachment = handle is null ? null : new CancellationTokenSource();

        return handle is not null;
    }

    /// <summary>Releases the current attachment, and the one an attach still in flight gets.</summary>
    public ValueTask DetachAsync()
    {
        _generation++;

        return ReleaseAsync(TakeHandle(), _handleGeneration);
    }

    /// <summary>Invokes a function the module exports and reports whether the call ran.</summary>
    protected ValueTask<bool> InvokeModuleAsync(string identifier, params object?[] args)
        => _module.TryInvokeVoidAsync(identifier, args);

    /// <summary>Invokes a void-returning method on the attached instance and reports whether the call ran.</summary>
    protected async ValueTask<bool> InvokeAsync(string identifier, params object?[] args)
    {
        if (_handle is null)
        {
            return false;
        }

        var releaseToken = _attachment!.Token;
        var connection = js.Connection.Token;

        try
        {
            await AwaitWhileAttachedAsync(_handle.InvokeAsync<IJSVoidResult>(identifier, args), releaseToken, connection);
            return true;
        }
        catch (OperationCanceledException) when (releaseToken.IsCancellationRequested)
        {
            return false;
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested)
        {
            InteropLog.CallCutShort(js.Logger, identifier, path, js.RuntimeId);
            return false;
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
        {
            LogCallFailure(identifier, ex);
            return false;
        }
    }

    /// <summary>Invokes a method on the attached instance and reads what it answers as a <typeparamref name="TValue"/>, where <see langword="default"/> means the call did not run or its answer was refused.</summary>
    /// <param name="identifier">The method.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <param name="args">The method's arguments.</param>
    /// <returns>The value, which is <see langword="default"/> where the script answered null.</returns>
    protected async ValueTask<TValue?> InvokeAsync<TValue>(string identifier, JsonTypeInfo<TValue> typeInfo, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        return JSModule.ReadAnswer(js, path, identifier, await InvokeCoreAsync<JsonElement>(identifier, args), typeInfo);
    }

    /// <summary>Invokes a method on the attached instance answering through the transfer, and reads the value it answers as a <typeparamref name="TValue"/>, at most the size the environment's transfer accepts.</summary>
    /// <param name="identifier">The method.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <param name="args">The method's arguments.</param>
    /// <returns>The value, where <see langword="default"/> means the call did not run, its answer was lost or refused, or the script answered null.</returns>
    protected async ValueTask<TValue?> InvokeJsonAsync<TValue>(string identifier, JsonTypeInfo<TValue> typeInfo, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        var transfer = await InvokeCoreAsync<JSTransfer>(identifier, args);

        try
        {
            return transfer is null ? default : await transfer.ReadJsonAsync(typeInfo, js.TransferOptions.MaximumLength);
        }
        catch (JSTransferException ex)
        {
            JSModule.LogTransferFailure(js, path, identifier, ex);
            return default;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await DetachAsync();
        await _attachments.DisposeAsync();
        await _module.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    // What the runtime reads an answer as itself: the JSON of a value or a transfer.
    private async ValueTask<TValue?> InvokeCoreAsync<[DynamicallyAccessedMembers(LinkerFlags.JsonSerialized)] TValue>(string identifier, object?[] args)
    {
        if (_handle is null)
        {
            return default;
        }

        var releaseToken = _attachment!.Token;
        var connection = js.Connection.Token;

        try
        {
            return await AwaitWhileAttachedAsync(_handle.InvokeAsync<TValue>(identifier, args), releaseToken, connection);
        }
        catch (OperationCanceledException) when (releaseToken.IsCancellationRequested)
        {
            return default;
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested)
        {
            InteropLog.CallCutShort(js.Logger, identifier, path, js.RuntimeId);
            return default;
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
        {
            LogCallFailure(identifier, ex);
            return default;
        }
    }

    // The wait ends with the attachment or the connection while the call keeps the runtime's own timeout, and a fault arriving after either is observed.
    private async ValueTask<TValue> AwaitWhileAttachedAsync<TValue>(ValueTask<TValue> call, CancellationToken releaseToken, CancellationToken connection)
    {
        var answer = js.Connection.WaitAsync(call.AsTask(), connection);

        try
        {
            return await answer.WaitAsync(releaseToken);
        }
        catch (OperationCanceledException) when (releaseToken.IsCancellationRequested && !answer.IsCompleted)
        {
            _ = answer.ContinueWith(static late => late.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            throw;
        }
    }

    // The calls still in flight on the attachment end with it.
    private IJSObjectReference? TakeHandle()
    {
        var handle = _handle;
        _handle = null;

        if (_attachment is { } attachment)
        {
            _attachment = null;
            attachment.Cancel();
            attachment.Dispose();
        }

        return handle;
    }

    // The browser releases the instance an attach of the generation made, and the reference to it is released.
    private ValueTask ReleaseAsync(IJSObjectReference? handle, int generation)
        => handle is null ? ValueTask.CompletedTask : _attachments.ReleaseAsync(_key, generation, handle);

    private void LogCallFailure(string identifier, Exception ex)
    {
        if (ex is JSDisconnectedException)
        {
            InteropLog.CircuitDroppedWhileCalling(js.Logger, identifier, path, js.RuntimeId);
        }
        else if (ex is OperationCanceledException)
        {
            InteropLog.CallCanceled(js.Logger, identifier, path, js.RuntimeId);
        }
        else
        {
            InteropLog.ScriptThrewWhileCalling(js.Logger, ex, identifier, path, js.RuntimeId);
        }
    }
}
