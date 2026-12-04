namespace Forma.Tests.Hosts;

using System.Text.Json;

using Microsoft.Playwright;

/// <summary>The pages of a browser connected over Chrome's DevTools protocol, as Playwright last reported them opening and closing.</summary>
/// <remarks>
/// Playwright adds and removes a browser's pages on the thread that reads the browser's messages, in lists that take no lock, so the
/// tracker reads those lists on that thread alone, in the handlers of what Playwright reports there: each page it adds or closes, and each
/// target the browser announces as tracking starts, whose messages Playwright reads after those of every page it added before. A browser
/// connected over the protocol keeps the contexts it connected with.
/// </remarks>
internal sealed class PageTracker
{
    /// <summary>How long a search for a page can go without progressing before it counts the pages stopped: a minute, as a framework's downloads get, since a web view starting its browser writes nothing and changes no page while it does.</summary>
    public static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(1);

    private readonly IBrowser _browser;
    private IReadOnlyList<IPage> _pages = [];

    private PageTracker(IBrowser browser)
    {
        _browser = browser;
    }

    /// <summary>The browser's pages, as Playwright last reported them.</summary>
    public IReadOnlyList<IPage> Pages
        => Volatile.Read(ref _pages);

    /// <summary>Raised for each page Playwright reports opening, once it is among <see cref="Pages"/>, on the thread that reads the browser's messages.</summary>
    public event Action<IPage>? Opened;

    /// <summary>Starts tracking the pages of <paramref name="browser"/>, the pages it holds now among them.</summary>
    /// <param name="browser">The browser, connected over Chrome's DevTools protocol.</param>
    /// <returns>The tracker, holding the pages the browser holds now.</returns>
    public static async Task<PageTracker> StartAsync(IBrowser browser)
    {
        ArgumentNullException.ThrowIfNull(browser);

        var tracker = new PageTracker(browser);

        foreach (var context in browser.Contexts)
        {
            context.Page += (_, _) => tracker.Record();
            context.PageClose += (_, _) => tracker.Record();
        }

        // The browser announces each target it holds before it answers the request to announce them.
        var session = await browser.NewBrowserCDPSessionAsync().ConfigureAwait(false);

        try
        {
            session.Event("Target.targetCreated").OnEvent += (_, _) => tracker.Record();
            await session.SendAsync("Target.setDiscoverTargets", new() { ["discover"] = true }).ConfigureAwait(false);
        }
        finally
        {
            await session.DetachAsync().ConfigureAwait(false);
        }

        return tracker;
    }

    /// <summary>Finds the page <paramref name="predicate"/> picks, once one is there, watching each page as the browser reports it open, a page there already among them, for as long as the search goes on progressing.</summary>
    /// <param name="predicate">A JavaScript function of <paramref name="argument"/> that holds in the page sought, read in each page as the page goes on, through its loads and renders.</param>
    /// <param name="argument">What the function reads.</param>
    /// <param name="describe">A JavaScript function answering what a page shows, which a failure names each page by.</param>
    /// <param name="excludedPages">The pages left out of the search, as pages already found.</param>
    /// <param name="watchProgress">Has the action it is given called on each step something beside the pages takes, as a line its application writes, and gives what stops that; none where only the pages progress.</param>
    /// <param name="cancellationToken">The token that ends the search.</param>
    /// <returns>The page.</returns>
    /// <exception cref="TimeoutException">No page was the one sought, and the search went <see cref="StallTimeout"/> without progressing; the exception names each page and what it shows.</exception>
    /// <remarks>
    /// The search progresses each time a page opens, a page it reads changes, a render, an attribute a script wrote or a resource it loaded, or
    /// <paramref name="watchProgress"/> reports a step, so a web view a busy machine starts slowly is found however long it takes, while one
    /// that has stopped fails the search. Each page is read in the page itself, so one that never answers, as one whose script never yields,
    /// or one that closes meanwhile, holds up the search for no other; once the search ends, each page still read stops reading.
    /// </remarks>
    public async Task<IPage> FindAsync(string predicate, object? argument, string describe, IReadOnlyCollection<IPage>? excludedPages = null, Func<Action, IDisposable>? watchProgress = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(predicate);
        ArgumentException.ThrowIfNullOrWhiteSpace(describe);

        var search = new PageSearch(predicate, argument);
        var excluded = excludedPages ?? [];
        var watchedPages = new HashSet<IPage>(excluded, ReferenceEqualityComparer.Instance);

        void Watch(IPage page)
        {
            lock (watchedPages)
            {
                if (!watchedPages.Add(page))
                {
                    return;
                }
            }

            search.Progress();
            _ = search.ReadAsync(page);
        }

        Opened += Watch;
        using var elsewhere = watchProgress?.Invoke(search.Progress);
        IPage? foundPage = null;

        try
        {
            foreach (var page in Pages)
            {
                Watch(page);
            }

            foundPage = await search.WaitAsync(cancellationToken).ConfigureAwait(false);

            return foundPage;
        }
        catch (TimeoutException exception)
        {
            IPage[] pages;

            lock (watchedPages)
            {
                pages = [.. watchedPages.Except(excluded)];
            }

            throw new TimeoutException($"No page was the one sought, and the search went {StallTimeout.TotalSeconds} seconds without progressing. {await DescribeAsync(pages, describe).ConfigureAwait(false)}", exception);
        }
        finally
        {
            Opened -= Watch;
            search.End(watchedPages, foundPage is null ? excluded : [.. excluded, foundPage]);
        }
    }

