namespace Forma.Blazor.Browser.Tests;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

/// <summary>The hold an early run keeps on a page's Forma scripts: each one the page requests once its runtime starts connecting waits until half a second after the page takes its first press, key or input, or two seconds after the page becomes interactive where it takes none.</summary>
/// <remarks>Blazor starts only once Forma's JavaScript initializers and what they import have loaded, the Server's before its circuit connects and WebAssembly's as its runtime loads, so an initializer passes, and so does each script it imports, directly or through the scripts it imports, read from each one's text as it passes. What's held is what a component imports as it attaches, the input router's, the DOM watcher's and engine's and its own. The page reports its first input from the capture phase of the window's listeners, ahead of any of its own. Once released, each script held goes on and then the page's scripts go unrouted, so the modules they import load as in a plain run. As the page closes, the hold writes to the check's output when it took the page's first input, when it released the scripts and which were still loading.</remarks>
public sealed partial class ScriptHold
{
    // Reports the page's first press, key or input to the hold, ahead of every listener of the page's own.
    private const string ReportFirstInput = """
        for (const type of ['pointerdown', 'mousedown', 'click', 'keydown', 'beforeinput', 'input', 'touchstart']) {
            addEventListener(type, () => globalThis.formaTookInput?.(), { capture: true, once: true });
        }
        """;

    // How long the scripts stay held once the page takes its first input, so a word typed and the key after it land first.
    private static readonly TimeSpan InputGrace = TimeSpan.FromMilliseconds(500);

    // How long the scripts stay held once the page becomes interactive, where the check takes no input.
    private static readonly TimeSpan IdleGrace = TimeSpan.FromSeconds(2);

    private static readonly ConditionalWeakTable<IPage, ScriptHold> Holds = [];

    private readonly IPage _page;
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentDictionary<string, bool> _startScripts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Task, bool> _routings = new();
    private readonly ConcurrentDictionary<IRequest, long> _loadingScripts = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _isConnecting;
    private int _hasTakenInput;
    private long _firstInputAt = -1;
    private long _releasedAt = -1;

    private ScriptHold(IPage page)
    {
        _page = page;
    }

    /// <summary>Whether <paramref name="page"/> is an early run's, its Forma scripts held as its runtime connects.</summary>
    /// <param name="page">The page.</param>
    /// <returns>True where the page carries a hold.</returns>
    public static bool IsInstalled(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return Holds.TryGetValue(page, out _);
    }

    /// <summary>Whether <paramref name="page"/>'s Forma scripts are held.</summary>
    /// <param name="page">The page.</param>
    /// <returns>True while the page's runtime is connecting and its scripts aren't released.</returns>
    public static bool IsHolding(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return Holds.TryGetValue(page, out var hold) && Volatile.Read(ref hold._isConnecting) == 1 && !hold._released.Task.IsCompleted;
    }

    /// <summary>Holds the Forma scripts <paramref name="page"/> requests once its runtime starts connecting.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <returns>The hold.</returns>
    public static async Task<ScriptHold> InstallAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var hold = new ScriptHold(page);
        var output = TestContext.Current.TestOutputHelper;
        Holds.Add(page, hold);
        page.Request += (_, request) =>
        {
            if (IsRuntimeConnecting(request.Url))
            {
                Interlocked.Exchange(ref hold._isConnecting, 1);
            }

            if (FormaScript().IsMatch(request.Url))
            {
                hold._loadingScripts[request] = hold._clock.ElapsedMilliseconds;
            }
        };
        page.RequestFinished += (_, request) => hold._loadingScripts.TryRemove(request, out long _);
        page.RequestFailed += (_, request) => hold._loadingScripts.TryRemove(request, out long _);
        page.Close += (_, _) => hold.Report(output);
        await page.ExposeFunctionAsync("formaTookInput", hold.TakeInput).ConfigureAwait(false);
        await page.AddInitScriptAsync(ReportFirstInput).ConfigureAwait(false);
        await page.RouteAsync(FormaScript(), hold.RouteTrackedAsync).ConfigureAwait(false);

