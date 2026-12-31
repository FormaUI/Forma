namespace Forma.Blazor.Browser.Tests;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>How each page a check still holds open answers once a wait of the check has timed out, Playwright's or one of the checks' own on a page that stopped: whether it answers a script, whether its document stands visible, how many animation frames it draws, in Chromium how much of a core its renderer runs, and in WebKit on Windows how much each of WebKit's processes runs, and the state of the element the wait last resolved, so the check's failure tells a page that stopped from a held script, from a check waiting on a state that never came, and from an element that never became actionable.</summary>
/// <remarks>
/// Each page is read on its own, a script's answer, which names the document's visibility, beside the count of its frames; a hidden
/// document draws no frame. A script that answers at all answers within milliseconds, so one that doesn't within
/// <see cref="AnswerTimeout"/> stands held. The frames are those the page's own animation
/// frames count over <see cref="FrameWindow"/>, which a held main thread never runs and which Playwright's actions wait on as they wait
/// for an element to stand still. In Chromium the browser reads the renderer without the page's thread: a trace started for the page
/// names its process, and the browser's process list gives the processor time the process took while the frames were counted, so a
/// renderer busy on a held script reads apart from one that stopped drawing while idle. WebKit names no page's process, so on Windows
/// the processor time each of WebKit's processes this run started took meanwhile is read from Windows, the busiest named: a web process
/// spinning on a script or a layout reads apart from processes all idle while the page draws nothing. A page that answers with its
/// document visible and draws no frame over the window is waited on for its next frame for <see cref="NextFrameTimeout"/>, so a page
/// whose frames each wait out a timeout reads apart from one whose drawing stopped: WebKit on Windows waits up to 15 seconds on the GPU
/// process for each frame it draws, and holds every frame after one whose drawing the GPU process or the UI process never acknowledged.
/// The element is the one the wait's call log last names as resolved, found again in each page by its <c>data-rid</c>, else its
/// <c>id</c>, and read as Playwright's actions wait on it, enabled, visible and still, so a target that never became actionable reads
/// apart from a browser that never answered Playwright's check of one that had.
/// </remarks>
internal static partial class PageAnswers
{
    /// <summary>How long a page may take to answer a script before it reads as held.</summary>
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long the page's animation frames are counted.</summary>
    public static readonly TimeSpan FrameWindow = TimeSpan.FromSeconds(2);

    /// <summary>How long a page that drew no frame over <see cref="FrameWindow"/> is waited on for its next frame.</summary>
    public static readonly TimeSpan NextFrameTimeout = TimeSpan.FromSeconds(20);

    // How long a reading of the browser's, a DevTools session, a trace or the process list, may take.
    private static readonly TimeSpan BrowserTimeout = TimeSpan.FromSeconds(5);

    // The names of WebKit's processes on Windows: its UI process, Playwright's build of it, and its web, GPU and network processes.
    private static readonly string[] WebKitProcesses = ["Playwright", "WebKitWebProcess", "WebKitGPUProcess", "WebKitNetworkProcess"];

    // How many of WebKit's busiest processes a reading names.
    private const int WebKitProcessCount = 4;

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

    // How many milliseconds pass until the page draws its next animation frame, or -1 where it draws none within the timeout it is given,
    // in milliseconds.
    private const string TimeNextFrame = """
        timeout => new Promise(resolve => {
            const start = performance.now();
            requestAnimationFrame(() => resolve(Math.round(performance.now() - start)));
            setTimeout(() => resolve(-1), timeout);
        })
        """;

