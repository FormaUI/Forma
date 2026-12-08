namespace Forma.Tests.Hosts;

using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

using Forma.Tests.Shared;

using Microsoft.Playwright;

using Xunit;

/// <summary>A Blazor Hybrid application started from its publish with WebView2's DevTools port open, and the browser connection a check drives its web views through.</summary>
/// <remarks>An application is published on Windows, the one platform WebView2 runs on; each check starts an application of its own, so no check sees another's culture, and every web view shares one browser process and one data folder of the check's. Its browser opens its DevTools on a port it chooses as it starts listening and writes in its data folder, so no other process can take the port first. Where a WebView2 policy supplies the application's browser arguments instead, as CI's does, which WebView2 reads only where no variable is set, the browser keeps the data folder the application's own default names, which its command line gives; the application clears it once it stops, so the next start finds none of what this one kept. A start that fails stops what it started the same way.</remarks>
public sealed partial class WebViewApplication : IAsyncDisposable
{
    /// <summary>How long a web view's page may take to answer a question asked of it before it counts as not answering.</summary>
    public static readonly TimeSpan PageAnswerTimeout = TimeSpan.FromSeconds(10);

    // What a web view's page shows: the name the check host gives it and the runtime rendering it, where the page shows them.
    private const string DescribeWebView = "() => `the web view ${document.querySelector('#web-view')?.textContent ?? 'unnamed'}, its runtime ${document.querySelector('#runtime, .runtime')?.textContent ?? 'not shown'}`";

    private readonly HostProcess _process;
    private readonly IPlaywright _playwright;
    private readonly PageTracker _pageTracker;
    private readonly TempDirectory _dataFolder;
    private readonly string? _policyDataFolder;
    private int _isDisposed;

    private WebViewApplication(HostProcess process, IPlaywright playwright, IBrowser browser, PageTracker pageTracker, TempDirectory dataFolder, string? policyDataFolder, string folder)
    {
        _process = process;
        _playwright = playwright;
        _pageTracker = pageTracker;
        _dataFolder = dataFolder;
        _policyDataFolder = policyDataFolder;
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

    /// <summary>How many lines the application has written.</summary>
    public int LineCount
        => _process.LineCount;

    /// <summary>The lines the application wrote after its first <paramref name="lineCount"/>.</summary>
    /// <param name="lineCount">How many of the first lines to pass over, a <see cref="LineCount"/> read before.</param>
    /// <returns>The lines, the newest last.</returns>
    public IReadOnlyList<string> GetLinesAfter(int lineCount)
        => _process.GetLinesAfter(lineCount);

    /// <summary>Starts the application <paramref name="name"/> names from its publish in <paramref name="folder"/>, skipping the check where WebView2 can't run.</summary>
    /// <param name="folder">The folder the application was published to.</param>
    /// <param name="name">The application's name, its executable's without the extension.</param>
    /// <param name="environment">The environment variables the application starts with beside its own, by name.</param>
    /// <param name="cancellationToken">The token that ends the start, which stops what it started.</param>
    /// <returns>The application, its first web view opening.</returns>
    public static async Task<WebViewApplication> StartAsync(string folder, string name, IReadOnlyDictionary<string, string>? environment = null, CancellationToken cancellationToken = default)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "WebView2 runs on Windows alone, so the web view's checks run in the Windows gate.");

        folder = Path.GetFullPath(folder);

        if (!Directory.Exists(folder))
        {
            throw new InvalidOperationException($"{folder} holds no publish; the gate's browser step publishes it first.");
        }

        var start = new ProcessStartInfo(Path.Combine(folder, $"{name}.exe")) { WorkingDirectory = folder };

        // Where a WebView2 policy supplies the application's browser arguments, the variables stay unset, since WebView2 reads the policy
        // only where none is set; either way the browser listens on a port it chooses, holds no spelling dictionary and connects from the
        // ports the system assigns.
        var isPolicyApplication = IsPolicyApplication(name);
        var dataFolder = new TempDirectory("forma-webview-");

        if (!isPolicyApplication)
        {
            start.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = $"--remote-debugging-port=0 \"{ChromiumArguments.NoSpellingDictionary}\" {ChromiumArguments.NoTcpPortRandomization}";
            start.Environment["WEBVIEW2_USER_DATA_FOLDER"] = dataFolder.Root;
        }

