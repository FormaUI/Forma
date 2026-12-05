namespace Forma.Blazor.Browser.Tests;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

/// <summary>How each page a check still holds open answers once a wait of the check has timed out, Playwright's or one of the checks' own on a page that stopped: whether it answers a script, how many animation frames it draws, and in Chromium how much of a core its renderer runs, so the check's failure tells a page that stopped from a held script and from a check waiting on a state that never came.</summary>
/// <remarks>
/// Each page is read on its own, a script's answer beside the count of its frames. A script that answers at all answers within
/// milliseconds, so one that doesn't within <see cref="AnswerTimeout"/> stands held. The frames are those the page's own animation
/// frames count over <see cref="FrameWindow"/>, which a held main thread never runs and which Playwright's actions wait on as they wait
/// for an element to stand still. In Chromium the browser reads the renderer without the page's thread: a trace started for the page
/// names its process, and the browser's process list gives the processor time the process took while the frames were counted, so a
/// renderer busy on a held script reads apart from one that stopped drawing while idle.
/// </remarks>
internal static class PageAnswers
{
    /// <summary>How long a page may take to answer a script before it reads as held.</summary>
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long the page's animation frames are counted.</summary>
    public static readonly TimeSpan FrameWindow = TimeSpan.FromSeconds(2);

    // How long a reading of the browser's, a DevTools session, a trace or the process list, may take.
    private static readonly TimeSpan BrowserTimeout = TimeSpan.FromSeconds(5);

    // The browser runs one trace at a time, so the pages read at once take their trace in turn.
    private static readonly SemaphoreSlim Tracing = new(1, 1);

    // The trace's one category, whose start names each frame's process.
    private static readonly string[] TracedCategories = ["disabled-by-default-devtools.timeline"];

    // Counts the animation frames the page draws over the window it is given, in milliseconds, and stops counting once it has passed.
    private const string CountFrames = """
        window => new Promise(resolve => {
            let frames = 0;
            let isCounting = true;
            const count = () => {
                if (isCounting) {
                    frames++;
                    requestAnimationFrame(count);
                }
            };
            requestAnimationFrame(count);
            setTimeout(() => {
                isCounting = false;
                resolve(frames);
            }, window);
        })
        """;

    /// <summary>Reads each of <paramref name="pages"/> still open, all at once.</summary>
    /// <param name="pages">The pages the check holds open.</param>
    /// <returns>A sentence for each page read, naming the page and how it answered; a reading that fails says why.</returns>
    public static async Task<IReadOnlyList<string>> ReadAsync(IEnumerable<IPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        return await Task.WhenAll(pages.Where(page => !page.IsClosed).Distinct().Select(ReadAsync)).ConfigureAwait(false);
    }

    private static async Task<string> ReadAsync(IPage page)
    {
        var address = Uri.TryCreate(page.Url, UriKind.Absolute, out var url) && url.Scheme.StartsWith("http", StringComparison.Ordinal) ? url.PathAndQuery : page.Url;
        var answer = ReadAnswerAsync(page);
        var (frames, load) = page.Context.Browser?.BrowserType.Name == "chromium"
            ? await CountFramesBesideLoadAsync(page).ConfigureAwait(false)
            : (await CountFramesAsync(page).ConfigureAwait(false), null);
        var drawn = frames switch
        {
            null => "drew no frame",
            0 => $"drew no frame in {FrameWindow.TotalSeconds} s",
            1 => $"drew 1 frame in {FrameWindow.TotalSeconds} s",
            _ => $"drew {frames} frames in {FrameWindow.TotalSeconds} s",
        };

        return $"As the check's wait timed out, its page at {address} {await answer.ConfigureAwait(false)} and {drawn}{(load is null ? string.Empty : $"; {load}")}.";
    }

    // How long the page took to answer a script, or that it didn't within the timeout.
    private static async Task<string> ReadAnswerAsync(IPage page)
    {
        var watch = Stopwatch.StartNew();
        var answer = page.EvaluateAsync<int>("() => 0");

        try
        {
            await answer.WaitAsync(AnswerTimeout).ConfigureAwait(false);

            return $"answered a script in {watch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)} ms";
        }
        catch (TimeoutException)
        {
            Observe(answer);

            return $"didn't answer a script within {AnswerTimeout.TotalSeconds} s";
        }
        catch (PlaywrightException exception)
        {
            return $"couldn't be asked a script: {FirstLine(exception)}";
        }
    }

    // The frames the page drew over the window, or null where the count never ran, the page holding its thread or closing.
    private static async Task<int?> CountFramesAsync(IPage page)
    {
        var count = page.EvaluateAsync<int>(CountFrames, FrameWindow.TotalMilliseconds);

        try
        {
            return await count.WaitAsync(AnswerTimeout + FrameWindow).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            Observe(count);

            return null;
        }
        catch (PlaywrightException)
        {
            return null;
        }
    }

