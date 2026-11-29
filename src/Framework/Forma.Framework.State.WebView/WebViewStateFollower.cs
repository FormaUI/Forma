namespace Forma.Framework.State.WebView;

using System.ComponentModel;

using Microsoft.Extensions.Logging;

/// <summary>A web view following the values an application's state synchronizer accepts: its UI thread takes each, and its document follows it, in the order the synchronizer accepted them.</summary>
/// <remarks>
/// The follower holds the synchronization context it joined on, the web view's UI thread, and posts each value to it with the caller's flow
/// suppressed, so whatever the thread takes stays on it for every event it dispatches after, and the document follows the value from there,
/// in the order the synchronizer accepted them; a value accepted before the document started following, which reaches a web view with no context
/// of its own on the switching thread, is followed once it starts, the latest of any such values alone. A web view whose thread no longer
/// takes work, or whose document can't follow or leaves a follow unanswered for a minute, the time Blazor Server gives a call into script by
/// default, leaves the synchronizer, as one never disposed after its native window closed does, whose document answers nothing.
/// </remarks>
/// <typeparam name="TValue">The setting's value.</typeparam>
public abstract class WebViewStateFollower<TValue>
    where TValue : class
{
    private static readonly TimeSpan FollowTimeout = TimeSpan.FromMinutes(1);

    private readonly ApplicationStateSynchronizer<TValue> _synchronizer;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly Lock _documentLock = new();
    private SynchronizationContext? _context;
    private bool _isFollowing;
    private TValue? _waitingValue;
    private volatile bool _isReleased;

    /// <summary>Creates the follower of the values <paramref name="synchronizer"/> accepts.</summary>
    /// <param name="synchronizer">The application's state synchronizer.</param>
    /// <param name="timeProvider">The clock a follow left unanswered is measured by.</param>
    /// <param name="logger">The logger the follower writes what it absorbs to.</param>
    protected WebViewStateFollower(ApplicationStateSynchronizer<TValue> synchronizer, TimeProvider timeProvider, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(synchronizer);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _synchronizer = synchronizer;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Whether the web view left the synchronizer.</summary>
    protected bool IsReleased
        => _isReleased;

    /// <summary>Joins the synchronizer from the web view's UI thread, the thread this is called on, which takes the value the application holds at once and every value accepted after it.</summary>
    /// <returns>The value the application holds, which the web view's document starts from.</returns>
    protected TValue Join()
    {
        _context = SynchronizationContext.Current;

        return _synchronizer.Register(this);
    }

    /// <summary>Starts having the web view's document follow each value accepted after it joined, the latest of any accepted before this alone.</summary>
    protected void StartFollowing()
    {
        lock (_documentLock)
        {
            _isFollowing = true;

            if (_waitingValue is { } value)
            {
                _waitingValue = null;
                _ = FollowAsync(value);
            }
        }
    }

    /// <summary>Applies <paramref name="value"/> on the web view's UI thread, as the thread takes it.</summary>
    /// <param name="value">The value accepted.</param>
    protected virtual void ApplyToThread(TValue value)
    {
    }

    /// <summary>Has the web view's document follow <paramref name="value"/>, on the web view's UI thread.</summary>
    /// <param name="value">The value accepted.</param>
    /// <param name="cancellationToken">Gives up on a document that doesn't answer.</param>
    /// <returns>Whether the document followed it; it can't once the web view is gone, or the token gave up on it.</returns>
    protected abstract Task<bool> FollowDocumentAsync(TValue value, CancellationToken cancellationToken);

    /// <summary>Leaves the synchronizer, leaving the setting to the application.</summary>
    protected void Release()
    {
        _isReleased = true;
        _synchronizer.Release(this);
    }

    /// <summary>Has the web view's UI thread take <paramref name="value"/>, the value the application holds as the web view joins.</summary>
    /// <param name="value">The value the application holds.</param>
    internal void Take(TValue value)
        => Post(() => ApplyToThread(value));

    /// <summary>Has the web view's UI thread take <paramref name="value"/>, and its document follow it there.</summary>
    /// <param name="value">The value accepted.</param>
    internal void Follow(TValue value)
        => Post(() =>
        {
            ApplyToThread(value);
            FollowDocument(value);
        });

    private static void Run(object? action)
        => ((Action)action!)();

    // Without a context of its own, the web view's components run wherever they're dispatched, which the caller's flow stands for.
    private void Post(Action action)
    {
        if (_context is not { } context)
        {
            action();

            return;
        }

        try
        {
            if (ExecutionContext.IsFlowSuppressed())
            {
                context.Post(Run, action);

                return;
            }

            using (ExecutionContext.SuppressFlow())
            {
                context.Post(Run, action);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException or InvalidAsynchronousStateException)
        {
            StateWebViewLog.ThreadStopped(_logger, exception);
            Release();
        }
    }

    // A value handed over before the document started following waits for it, the latest in place of any before it, and each is handed to
    // the document under the lock, so the document follows them in the order the synchronizer accepted them.
    private void FollowDocument(TValue value)
    {
        lock (_documentLock)
        {
            if (!_isFollowing)
            {
                _waitingValue = value;

                return;
            }

            _ = FollowAsync(value);
        }
    }

    private async Task FollowAsync(TValue value)
    {
        if (_isReleased)
        {
            return;
        }

        // A web view released meanwhile has no document left to follow, which is no failure.
        using var timeout = new CancellationTokenSource(FollowTimeout, _timeProvider);
        var isFollowing = await FollowDocumentAsync(value, timeout.Token).ConfigureAwait(false);

        if (isFollowing || _isReleased)
        {
            return;
        }

        StateWebViewLog.DocumentDidNotFollow(_logger, value);
        Release();
    }
}
