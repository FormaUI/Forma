namespace Forma.Blazor.Browser.Host;

using Microsoft.AspNetCore.Components.Server.Circuits;

/// <summary>Whether a circuit's connection to its browser is up, which a check learns over HTTP once it has closed the connection.</summary>
/// <remarks>It hears of the connection after every other handler of the circuit, so once it reports the connection down, the circuit's culture registration knows it is.</remarks>
public sealed class CircuitConnection : CircuitHandler
{
    private readonly Lock _gate = new();
    private TaskCompletionSource _down = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc />
    public override int Order
        => int.MaxValue;

    /// <inheritdoc />
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_down.Task.IsCompleted)
            {
                _down = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _down.TrySetResult();
        }

        return Task.CompletedTask;
    }

    /// <summary>Waits until the circuit's connection is down.</summary>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once the connection is down.</returns>
    public Task WaitForDownAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return _down.Task.WaitAsync(cancellationToken);
        }
    }
}