    // The frames the page drew, counted while the browser reads how much of a core the page's renderer took meanwhile, and that load or
    // why it couldn't be read.
    private static async Task<(int? Frames, string Load)> CountFramesBesideLoadAsync(IPage page)
    {
        ICDPSession? session = null;
        ICDPSession? browser = null;
        Task<int?>? counting = null;

        try
        {
            session = await page.Context.NewCDPSessionAsync(page).WaitAsync(BrowserTimeout).ConfigureAwait(false);
            browser = await page.Context.Browser!.NewBrowserCDPSessionAsync().WaitAsync(BrowserTimeout).ConfigureAwait(false);

            if (await FindProcessAsync(session).ConfigureAwait(false) is not { } process)
            {
                return (await CountFramesAsync(page).ConfigureAwait(false), "its renderer's process couldn't be found");
            }

            var before = await ReadProcessorTimeAsync(browser, process).ConfigureAwait(false);
            var watch = Stopwatch.StartNew();
            counting = CountFramesAsync(page);
            var frames = await counting.ConfigureAwait(false);
            var elapsed = watch.Elapsed;
            var after = await ReadProcessorTimeAsync(browser, process).ConfigureAwait(false);

            if (before is not { } start || after is not { } end)
            {
                return (frames, $"its renderer's process {process.ToString(CultureInfo.InvariantCulture)} wasn't among the browser's");
            }

            var percent = Math.Round((end - start) / elapsed.TotalSeconds * 100);

            return (frames, $"its renderer ran {percent.ToString(CultureInfo.InvariantCulture)}% of a core over {elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s");
        }
        catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
        {
            return (await (counting ?? CountFramesAsync(page)).ConfigureAwait(false), $"its renderer couldn't be read: {FirstLine(exception)}");
        }
        finally
        {
            await DetachAsync(session).ConfigureAwait(false);
            await DetachAsync(browser).ConfigureAwait(false);
        }
    }

    // The process of the page's main frame, as the trace a DevTools session starts names it as it begins.
    private static async Task<int?> FindProcessAsync(ICDPSession session)
    {
        var process = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.Event("Tracing.dataCollected").OnEvent += (_, data) =>
        {
            if (data is { } collected && FindMainFrameProcess(collected) is { } id)
            {
                process.TrySetResult(id);
            }
        };
        session.Event("Tracing.tracingComplete").OnEvent += (_, _) => completed.TrySetResult();

        await Tracing.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

        try
        {
            await session.SendAsync("Tracing.start", new()
            {
                ["traceConfig"] = new Dictionary<string, object> { ["includedCategories"] = TracedCategories },
                ["transferMode"] = "ReportEvents",
            }).WaitAsync(BrowserTimeout).ConfigureAwait(false);
            await session.SendAsync("Tracing.end").WaitAsync(BrowserTimeout).ConfigureAwait(false);
            await completed.Task.WaitAsync(BrowserTimeout).ConfigureAwait(false);
        }
        finally
        {
            Tracing.Release();
        }

        process.TrySetResult(null);

        return await process.Task.ConfigureAwait(false);
    }

    // The process the trace's start names for the main frame, the one with no parent, where the collected events hold the start.
    private static int? FindMainFrameProcess(JsonElement collected)
    {
        if (!collected.TryGetProperty("value", out var events) || events.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var traced in events.EnumerateArray())
        {
            if (traced.TryGetProperty("name", out var name) && name.ValueEquals("TracingStartedInBrowser")
                && traced.TryGetProperty("args", out var args) && args.TryGetProperty("data", out var data)
                && data.TryGetProperty("frames", out var frames) && frames.ValueKind == JsonValueKind.Array)
            {
                foreach (var frame in frames.EnumerateArray())
                {
                    if (!frame.TryGetProperty("parent", out _) && frame.TryGetProperty("processId", out var id) && id.TryGetInt32(out var process))
                    {
                        return process;
                    }
                }
            }
        }

        return null;
    }

    // The processor time, in seconds, the process has taken since it started, as the browser's process list reads it.
    private static async Task<double?> ReadProcessorTimeAsync(ICDPSession browser, int process)
    {
        var answer = await browser.SendAsync("SystemInfo.getProcessInfo").WaitAsync(BrowserTimeout).ConfigureAwait(false);

        if (answer is not { } list || !list.TryGetProperty("processInfo", out var processes))
        {
            return null;
        }

        foreach (var info in processes.EnumerateArray())
        {
            if (info.GetProperty("id").GetInt32() == process)
            {
                return info.GetProperty("cpuTime").GetDouble();
            }
        }

        return null;
    }

    private static async Task DetachAsync(ICDPSession? session)
    {
        if (session is null)
        {
            return;
        }

        try
        {
            await session.DetachAsync().WaitAsync(BrowserTimeout).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
        {
            // The page or the browser closed first, which ends the session with it.
        }
    }

    // Takes the failure of a call left behind once its timeout passed, which the page's close gives it.
    private static void Observe(Task call)
        => call.ContinueWith(static ended => ended.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

    private static string FirstLine(Exception exception)
        => exception.Message.Split('\n')[0].Trim();
}