    // The state of the element the selector it is given finds, as Playwright's actions wait on it: whether it is disabled, natively or
    // through aria-disabled, whether it stands in an inert part of the page, its visibility and its box, which element a press at its
    // center reaches, and whether its box moved between two animation frames, left unread where the page draws none within the timeout.
    private const string ReadTarget = """
        ({ selector, timeout }) => new Promise(resolve => {
            const target = document.querySelector(selector);
            if (target === null) {
                resolve({ isFound: false });
                return;
            }
            const box = target.getBoundingClientRect();
            const center = document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2);
            const state = {
                isFound: true,
                isDisabled: target.matches(':disabled'),
                isAriaDisabled: target.closest('[aria-disabled="true"]') !== null,
                isInert: target.closest('[inert]') !== null,
                visibility: getComputedStyle(target).visibility,
                box: [box.x, box.y, box.width, box.height].map(Math.round),
                reached: center === null ? null
                    : target.contains(center) ? ''
                    : center.localName + (center.id ? '#' + center.id : '') + [...center.classList].map(name => '.' + name).join(''),
            };
            const frames = setTimeout(() => resolve(state), timeout);
            requestAnimationFrame(() => requestAnimationFrame(() => {
                clearTimeout(frames);
                const next = target.getBoundingClientRect();
                state.hasMoved = next.x !== box.x || next.y !== box.y || next.width !== box.width || next.height !== box.height;
                resolve(state);
            }));
        })
        """;

    // What a call log writes before the element a locator resolved to.
    private const string ResolvedTo = "locator resolved to <";

    /// <summary>Reads each of <paramref name="pages"/> still open, all at once, with the element the wait that timed out last resolved.</summary>
    /// <param name="pages">The pages the check holds open.</param>
    /// <param name="timeout">The failure of the wait that timed out, whose call log names the element it last resolved.</param>
    /// <returns>A sentence for each page read, naming the page and how it answered, and the element's state where the call log names one; a reading that fails says why.</returns>
    public static async Task<IReadOnlyList<string>> ReadAsync(IEnumerable<IPage> pages, Exception timeout)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(timeout);

        var resolvedLine = timeout.Message.Split('\n').LastOrDefault(line => line.Contains(ResolvedTo, StringComparison.Ordinal));

