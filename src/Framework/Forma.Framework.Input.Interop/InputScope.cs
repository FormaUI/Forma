namespace Forma.Framework.Input.Interop;

using Forma.Framework.JavaScript.Interop;

using Microsoft.JSInterop;

/// <summary>An input scope registered with the router.</summary>
/// <remarks>Holding the scope active, releasing it and replacing what it contributes each set what the browser holds, so one a dropped connection cut short is made again over the connection that came up.</remarks>
public sealed class InputScope(IJSObjectReference handle, IJSEnvironment environment) : IAsyncDisposable
{
    private IJSObjectReference? _handle = handle;
    private InputScopeAttachment? _attachment;

    /// <summary>Initializes a scope the router registered under <paramref name="attachment"/>, held active from the start while <paramref name="isActive"/>.</summary>
    internal InputScope(IJSObjectReference handle, IJSEnvironment environment, bool isActive, InputScopeAttachment attachment)
        : this(handle, environment)
    {
        IsActive = isActive;
        _attachment = attachment;
    }

    /// <summary>Whether the scope is held active.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Holds the scope active, reporting whether the call ran.</summary>
    public async ValueTask<bool> ActivateAsync()
    {
        var hasRun = await InvokeAsync("activate");
        IsActive = IsActive || hasRun;

        return hasRun;
    }

    /// <summary>Releases the hold, reporting whether the call ran.</summary>
    public async ValueTask<bool> ReleaseAsync()
    {
        var hasRun = await InvokeAsync("release");
        IsActive = IsActive && !hasRun;

        return hasRun;
    }

    /// <summary>Replaces what the scope contributes, reporting whether the call ran.</summary>
    public ValueTask<bool> UpdateAsync(InputProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return InvokeAsync("update", profile);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        var handle = _handle;
        var attachment = _attachment;
        _handle = null;
        _attachment = null;
        IsActive = false;

        if (handle is null)
        {
            return;
        }

        if (attachment is not null)
        {
            await attachment.Attachments.ReleaseAsync(attachment.Key, attachment.Generation, handle);

            return;
        }

        // A script whose dispose throws, or whose dispose a dropped connection cut short, still has its reference released, which only
        // a dropped circuit can't release.
        try
        {
            await environment.Connection.WaitAsync(handle.InvokeVoidAsync("dispose").AsTask());
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
        {
            LogFailure("dispose", ex);

            if (ex is JSDisconnectedException)
            {
                return;
            }
        }

        try
        {
            await environment.Connection.WaitAsync(handle.DisposeAsync().AsTask());
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
        {
            LogFailure("dispose", ex);
        }
    }

    private async ValueTask<bool> InvokeAsync(string identifier, params object?[] args)
    {
        while (_handle is { } handle)
        {
            var connection = environment.Connection.Token;

            try
            {
                await environment.Connection.WaitAsync(handle.InvokeVoidAsync(identifier, args).AsTask(), connection);
                return true;
            }
            catch (OperationCanceledException) when (connection.IsCancellationRequested)
            {
                InputInteropLog.CallCutShort(environment.Logger, identifier, environment.RuntimeId);
            }
            catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
            {
                LogFailure(identifier, ex);
                return false;
            }
        }

        return false;
    }

    private void LogFailure(string identifier, Exception ex)
    {
        if (ex is JSDisconnectedException)
        {
            InputInteropLog.CircuitDroppedWhileCalling(environment.Logger, identifier, environment.RuntimeId);
        }
        else if (ex is OperationCanceledException)
        {
            InputInteropLog.CallCanceled(environment.Logger, identifier, environment.RuntimeId);
        }
        else
        {
            InputInteropLog.ScriptThrewWhileCalling(environment.Logger, ex, identifier, environment.RuntimeId);
        }
    }
}
