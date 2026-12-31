namespace Forma.Framework.JavaScript.Interop;

using System.Runtime.CompilerServices;

using Microsoft.JSInterop;

/// <summary>The connection a JS runtime's calls cross to the browser, which a Server circuit renews each time it comes back.</summary>
/// <remarks>
/// A call sent over a connection that goes is never answered, so each import, call and release is awaited while the
/// connection it crosses lasts, the call itself keeping the runtime's own timeout, which a call given a token goes without.
/// Renewing the connection ends its token, so whatever is still waiting on the connection that went ends at once, and an
/// import, an attach or a release cut short is made again over the connection that came up.
/// A runtime that never reconnects, as WebAssembly's or a web view's, keeps its first connection for its whole life.
/// </remarks>
public sealed class JSConnection
{
    private static readonly ConditionalWeakTable<IJSRuntime, JSConnection> Connections = [];

    private CancellationTokenSource _current = new();

    private JSConnection()
    {
        Token = _current.Token;
    }

    /// <summary>The token of the current connection, which ends as the connection after it comes up.</summary>
    public CancellationToken Token { get; private set; }

    /// <summary>Gets <paramref name="runtime"/>'s connection.</summary>
    public static JSConnection Get(IJSRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        return Connections.GetValue(runtime, static _ => new JSConnection());
    }

    /// <summary>Takes the connection that came up as the current one, ending the token of the one it replaces.</summary>
    public void Renew()
    {
        // The next token is in place before the ended one's waiters resume, so whatever they start at once crosses the new connection.
        var ended = _current;
        _current = new CancellationTokenSource();
        Token = _current.Token;
        ended.Cancel();
        ended.Dispose();
    }
}
