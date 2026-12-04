namespace Forma.Blazor.Browser.Host;

using System.Collections.Concurrent;

/// <summary>The switches the culture panel holds until a check releases them, each under a key of its own the panel shows, so a check releases and counts its own switch alone, however many others another check left held.</summary>
public sealed class DelayedSwitches
{
    private readonly ConcurrentDictionary<string, DelayedSwitch> _switches = new(StringComparer.Ordinal);

    /// <summary>The held switch <paramref name="key"/> names, held anew where none is.</summary>
    /// <param name="key">The switch's key.</param>
    /// <returns>The switch.</returns>
    public DelayedSwitch Get(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return _switches.GetOrAdd(key, _ => new DelayedSwitch());
    }
}

/// <summary>A switch the culture panel holds until a check releases it, how many times it has started and settled, and the connection of the circuit holding it, which a check reads over HTTP while nothing reaches the browser.</summary>
public sealed class DelayedSwitch
{
    private readonly Lock _gate = new();
    private readonly TaskCompletionSource<CircuitConnection> _connection = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _release = CreateSignal();
    private TaskCompletionSource _change = CreateSignal();
    private int _startCount;
    private int _count;
    private int _failures;

    /// <summary>The switches settled so far.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    /// <summary>The settled switches that failed.</summary>
    public int Failures
    {
        get
        {
            lock (_gate)
            {
                return _failures;
            }
        }
    }

    /// <summary>The release the switch held now waits for.</summary>
    /// <returns>A task that completes once a check releases it.</returns>
    public Task WaitForReleaseAsync()
    {
        lock (_gate)
        {
            return _release.Task;
        }
    }

    /// <summary>Releases the switch held.</summary>
    /// <param name="cancellationToken">The token that ends the wait for it to start.</param>
    /// <returns>A task that completes once it has started.</returns>
    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource release;
        int startCount;

        lock (_gate)
        {
            release = _release;
            startCount = _startCount;
            _release = CreateSignal();
        }

        release.SetResult();
        await WaitForAsync(() => _startCount, startCount, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Waits until more switches than <paramref name="count"/> have settled.</summary>
    /// <param name="count">The settled switches already counted.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>The switches settled.</returns>
    public Task<int> WaitForSettledAsync(int count, CancellationToken cancellationToken)
        => WaitForAsync(() => _count, count, cancellationToken);

    /// <summary>Records the connection of the circuit holding the switch.</summary>
    /// <param name="connection">The circuit's connection.</param>
    public void Attach(CircuitConnection connection)
        => _connection.TrySetResult(connection);

    /// <summary>Waits until the connection of the circuit holding the switch is down, as the circuit knows once the check has closed it.</summary>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once the connection is down.</returns>
    public async Task WaitForDisconnectionAsync(CancellationToken cancellationToken)
        => await (await _connection.Task.WaitAsync(cancellationToken).ConfigureAwait(false)).WaitForDownAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>Records a switch that started.</summary>
    public void RecordStart()
        => Change(() => _startCount++);

    /// <summary>Records a switch that settled, and whether it failed.</summary>
    /// <param name="isFailed">Whether the switch failed.</param>
    public void Record(bool isFailed)
        => Change(() =>
        {
            if (isFailed)
            {
                _failures++;
            }

            _count++;
        });

    private static TaskCompletionSource CreateSignal()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);

    // A count read under the gate, awaited past each change until it exceeds the one given.
    private async Task<int> WaitForAsync(Func<int> readCount, int count, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task change;

            lock (_gate)
            {
                var current = readCount();

                if (current > count)
                {
                    return current;
                }

                change = _change.Task;
            }

            await change.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private void Change(Action change)
    {
        TaskCompletionSource changed;

        lock (_gate)
        {
            change();
            changed = _change;
            _change = CreateSignal();
        }

        changed.SetResult();
    }
}
