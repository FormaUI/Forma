namespace Forma.Framework.Input.Interop;

using Forma.Framework.JavaScript.Interop;

using Microsoft.JSInterop;

/// <summary>An input scope registered with the router.</summary>
public sealed class InputScope(IJSObjectReference handle, IJSEnvironment environment) : IAsyncDisposable
{
    private IJSObjectReference? _handle = handle;

    /// <summary>Initializes a scope the router registered, held active from the start while <paramref name="isActive"/>.</summary>
    internal InputScope(IJSObjectReference handle, IJSEnvironment environment, bool isActive)
        : this(handle, environment)
    {
        IsActive = isActive;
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
        _handle = null;
        IsActive = false;

        if (handle is null)
        {
            return;
        }

        // A script whose dispose throws still has its reference released, which only a dropped circuit can't release.
        try
        {
            await handle.InvokeVoidAsync("dispose");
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
            await handle.DisposeAsync();
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
        {
            LogFailure("dispose", ex);
        }
    }

    private async ValueTask<bool> InvokeAsync(string identifier, params object?[] args)
    {
        if (_handle is null)
        {
            return false;
        }

        try
        {
            await _handle.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException)
        {
            LogFailure(identifier, ex);
            return false;
        }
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
