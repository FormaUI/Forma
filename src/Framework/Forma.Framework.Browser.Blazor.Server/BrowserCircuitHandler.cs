namespace Forma.Framework.Browser.Blazor.Server;

using Forma.Framework.Browser.Interop;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components.Server.Circuits;

/// <summary>Follows a circuit's connection: marks it down as it drops, renews it as it comes back, refreshing the circuit's established observations and bringing its text fields' edits back in step, and ends it as the circuit closes.</summary>
/// <remarks>
/// The handler runs ahead of every other, so whatever another handler sends as the connection comes back crosses the renewed
/// connection, and nothing is renewed as the circuit's first connection comes up, since nothing has crossed one before it.
/// </remarks>
internal sealed class BrowserCircuitHandler(JSConnection connection, DomBridge bridge) : CircuitHandler
{
    private bool _hasConnected;

    /// <inheritdoc />
    public override int Order
        => int.MinValue;

    /// <inheritdoc />
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (_hasConnected)
        {
            connection.Renew();
        }

        _hasConnected = true;
        bridge.BeginRefresh();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        connection.MarkDown();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        connection.End();

        return Task.CompletedTask;
    }
}
