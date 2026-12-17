namespace Forma.Framework.Events;

/// <summary>A debouncer that measures its delays on a clock.</summary>
/// <remarks>
/// The action runs on the thread the delay elapses on. The cancellation of the token it was handed completes the request, and any other
/// exception it throws reaches the caller, an <see cref="OperationCanceledException"/> of another token among them, as a timeout's is.
/// </remarks>
/// <param name="clock">The clock the delays are measured on.</param>
public sealed class Debouncer(TimeProvider clock) : IDebounceable
{
    // Whatever takes a request's cancellation out of this field disposes it, so a request is disposed once, by one caller.
    private CancellationTokenSource? _pendingCancellation;

    /// <summary>The clock the delays are measured on.</summary>
    public TimeProvider Clock { get; } = clock ?? throw new ArgumentNullException(nameof(clock));

    /// <inheritdoc />
    public async ValueTask DebounceAsync(Func<CancellationToken, Task> action, TimeSpan delay, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);

        var pendingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = pendingCancellation.Token;
        Release(Interlocked.Exchange(ref _pendingCancellation, pendingCancellation));

        try
        {
            await Task.Delay(delay, Clock, token).ConfigureAwait(false);

            // Only a request still pending once its delay elapses runs.
            if (!ReferenceEquals(Volatile.Read(ref _pendingCancellation), pendingCancellation))
            {
                return;
            }

            await action(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(Interlocked.CompareExchange(ref _pendingCancellation, null, pendingCancellation), pendingCancellation))
            {
                pendingCancellation.Dispose();
            }
        }
    }

    /// <inheritdoc />
    public void Cancel()
        => Release(Interlocked.Exchange(ref _pendingCancellation, null));

    private static void Release(CancellationTokenSource? pendingCancellation)
    {
        if (pendingCancellation is null)
        {
            return;
        }

        pendingCancellation.Cancel();
        pendingCancellation.Dispose();
    }
}