    // Each page, its address and what it shows, or that it didn't answer.
    private static async Task<string> DescribeAsync(IPage[] pages, string describe)
    {
        if (pages.Length == 0)
        {
            return "No page opened.";
        }

        var descriptions = new List<string>();

        foreach (var page in pages)
        {
            try
            {
                descriptions.Add($"{page.Url} shows {await page.EvaluateAsync<string>(describe).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false)}");
            }
            catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
            {
                descriptions.Add($"{page.Url} didn't answer: {exception.Message}");
            }
        }

        return $"The pages: {string.Join("; ", descriptions)}.";
    }

    private void Record()
    {
        var known = Volatile.Read(ref _pages);
        IReadOnlyList<IPage> pages = [.. _browser.Contexts.SelectMany(context => context.Pages)];
        Volatile.Write(ref _pages, pages);

        foreach (var page in pages.Except(known))
        {
            Opened?.Invoke(page);
        }
    }

    // One search for a page: each page's reading, the progress they and anything beside them make, and the page found. A page's reading
    // answers once the page is the one sought, once it changed since the reading before, once it went twice the stall guard without
    // changing, which lets a reading the search's end missed end too, or once the search ended.
    private sealed class PageSearch(string predicate, object? argument)
    {
        private readonly string _key = Guid.NewGuid().ToString("N");
        private readonly TaskCompletionSource<IPage> _found = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Lock _gate = new();
        private CancellationTokenSource? _stall;
        private volatile bool _isEnded;

        // The reading in the page, the page's changes noted as PageStates notes them, timed in milliseconds since the epoch, a clock every
        // document the page navigates to shares, so a new document's changes count from the times the one before it answered.
        private string Reading
            => $$"""
                ([argument, key, since, idleFrom, idle]) => {
                    if (globalThis.formaEndedSearches?.has(key)) {
                        return { outcome: 'ended' };
                    }

                    let isFound = false;

                    try {
                        isFound = Boolean(({{predicate}})(argument));
                    } catch {
                        // A page still loading, which the next reading reads again.
                    }

                    if (isFound) {
                        return { outcome: 'found' };
                    }

                    if (!globalThis.formaPageChanges) {
                        ({{PageStates.WatchChanges}})();
                    }

                    const at = performance.timeOrigin + globalThis.formaPageChanges.at;

                    if (at > since) {
                        return { outcome: 'changed', at };
                    }

                    const now = performance.timeOrigin + performance.now();

                    return now - Math.max(at, idleFrom) > idle ? { outcome: 'idle', now } : false;
                }
                """;

        // The search progressed: the stall guard starts again.
        public void Progress()
        {
            lock (_gate)
            {
                _stall?.CancelAfter(StallTimeout);
            }
        }

        // The page found, once one is, failing once the search went the stall guard without progressing.
        public async Task<IPage> WaitAsync(CancellationToken cancellationToken)
        {
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            lock (_gate)
            {
                _stall = stall;
                stall.CancelAfter(StallTimeout);
            }

            try
            {
                return await _found.Task.WaitAsync(stall.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("The search stopped progressing.", exception);
            }
            finally
            {
                lock (_gate)
                {
                    _stall = null;
                }
            }
        }

        // Reads the page in the page, each change it makes a step of the search's, until it is the one sought, it closes or crashes, or
        // the search ends. Playwright reads a page's state again in each document it navigates to, but the answer is read from the
        // document that gave it, so a page that navigates between the two, as a web view does from its blank page to its application's,
        // fails that one reading and is read again; a page whose reading fails twice running has stopped answering.
        public async Task ReadAsync(IPage page)
        {
            var since = -1d;
            var idleFrom = 0d;
            var isCrashed = false;
            var isFailing = false;
            void Crashed(object? sender, IPage crashed)
            {
                isCrashed = true;
            }

            page.Crash += Crashed;

            try
            {
                while (!_isEnded && !page.IsClosed && !isCrashed)
                {
                    JsonElement answer;

                    try
                    {
                        var reading = await page.WaitForFunctionAsync(Reading, new object?[] { argument, _key, since, idleFrom, StallTimeout.TotalMilliseconds * 2 }, new() { Timeout = 0, PollingInterval = 100 }).ConfigureAwait(false);
                        answer = await reading.JsonValueAsync<JsonElement>().ConfigureAwait(false);
                        await reading.DisposeAsync().ConfigureAwait(false);
                    }
                    catch (PlaywrightException) when (!isFailing)
                    {
                        isFailing = true;

                        continue;
                    }

                    isFailing = false;

                    switch (answer.GetProperty("outcome").GetString())
                    {
                        case "found":
                            _found.TrySetResult(page);

                            return;
                        case "changed":
                            since = answer.GetProperty("at").GetDouble();
                            Progress();
                            break;
                        case "idle":
                            idleFrom = answer.GetProperty("now").GetDouble();
                            break;
                        default:
                            return;
                    }
                }
            }
            catch (PlaywrightException)
            {
                // The page stopped answering, closed or crashed.
            }
            finally
            {
                page.Crash -= Crashed;
            }
        }

        // Ends the search: each page still read stops reading, but the pages left out of it and the one it found; a page that closed
        // meanwhile has stopped.
        public void End(HashSet<IPage> watchedPages, IReadOnlyCollection<IPage> settledPages)
        {
            _isEnded = true;
            IPage[] pages;

            lock (watchedPages)
            {
                pages = [.. watchedPages.Except(settledPages)];
            }

            foreach (var page in pages)
            {
                _ = EndAsync(page);
            }
        }

        private async Task EndAsync(IPage page)
        {
            try
            {
                await page.EvaluateAsync("key => (globalThis.formaEndedSearches ??= new Set()).add(key)", _key).ConfigureAwait(false);
            }
            catch (PlaywrightException)
            {
                // The page closed, and its reading with it.
            }
        }
    }
}
