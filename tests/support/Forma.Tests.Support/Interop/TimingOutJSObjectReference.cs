namespace Forma.Tests.Interop;

using Microsoft.JSInterop;

/// <summary>A JS object reference the browser never answers, whose every call runs out of time as a runtime's call does, and whose call given a token waits on the token alone, as a runtime's call given one does.</summary>
public sealed class TimingOutJSObjectReference : IJSObjectReference
{
    /// <inheritdoc />
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => ValueTask.FromCanceled<TValue>(new CancellationToken(canceled: true));

    /// <inheritdoc />
    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);

        return default!;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
