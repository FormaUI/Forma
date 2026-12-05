namespace Forma.Tests.Hosts;

using Microsoft.Playwright;

/// <summary>Navigates a page and waits for it to load for as long as the load goes on progressing: a request the page starts or settles, its frame navigating, or its document reaching the next of its states.</summary>
/// <remarks>
/// A busy machine loads a page only as fast as it lets the browser, its network process and the host get through the requests, so a
/// navigation is given no deadline of its own: it fails once nothing has moved for the stall window, the run's deadline for a page
/// that has stopped, naming what it waited for and how far the page got, rather than once a fixed time has passed.
/// </remarks>
public static class PageNavigations
{
    // How long a navigation can go without a request starting or settling, or its frame or document moving on, before it counts as
    // stopped: the run's deadline for a page that has stopped.
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Navigates <paramref name="page"/> to <paramref name="address"/> and waits for its load, for as long as the load goes on progressing.</summary>
    /// <param name="page">The page.</param>
    /// <param name="address">The address, relative to the page's context's base where it has one.</param>
    /// <param name="options">The navigation's options but its timeout, which the stall window takes the place of.</param>
    /// <returns>The main resource's response, as Playwright's navigation gives it.</returns>
    /// <exception cref="PageStallException">The load went the stall window without progressing.</exception>
    public static Task<IResponse?> GotoAsync(IPage page, string address, PageGotoOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        return NavigateAsync(page, $"navigating to {address}", () => page.GotoAsync(address, options is null ? new() { Timeout = 0 } : new(options) { Timeout = 0 }));
    }

    /// <summary>Reloads <paramref name="page"/> and waits for its load, for as long as the load goes on progressing.</summary>
    /// <param name="page">The page.</param>
    /// <param name="options">The reload's options but its timeout, which the stall window takes the place of.</param>
    /// <returns>The main resource's response, as Playwright's reload gives it.</returns>
    /// <exception cref="PageStallException">The load went the stall window without progressing.</exception>
    public static Task<IResponse?> ReloadAsync(IPage page, PageReloadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        return NavigateAsync(page, $"reloading {page.Url}", () => page.ReloadAsync(options is null ? new() { Timeout = 0 } : new(options) { Timeout = 0 }));
    }

    /// <summary>Goes back in <paramref name="page"/>'s history and waits for the load, for as long as it goes on progressing.</summary>
    /// <param name="page">The page.</param>
    /// <param name="options">The navigation's options but its timeout, which the stall window takes the place of.</param>
    /// <returns>The main resource's response, or none where the history went back within the document.</returns>
    /// <exception cref="PageStallException">The load went the stall window without progressing.</exception>
    public static Task<IResponse?> GoBackAsync(IPage page, PageGoBackOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        return NavigateAsync(page, $"going back from {page.Url}", () => page.GoBackAsync(options is null ? new() { Timeout = 0 } : new(options) { Timeout = 0 }));
    }

    /// <summary>Goes forward in <paramref name="page"/>'s history and waits for the load, for as long as it goes on progressing.</summary>
    /// <param name="page">The page.</param>
    /// <param name="options">The navigation's options but its timeout, which the stall window takes the place of.</param>
    /// <returns>The main resource's response, or none where the history went forward within the document.</returns>
    /// <exception cref="PageStallException">The load went the stall window without progressing.</exception>
    public static Task<IResponse?> GoForwardAsync(IPage page, PageGoForwardOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        return NavigateAsync(page, $"going forward from {page.Url}", () => page.GoForwardAsync(options is null ? new() { Timeout = 0 } : new(options) { Timeout = 0 }));
    }

    /// <summary>Waits until <paramref name="page"/>'s document reaches <paramref name="state"/>, for as long as its load goes on progressing.</summary>
    /// <param name="page">The page.</param>
    /// <param name="state">The state, its load where none is named.</param>
    /// <returns>A task that completes once the document reached the state.</returns>
    /// <exception cref="PageStallException">The load went the stall window without progressing.</exception>
    /// <remarks>
    /// The content's end and the load are read from the document's own ready state, in the page, since Playwright's wait for a load state
    /// checks the states it has heard of and then listens for the next, and a state heard in between, on the thread that reads the
    /// browser's messages, is missed for good. The network's idleness has no state of the document's and stays Playwright's.
    /// </remarks>
    public static Task WaitForLoadStateAsync(IPage page, LoadState? state = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        return state == LoadState.NetworkIdle
            ? NavigateAsync(page, $"loading {page.Url} until its network is idle", async () =>
            {
                await page.WaitForLoadStateAsync(state, new() { Timeout = 0 }).ConfigureAwait(false);

                return null;
            })
            : WaitForReadyStateAsync(page, state ?? LoadState.Load, null);
    }

