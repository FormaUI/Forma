namespace Forma.Tests.Hosts;

using System.Text.Json;

using Microsoft.Playwright;

/// <summary>Waits for a state a page reaches, read in the page, for as long as the page goes on changing: a runtime it starts among them, which takes as long as the machine's load makes its download and its start.</summary>
public static class PageStates
{
    /// <summary>The state of a page whose stylesheets have loaded: the document loaded, which waits for the stylesheets its markup links, and every stylesheet linked, one a script added after among them, holding its rules; for <see cref="WaitForAsync"/>, its argument none.</summary>
    public const string StylesheetsLoadedState = """
        () => {
            const waiting = [...document.querySelectorAll('link[rel=stylesheet]')].filter(link => link.sheet === null).map(link => link.href);

            return document.readyState === 'complete' && waiting.length === 0
                ? { isReached: true }
                : { isReached: false, description: `the document is ${document.readyState}, and ${waiting.length === 0 ? 'every stylesheet it links holds its rules' : `${waiting.join(', ')} hold no rules yet`}` };
        }
        """;

    // How long, in milliseconds, a page can go without changing before a wait on its progress counts it stopped: the deadline the run
    // keeps for a page that has stopped.
    private const int StallTimeout = 30000;

    // How long, in milliseconds, a page starting a runtime can go without changing before a wait for the runtime counts it stopped:
    // a minute, as the framework's downloads get, since a runtime starts once its last download is in, changing nothing on the page
    // as it does.
    private const int StartStallTimeout = 60000;

    // How long, in milliseconds, a reading of the page goes on in the page before it answers that the state hasn't come yet.
    private const int AnswerInterval = 5000;

    // How long a description of what the page holds may take once a wait on it has failed.
    private static readonly TimeSpan DescriptionTimeout = TimeSpan.FromSeconds(5);

    // How long the page can go without answering a reading before its main thread counts as held: a stall, which no load explains.
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Notes, once per page, when the page last changed, in <c>globalThis.formaPageChanges.at</c>: a render, an attribute a script wrote, or a resource it finished loading.</summary>
    internal const string WatchChanges = """
        () => {
            if (globalThis.formaPageChanges) {
                return;
            }

            const changes = globalThis.formaPageChanges = { at: performance.now() };
            const note = () => { changes.at = performance.now(); };
            new MutationObserver(note).observe(document, { subtree: true, childList: true, attributes: true, characterData: true });
            new PerformanceObserver(note).observe({ type: 'resource' });
        }
        """;

    // Where the element showing a runtime stands on its way to the runtime expected: drawn, and reading it.
    private const string RuntimeState = """
        ([selector, expected]) => {
            const shown = document.querySelector(selector)?.textContent ?? null;

            if (shown !== null && new RegExp(expected).test(shown)) {
                return { isReached: true };
            }

            return { isReached: false, description: shown === null ? `nothing on the page matches ${selector}` : `${selector} reads ${shown}` };
        }
        """;

