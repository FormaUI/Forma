namespace Forma.Framework.JavaScript.Interop;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

/// <summary>A lazily imported JS module.</summary>
/// <remarks>
/// The import task is held rather than its result, so concurrent callers share one import. What a script answers a
/// <c>TryInvoke</c> call is what the browser sent, so it's read as JSON through the caller's contract, and an answer that
/// isn't the value asked for is refused as the transfer refuses one. Each import, call and release is awaited while the
/// environment's connection lasts, so one a dropped connection left unanswered ends as the connection comes back; an import
/// it cut short is made again over the new connection, a call it cut short is reported as not having succeeded, since it
/// may have run, and a release it cut short leaves the module's reference to the browser, since a reference is released
/// once. The call itself goes without a token, which would cost it the runtime's own timeout.
/// </remarks>
public sealed class JSModule(IJSEnvironment js, string path) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _import;
    private CancellationToken _importConnection;
    private bool _isDisposed;

    /// <summary>Invokes a void-returning export of the module.</summary>
    public async ValueTask InvokeVoidAsync(string identifier, params object?[] args)
    {
        var module = await ImportAsync();

        try
        {
            await js.Connection.WaitAsync(module.InvokeVoidAsync(identifier, args).AsTask());
        }
        catch (JSDisconnectedException ex)
        {
            ThrowEnriched(ex);
        }
    }

    /// <summary>Invokes an export of the module returning <typeparamref name="TValue"/>.</summary>
    public async ValueTask<TValue> InvokeAsync<[DynamicallyAccessedMembers(LinkerFlags.JsonSerialized)] TValue>(string identifier, params object?[] args)
    {
        var module = await ImportAsync();

        try
        {
            return await js.Connection.WaitAsync(module.InvokeAsync<TValue>(identifier, args).AsTask());
        }
        catch (JSDisconnectedException ex)
        {
            ThrowEnriched(ex);
            throw; // Unreachable — ThrowEnriched always throws.
        }
    }

    /// <summary>Tries to invoke a void-returning export and reports whether the call succeeded.</summary>
    public async ValueTask<bool> TryInvokeVoidAsync(string identifier, params object?[] args)
        => await TryCallVoidAsync(identifier, args) is JSCallOutcome.Ran;

    /// <summary>Tries to invoke an export and reads what it answers as a <typeparamref name="TValue"/>, where <see langword="default"/> means the call did not succeed or its answer was refused.</summary>
    /// <param name="identifier">The export.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <param name="args">The export's arguments.</param>
    /// <returns>The value, which is <see langword="default"/> where the script answered null.</returns>
    public async ValueTask<TValue?> TryInvokeAsync<TValue>(string identifier, JsonTypeInfo<TValue> typeInfo, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        return ReadAnswer(js, path, identifier, (await TryCallAsync<JsonElement>(identifier, args)).Answer, typeInfo);
    }

    /// <summary>Tries to invoke an export that only reads the page, and reads what it answers as a <typeparamref name="TValue"/>, where <see langword="default"/> means the read did not succeed or its answer was refused.</summary>
    /// <remarks>A read a dropped connection cut short is made again over the connection that came up, since reading again changes nothing in the browser.</remarks>
    /// <param name="identifier">The export.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <param name="args">The export's arguments.</param>
    /// <returns>The value, which is <see langword="default"/> where the script answered null.</returns>
    public async ValueTask<TValue?> TryReadAsync<TValue>(string identifier, JsonTypeInfo<TValue> typeInfo, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        while (true)
        {
            var (answer, outcome) = await TryCallAsync<JsonElement>(identifier, args);

            if (outcome is not JSCallOutcome.CutShort)
            {
                return ReadAnswer(js, path, identifier, answer, typeInfo);
            }
        }
    }

    /// <summary>Tries to invoke an export answering through the transfer, and reads the text it answers, at most <paramref name="maximumLength"/> bytes of it.</summary>
    /// <param name="identifier">The export.</param>
    /// <param name="maximumLength">The size the caller accepts, in bytes.</param>
    /// <param name="args">The export's arguments.</param>
    /// <returns>The text, where <see langword="null"/> means the call didn't succeed or its answer was lost or refused.</returns>
    public async ValueTask<string?> TryInvokeTextAsync(string identifier, long maximumLength, params object?[] args)
    {
        var transfer = (await TryCallAsync<JSTransfer>(identifier, args)).Answer;

        try
        {
            return transfer is null ? null : await transfer.ReadTextAsync(maximumLength);
        }
        catch (JSTransferException ex)
        {
            LogTransferFailure(js, path, identifier, ex);
            return null;
        }
    }

    /// <summary>Tries to invoke an export answering through the transfer, and reads the value it answers as a <typeparamref name="TValue"/>, at most <paramref name="maximumLength"/> bytes of its JSON.</summary>
    /// <param name="identifier">The export.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <param name="maximumLength">The size the caller accepts, in bytes.</param>
    /// <param name="args">The export's arguments.</param>
    /// <returns>The value, where <see langword="default"/> means the call didn't succeed, its answer was lost or refused, or the script answered null.</returns>
    public async ValueTask<TValue?> TryInvokeJsonAsync<TValue>(string identifier, JsonTypeInfo<TValue> typeInfo, long maximumLength, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        var transfer = (await TryCallAsync<JSTransfer>(identifier, args)).Answer;

        try
        {
            return transfer is null ? default : await transfer.ReadJsonAsync(typeInfo, maximumLength);
        }
        catch (JSTransferException ex)
        {
            LogTransferFailure(js, path, identifier, ex);
            return default;
        }
    }

    /// <summary>Tries to invoke an export answering a JS object, and returns the reference to it, where <see langword="null"/> means the call did not succeed.</summary>
    public async ValueTask<IJSObjectReference?> TryInvokeReferenceAsync(string identifier, params object?[] args)
        => (await TryCallAsync<IJSObjectReference>(identifier, args)).Answer;

    /// <summary>Reads <paramref name="answer"/>, what <paramref name="identifier"/> in <paramref name="module"/> answered, as a <typeparamref name="TValue"/>, refusing what isn't one under <paramref name="js"/>'s owner.</summary>
    /// <returns>The value, where <see langword="default"/> means the call answered nothing, null, or a value that was refused.</returns>
    internal static TValue? ReadAnswer<TValue>(IJSEnvironment js, string module, string identifier, JsonElement answer, JsonTypeInfo<TValue> typeInfo)
    {
        // A call that didn't succeed answers no JSON at all, which a browser's answer always is.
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
            InteropLog.AnswerRefused(js.Logger, ex, identifier, module, js.RuntimeId);
            return default;
        }
    }

    /// <summary>Logs a value <paramref name="identifier"/> in <paramref name="module"/> answered through the transfer that its caller applies nothing of, as refused or as lost on its way.</summary>
    internal static void LogTransferFailure(IJSEnvironment js, string module, string identifier, JSTransferException exception)
    {
        if (exception.IsRefused)
        {
            InteropLog.AnswerRefused(js.Logger, exception, identifier, module, js.RuntimeId);
        }
        else
        {
            InteropLog.AnswerLost(js.Logger, exception, identifier, module, js.RuntimeId);
        }
    }

    /// <inheritdoc />
    /// <remarks>An import still under way is released once it completes, which disposing doesn't wait for, so a runtime that never answers it, as a web view being torn down answers none, can't hold disposal open.</remarks>
    public ValueTask DisposeAsync()
    {
        _isDisposed = true;
        var import = _import;
        _import = null;

        if (import is null || import.IsFaulted || import.IsCanceled)
        {
            return ValueTask.CompletedTask;
        }

        var release = ReleaseAsync(import);

        return import.IsCompleted ? new ValueTask(release) : ValueTask.CompletedTask;
    }

    /// <summary>Imports the module and returns its reference.</summary>
    /// <remarks>
    /// The first call starts the import and every later call shares it while it runs and once it succeeded. An import
    /// that failed fails every caller sharing it and is then dropped, so the next call imports again, as is one still
    /// under way over a connection that has gone. A module disposed imports nothing again, so no reference outlives it.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The module has been disposed, as the task's failure.</exception>
    public Task<IJSObjectReference> ImportAsync()
    {
        if (_isDisposed)
        {
            return Task.FromException<IJSObjectReference>(new ObjectDisposedException(nameof(JSModule), $"The module {path} has been disposed."));
        }

        if (_import is { IsCompletedSuccessfully: false } import && (import.IsCompleted || _importConnection.IsCancellationRequested))
        {
            _import = null;
        }

        if (_import is null)
        {
            _importConnection = js.Connection.Token;
            _import = js.Connection.WaitAsync(js.InvokeAsync<IJSObjectReference>("import", path).AsTask(), _importConnection);
        }

        return _import;
    }

    /// <summary>Imports the module ahead of its first call, so that call crosses without waiting on the import, and reports whether it loaded.</summary>
    /// <remarks>An import that failed is logged as a call's is, and the next call imports again.</remarks>
    public async ValueTask<bool> TryLoadAsync()
        => await TryImportAsync() is not null;

    /// <summary>Tries to import the module, importing it again over the connection that came up where a dropped one cut the import short.</summary>
    private async ValueTask<IJSObjectReference?> TryImportAsync()
    {
        while (true)
        {
            var connection = js.Connection.Token;

            try
            {
                return await ImportAsync();
            }
            catch (OperationCanceledException) when (connection.IsCancellationRequested && !_isDisposed)
            {
                InteropLog.ImportCutShort(js.Logger, path, js.RuntimeId);
            }
            catch (Exception ex) when (ex is JSDisconnectedException or OperationCanceledException or JSException or ObjectDisposedException)
            {
                LogImportFailure(ex);
                return null;
            }
        }
    }

    private void LogImportFailure(Exception ex)
    {
        if (ex is JSDisconnectedException)
        {
            InteropLog.CircuitDroppedWhileImporting(js.Logger, path, js.RuntimeId);
        }
        else if (ex is OperationCanceledException)
        {
            InteropLog.ImportCanceled(js.Logger, path, js.RuntimeId);
        }
        else if (ex is JSException)
        {
            InteropLog.ImportFailed(js.Logger, ex, path, js.RuntimeId);
        }
    }

    /// <summary>Tries to call <paramref name="identifier"/>, reading its answer as what the runtime reads one as itself: the JSON of a value, a transfer, or a JS object's reference.</summary>
    /// <param name="identifier">The export.</param>
    /// <param name="args">The export's arguments.</param>
    /// <param name="subject">The module a failure is logged under, where it isn't this one.</param>
    /// <returns>The answer, and how the call went.</returns>
    internal ValueTask<(TValue? Answer, JSCallOutcome Outcome)> TryCallAsync<[DynamicallyAccessedMembers(LinkerFlags.JsonSerialized)] TValue>(string identifier, object?[] args, string? subject = null)
        => TryCallCoreAsync(identifier, subject, module => module.InvokeAsync<TValue>(identifier, args));

    /// <summary>Tries to call <paramref name="identifier"/>, which answers nothing.</summary>
    /// <param name="identifier">The export.</param>
    /// <param name="args">The export's arguments.</param>
    /// <param name="subject">The module a failure is logged under, where it isn't this one.</param>
    /// <returns>How the call went.</returns>
    internal async ValueTask<JSCallOutcome> TryCallVoidAsync(string identifier, object?[] args, string? subject = null)
    {
        var (_, outcome) = await TryCallCoreAsync(identifier, subject, async module =>
        {
            await module.InvokeVoidAsync(identifier, args);

            return true;
        });

        return outcome;
    }

    private async ValueTask<(TValue? Answer, JSCallOutcome Outcome)> TryCallCoreAsync<TValue>(string identifier, string? subject, Func<IJSObjectReference, ValueTask<TValue>> call)
    {
        var module = await TryImportAsync();

        if (module is null)
        {
            return (default, JSCallOutcome.Failed);
        }

        var connection = js.Connection.Token;

        try
        {
            return (await js.Connection.WaitAsync(call(module).AsTask(), connection), JSCallOutcome.Ran);
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested)
        {
            InteropLog.CallCutShort(js.Logger, identifier, subject ?? path, js.RuntimeId);
            return (default, JSCallOutcome.CutShort);
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            LogCallFailure(identifier, subject ?? path, ex);
            return (default, ex is JSDisconnectedException ? JSCallOutcome.Disconnected : JSCallOutcome.Failed);
        }
    }

    // JSDisconnectedException derives from Exception, so it is named beside JSException; a call the runtime canceled, as its
    // circuit ended or the call ran out of time, didn't run either, nor did one whose module, or an object it passes, was released.
    private static bool IsInteropFailure(Exception ex)
        => ex is JSDisconnectedException or JSException or OperationCanceledException or ObjectDisposedException;

    // The release touches nothing of the owner's, so it needn't return to the owner's context. A reference releases once, so a
    // release the connection cut short can't be made again.
    private async Task ReleaseAsync(Task<IJSObjectReference> import)
    {
        CancellationToken connection = default;

        try
        {
            var module = await import.ConfigureAwait(false);
            connection = js.Connection.Token;
            await js.Connection.WaitAsync(module.DisposeAsync().AsTask(), connection).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested)
        {
            InteropLog.ReleaseCutShort(js.Logger, path, js.RuntimeId);
        }
        catch (JSDisconnectedException)
        {
            InteropLog.CircuitDroppedWhileReleasing(js.Logger, path, js.RuntimeId);
        }
        catch (OperationCanceledException)
        {
            InteropLog.ReleaseCanceled(js.Logger, path, js.RuntimeId);
        }
        catch (JSException ex)
        {
            InteropLog.ScriptThrewWhileReleasing(js.Logger, ex, path, js.RuntimeId);
        }
    }

    private void LogCallFailure(string identifier, string module, Exception ex)
    {
        if (ex is JSDisconnectedException)
        {
            InteropLog.CircuitDroppedWhileCalling(js.Logger, identifier, module, js.RuntimeId);
        }
        else if (ex is OperationCanceledException)
        {
            InteropLog.CallCanceled(js.Logger, identifier, module, js.RuntimeId);
        }
        else if (ex is ObjectDisposedException)
        {
            InteropLog.ReleasedBeforeCalling(js.Logger, ex, identifier, module, js.RuntimeId);
        }
        else
        {
            InteropLog.ScriptThrewWhileCalling(js.Logger, ex, identifier, module, js.RuntimeId);
        }
    }

    // JSDisconnectedException takes only a message, so the module path is folded into it.
    [DoesNotReturn]
    private void ThrowEnriched(JSDisconnectedException ex)
        => throw new JSDisconnectedException($"{ex.Message} (module: {path})");
}