        return await Task.WhenAll(pages.Where(page => !page.IsClosed).Distinct().Select(page => ReadAsync(page, resolvedLine))).ConfigureAwait(false);
    }

    private static async Task<string> ReadAsync(IPage page, string? resolvedLine)
    {
        var targetState = resolvedLine is null ? Task.FromResult(string.Empty) : ReadTargetAsync(page, resolvedLine);
        var pageState = ReadPageAsync(page);

        return $"{await pageState.ConfigureAwait(false)}{await targetState.ConfigureAwait(false)}";
    }

    private static async Task<string> ReadPageAsync(IPage page)
    {
        var address = Uri.TryCreate(page.Url, UriKind.Absolute, out var url) && url.Scheme.StartsWith("http", StringComparison.Ordinal) ? url.PathAndQuery : page.Url;
        var answer = ReadAnswerAsync(page);
        var (frames, load) = page.Context.Browser?.BrowserType.Name switch
        {
            "chromium" => await CountFramesBesideLoadAsync(page).ConfigureAwait(false),
            "webkit" when OperatingSystem.IsWindows() => await CountFramesBesideWebKitAsync(page).ConfigureAwait(false),
            _ => (await CountFramesAsync(page).ConfigureAwait(false), null),
        };
        var (answered, isHidden) = await answer.ConfigureAwait(false);
        var drawn = frames switch
        {
            null => "drew no frame",
            0 when isHidden => $"drew no frame in {FrameWindow.TotalSeconds} s",
            0 => $"drew no frame in {FrameWindow.TotalSeconds} s{await TimeNextFrameAsync(page).ConfigureAwait(false)}",
            1 => $"drew 1 frame in {FrameWindow.TotalSeconds} s",
            _ => $"drew {frames} frames in {FrameWindow.TotalSeconds} s",
        };

        return $"As the check's wait timed out, its page at {address} {answered} and {drawn}{(load is null ? string.Empty : $"; {load}")}.";
    }

    // How long the page took to answer a script and whether its document stood visible, since a hidden one draws no frame; or that it
    // didn't answer within the timeout.
    private static async Task<(string Sentence, bool IsHidden)> ReadAnswerAsync(IPage page)
    {
        var watch = Stopwatch.StartNew();
        var answer = page.EvaluateAsync<string>("() => document.visibilityState");

        try
        {
            var visibility = await answer.WaitAsync(AnswerTimeout).ConfigureAwait(false);

            return ($"answered a script in {watch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)} ms, its document {visibility}", visibility == "hidden");
        }
        catch (TimeoutException)
        {
            Observe(answer);

            return ($"didn't answer a script within {AnswerTimeout.TotalSeconds} s", false);
        }
        catch (PlaywrightException exception)
        {
            return ($"couldn't be asked a script: {FirstLine(exception)}", false);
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

    // When the page that drew no frame over the window draws its next one, as a clause of the sentence naming its frames.
    private static async Task<string> TimeNextFrameAsync(IPage page)
    {
        var timing = page.EvaluateAsync<int>(TimeNextFrame, NextFrameTimeout.TotalMilliseconds);

        try
        {
            return await timing.WaitAsync(AnswerTimeout + NextFrameTimeout).ConfigureAwait(false) switch
            {
                < 0 => $" nor in the {NextFrameTimeout.TotalSeconds} s after",
                var elapsed => $", its next frame drawn {(elapsed / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)} s later",
            };
        }
        catch (TimeoutException)
        {
            Observe(timing);

            return $", and its next frame couldn't be timed within {(AnswerTimeout + NextFrameTimeout).TotalSeconds} s";
        }
        catch (PlaywrightException exception)
        {
            return $", and its next frame couldn't be timed: {FirstLine(exception)}";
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

    // The frames the page drew, counted while Windows reads how much of a core each process of WebKit's this run started took
    // meanwhile: its UI process, which composites, and its web, GPU and network processes. WebKit names no page's process, so the
    // busiest are named, a web process spinning on a script or a layout apart from processes all idle while the page draws nothing.
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async Task<(int? Frames, string Load)> CountFramesBesideWebKitAsync(IPage page)
    {
        var before = ReadWebKitProcessorTimes();
        var watch = Stopwatch.StartNew();
        var frames = await CountFramesAsync(page).ConfigureAwait(false);
        var elapsed = watch.Elapsed.TotalSeconds;
        var loads = ReadWebKitProcessorTimes()
            .Where(after => before.ContainsKey(after.Key))
            .Select(after => (Process: after.Value.Name, Id: after.Key, Percent: Math.Round((after.Value.Time - before[after.Key].Time).TotalSeconds / elapsed * 100)))
            .OrderByDescending(load => load.Percent)
            .ToList();

        if (loads.Count == 0)
        {
            return (frames, "WebKit's processes couldn't be read");
        }

        var busiest = loads.Take(WebKitProcessCount).Select(load => $"{load.Process} {load.Id.ToString(CultureInfo.InvariantCulture)} {load.Percent.ToString(CultureInfo.InvariantCulture)}%");
        var rest = loads.Count > WebKitProcessCount ? $", {loads.Count - WebKitProcessCount} more at {loads.Skip(WebKitProcessCount).Max(load => load.Percent).ToString(CultureInfo.InvariantCulture)}% or less" : string.Empty;

        return (frames, $"WebKit's processes ran, in percent of a core over {elapsed.ToString("0.0", CultureInfo.InvariantCulture)} s: {string.Join(", ", busiest)}{rest}");
    }

    // The processor time each of WebKit's processes started under this one has taken, by its identifier.
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static Dictionary<int, (string Name, TimeSpan Time)> ReadWebKitProcessorTimes()
    {
        var times = new Dictionary<int, (string Name, TimeSpan Time)>();

        foreach (var name in WebKitProcesses)
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    try
                    {
                        if (IsStartedHere(process.Id))
                        {
                            times[process.Id] = (name, process.TotalProcessorTime);
                        }
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        // The process exited, or another user's runs it.
                    }
                }
            }
        }

        return times;
    }

    // Whether this process started the process, through the processes between them, as Playwright's driver and WebKit's UI process.
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static bool IsStartedHere(int process)
    {
        for (var (id, depth) = (process, 0); depth < 6; depth++)
        {
            if (GetParent(id) is not { } parent)
            {
                return false;
            }

            if (parent == Environment.ProcessId)
            {
                return true;
            }

            id = parent;
        }

        return false;
    }

    // The process that started the process, or null where it can't be read.
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static int? GetParent(int process)
    {
        try
        {
            using var running = Process.GetProcessById(process);

            return NativeMethods.NtQueryInformationProcess(running.Handle, 0, out var information, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.ProcessBasicInformation>(), out _) == 0
                ? (int)information.InheritedFromUniqueProcessId
                : null;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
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

    // The state of the element a call log line names, as a sentence after the page's own: the element is found again by its data-rid,
    // the runtime identity of a Forma component's root, or else by its id.
    private static async Task<string> ReadTargetAsync(IPage page, string resolvedLine)
    {
        var element = resolvedLine[(resolvedLine.IndexOf(ResolvedTo, StringComparison.Ordinal) + ResolvedTo.Length - 1)..].Trim();
        var attributes = ElementAttribute().Matches(element).ToLookup(match => match.Groups["name"].Value, match => match.Groups["value"].Value);
        var selector = attributes["data-rid"].Select(value => $"[data-rid=\"{value}\"]")
            .Concat(attributes["id"].Select(value => $"[id=\"{value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"]"))
            .FirstOrDefault();

        if (selector is null)
        {
            return " The element the wait last resolved carried neither a data-rid nor an id to find it by.";
        }

        var reading = page.EvaluateAsync<JsonElement>(ReadTarget, new { selector, timeout = FrameWindow.TotalMilliseconds });

        try
        {
            var state = await reading.WaitAsync(AnswerTimeout + FrameWindow).ConfigureAwait(false);

            return $" The element the wait last resolved, {selector}, {DescribeTarget(state)}.";
        }
        catch (TimeoutException)
        {
            Observe(reading);

            return $" The element the wait last resolved, {selector}, couldn't be read within {(AnswerTimeout + FrameWindow).TotalSeconds} s.";
        }
        catch (PlaywrightException exception)
        {
            return $" The element the wait last resolved, {selector}, couldn't be read: {FirstLine(exception)}.";
        }
    }

    private static string DescribeTarget(JsonElement state)
    {
        if (!state.GetProperty("isFound").GetBoolean())
        {
            return "wasn't in the page";
        }

        var box = state.GetProperty("box").EnumerateArray().Select(side => side.GetDouble().ToString(CultureInfo.InvariantCulture)).ToArray();
        var visibility = state.GetProperty("visibility").GetString();
        string?[] parts =
        [
            state.GetProperty("isDisabled").GetBoolean() ? "disabled"
                : state.GetProperty("isAriaDisabled").GetBoolean() ? "disabled through aria-disabled"
                : "enabled",
            state.GetProperty("isInert").GetBoolean() ? "inside an inert part of the page" : null,
            visibility == "visible" ? "visible" : $"of visibility {visibility}",
            $"{box[2]} by {box[3]} px at {box[0]}, {box[1]}",
            state.GetProperty("reached").GetString() switch
            {
                null => "its center outside the viewport",
                "" => "a press at its center reaching it",
                var reached => $"a press at its center reaching {reached}",
            },
            state.TryGetProperty("hasMoved", out var hasMoved)
                ? hasMoved.GetBoolean() ? "moving between two frames" : "still over two frames"
                : $"the page drawing no two frames within {FrameWindow.TotalSeconds} s",
        ];
        var described = parts.OfType<string>().ToArray();

        return $"was {string.Join(", ", described[..^1])} and {described[^1]}";
    }

    // An attribute of an element as a call log writes it, its name and its value.
    [GeneratedRegex(@"\s(?<name>[\w-]+)=""(?<value>[^""]*)""")]
    private static partial Regex ElementAttribute();

    // Takes the failure of a call left behind once its timeout passed, which the page's close gives it.
    private static void Observe(Task call)
        => call.ContinueWith(static ended => ended.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

    private static string FirstLine(Exception exception)
        => exception.Message.Split('\n')[0].Trim();
}
