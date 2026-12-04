namespace Forma.Tests.Hosts;

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

using Forma.Tests.Shared;

using Microsoft.Playwright;

using Xunit;

/// <summary>A Blazor Hybrid application started from its publish with WebView2's DevTools port open, and the browser connection a check drives its web views through.</summary>
/// <remarks>An application is published on Windows, the one platform WebView2 runs on; each check starts an application of its own, so no check sees another's culture, and every web view shares one browser process and one data folder of the check's. Its browser opens its DevTools on a port the system chooses as it starts listening and writes in the data folder, so no other process can take the port first, unless a policy fixes the port for every start of the application. An application whose port a policy fixes stops once its browser has let go of the port, so the next start finds it free; a start that fails stops what it started the same way.</remarks>
public sealed class WebViewApplication : IAsyncDisposable
{
    /// <summary>How long a web view's page may take to answer a question asked of it before it counts as not answering.</summary>
    public static readonly TimeSpan PageAnswerTimeout = TimeSpan.FromSeconds(10);

    private readonly HostProcess _process;
    private readonly IPlaywright _playwright;
    private readonly PageTracker _pageTracker;
    private readonly TempDirectory _dataFolder;
    private readonly int? _policyPort;
    private int _isDisposed;

    private WebViewApplication(HostProcess process, IPlaywright playwright, IBrowser browser, PageTracker pageTracker, TempDirectory dataFolder, int? policyPort, string folder)
    {
        _process = process;
        _playwright = playwright;
        _pageTracker = pageTracker;
        _dataFolder = dataFolder;
        _policyPort = policyPort;
        Browser = browser;
        Folder = folder;
    }

    /// <summary>The application's process.</summary>
    public int ProcessId
        => _process.Id;

    /// <summary>Whether the application's process has exited.</summary>
    public bool HasExited
        => _process.HasExited;

    /// <summary>Whether the application has stopped: its process exited, or its browser, which every web view is a page of, disconnected.</summary>
    public bool HasStopped
        => _process.HasExited || !Browser.IsConnected;

    /// <summary>The browser every web view is a page of.</summary>
    public IBrowser Browser { get; }

    /// <summary>The folder the application was published to.</summary>
    public string Folder { get; }

    /// <summary>The last of what the application wrote, its log among it, a line apiece.</summary>
    /// <param name="count">How many lines to give at most.</param>
    /// <returns>The lines, the newest last.</returns>
    public string GetOutput(int count)
        => _process.GetOutput(count);

