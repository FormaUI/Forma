namespace Forma.Tests.Interop;

using Microsoft.JSInterop;

/// <summary>A JS runtime the browser never answers, whose every call, an import among them, runs out of time as the platform's does, and whose call given a token waits on the token alone, as the platform's call given one does.</summary>
public sealed class TimingOutJSRuntime : IJSRuntime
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
}
