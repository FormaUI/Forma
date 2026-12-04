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
    /// the state names. It reads the state in the page, since an assertion that finds it not yet reached describes the element it
    /// reads, hundreds of items on such a page, and holds the page from drawing what it waits for.
    /// </remarks>
    public static Task WaitForAsync(IPage page, string state, object? argument, string subject)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        return WaitAsync(page, state, argument, subject, StallTimeout);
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

    // The wait, failing once the page went stall milliseconds without changing.
    private static async Task WaitAsync(IPage page, string state, object? argument, string subject, int stall)
    {
        await page.EvaluateAsync(WatchChanges).ConfigureAwait(false);
        var reached = await page.WaitForFunctionAsync(
            $$"""
            ([argument, stall]) => {
                const reading = ({{state}})(argument);

                return reading.isReached || performance.now() - globalThis.formaPageChanges.at > stall ? reading : false;
            }
            """,
            new[] { argument, stall },
            new() { Timeout = 0 }).ConfigureAwait(false);
        var reading = await reached.JsonValueAsync<JsonElement>().ConfigureAwait(false);

        if (!reading.GetProperty("isReached").GetBoolean())
        {
            throw new TimeoutException($"{subject}: {reading.GetProperty("description").GetString()}, and the page went {stall / 1000} seconds without changing.");
        }
    }
}
