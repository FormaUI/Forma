namespace Forma.Blazor.Browser.Tests;

using System.Text.Json;

/// <summary>The hold a check keeps on the timers one of a page's scripts sets to wait out a delay of its own, as the tooltip's wait for the pointer to rest: each such timer waits in the page until the check runs it, as the delay passing would, or forever where the check never does.</summary>
/// <remarks>The page wraps <c>setTimeout</c> and <c>clearTimeout</c> before any script of its own runs, so a timer of a delay set by a function of the script named, the first function of the call that comes from an address, is held, and one cleared is let go; every other timer, the runtime's own, Blazor's and those a held script sets through another script, goes on in the browser's time.</remarks>
public static class TimerHold
{
    // Wraps the page's timers, holding those of a delay that the script whose address matches the pattern sets itself.
    private const string HoldingTimers = """
        (scriptPattern => {
            const script = new RegExp(scriptPattern);
            const setTimeout = globalThis.setTimeout;
            const clearTimeout = globalThis.clearTimeout;
            const held = new Map();
            let nextId = -1;
            const isSetByScript = () => script.test(new Error().stack.split('\n').find(line => /(?:https?|file):\/\//.test(line)) ?? '');
            globalThis.setTimeout = function (callback, delay, ...args) {
                if (typeof callback !== 'function' || !(Number(delay) > 0) || !isSetByScript()) {
                    return setTimeout.call(this, callback, delay, ...args);
                }

                const id = nextId--;
                held.set(id, { callback, args, dueAt: performance.now() + Number(delay) });

                return id;
            };
            globalThis.clearTimeout = function (id) {
                if (!held.delete(id)) {
                    clearTimeout.call(this, id);
                }
            };
            globalThis.formaRunHeldTimers = () => {
                const due = [...held.values()].sort((first, second) => first.dueAt - second.dueAt);
                held.clear();

                for (const { callback, args } of due) {
                    callback(...args);
                }

                return due.length;
            };
        })
        """;

    /// <summary>Holds every timer of a delay the script <paramref name="script"/> names sets on <paramref name="page"/>, from the page's start until the check runs it through <see cref="RunAsync"/>.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <param name="script">The script's name without its extension, as <c>Tooltip</c>, which a published host's fingerprint follows.</param>
    /// <returns>A task that completes once the page holds the timers.</returns>
    public static Task InstallAsync(IPage page, string script)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(script);

        return page.AddInitScriptAsync($"{HoldingTimers}({JsonSerializer.Serialize($"/{script}(?:\\.[0-9a-z]+)?\\.js(?:[?#]|:\\d)")});");
    }

    /// <summary>Runs the timers <paramref name="page"/> holds, in the order they come due, as their delays passing would, failing where it holds none.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once each timer held has run.</returns>
    public static async Task RunAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var run = await page.EvaluateAsync<int>("() => globalThis.formaRunHeldTimers()").ConfigureAwait(false);
        Assert.True(run > 0, "The page held no timer to run: the script set none, or cleared each it set.");
    }
}