    /// <summary>Starts the application <paramref name="name"/> names from its publish in <paramref name="folder"/>, skipping the check where WebView2 can't run.</summary>
    /// <param name="folder">The folder the application was published to.</param>
    /// <param name="name">The application's name, its executable's without the extension.</param>
    /// <param name="environment">The environment variables the application starts with beside its own, by name.</param>
    /// <returns>The application, its first web view opening.</returns>
    public static async Task<WebViewApplication> StartAsync(string folder, string name, IReadOnlyDictionary<string, string>? environment = null)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "WebView2 runs on Windows alone, so the web view's checks run in the Windows gate.");

        folder = Path.GetFullPath(folder);

        if (!Directory.Exists(folder))
        {
            throw new InvalidOperationException($"{folder} holds no publish; the gate's browser step publishes it first.");
        }

        var start = new ProcessStartInfo(Path.Combine(folder, $"{name}.exe")) { WorkingDirectory = folder };

        // Where the machine's WebView2 policy names the application's DevTools port, the variables stay unset, since WebView2 reads the
        // policy only where none is set; elsewhere the browser listens on a port the system chooses.
        var policyPort = GetPolicyPort(name);
        var dataFolder = new TempDirectory("forma-webview-");

        if (policyPort is null)
        {
            start.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = "--remote-debugging-port=0";
            start.Environment["WEBVIEW2_USER_DATA_FOLDER"] = dataFolder.Root;
        }

        foreach (var (variable, value) in environment ?? new Dictionary<string, string>())
        {
            start.Environment[variable] = value;
        }

        HostProcess? process = null;
        IPlaywright? playwright = null;

        try
        {
            // What the host writes, its WebView2 runtime and each web view's initialization among it, read as it writes.
            process = HostProcess.Start(start, name);
            var port = policyPort ?? await WaitForDevToolsPortAsync(process, dataFolder.Root).ConfigureAwait(false);
            var endpoint = new Uri($"http://127.0.0.1:{port}/");
            await WaitForDevToolsAsync(process, endpoint, dataFolder.Root).ConfigureAwait(false);
            playwright = await Playwright.CreateAsync().ConfigureAwait(false);
            var browser = await playwright.Chromium.ConnectOverCDPAsync(endpoint.ToString()).ConfigureAwait(false);
            var pageTracker = await PageTracker.StartAsync(browser).ConfigureAwait(false);

            return new WebViewApplication(process, playwright, browser, pageTracker, dataFolder, policyPort, folder);
        }
        catch (Exception startFailure)
        {
            try
            {
                await StopAsync(playwright, process, policyPort, dataFolder).ConfigureAwait(false);
            }
            catch (Exception stopFailure)
            {
                throw new AggregateException(startFailure, stopFailure);
            }

            throw;
        }
    }

    /// <summary>Finds the page of the web view <paramref name="predicate"/> picks, once one is there, asking each page again as web views open and load.</summary>
    /// <param name="predicate">Whether a page is the web view's, asked of a page that may still be loading or may close meanwhile.</param>
    /// <param name="description">What the web view does, which a failure to find it names it by, as <c>named A rendered interactively</c>.</param>
    /// <param name="timeout">How long to look.</param>
    /// <returns>The web view's page.</returns>
    /// <exception cref="TimeoutException">No page was the web view's within <paramref name="timeout"/>.</exception>
    /// <remarks>A page that doesn't answer within <see cref="PageAnswerTimeout"/>, as one whose script never yields, counts as not the web view's, so it holds up the search for no other.</remarks>
    public async Task<IPage> FindWebViewAsync(Func<IPage, Task<bool>> predicate, string description, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            foreach (var page in _pageTracker.Pages)
            {
                try
                {
                    if (await predicate(page).WaitAsync(PageAnswerTimeout).ConfigureAwait(false))
                    {
                        return page;
                    }
                }
                catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
                {
                    // A page still loading, one that closed meanwhile, or one that doesn't answer; the next pass asks again.
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100)).ConfigureAwait(false);
        }

        throw new TimeoutException($"No web view {description} within {timeout.TotalSeconds} seconds.{_process.DescribeOutput()}");
    }

    /// <summary>Finds the page of a web view other than <paramref name="knownPages"/>, once <paramref name="runtime"/> on it reads that it renders interactively.</summary>
    /// <param name="knownPages">The web views' pages already found.</param>
    /// <param name="runtime">The selector of the element the page shows its runtime in.</param>
    /// <returns>The web view's page.</returns>
    public Task<IPage> GetOtherWebViewAsync(IReadOnlyCollection<IPage> knownPages, string runtime)
    {
        ArgumentNullException.ThrowIfNull(knownPages);

        return FindWebViewAsync(
            async page => !knownPages.Contains(page) && await page.EvaluateAsync<string?>("selector => document.querySelector(selector)?.textContent ?? null", runtime).ConfigureAwait(false) == "WebView True",
            "other than those found rendered interactively",
            TimeSpan.FromMinutes(1));
    }

    /// <summary>Waits a minute at most for the application's process to exit.</summary>
    /// <returns>A task that completes once it exited.</returns>
    public Task WaitForExitAsync()
        => _process.WaitForExitAsync(TimeSpan.FromMinutes(1));

    /// <inheritdoc />
    /// <remarks>The application stops once, however many times it is disposed, as a check's limit and the check's own end may each dispose it.</remarks>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1)
        {
            return;
        }

        try
        {
            if (Browser.IsConnected)
            {
                await Browser.CloseAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            await StopAsync(_playwright, _process, _policyPort, _dataFolder).ConfigureAwait(false);
        }
    }

    // Takes back what a start made, each part however the one before it ends: the driver, the application with every process it
    // started, the DevTools port a policy fixes for every start, which its browser holds until it has ended, and the data folder.
    private static async Task StopAsync(IPlaywright? playwright, HostProcess? process, int? policyPort, TempDirectory dataFolder)
    {
        try
        {
            playwright?.Dispose();
        }
        finally
        {
            try
            {
                if (process is not null)
                {
                    await process.DisposeAsync().ConfigureAwait(false);
                    if (policyPort is { } port)
                    {
                        await WaitForPortReleaseAsync(port).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                dataFolder.Dispose();
            }
        }
    }

    // The DevTools port a WebView2 policy names for the application, from FORMA_WEBVIEW_POLICY_PORTS, as name=port pairs separated by ';'.
    private static int? GetPolicyPort(string name)
        => (Environment.GetEnvironmentVariable("FORMA_WEBVIEW_POLICY_PORTS") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(pair => pair.Split('=', 2))
            .Where(pair => pair.Length == 2 && pair[0] == name && int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out _))
            .Select(pair => (int?)int.Parse(pair[1], CultureInfo.InvariantCulture))
            .FirstOrDefault();

    // The browser process holds the DevTools port a policy fixes until it has ended, which a stopped application's browser can take a while
    // to; a port still held a minute later fails naming what holds it.
    private static async Task WaitForPortReleaseAsync(int port)
    {
        var deadline = DateTime.UtcNow.AddMinutes(1);

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();

                return;
            }
            catch (SocketException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
            }
        }

        throw new TimeoutException($"The DevTools port {port} a policy fixes was still held a minute after its application stopped: {await DescribePortAsync(port).ConfigureAwait(false)}");
    }

    // What holds a port of this machine: each connection on it, its state and the process it belongs to, as the system lists them.
    private static async Task<string> DescribePortAsync(int port)
    {
        var query = new ProcessStartInfo("pwsh", ["-NoProfile", "-Command", $"@(Get-NetTCPConnection -LocalPort {port} -ErrorAction SilentlyContinue | ForEach-Object {{ \"$($_.State) with $($_.RemoteAddress):$($_.RemotePort), held by $(if ($_.OwningProcess) {{ \"$((Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName) $($_.OwningProcess)\" }} else {{ 'no process, the system ending it' }})\" }}) -join '; '"])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        using var describeProcess = Process.Start(query);

        if (describeProcess is null)
        {
            return "what holds it couldn't be asked.";
        }

        var connections = (await describeProcess.StandardOutput.ReadToEndAsync().ConfigureAwait(false)).Trim();
        await describeProcess.WaitForExitAsync().ConfigureAwait(false);

        return connections.Length == 0 ? "the system lists no connection on it." : $"{connections}.";
    }

    // The command line of the browser process WebView2 started for the data folder, which names the arguments it took, or of every
    // WebView2 browser process where none is the data folder's.
    private static async Task<string> DescribeBrowserAsync(string dataFolder)
    {
        var query = new ProcessStartInfo("pwsh", ["-NoProfile", "-Command", $"$browsers = Get-CimInstance Win32_Process -Filter \"Name='msedgewebview2.exe'\" | Where-Object {{ $_.CommandLine -notlike '*--type=*' }}; $own = $browsers | Where-Object {{ $_.CommandLine -like '*{dataFolder}*' }}; if ($own) {{ $own.CommandLine }} elseif ($browsers) {{ 'None for its data folder; every WebView2 browser process:'; $browsers.CommandLine }}"])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        using var describeProcess = Process.Start(query);

        if (describeProcess is null)
        {
            return string.Empty;
        }

        var commandLine = await describeProcess.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        await describeProcess.WaitForExitAsync().ConfigureAwait(false);

        return commandLine.Length == 0 ? " WebView2 runs no browser process at all." : $" WebView2's browser process started as:{Environment.NewLine}{commandLine.Trim()}";
    }

    // WebView2's browser writes the DevTools port it chose on the first line of DevToolsActivePort in its data folder once it listens
    // there, which a browser that never starts never writes.
    private static async Task<int> WaitForDevToolsPortAsync(HostProcess process, string dataFolder)
    {
        var activePort = Path.Combine(dataFolder, "EBWebView", "DevToolsActivePort");
        var deadline = DateTime.UtcNow.AddMinutes(1);

        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"{process.Name} exited before its browser opened its DevTools.{process.DescribeOutput()}");
            }

            if (TryReadPort(activePort) is { } port)
            {
                return port;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
        }

        throw new TimeoutException($"{process.Name}'s browser wrote no DevTools port within a minute.{process.DescribeOutput()}{await DescribeBrowserAsync(dataFolder).ConfigureAwait(false)}");
    }

    // The port DevToolsActivePort names on its first line, once the browser has written it.
    private static int? TryReadPort(string activePort)
    {
        try
        {
            return File.Exists(activePort) && int.TryParse(File.ReadLines(activePort).FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                ? port
                : null;
        }
        catch (IOException)
        {
            // The browser is writing it still; the next read finds it written.
            return null;
        }
    }

    // A DevTools port that never answers fails with what the host wrote and the browser process WebView2 started, which names the
    // arguments it took.
    private static async Task WaitForDevToolsAsync(HostProcess process, Uri endpoint, string dataFolder)
    {
        try
        {
            await process.WaitForAnswerAsync(new Uri(endpoint, "json/version")).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"{exception.Message}{await DescribeBrowserAsync(dataFolder).ConfigureAwait(false)}", exception);
        }
    }
}