    /// <summary>Runs <paramref name="action"/>, which navigates <paramref name="page"/> to a new document at an address ending in <paramref name="path"/>, and waits until that document has committed and then reached <paramref name="state"/>, in that order, for as long as its load goes on progressing.</summary>
    /// <param name="page">The page.</param>
    /// <param name="action">What navigates the page, as a press on a link or a button.</param>
    /// <param name="path">The end of the new document's path, as <c>/nav/b</c>.</param>
    /// <param name="state">The state the new document reaches, its load where none is named.</param>
    /// <returns>A task that completes once the new document reached the state.</returns>
    /// <exception cref="PageStallException">The load went the stall window without progressing.</exception>
    /// <remarks>The commit is heard as the page reports its main frame navigated, listened for before the action runs, and the state is read from the new document's own ready state, in the page, as <see cref="WaitForLoadStateAsync"/> reads it.</remarks>
    public static async Task RunAndWaitForDocumentAsync(IPage page, Func<Task> action, string path, LoadState state = LoadState.Load)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var committed = new TaskCompletionSource<IResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnNavigated(object? sender, IFrame frame)
        {
            if (frame == page.MainFrame && Uri.TryCreate(frame.Url, UriKind.Absolute, out var address) && address.AbsolutePath.EndsWith(path, StringComparison.Ordinal))
            {
                committed.TrySetResult(null);
            }
        }

        page.FrameNavigated += OnNavigated;

        try
        {
            await NavigateAsync(page, $"replacing its document with one at {path}", async () =>
            {
                await action().ConfigureAwait(false);

                return await committed.Task.ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        finally
        {
            page.FrameNavigated -= OnNavigated;
        }

        await WaitForReadyStateAsync(page, state, path).ConfigureAwait(false);
    }

    // Reads the document's own ready state in the page, at the path where one is named, for as long as the page goes on changing.
    private static Task WaitForReadyStateAsync(IPage page, LoadState state, string? path)
    {
        if (state == LoadState.NetworkIdle)
        {
            throw new ArgumentOutOfRangeException(nameof(state), state, "A document's ready state reaches its content's end and its load; the network's idleness is Playwright's.");
        }

        var isLoad = state == LoadState.Load;

        return PageStates.WaitUntilAsync(
            page,
            "([path, isLoad]) => (path === null || location.pathname.endsWith(path)) && (isLoad ? document.readyState === 'complete' : document.readyState !== 'loading')",
            "() => `its document at ${location.href} is ${document.readyState}`",
            new object?[] { path, isLoad },
            $"The document{(path is null ? string.Empty : $" at {path}")} didn't reach its {(isLoad ? "load" : "content's end")}");
    }

    // Runs the navigation, waiting on it while the page's requests, frame and document move on, failing once they haven't for the stall
    // window. A navigation left behind settles once the page closes with the check.
    private static async Task<IResponse?> NavigateAsync(IPage page, string navigation, Func<Task<IResponse?>> navigate)
    {
        using var progress = new LoadProgress(page);
        var navigating = navigate();

        while (!navigating.IsCompleted)
        {
            var moved = progress.Next;

            try
            {
                await Task.WhenAny(navigating, moved).WaitAsync(StallTimeout).ConfigureAwait(false);
            }
            catch (TimeoutException exception)
            {
                _ = navigating.ContinueWith(navigated => navigated.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

                throw new PageStallException($"The page stopped {navigation}: nothing moved for {StallTimeout.TotalSeconds} seconds, {progress.Describe()}.", exception);
            }
        }

        return await navigating.ConfigureAwait(false);
    }

    // What the page's load did, each step a move: a request starting or settling, the frame navigating, the document reaching its
    // content's end or its load.
    private sealed class LoadProgress : IDisposable
    {
        private readonly IPage _page;
        private readonly Lock _gate = new();
        private TaskCompletionSource _moved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _started;
        private int _settled;
        private string _reached = "no document of its own yet";

        public LoadProgress(IPage page)
        {
            _page = page;
            page.Request += OnRequest;
            page.RequestFinished += OnSettled;
            page.RequestFailed += OnSettled;
            page.FrameNavigated += OnNavigated;
            page.DOMContentLoaded += OnContentLoaded;
            page.Load += OnLoaded;
        }

        // The next move's task, which completes once the page moves.
        public Task Next
        {
            get
            {
                lock (_gate)
                {
                    return _moved.Task;
                }
            }
        }

        public string Describe()
        {
            lock (_gate)
            {
                return $"its document at {_reached}, {_started} requests started and {_settled} settled";
            }
        }

        public void Dispose()
        {
            _page.Request -= OnRequest;
            _page.RequestFinished -= OnSettled;
            _page.RequestFailed -= OnSettled;
            _page.FrameNavigated -= OnNavigated;
            _page.DOMContentLoaded -= OnContentLoaded;
            _page.Load -= OnLoaded;
        }

        private void OnRequest(object? sender, IRequest request)
            => Move(() => _started++);

        private void OnSettled(object? sender, IRequest request)
            => Move(() => _settled++);

        private void OnNavigated(object? sender, IFrame frame)
            => Move(() => _reached = frame.ParentFrame is null ? "a new document, not yet loaded" : _reached);

        private void OnContentLoaded(object? sender, IPage page)
            => Move(() => _reached = "its content's end, its subresources still loading");

        private void OnLoaded(object? sender, IPage page)
            => Move(() => _reached = "its load");

        private void Move(Action noted)
        {
            lock (_gate)
            {
                noted();
                _moved.TrySetResult();
                _moved = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
    }
}