        return hold;
    }

    /// <summary>Releases the held scripts two seconds from now, unless the page takes an input first, which releases them half a second after it.</summary>
    public void ReleaseWhenIdle()
        => _ = ReleaseWhenIdleAsync();

    // Whether an address is the Server's circuit negotiating or WebAssembly's runtime loading, the runtime starting to connect.
    private static bool IsRuntimeConnecting(string address)
        => address.Contains("/_blazor/negotiate", StringComparison.Ordinal) || address.Contains("/_framework/dotnet.", StringComparison.Ordinal);

    // A script's address without its query or the fingerprint a published host's import map adds to its name, as Tooltip.sb76ur18xe.js.
    private static string GetScriptAddress(string address)
        => Fingerprint().Replace(new Uri(address).GetLeftPart(UriPartial.Path), string.Empty);

    // A script's routing is kept until it ends, so the release lets every script held go on before the route goes.
    private async Task RouteTrackedAsync(IRoute route)
    {
        var routing = RouteAsync(route);
        _routings.TryAdd(routing, true);

        try
        {
            await routing.ConfigureAwait(false);
        }
        finally
        {
            _routings.TryRemove(routing, out _);
        }
    }

    // A script an initializer imports, directly or through another, passes, read for the scripts it imports in turn; any other waits
    // while the hold holds it.
    private async Task RouteAsync(IRoute route)
    {
        var address = GetScriptAddress(route.Request.Url);

        if (address.EndsWith(".lib.module.js", StringComparison.Ordinal) || _startScripts.ContainsKey(address))
        {
            var response = await route.FetchAsync().ConfigureAwait(false);
            var text = await response.TextAsync().ConfigureAwait(false);

            foreach (Match import in ImportedScript().Matches(text))
            {
                _startScripts.TryAdd(GetScriptAddress(new Uri(new Uri(address), import.Groups["path"].Value).AbsoluteUri), true);
            }

            await route.FulfillAsync(new() { Response = response }).ConfigureAwait(false);

            return;
        }

        if (Volatile.Read(ref _isConnecting) == 1)
        {
            await _released.Task.ConfigureAwait(false);
        }

        await route.FallbackAsync().ConfigureAwait(false);
    }

    private void TakeInput()
    {
        if (Interlocked.Exchange(ref _hasTakenInput, 1) == 0)
        {
            Interlocked.Exchange(ref _firstInputAt, _clock.ElapsedMilliseconds);
            _ = ReleaseAfterAsync(InputGrace);
        }
    }

    private async Task ReleaseWhenIdleAsync()
    {
        await Task.Delay(IdleGrace).ConfigureAwait(false);

        if (Volatile.Read(ref _hasTakenInput) == 0)
        {
            await ReleaseAsync().ConfigureAwait(false);
        }
    }

    private async Task ReleaseAfterAsync(TimeSpan delay)
    {
        await Task.Delay(delay).ConfigureAwait(false);
        await ReleaseAsync().ConfigureAwait(false);
    }

    // The scripts held go on, and once each has, every script requested after them goes unrouted, the page closing meanwhile ending
    // nothing; a route taken away while a script held still waits on it would leave that script unanswered.
    private async Task ReleaseAsync()
    {
        if (!_released.TrySetResult())
        {
            return;
        }

        Interlocked.Exchange(ref _releasedAt, _clock.ElapsedMilliseconds);
        await Task.WhenAll(_routings.Keys).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        try
        {
            await _page.UnrouteAsync(FormaScript()).ConfigureAwait(false);
        }
        catch (PlaywrightException) when (_page.IsClosed)
        {
        }
    }

    // When the hold took the page's first input and released its scripts, and which of them were still loading, since the page opened.
    private void Report(ITestOutputHelper? output)
    {
        var firstInputAt = Interlocked.Read(ref _firstInputAt);
        var releasedAt = Interlocked.Read(ref _releasedAt);
        var loading = _loadingScripts.OrderBy(script => script.Value).Select(script => $"{new Uri(script.Key.Url).Segments[^1]} from {script.Value} ms").ToList();
        var report = $"The hold took the page's first input {(firstInputAt < 0 ? "at no time" : $"at {firstInputAt} ms")} and released its scripts {(releasedAt < 0 ? "at no time" : $"at {releasedAt} ms")}; as the page closed {(loading.Count == 0 ? "no Forma script was still loading" : $"these were still loading: {string.Join(", ", loading)}")}.";

        try
        {
            output?.WriteLine(report);
        }
        catch (InvalidOperationException)
        {
            // The check has ended, and its output with it.
        }
    }

    // A script of Forma's, served under _content/forma/ or under its assembly's name, which the browser matches without asking the
    // check, so every other request the page makes goes on unrouted.
    [GeneratedRegex(@"/_content/(?:forma/|Forma\.)[^?#]*\.m?js(?:[?#]|$)")]
    private static partial Regex FormaScript();

    // The fingerprint a published host's import map adds to a script's name, ahead of its extension.
    [GeneratedRegex(@"\.[0-9a-z]{10}(?=\.m?js$)")]
    private static partial Regex Fingerprint();

    // A relative module a script imports or exports from, statically or as a dynamic import of a literal path.
    [GeneratedRegex("""(?:\bimport|\bexport)\s*(?:\(\s*|[^'";]*?\bfrom\s*)?['"](?<path>\.{1,2}/[^'"]+)['"]""")]
    private static partial Regex ImportedScript();
}
