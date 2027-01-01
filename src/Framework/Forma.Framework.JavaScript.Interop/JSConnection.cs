namespace Forma.Framework.JavaScript.Interop;

using System.Runtime.CompilerServices;

using Microsoft.JSInterop;

/// <summary>The connection a JS runtime's calls cross to the browser, which a Server circuit renews each time it comes back.</summary>
/// <remarks>
/// A call sent over a connection that goes is never answered, so each import, call and release is awaited through
/// <see cref="WaitAsync{TValue}(Task{TValue}, CancellationToken)"/> while the connection it crosses lasts, the call itself
/// keeping the runtime's own timeout, which a call given a token goes without. Renewing the connection ends its token, so
/// whatever is still waiting on the connection that went ends at once, and an import, an attach or a release cut short is
/// made again over the connection that came up. A call the runtime stops waiting for while its connection is down waits on
/// for the connection after it, so a drop longer than the runtime's timeout cuts it short as a shorter one does. Ending
/// the connection as its circuit closes ends whatever waits on it with <see cref="JSDisconnectedException"/>, so nothing
/// waiting on it is made again.
/// A runtime that never reconnects, as WebAssembly's or a web view's, keeps its first connection for its whole life.
/// </remarks>
public sealed class JSConnection
{
    private static readonly ConditionalWeakTable<IJSRuntime, JSConnection> Connections = [];

    private CancellationTokenSource _current = new();

    // Whether the current connection has gone down, which the connection after it coming up ends.
    private volatile bool _isDown;

    // The token of the connection that ended as its circuit closed.
    private CancellationToken _closed;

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

    /// <summary>Marks the current connection down, so a call over it the runtime stops waiting for waits for the connection after it.</summary>
    public void MarkDown()
        => _isDown = true;

    /// <summary>Takes the connection that came up as the current one, ending the token of the one it replaces.</summary>
    public void Renew()
        => Replace();

    /// <summary>Ends the current connection as its circuit closes, ending whatever waits on it as the circuit's disconnection.</summary>
    public void End()
    {
        _closed = _current.Token;
        Replace();
    }

    /// <summary>Whether a call made over the connection whose token is <paramref name="connection"/> was cut short by the connection after it coming up.</summary>
    /// <param name="connection">The token of the connection the call crosses.</param>
    /// <returns><see langword="true"/> where a connection after it came up, and <see langword="false"/> where it lasts or its circuit closed.</returns>
    public bool IsCutShort(CancellationToken connection)
        => connection.IsCancellationRequested && connection != _closed;

    /// <summary>Waits for <paramref name="call"/>, made over the connection whose token is <paramref name="connection"/>, while that connection lasts.</summary>
    /// <param name="call">The call.</param>
    /// <param name="connection">The token of the connection the call crosses.</param>
    /// <returns>The call's answer.</returns>
    /// <exception cref="OperationCanceledException">The connection after the one the call crosses came up before the call answered.</exception>
    /// <exception cref="JSDisconnectedException">The circuit closed before the call answered.</exception>
    public async Task<TValue> WaitAsync<TValue>(Task<TValue> call, CancellationToken connection)
    {
        ArgumentNullException.ThrowIfNull(call);

        await WaitAsync((Task)call, connection);

        return await call;
    }

    /// <summary>Waits for <paramref name="call"/>, made over the current connection, while that connection lasts.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The call's answer.</returns>
    /// <exception cref="OperationCanceledException">The connection after the current one came up before the call answered.</exception>
    /// <exception cref="JSDisconnectedException">The circuit closed before the call answered.</exception>
    public Task<TValue> WaitAsync<TValue>(Task<TValue> call)
        => WaitAsync(call, Token);

    /// <summary>Waits for <paramref name="call"/>, made over the current connection, while that connection lasts.</summary>
    /// <param name="call">The call.</param>
    /// <returns>A task that completes as the call does.</returns>
    /// <exception cref="OperationCanceledException">The connection after the current one came up before the call answered.</exception>
    /// <exception cref="JSDisconnectedException">The circuit closed before the call answered.</exception>
    public Task WaitAsync(Task call)
        => WaitAsync(call, Token);

    /// <summary>Waits for <paramref name="call"/>, made over the connection whose token is <paramref name="connection"/>, while that connection lasts.</summary>
    /// <param name="call">The call.</param>
    /// <param name="connection">The token of the connection the call crosses.</param>
    /// <returns>A task that completes as the call does.</returns>
    /// <exception cref="OperationCanceledException">The connection after the one the call crosses came up before the call answered.</exception>
    /// <exception cref="JSDisconnectedException">The circuit closed before the call answered.</exception>
    public async Task WaitAsync(Task call, CancellationToken connection)
    {
        ArgumentNullException.ThrowIfNull(call);

        try
        {
            await call.WaitAsync(connection);
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested && !call.IsCompleted)
        {
            // The call goes on without a waiter, so a fault it meets later is observed here.
            _ = call.ContinueWith(static late => late.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            ThrowIfClosed(connection);

            throw;
        }
        catch (OperationCanceledException) when (!connection.IsCancellationRequested && _isDown && connection == Token)
        {
            // The runtime stopped waiting for a call its connection's drop left unanswered, which ends cut short as the next connection comes up.
            try
            {
                await Task.Delay(Timeout.Infinite, connection);
            }
            catch (OperationCanceledException)
            {
                ThrowIfClosed(connection);

                throw;
            }

            throw;
        }
        catch (OperationCanceledException) when (IsClosed(connection))
        {
            // The call itself ended canceled as its circuit closed.
            ThrowIfClosed(connection);

            throw;
        }
    }

    // A call whose circuit closed ends as a disconnection, so nothing waiting on it is made again.
    private void ThrowIfClosed(CancellationToken connection)
    {
        if (IsClosed(connection))
        {
            throw new JSDisconnectedException("The circuit closed before the call was answered.");
        }
    }

    // A closed connection's token is canceled, so a token that never ends is never taken for one.
    private bool IsClosed(CancellationToken connection)
        => connection.IsCancellationRequested && connection == _closed;

    private void Replace()
    {
        // The next token is in place before the ended one's waiters resume, so whatever they start at once crosses the new connection.
        var ended = _current;
        _current = new CancellationTokenSource();
        Token = _current.Token;
        _isDown = false;
        ended.Cancel();
        ended.Dispose();
    }
}