        foreach (var (variable, value) in environment ?? new Dictionary<string, string>())
        {
            start.Environment[variable] = value;
        }

        HostProcess? process = null;
        IPlaywright? playwright = null;
        string? policyDataFolder = null;

        try
        {
            // What the host writes, its WebView2 runtime and each web view's initialization among it, read as it writes.
            process = HostProcess.Start(start, name);
            var browserDataFolder = isPolicyApplication
                ? policyDataFolder = await WaitForBrowserDataFolderAsync(process, cancellationToken).ConfigureAwait(false)
                : Path.Combine(dataFolder.Root, "EBWebView");
            var port = await WaitForDevToolsPortAsync(process, browserDataFolder, cancellationToken).ConfigureAwait(false);
            var endpoint = new Uri($"http://127.0.0.1:{port}/");
            await EnsureDevToolsAnswerAsync(process, endpoint, browserDataFolder, cancellationToken).ConfigureAwait(false);
            playwright = await Playwright.CreateAsync().ConfigureAwait(false);
            var browser = await playwright.Chromium.ConnectOverCDPAsync(endpoint.ToString()).ConfigureAwait(false);
            var pageTracker = await PageTracker.StartAsync(browser).ConfigureAwait(false);

            return new WebViewApplication(process, playwright, browser, pageTracker, dataFolder, policyDataFolder, folder);
        }
        catch (Exception startFailure)
        {
            try
            {
                await StopAsync(playwright, process, policyDataFolder, dataFolder).ConfigureAwait(false);
            }
            catch (Exception stopFailure)
            {
                throw new AggregateException(startFailure, stopFailure);
            }

            throw;
        }
    }

    /// <summary>Finds the page of the web view <paramref name="predicate"/> picks, once one is there, watching each page as the browser reports it open, a page there already among them, for as long as the application and its web views go on progressing.</summary>
    /// <param name="predicate">A JavaScript function of <paramref name="argument"/> that holds in the web view's page, read in each page as the page goes on, through its loads and renders.</param>
    /// <param name="argument">What the function reads.</param>
    /// <param name="description">What the web view does, which a failure to find it names it by, as <c>named A rendered interactively</c>.</param>
    /// <param name="excludedPages">The pages left out of the search, as web views already found.</param>
    /// <param name="cancellationToken">The token that ends the search.</param>
    /// <returns>The web view's page.</returns>
    /// <exception cref="TimeoutException">No page was the web view's, and nothing progressed for <see cref="PageTracker.StallTimeout"/>; the exception names each page, what it shows, and what the application wrote.</exception>
    /// <remarks>Each line the application writes, a web view initializing, its browser started or a file served among them, is a step of the search, beside the steps <see cref="PageTracker.FindAsync"/> sets out, so a web view a busy machine starts slowly is found however long it takes.</remarks>
    public async Task<IPage> FindWebViewAsync(string predicate, object? argument, string description, IReadOnlyCollection<IPage>? excludedPages = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _pageTracker.FindAsync(predicate, argument, DescribeWebView, excludedPages, _process.WatchLines, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"No web view {description}: {exception.Message}{_process.DescribeOutput()}", exception);
        }
    }

    /// <summary>Finds the page of a web view other than <paramref name="knownPages"/>, once <paramref name="runtime"/> on it reads that it renders interactively.</summary>
    /// <param name="knownPages">The web views' pages already found.</param>
    /// <param name="runtime">The selector of the element the page shows its runtime in.</param>
    /// <param name="cancellationToken">The token that ends the search.</param>
    /// <returns>The web view's page.</returns>
    public Task<IPage> GetOtherWebViewAsync(IReadOnlyCollection<IPage> knownPages, string runtime, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(knownPages);

        return FindWebViewAsync(
            "selector => document.querySelector(selector)?.textContent === 'WebView True'",
            runtime,
            "other than those found rendered interactively",
            knownPages,
            cancellationToken);
    }

    /// <summary>Waits a minute at most for the application's process to exit.</summary>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once it exited.</returns>
    public Task WaitForExitAsync(CancellationToken cancellationToken = default)
        => _process.WaitForExitAsync(TimeSpan.FromMinutes(1), cancellationToken);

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
            await StopAsync(_playwright, _process, _policyDataFolder, _dataFolder).ConfigureAwait(false);
        }
    }

    // Takes back what a start made, each part however the one before it ends: the driver, the application with every process it
    // started, the data folder a policy left the browser in, and the start's own data folder.
    private static async Task StopAsync(IPlaywright? playwright, HostProcess? process, string? policyDataFolder, TempDirectory dataFolder)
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
                }
            }
            finally
            {
                try
                {
                    if (policyDataFolder is not null)
                    {
                        await ClearAsync(policyDataFolder).ConfigureAwait(false);
                    }
                }
                finally
                {
                    dataFolder.Dispose();
                }
            }
        }
    }

    // Whether a WebView2 policy supplies the application's browser arguments, as FORMA_WEBVIEW_POLICY_APPS says by naming it among the
    // applications it lists, separated by ';'.
    private static bool IsPolicyApplication(string name)
        => (Environment.GetEnvironmentVariable("FORMA_WEBVIEW_POLICY_APPS") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(name, StringComparer.OrdinalIgnoreCase);

    // The data folder of the browser WebView2 started for the application, which its command line names; a browser that never starts
    // never names one.
    private static async Task<string> WaitForBrowserDataFolderAsync(HostProcess process, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddMinutes(1);
        var errors = string.Empty;

        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"{process.Name} exited before WebView2 started its browser.{process.DescribeOutput()}");
            }

            (var commandLine, errors) = await ReadBrowserCommandLineAsync(process.Id, cancellationToken).ConfigureAwait(false);

            if (UserDataFolder().Match(commandLine) is { Success: true } match)
            {
                return match.Groups["folder"].Value;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
        }

        var queryErrors = errors.Length == 0 ? string.Empty : $"{Environment.NewLine}The last query of WebView2's processes wrote:{Environment.NewLine}{errors}";

        throw new TimeoutException($"{process.Name} started no WebView2 browser within a minute.{process.DescribeOutput()}{queryErrors}");
    }

    // The command line of the WebView2 browser process the application's process started, its own and not one of its helpers', or an
    // empty output where none runs yet.
    private static Task<(string Output, string Errors)> ReadBrowserCommandLineAsync(int processId, CancellationToken cancellationToken)
        => ReadBrowserProcessesAsync($"Get-CimInstance Win32_Process -Filter \"Name='msedgewebview2.exe' AND ParentProcessId={processId}\" | Where-Object {{ $_.CommandLine -notlike '*--type=*' }} | Select-Object -First 1 -ExpandProperty CommandLine", cancellationToken);

    // What a PowerShell query of the WebView2 browser processes wrote, and the errors it wrote apart, each trimmed, so neither reaches the
    // output of whichever check runs meanwhile; a query the token ends is stopped.
    private static async Task<(string Output, string Errors)> ReadBrowserProcessesAsync(string query, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("pwsh", ["-NoProfile", "-Command", query])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        // Errors come as plain text, as a check's message carries them.
        start.Environment["NO_COLOR"] = "1";

        using var queryProcess = Process.Start(start) ?? throw new InvalidOperationException("pwsh didn't start to read the WebView2 browser processes.");

        try
        {
            var output = queryProcess.StandardOutput.ReadToEndAsync(cancellationToken);
            var errors = queryProcess.StandardError.ReadToEndAsync(cancellationToken);
            await queryProcess.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            return ((await output.ConfigureAwait(false)).Trim(), (await errors.ConfigureAwait(false)).Trim());
        }
        catch (OperationCanceledException)
        {
            queryProcess.Kill(entireProcessTree: true);

            throw;
        }
    }

    // Removes the data folder a policy left the browser in, once nothing holds it, a stopped browser letting go of its files a moment
    // after its process ends; only a browser's data folder, which WebView2 names EBWebView, is ever removed.
    private static async Task ClearAsync(string policyDataFolder)
    {
        if (!string.Equals(Path.GetFileName(policyDataFolder.TrimEnd(Path.DirectorySeparatorChar)), "EBWebView", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The browser's data folder {policyDataFolder} isn't one WebView2 names, so it is left as it is.");
        }

        for (var attempt = 1; attempt <= 50; attempt++)
        {
            try
            {
                Directory.Delete(policyDataFolder, recursive: true);

                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100)).ConfigureAwait(false);
            }
        }

        throw new IOException($"The browser's data folder {policyDataFolder} was still held five seconds after its application stopped.");
    }

    // The command line of the browser process WebView2 started for the data folder, which names the arguments it took, or of every
    // WebView2 browser process where none is the data folder's.
    private static async Task<string> DescribeBrowserAsync(string dataFolder, CancellationToken cancellationToken)
    {
        var (commandLine, errors) = await ReadBrowserProcessesAsync($"$browsers = Get-CimInstance Win32_Process -Filter \"Name='msedgewebview2.exe'\" | Where-Object {{ $_.CommandLine -notlike '*--type=*' }}; $own = $browsers | Where-Object {{ $_.CommandLine -like '*{dataFolder}*' }}; if ($own) {{ $own.CommandLine }} elseif ($browsers) {{ 'None for its data folder; every WebView2 browser process:'; $browsers.CommandLine }}", cancellationToken).ConfigureAwait(false);

        var queryErrors = errors.Length == 0 ? string.Empty : $"{Environment.NewLine}The query of WebView2's processes wrote:{Environment.NewLine}{errors}";

        return (commandLine.Length == 0 ? " WebView2 runs no browser process at all." : $" WebView2's browser process started as:{Environment.NewLine}{commandLine}") + queryErrors;
    }

    // WebView2's browser writes the DevTools port it chose on the first line of DevToolsActivePort in its data folder once it listens
    // there, which a browser that never starts never writes. The file is read once the file system reports it written, watched from
    // the nearest folder that exists, and once as the watch starts, for a file written before it.
    private static async Task<int> WaitForDevToolsPortAsync(HostProcess process, string browserDataFolder, CancellationToken cancellationToken)
    {
        var activePort = Path.Combine(browserDataFolder, "DevToolsActivePort");
        var written = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var watchedFolder = browserDataFolder;

        while (!Directory.Exists(watchedFolder))
        {
            watchedFolder = Path.GetDirectoryName(watchedFolder) ?? throw new InvalidOperationException($"No folder holding {browserDataFolder} exists.");
        }

        void Read()
        {
            if (TryReadPort(activePort) is { } port)
            {
                written.TrySetResult(port);
            }
        }

        using var watcher = new FileSystemWatcher(watchedFolder)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        watcher.Created += (_, _) => Read();
        watcher.Changed += (_, _) => Read();
        watcher.Renamed += (_, _) => Read();
        watcher.Error += (_, _) => Read();
        watcher.EnableRaisingEvents = true;
        Read();

        var exited = process.WaitForExitAsync(Timeout.InfiniteTimeSpan, cancellationToken);
        var finished = await Task.WhenAny(written.Task, exited, Task.Delay(TimeSpan.FromMinutes(1), cancellationToken)).ConfigureAwait(false);

        if (finished == written.Task)
        {
            return await written.Task.ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();

        throw finished == exited
            ? new InvalidOperationException($"{process.Name} exited before its browser opened its DevTools.{process.DescribeOutput()}")
            : new TimeoutException($"{process.Name}'s browser wrote no DevTools port within a minute.{process.DescribeOutput()}{await DescribeBrowserAsync(browserDataFolder, cancellationToken).ConfigureAwait(false)}");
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

    // The browser listens on the DevTools port once it has written it, so the port answers at once; one that doesn't fails with what
    // the host wrote and the browser process WebView2 started, which names the arguments it took.
    private static async Task EnsureDevToolsAnswerAsync(HostProcess process, Uri endpoint, string dataFolder, CancellationToken cancellationToken)
    {
        try
        {
            await process.EnsureAnswersAsync(new Uri(endpoint, "json/version"), cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"{exception.Message}{await DescribeBrowserAsync(dataFolder, cancellationToken).ConfigureAwait(false)}", exception);
        }
    }

    // The data folder a WebView2 browser's command line names.
    [GeneratedRegex("--user-data-dir=\"(?<folder>[^\"]+)\"")]
    private static partial Regex UserDataFolder();
}
