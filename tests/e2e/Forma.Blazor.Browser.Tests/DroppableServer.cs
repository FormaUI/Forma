namespace Forma.Blazor.Browser.Tests;

/// <summary>The server a page's circuit reaches through a route the check drops: once dropped, the connection closes and each attempt to reconnect is refused until the check restores it.</summary>
internal sealed class DroppableServer
{
    private readonly Lock _gate = new();
    private (IWebSocketRoute Page, IWebSocketRoute Server)? _connection;
    private bool _isDown;

    /// <summary>Carries the circuit's connection that <paramref name="page"/> opens, and its attempts to reconnect, through routes the check drops.</summary>
    /// <param name="page">The page, before it opens the circuit.</param>
    /// <returns>A task that completes once the page's circuit goes through the routes.</returns>
    public async Task CarryAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        await page.RouteWebSocketAsync("**/_blazor**", connection =>
        {
            lock (_gate)
            {
                _connection = (connection, connection.ConnectToServer());
            }
        }).ConfigureAwait(false);
        await page.RouteAsync("**/_blazor/negotiate**", route =>
        {
            lock (_gate)
            {
                return _isDown ? route.AbortAsync("connectionreset") : route.ContinueAsync();
            }
        }).ConfigureAwait(false);
    }

    /// <summary>Drops the circuit's connection at both ends, and refuses each attempt to reconnect until <see cref="Restore"/>.</summary>
    /// <returns>A task that completes once both ends have closed.</returns>
    public async Task DropAsync()
    {
        (IWebSocketRoute Page, IWebSocketRoute Server) connection;

        lock (_gate)
        {
            _isDown = true;
            connection = _connection ?? throw new InvalidOperationException("The page opened no circuit connection to drop.");
        }

        await connection.Server.CloseAsync().ConfigureAwait(false);
        await connection.Page.CloseAsync().ConfigureAwait(false);
    }

    /// <summary>Lets the next attempt to reconnect through.</summary>
    public void Restore()
    {
        lock (_gate)
        {
            _isDown = false;
        }
    }
}
