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
    public static Task WaitForLoadStateAsync(IPage page, LoadState? state = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        return NavigateAsync(page, $"loading {page.Url} to its {state ?? LoadState.Load}", async () =>
        {
            await page.WaitForLoadStateAsync(state, new() { Timeout = 0 }).ConfigureAwait(false);

            return null;
        });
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
