namespace Forma.Framework.Themes.WebView;

using Forma.Framework.State.WebView;

using Microsoft.Extensions.Logging;

/// <summary>The application's theme coordinator, which orders every switch across the application's web views and its native code, applies each choice it accepts to the application's theme state, has every web view follow it, and keeps it in the application's store.</summary>
/// <remarks>
/// Switches are accepted one at a time by the application's state synchronizer, and every web view follows the choice the state then holds, on its
/// own UI thread, in the order they were accepted. The store is read once, as the coordinator is created, and the choice it holds is applied as
/// the application's next switch unless one was accepted first; a read that completes as it's asked, as a native application's settings do,
/// applies it before the coordinator is handed out. The store is written in the order the choices were accepted, one write at a time, each
/// one revision past the latest the application knows of: a newer accepted choice takes the place of a write that hasn't started, whose
/// switch completes once the newer write does.
/// </remarks>
internal sealed class ApplicationThemeCoordinator
{
    private readonly IThemeState _state;
    private readonly IThemeStateIntegration _integration;
    private readonly IThemePreferenceStore? _store;
    private readonly TaskScheduler _writeScheduler;
    private readonly ILogger<ApplicationThemeCoordinator> _logger;
    private readonly Lock _writeLock = new();
    private StoreWrite? _waitingWrite;
    private bool _isWriting;
    private long _revision;
    private bool _hasSwitched;

    /// <summary>Creates the coordinator over the application's theme state, reading the application's store where it has one.</summary>
    /// <param name="state">The application's theme state, which is its own integration.</param>
    /// <param name="registry">The themes registered, which a switch is checked against.</param>
    /// <param name="logger">The logger the coordinator writes what it absorbs to.</param>
    /// <param name="writeScheduler">The scheduler each store write starts on, off the switching thread and its locks.</param>
    /// <param name="store">The application's store, where the host registered one.</param>
    /// <exception cref="InvalidOperationException">The state doesn't implement <see cref="IThemeStateIntegration"/>.</exception>
    public ApplicationThemeCoordinator(IThemeState state, ThemeRegistry registry, ILogger<ApplicationThemeCoordinator> logger, TaskScheduler writeScheduler, IThemePreferenceStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(writeScheduler);

        _state = state;
        _integration = state as IThemeStateIntegration
            ?? throw new InvalidOperationException($"The registered {nameof(IThemeState)}, {state.GetType().Name}, doesn't implement {nameof(IThemeStateIntegration)}.");
        _store = store;
        _writeScheduler = writeScheduler;
        _logger = logger;
        Registry = registry;
        Synchronizer = new ApplicationStateSynchronizer<ThemeChoice>(() => _state.Choice);

        if (store is not null)
        {
            _ = ReadStoreAsync(store);
        }
    }

    /// <summary>The themes registered.</summary>
    public ThemeRegistry Registry { get; }

    /// <summary>The application's state synchronizer of the theme, which accepts its switches in order and every web view follows.</summary>
    public ApplicationStateSynchronizer<ThemeChoice> Synchronizer { get; }

    /// <summary>Accepts <paramref name="choice"/> as the application's next switch.</summary>
    /// <param name="choice">The choice requested.</param>
    /// <returns>A task that completes once the state's subscribers have heard of the change and the store holds it or a newer choice, faulted with the store's exception where its write failed.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="choice"/> names a theme that isn't registered.</exception>
    public Task SwitchAsync(ThemeChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        if (!Registry.TryGetTheme(choice.Theme, out _))
        {
            throw new InvalidOperationException($"The theme '{choice.Theme}' isn't selectable: it isn't registered.");
        }

        return Synchronizer.Accept<Task>(number =>
        {
            _hasSwitched = true;
            var (notification, followed) = Apply(choice, number);
            var written = _store is null ? Task.CompletedTask : Write(_state.Choice);

            return (Task.WhenAll(notification, written), followed);
        });
    }

    private (Task Notification, ThemeChoice? Followed) Apply(ThemeChoice choice, int number)
    {
        var revision = _state.Revision;
        var notification = _integration.ApplyAsync(new AcceptedTheme(choice, new ThemeVersion(Synchronizer.SequenceKey, number)));

        return (notification, _state.Revision == revision ? null : _state.Choice);
    }

    // A store that fails to read leaves the application in the choice it started in.
    private async Task ReadStoreAsync(IThemePreferenceStore store)
    {
        ThemePreference? preference;

        try
        {
            preference = await store.ReadAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ThemesWebViewLog.StoreReadFailed(_logger, exception);

            return;
        }

        if (preference is null)
        {
            return;
        }

        var notification = Synchronizer.Accept<Task>(number =>
        {
            if (_hasSwitched)
            {
                return (Task.CompletedTask, null);
            }

            lock (_writeLock)
            {
                _revision = Math.Max(_revision, preference.Revision);
            }

            return Apply(preference.Choice, number);
        });

        await notification.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private Task Write(ThemeChoice choice)
    {
        lock (_writeLock)
        {
            var write = _waitingWrite ??= new StoreWrite();
            write.Choice = choice;
            StartWaitingWrite();

            return write.Completion.Task;
        }
    }

    // Under the write lock: the waiting write starts once none is under way, on the write scheduler, off the switching thread and its locks.
    private void StartWaitingWrite()
    {
        if (_isWriting || _waitingWrite is not { } write)
        {
            return;
        }

        _isWriting = true;
        _waitingWrite = null;
        var preference = new ThemePreference(write.Choice, Math.Min(_revision + 1, ThemePreference.MaximumRevision));
        _ = Task.Factory.StartNew(() => WriteAsync(write, preference), CancellationToken.None, TaskCreationOptions.DenyChildAttach, _writeScheduler).Unwrap();
    }

    private async Task WriteAsync(StoreWrite write, ThemePreference preference)
    {
        try
        {
            await _store!.WriteAsync(preference, CancellationToken.None).ConfigureAwait(false);

            lock (_writeLock)
            {
                _revision = Math.Max(_revision, preference.Revision);
            }

            write.Completion.TrySetResult();
        }
        catch (OperationCanceledException exception)
        {
            write.Completion.TrySetCanceled(exception.CancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ThemesWebViewLog.StoreWriteFailed(_logger, exception);
            write.Completion.TrySetException(exception);
        }
        finally
        {
            lock (_writeLock)
            {
                _isWriting = false;
                StartWaitingWrite();
            }
        }
    }

    // A write waiting its turn: the choice it keeps, the latest accepted, and what every switch it stands for waits on.
    private sealed class StoreWrite
    {
        public ThemeChoice Choice { get; set; } = default!;

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