    /// <summary>Waits until the page reaches the state <paramref name="state"/> reads, for as long as the page goes on changing.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="state">A JavaScript function of <paramref name="argument"/> answering <c>{ isReached, description }</c>: whether the page has reached the state and, where it hasn't, the step the page didn't take and what it holds.</param>
    /// <param name="argument">What the function reads.</param>
    /// <param name="subject">What the wait is for, which its failure opens with.</param>
    /// <returns>A task that completes once the page reaches the state.</returns>
    /// <remarks>
    /// The wait bounds how long the page goes without changing rather than how long it takes, since a page drawing hundreds of items
    /// gets through its renders and its scripts' answers only as fast as a busy machine lets it: it fails once the page has gone the
    /// run's deadline for a page that has stopped without a render, an attribute a script wrote or a resource it loaded, with the step
    /// the state names. A page that doesn't answer at all for a minute has its main thread held, which is a stall however busy the
    /// machine, and the wait fails saying so. It reads the state in the page, since an assertion that finds it not yet reached describes
    /// the element it reads, hundreds of items on such a page, and holds the page from drawing what it waits for.
    /// </remarks>
    public static Task WaitForAsync(IPage page, string state, object? argument, string subject)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        return WaitAsync(page, state, argument, subject, StallTimeout);
    }

    /// <summary>Waits until <paramref name="predicate"/> holds of the page, for as long as the page goes on changing, failing with what <paramref name="describe"/> reads of it once it has stopped.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="predicate">A JavaScript function of <paramref name="argument"/> answering whether the page has reached the state.</param>
    /// <param name="describe">A JavaScript function of <paramref name="argument"/> answering, as text, what the page holds in its place, read once the wait fails.</param>
    /// <param name="argument">What both functions read.</param>
    /// <param name="subject">What the wait is for, which its failure opens with.</param>
    /// <returns>A task that completes once the predicate holds.</returns>
    /// <remarks>The wait is <see cref="WaitForAsync"/>'s, bounding how long the page goes without changing or answering rather than how long it takes.</remarks>
    public static Task WaitUntilAsync(IPage page, string predicate, string describe, object? argument, string subject)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(predicate);
        ArgumentException.ThrowIfNullOrWhiteSpace(describe);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        return WaitAsync(page, PredicateState(predicate), argument, subject, StallTimeout, describe);
    }

    /// <summary>Waits until the element <paramref name="selector"/> names shows the runtime <paramref name="expected"/> matches, for as long as the page goes on changing.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The element showing the runtime, as <c>#runtime</c>.</param>
    /// <param name="expected">A regular expression, in JavaScript's syntax, the element's text matches once the runtime runs, as <c>^WebAssembly True$</c>.</param>
    /// <returns>A task that completes once the element shows the runtime.</returns>
    /// <remarks>The wait bounds how long the page goes without changing, as <see cref="WaitForAsync"/> does, rather than how long the runtime takes to download and start, but gives a runtime a minute, since it starts after its last download without changing the page.</remarks>
    public static Task WaitForRuntimeAsync(IPage page, string selector, string expected)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(selector);
        ArgumentException.ThrowIfNullOrWhiteSpace(expected);

        return WaitAsync(page, RuntimeState, new[] { selector, expected }, $"The page didn't show the runtime {expected} in {selector}", StartStallTimeout);
    }

    // The wait, failing once the page went stall milliseconds without changing, or didn't answer for a minute. Each reading reads the
    // state in the page on a timer, answering once it is reached, once the page went the stall window without changing, or once a few
    // seconds passed, so a page that answers none of it holds its main thread. A reading a navigation ends, or one the state's script
    // fails, is made again once. Where a description is given, it is read once the wait fails, apart from the reading, so a description
    // that can't be read leaves the wait as it is.
    private static async Task WaitAsync(IPage page, string state, object? argument, string subject, int stall, string? describe = null)
    {
        var reading = Reading(state);
        var isFailing = false;

        while (true)
        {
            JsonElement answer;

            try
            {
                answer = await ReadAsync(page, reading, [argument, stall, AnswerInterval], subject).ConfigureAwait(false);
            }
            catch (PlaywrightException) when (!isFailing && !page.IsClosed)
            {
                isFailing = true;

                continue;
            }

            isFailing = false;

            if (answer.GetProperty("isReached").GetBoolean())
            {
                return;
            }

            if (answer.TryGetProperty("isStalled", out _))
            {
                var description = describe is null ? answer.GetProperty("description").GetString() : await ReadDescriptionAsync(page, describe, argument).ConfigureAwait(false);

                throw new PageStallException($"{subject}: {description}, and the page went {stall / 1000} seconds without changing.");
            }
        }
    }

    // A reading of the page, answered once the state is reached, once the page went the stall window without changing, or once the
    // interval passed; failing once the page doesn't answer for a minute, with the stack that holds its main thread where its check
    // attached the debugger.
    private static async Task<JsonElement> ReadAsync(IPage page, string reading, object?[] arguments, string subject)
    {
        var answer = page.EvaluateAsync<JsonElement>(reading, arguments);
        _ = answer.ContinueWith(read => read.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        try
        {
            return await answer.WaitAsync(AnswerTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            var stack = await HeldThreads.DescribeAsync(page).ConfigureAwait(false) is { } held ? $"; {held}" : string.Empty;

            throw new PageStallException($"{subject}: the page didn't answer for {AnswerTimeout.TotalSeconds} seconds, its main thread held{stack}.", exception);
        }
    }

    // What a description answers of the page, or why it couldn't: its script failing, its main thread held, or the page gone.
    private static async Task<string> ReadDescriptionAsync(IPage page, string describe, object? argument)
    {
        try
        {
            return await page.EvaluateAsync<string>(describe, argument).WaitAsync(DescriptionTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return $"its description didn't answer within {DescriptionTimeout.TotalSeconds} seconds, its main thread held";
        }
        catch (PlaywrightException exception)
        {
            return $"its description couldn't be read: {exception.Message.Split('\n')[0].Trim()}";
        }
    }

    // The state a predicate reads, as an expression or a function of the argument, as Playwright's wait for a function takes it.
    private static string PredicateState(string predicate)
        => $$"""
            argument => {
                const predicate = ({{predicate}});

                return { isReached: Boolean(typeof predicate === 'function' ? predicate(argument) : predicate) };
            }
            """;

    // The reading of the state in the page.
    private static string Reading(string state)
        => $$"""
            ([argument, stall, interval]) => new Promise(resolve => {
                ({{WatchChanges}})();
                const started = performance.now();
                const read = () => {
                    const state = ({{state}});
                    const reading = typeof state === 'function' ? state(argument) : state;

                    if (reading.isReached) {
                        resolve(reading);
                    } else if (performance.now() - globalThis.formaPageChanges.at > stall) {
                        resolve({ ...reading, isStalled: true });
                    } else if (performance.now() - started > interval) {
                        resolve({ isReached: false });
                    } else {
                        setTimeout(read, 100);
                    }
                };

                read();
            })
            """;
}
