namespace Forma.Tests.Hosts;

using System.Runtime.CompilerServices;
using System.Text.Json;

using Microsoft.Playwright;

/// <summary>The debugger a check attaches to its Chromium page, so a wait that finds the page's main thread held names the stack holding it.</summary>
/// <remarks>
/// The DevTools protocol reaches a page's own domains on its main thread, which a held thread never gives it, all but a few commands
/// the browser interrupts a running script for, the debugger's pause among them; the debugger is enabled before the thread is held,
/// as the page opens. An enabled debugger has V8 run WebAssembly in its debugging tier, so a check opts in where a held thread is what
/// it has to explain.
/// </remarks>
public static class HeldThreads
{
    // How long a DevTools command, or the pause it asks for, may take.
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);

    // How many of the held stack's frames a failure names, the innermost first.
    private const int FrameCount = 8;

    // The debugger attached to each page that opted in.
    private static readonly ConditionalWeakTable<IPage, Debugger> Debuggers = new();

    /// <summary>Attaches the debugger to <paramref name="page"/>, where it runs in Chromium, for as long as the page lives.</summary>
    /// <param name="page">The page, before it holds its main thread, as it opens.</param>
    /// <returns>A task that completes once the debugger is enabled, or at once in another engine.</returns>
    public static async Task WatchAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (page.Context.Browser?.BrowserType.Name != "chromium")
        {
            return;
        }

        var session = await page.Context.NewCDPSessionAsync(page).ConfigureAwait(false);
        var debugger = new Debugger(session);
        await session.SendAsync("Debugger.enable").ConfigureAwait(false);
        Debuggers.AddOrUpdate(page, debugger);
    }

    /// <summary>Pauses <paramref name="page"/>'s held main thread once, where its check attached the debugger, and resumes it.</summary>
    /// <param name="page">The page whose main thread is held.</param>
    /// <returns>The held stack's innermost frames, why the debugger couldn't pause it, or null where the page has no debugger.</returns>
    internal static async Task<string?> DescribeAsync(IPage page)
        => Debuggers.TryGetValue(page, out var debugger) ? await debugger.PauseAsync().ConfigureAwait(false) : null;

    // One page's debugger, and the pause it reports.
    private sealed class Debugger
    {
        private readonly ICDPSession _session;
        private readonly TaskCompletionSource<JsonElement> _paused = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Debugger(ICDPSession session)
        {
            _session = session;
            session.Event("Debugger.paused").OnEvent += (_, paused) =>
            {
                if (paused is { } data)
                {
                    _paused.TrySetResult(data.Clone());
                }
            };
        }

        // Pauses the thread where it runs, reads its stack and lets it go on; the pause answers once the thread has stopped.
        public async Task<string> PauseAsync()
        {
            try
            {
                var pause = _session.SendAsync("Debugger.pause");
                var paused = await _paused.Task.WaitAsync(CommandTimeout).ConfigureAwait(false);
                await _session.SendAsync("Debugger.resume").WaitAsync(CommandTimeout).ConfigureAwait(false);
                await pause.WaitAsync(CommandTimeout).ConfigureAwait(false);

                return $"the debugger paused it in {DescribeStack(paused)}";
            }
            catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
            {
                return $"the debugger couldn't pause it: {exception.Message}";
            }
        }

        // The stack's innermost frames, each its function and where it stands.
        private static string DescribeStack(JsonElement paused)
        {
            var frames = paused.GetProperty("callFrames").EnumerateArray().Take(FrameCount).Select(frame =>
            {
                var name = frame.GetProperty("functionName").GetString() is { Length: > 0 } functionName ? functionName : "(anonymous)";
                var url = frame.TryGetProperty("url", out var address) ? address.GetString() : null;
                var line = frame.GetProperty("location").GetProperty("lineNumber").GetInt32() + 1;

                return string.IsNullOrEmpty(url) ? $"{name}:{line}" : $"{name} ({url}:{line})";
            }).ToList();

            return frames.Count == 0 ? "no frame" : string.Join(" < ", frames);
        }
    }
}
