namespace Forma.Blazor.Browser.Tests;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;

using Forma.Tests.Shared;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>The published host the checks drive, running on ports of its own choosing in each of its modes, the published full client served as a standalone app, the published components host and example hosts, each started as the first check asks for its address, and the browser they drive them in.</summary>
/// <remarks>The host runs with islands and culture addresses, with interactive routing and culture addresses, the same with a switch that times out a second after it navigates, with islands switching the culture state alone, with islands persisting a switch in the culture cookie, with islands and culture addresses beside an independent client culture, and with the recording router in each runtime. The gate publishes the host, the full client, the components host and the example hosts and names their folders in <c>FORMA_BROWSER_HOST</c>, <c>FORMA_BROWSER_FULL</c>, <c>FORMA_BROWSER_COMPONENTS</c> and <c>FORMA_BROWSER_EXAMPLES</c>, and the check loop names the components host it keeps running in <c>FORMA_BROWSER_COMPONENTS_ADDRESS</c>; <c>FORMA_BROWSER_VISIBLE</c> opens a visible window instead of a headless one.</remarks>
public sealed class BrowserHost : IAsyncLifetime
{
    // Each engine's texts for a request whose connection the machine didn't make: Chrome's for one refused, reset, timed out, or made
    // from no port, WebKit's for one it couldn't make, and Firefox's for one refused, reset, interrupted or timed out.
    private static readonly string[] ChromeConnectionFailures = ["net::ERR_CONNECTION_", "net::ERR_ADDRESS_", "net::ERR_NO_BUFFER_SPACE"];
    private static readonly string[] WebKitConnectionFailures = ["Could not connect to server"];
    private static readonly string[] FirefoxConnectionFailures = ["NS_ERROR_CONNECTION_REFUSED", "NS_ERROR_NET_RESET", "NS_ERROR_NET_INTERRUPT", "NS_ERROR_NET_TIMEOUT"];

    // Whether the browsers open visible windows rather than headless ones.
    private static readonly bool IsVisible = Environment.GetEnvironmentVariable("FORMA_BROWSER_VISIBLE") is not null;

    private readonly List<WebHostProcess> _hosts = [];
    private readonly Lock _hostsLock = new();
    private readonly Dictionary<string, SharedHost> _sharedHosts = [];
    private readonly HttpClient _client = new();
    private readonly Lock _webViewLock = new();
    private readonly Lock _androidLock = new();
    private readonly SharedBrowser _chrome;
    private readonly SharedBrowser _webKit;
    private readonly SharedBrowser _firefox;
    private Task<WebViewApplication>? _webView;
    private WebViewApplication? _discardedWebView;
    private IPage? _webViewControl;
    private Task<AndroidCheckApplication>? _android;
    private AndroidCheckApplication? _discardedAndroid;
    private IPlaywright? _playwright;
    private WebApplication? _standalone;

    // Each publish is found as the first check that runs on it asks for it, so a run of some checks needs only the publishes they run on.
    private readonly Lazy<string> _hostFolder = new(() => GetFolder("FORMA_BROWSER_HOST", Path.Combine("artifacts", "browser", "host")));
    private readonly Lazy<string> _fullClientFolder = new(() => GetFolder("FORMA_BROWSER_FULL", Path.Combine("artifacts", "browser", "full")));
    private readonly Lazy<string> _componentsFolder = new(() => GetFolder("FORMA_BROWSER_COMPONENTS", Path.Combine("artifacts", "browser", "components")));
    private readonly Lazy<string> _examplesFolder = new(() => GetFolder("FORMA_BROWSER_EXAMPLES", Path.Combine("artifacts", "browser", "examples")));

    /// <summary>Creates the fixture, its browsers launched as the checks first ask for them.</summary>
    public BrowserHost()
    {
        _chrome = new SharedBrowser("Chrome", () => RunTimings.TimeAsync("launching Chrome", () => _playwright!.Chromium.LaunchAsync(new() { Channel = "chrome", Headless = !IsVisible, Args = [ChromiumArguments.NoSpellingDictionary] })));
        _webKit = new SharedBrowser("WebKit", () => RunTimings.TimeAsync("launching WebKit", () => _playwright!.Webkit.LaunchAsync(new() { Headless = !IsVisible })));
        _firefox = new SharedBrowser("Firefox", () => RunTimings.TimeAsync("launching Firefox", () => _playwright!.Firefox.LaunchAsync(new() { Headless = !IsVisible })));
    }

    /// <summary>The repository the checks run in.</summary>
    public string RepositoryRoot { get; } = RepositoryFolder.Find();

    /// <summary>The folder the host was published to.</summary>
    public string HostFolder
        => _hostFolder.Value;

    /// <summary>The folder the full client was published to.</summary>
    public string FullClientFolder
        => _fullClientFolder.Value;

    /// <summary>The folder the components host was published to.</summary>
    public string ComponentsFolder
        => _componentsFolder.Value;

    /// <summary>The folder each example host was published to a folder of its own in.</summary>
    public string ExamplesFolder
        => _examplesFolder.Value;

    /// <summary>One component check's turn in a web view of <see cref="GetWebViewApplicationAsync"/>, which runs one check at a time, since every web view of a WPF application dispatches on its UI thread.</summary>
    public SemaphoreSlim WebViewTurn { get; } = new(1, 1);

    /// <summary>One component check's turn in the web view of <see cref="GetAndroidApplicationAsync"/>, which shows one page at a time.</summary>
    public SemaphoreSlim AndroidTurn { get; } = new(1, 1);

    /// <inheritdoc />
    /// <remarks>
    /// Every check's expectations wait 30 seconds, one deadline for the run set before any check runs, a guard against a page that stopped
    /// rather than a limit on a slow one; a check never changes it while others run. Chrome launches with the run, so a machine that can't
    /// launch it fails before any check runs. What the process took to start, and each launch and host start after it, is written among
    /// the runner's messages, as <see cref="RunTimings"/> sets out.
    /// </remarks>
    public async ValueTask InitializeAsync()
    {
        RunTimings.WriteProcessStart();
        Assertions.SetDefaultExpectTimeout(30000);
        _playwright = await RunTimings.TimeAsync("starting Playwright", Playwright.CreateAsync).ConfigureAwait(false);
        await GetChromeAsync().ConfigureAwait(false);
    }

    /// <summary>The address of the host whose pages are islands under a static router, switching through culture addresses, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetAddressAsync()
        => GetStartedHostAsync(nameof(GetAddressAsync), () => StartAsync(routes: null, culture: null));

    /// <summary>The address of the host whose router is interactive on the Server, switching through culture addresses, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetInteractiveAddressAsync()
        => GetStartedHostAsync(nameof(GetInteractiveAddressAsync), () => StartAsync(routes: "interactive", culture: null));

    /// <summary>The address of the host whose pages are islands under a static router, switching through culture addresses, rendering the reconnect notice, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetReconnectNoticeAddressAsync()
        => GetStartedHostAsync(nameof(GetReconnectNoticeAddressAsync), () => StartAsync(routes: null, culture: null, reconnectNotice: "on"));

    /// <summary>The address of the host whose router is interactive on the Server, switching through culture addresses, rendering the reconnect notice, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetInteractiveReconnectNoticeAddressAsync()
        => GetStartedHostAsync(nameof(GetInteractiveReconnectNoticeAddressAsync), () => StartAsync(routes: "interactive", culture: null, reconnectNotice: "on"));

    /// <summary>The address of the host whose router is interactive on the Server, switching through culture addresses, whose switch in place times out a second after it navigates, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    /// <remarks>Every other host switching through culture addresses waits five minutes for a switch's navigation to land, so only the check of the timeout itself meets one.</remarks>
    public Task<Uri> GetSwitchTimeoutAddressAsync()
        => GetStartedHostAsync(nameof(GetSwitchTimeoutAddressAsync), () => StartAsync(routes: "interactive", culture: null, switchTimeout: "1000"));

    /// <summary>The address of the host whose pages are islands, switching the culture state alone, which renders every request in <c>en-US</c>, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetStateAddressAsync()
        => GetStartedHostAsync(nameof(GetStateAddressAsync), () => StartAsync(routes: null, culture: "state", requestCulture: "en-US"));

    /// <summary>The address of the host whose pages are islands, switching the culture state alone, which renders every request in the invariant culture, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetInvariantStateAddressAsync()
        => GetStartedHostAsync(nameof(GetInvariantStateAddressAsync), () => StartAsync(routes: null, culture: "state", requestCulture: "invariant"));

    /// <summary>The address of the host whose pages are islands, persisting a switch in the culture cookie request localization reads, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetCookieAddressAsync()
        => GetStartedHostAsync(nameof(GetCookieAddressAsync), () => StartAsync(routes: null, culture: "cookie"));

    /// <summary>The address of the host whose pages are islands switching through culture addresses, beside a client culture each WebAssembly runtime keeps as its own, with culture capture off, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetIndependentAddressAsync()
        => GetStartedHostAsync(nameof(GetIndependentAddressAsync), () => StartAsync(routes: null, culture: null, arrangement: "independent"));

    /// <summary>The address the full client is served at as a standalone app, with no server of its own, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetStandaloneAddressAsync()
        => GetStartedHostAsync(nameof(GetStandaloneAddressAsync), StartStandaloneAsync);

    /// <summary>The address of the components host, whose check pages each render one component in the runtime their address names, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    /// <remarks>Where <c>FORMA_BROWSER_COMPONENTS_ADDRESS</c> names the host the check loop keeps running between its runs, and that host answers, the checks take it rather than start one of their own.</remarks>
    public Task<Uri> GetComponentsAddressAsync()
        => GetStartedHostAsync(nameof(GetComponentsAddressAsync), StartComponentsAsync);

    /// <summary>The address of the example host whose client follows the page's culture, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetCoordinatedExampleAddressAsync()
        => GetStartedHostAsync(nameof(GetCoordinatedExampleAddressAsync), () => StartExampleAsync("Coordinated"));

    /// <summary>The address of the example host whose client's culture is its own, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetIndependentExampleAddressAsync()
        => GetStartedHostAsync(nameof(GetIndependentExampleAddressAsync), () => StartExampleAsync("Independent"));

    /// <summary>The address of the host rendering the recording router on the Server, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetNavigationServerAddressAsync()
        => GetStartedHostAsync(nameof(GetNavigationServerAddressAsync), () => StartAsync(routes: "navigation-server", culture: null));

    /// <summary>The address of the host rendering the recording router under WebAssembly, started as the first check asks for it.</summary>
    /// <returns>The address.</returns>
    public Task<Uri> GetNavigationWebAssemblyAddressAsync()
        => GetStartedHostAsync(nameof(GetNavigationWebAssemblyAddressAsync), () => StartAsync(routes: "navigation-webassembly", culture: null));

    /// <summary>Opens a page in Chrome, in a context of its own, which shares no cache, storage or cookie with another check's.</summary>
    /// <param name="address">The host the page's relative addresses resolve against; the islands host where none is given.</param>
    /// <param name="locale">The language the browser reads pages in and asks for, as <c>de-DE</c>; the machine's where none is given.</param>
    /// <returns>The page and the context that owns it.</returns>
    public async Task<(IBrowserContext Context, IPage Page)> OpenPageAsync(Uri? address = null, string? locale = null)
    {
        var baseAddress = address ?? await GetAddressAsync().ConfigureAwait(false);
        var context = await (await GetChromeAsync().ConfigureAwait(false)).NewContextAsync(new() { BaseURL = baseAddress.ToString(), Locale = locale }).ConfigureAwait(false);

        return await OpenPageAsync(context, ChromeConnectionFailures).ConfigureAwait(false);
    }

    /// <summary>Opens a page in WebKit, the engine of Safari and of Apple's web views, in a context of its own.</summary>
    /// <param name="address">The host the page's relative addresses resolve against.</param>
    /// <returns>The page and the context that owns it.</returns>
    public async Task<(IBrowserContext Context, IPage Page)> OpenWebKitPageAsync(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var context = await (await GetWebKitAsync().ConfigureAwait(false)).NewContextAsync(new() { BaseURL = address.ToString() }).ConfigureAwait(false);

        return await OpenPageAsync(context, WebKitConnectionFailures).ConfigureAwait(false);
    }

    /// <summary>Opens a page in Firefox, Playwright's own build of it, in a context of its own.</summary>
    /// <param name="address">The host the page's relative addresses resolve against.</param>
    /// <returns>The page and the context that owns it.</returns>
    public async Task<(IBrowserContext Context, IPage Page)> OpenFirefoxPageAsync(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var context = await (await GetFirefoxAsync().ConfigureAwait(false)).NewContextAsync(new() { BaseURL = address.ToString() }).ConfigureAwait(false);

        return await OpenPageAsync(context, FirefoxConnectionFailures).ConfigureAwait(false);
    }

    /// <summary>Asks a host how many times the delayed switch <paramref name="key"/> names has settled, past the browser, which a check may hold offline.</summary>
    /// <param name="address">The host asked.</param>
    /// <param name="key">The key the culture panel shows for the switch it holds.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>The times it settled so far.</returns>
    public async Task<int> GetDelayedSwitchesAsync(Uri address, string key, CancellationToken cancellationToken)
        => int.Parse(await _client.GetStringAsync(new Uri(address, $"_check/delayed?key={Uri.EscapeDataString(key)}"), cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Asks a host how many times the delayed switch <paramref name="key"/> names failed as it settled.</summary>
    /// <param name="address">The host asked.</param>
    /// <param name="key">The key the culture panel shows for the switch it holds.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>The times it failed so far.</returns>
    public async Task<int> GetDelayedSwitchFailuresAsync(Uri address, string key, CancellationToken cancellationToken)
        => int.Parse(await _client.GetStringAsync(new Uri(address, $"_check/delayed-failures?key={Uri.EscapeDataString(key)}"), cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Releases the delayed switch <paramref name="key"/> names, which a host holds past the browser, which a check may hold offline, leaving any other check's held.</summary>
    /// <param name="address">The host asked.</param>
    /// <param name="key">The key the culture panel shows for the switch it holds.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once it has started.</returns>
    public async Task ReleaseDelayedSwitchAsync(Uri address, string key, CancellationToken cancellationToken)
    {
        using var response = await _client.PostAsync(new Uri(address, $"_check/delayed/release?key={Uri.EscapeDataString(key)}"), content: null, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Waits until the delayed switch <paramref name="key"/> names has settled more times than <paramref name="count"/>.</summary>
    /// <param name="address">The host asked.</param>
    /// <param name="key">The key the culture panel shows for the switch it holds.</param>
    /// <param name="count">The times it settled already counted.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once it settled again.</returns>
    public async Task WaitForDelayedSwitchAsync(Uri address, string key, int count, CancellationToken cancellationToken)
    {
        using var response = await _client.GetAsync(new Uri(address, $"_check/delayed/settled?key={Uri.EscapeDataString(key)}&after={count}"), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Waits until the circuit holding the delayed switch <paramref name="key"/> names knows its connection to the browser is down, as it does once a check closed it.</summary>
    /// <param name="address">The host asked.</param>
    /// <param name="key">The key the culture panel shows for the switch it holds.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once the circuit knows.</returns>
    public async Task WaitForDelayedSwitchDisconnectionAsync(Uri address, string key, CancellationToken cancellationToken)
    {
        using var response = await _client.GetAsync(new Uri(address, $"_check/delayed/disconnected?key={Uri.EscapeDataString(key)}"), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    // Chrome, launched as the fixture starts, and anew where the one before it disconnected.
    private Task<IBrowser> GetChromeAsync()
        => _chrome.GetAsync(TestContext.Current.CancellationToken);

    // WebKit, launched as the first check asking for it opens its page, so a run selecting none never needs it installed, and anew where
    // the one before it disconnected.
    private Task<IBrowser> GetWebKitAsync()
        => _webKit.GetAsync(TestContext.Current.CancellationToken);

    // Firefox, launched as the first check asking for it opens its page, so a run selecting none never needs it installed, and anew where
    // the one before it disconnected.
    private Task<IBrowser> GetFirefoxAsync()
        => _firefox.GetAsync(TestContext.Current.CancellationToken);

    /// <summary>The WebView check host the component checks open their pages in under the WebView runtime, with the page of its first web view, <c>A</c>, through which each check opens and closes its own, started as the first of them asks for it and started again as one asks for it once it stopped answering.</summary>
    /// <returns>The application and its first web view's page.</returns>
    /// <remarks>
    /// A check asks for it in its <see cref="WebViewTurn"/>, so an application stopped here has no check left in it. An application stops
    /// answering once its process exits, its browser disconnects, its first web view, once found, no longer renders interactively or
    /// doesn't answer within <see cref="WebViewApplication.PageAnswerTimeout"/>, or a check's end discarded it; it is stopped, what it last
    /// wrote goes to the output of the check that asked, and another starts in its place. While its first web view has never been found,
    /// as in an application still starting, each check that asks looks for it again, and a start that failed starts again.
    /// </remarks>
    public async Task<(WebViewApplication Application, IPage Control)> GetWebViewApplicationAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var application = await GetStartedWebViewApplicationAsync().WaitAsync(cancellationToken).ConfigureAwait(false);

        if (!await IsAnsweringAsync(application, cancellationToken).ConfigureAwait(false))
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"The WebView check host stopped answering, so another starts in its place. It last wrote:{Environment.NewLine}{application.GetOutput(80)}");

            lock (_webViewLock)
            {
                _webView = null;
                _discardedWebView = null;
                _webViewControl = null;
            }

            await application.DisposeAsync().ConfigureAwait(false);
            application = await GetStartedWebViewApplicationAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        _webViewControl ??= await application.GetWebViewAsync("A").ConfigureAwait(false);

        return (application, _webViewControl);
    }

    /// <summary>Has the next check that asks for the WebView check host start another in place of <paramref name="application"/>, which a check's end couldn't bring back to where the next check starts from.</summary>
    /// <param name="application">The application.</param>
    public void DiscardWebViewApplication(WebViewApplication application)
    {
        lock (_webViewLock)
        {
            _discardedWebView = application;
        }
    }

    /// <summary>The Android check host the component checks open their pages in under the android runtime, started as the first of them asks for it and started afresh as one asks for it once it stopped answering.</summary>
    /// <param name="build">The check host's signed package.</param>
    /// <returns>The application.</returns>
    /// <remarks>
    /// A check asks for it in its <see cref="AndroidTurn"/>, so an application stopped here has no check left in it. An application stops
    /// answering once its process is no longer the one started, as one that crashed isn't, its web view's DevTools no longer list its
    /// page, or a check's end discarded it; it is stopped, and another starts afresh in its place, its data cleared, which the output of
    /// the check that asked says. A start that failed starts again.
    /// </remarks>
    public async Task<AndroidCheckApplication> GetAndroidApplicationAsync(string build)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var application = await GetStartedAndroidApplicationAsync(build).WaitAsync(cancellationToken).ConfigureAwait(false);

        if (!await IsAnsweringAsync(application, cancellationToken).ConfigureAwait(false))
        {
            WriteOutput("The Android check host stopped answering, so another starts afresh in its place.");

            lock (_androidLock)
            {
                _android = null;
                _discardedAndroid = null;
            }

            await application.DisposeAsync().ConfigureAwait(false);
            application = await GetStartedAndroidApplicationAsync(build).WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        return application;
    }

    /// <summary>Has the next check that asks for the Android check host start another in place of <paramref name="application"/>, which a check's end couldn't bring back to where the next check starts from.</summary>
    /// <param name="application">The application.</param>
    public void DiscardAndroidApplication(AndroidCheckApplication application)
    {
        lock (_androidLock)
        {
            _discardedAndroid = application;
        }
    }

    /// <inheritdoc />
    /// <remarks>A host still starting is awaited first, and each part is then stopped however the one before it ends, so a part that fails to stop leaves no host running after the run, nor a publish it holds locked.</remarks>
    public ValueTask DisposeAsync()
        => RunTimings.TimeAsync("stopping the hosts and the browsers", DisposeAllAsync);

    // Every part stopped in turn, a host still starting awaited first.
    private async ValueTask DisposeAllAsync()
    {
        Task[] hostStarts;

        lock (_hostsLock)
        {
            hostStarts = [.. _sharedHosts.Values.Select(sharedHost => sharedHost.Starting)];
        }

        await Task.WhenAll(hostStarts).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        try
        {
            await DisposeInTurnAsync(
            [
                async () =>
                {
                    if (_webView is { IsCompletedSuccessfully: true } webView)
                    {
                        await (await webView.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
                    }
                },
                async () =>
                {
                    if (_android is { IsCompletedSuccessfully: true } android)
                    {
                        await (await android.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
                    }
                },
                () =>
                {
                    WebViewTurn.Dispose();
                    AndroidTurn.Dispose();

                    return ValueTask.CompletedTask;
                },
                _chrome.CloseAsync,
                _webKit.CloseAsync,
                _firefox.CloseAsync,
                () =>
                {
                    _playwright?.Dispose();

                    return ValueTask.CompletedTask;
                },
                .. _hosts.Select(host => (Func<ValueTask>)host.DisposeAsync),
            ]).ConfigureAwait(false);
        }
        finally
        {
            try
            {
                if (_standalone is not null)
                {
                    await _standalone.DisposeAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                _client.Dispose();
            }
        }
    }

    private Task<StartedHost> StartAsync(string? routes, string? culture, string? requestCulture = null, string? arrangement = null, string? switchTimeout = null, string? reconnectNotice = null)
        => StartProcessAsync(HostFolder, "Forma.Blazor.Browser.Host.dll", "_check/ready", new()
        {
            ["FORMA_BROWSER_ROUTES"] = routes,
            ["FORMA_BROWSER_CULTURE"] = culture,
            ["FORMA_BROWSER_REQUEST_CULTURE"] = requestCulture,
            ["FORMA_BROWSER_ARRANGEMENT"] = arrangement,
            ["FORMA_BROWSER_SWITCH_TIMEOUT"] = switchTimeout,
            ["FORMA_BROWSER_RECONNECT_NOTICE"] = reconnectNotice,
        });

    // The components host the check loop keeps, where one is named and answers at its ready address, and otherwise one started from the
    // components host's folder; a kept host that stopped answering is left to the loop, which starts it again on its next run.
    private async Task<StartedHost> StartComponentsAsync()
    {
        if (Environment.GetEnvironmentVariable("FORMA_BROWSER_COMPONENTS_ADDRESS") is { Length: > 0 } kept)
        {
            var address = new Uri($"{kept.TrimEnd('/')}/");
            var readyAddress = new Uri(address, "_check/ready");
            using var stall = new CancellationTokenSource(SharedHost.StallTimeout);

            if (await AnswersAsync(_client, readyAddress, stall.Token).ConfigureAwait(false))
            {
                return new StartedHost(address, readyAddress, Process: null);
            }

            WriteOutput($"The components host the check loop keeps at {address} doesn't answer, so the checks start one of their own.");
        }

        return await StartProcessAsync(ComponentsFolder, "Forma.Blazor.Browser.Components.dll", "_check/ready", []).ConfigureAwait(false);
    }

    // An example host answers its page alone, as a host built from the README does.
    private Task<StartedHost> StartExampleAsync(string name)
        => StartProcessAsync(Path.Combine(ExamplesFolder, name), $"Forma.Examples.{name}.dll", string.Empty, []);

    // A host starts as the first check asks for it, and a check asking while it starts awaits the same start, which the check's
    // cancellation token ends; SharedHost sets out how the host is checked before each check takes it.
    private Task<Uri> GetStartedHostAsync(string name, Func<Task<StartedHost>> start)
    {
        SharedHost sharedHost;

        lock (_hostsLock)
        {
            if (!_sharedHosts.TryGetValue(name, out sharedHost!))
            {
                sharedHost = new SharedHost(name, () => RunTimings.TimeAsync($"starting the host behind {name}", start), _client);
                _sharedHosts[name] = sharedHost;
            }
        }

        return sharedHost.GetAddressAsync(TestContext.Current.CancellationToken);
    }

    private async Task<StartedHost> StartProcessAsync(string folder, string assembly, string readyPath, Dictionary<string, string?> environment)
    {
        var host = await WebHostProcess.StartAsync(folder, assembly, readyPath, environment).ConfigureAwait(false);

        lock (_hostsLock)
        {
            _hosts.Add(host);
        }

        return new StartedHost(host.Address, new Uri(host.Address, readyPath), host);
    }

    // The full client's published files, served as a static host serves a standalone app: each file as it is, and the page for
    // every address that names none, on a port the system chooses as it starts listening.
    private async Task<StartedHost> StartStandaloneAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { WebRootPath = Path.Combine(FullClientFolder, "wwwroot") });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        app.UseStaticFiles(new StaticFileOptions { ServeUnknownFileTypes = true });
        app.MapFallbackToFile("index.html");
        await app.StartAsync().ConfigureAwait(false);
        _standalone = app;

        return new StartedHost(new Uri($"{app.Urls.Single().TrimEnd('/')}/"), ReadyAddress: null, Process: null);
    }

    // The Android check host running, started where none is or where the last start failed.
    private Task<AndroidCheckApplication> GetStartedAndroidApplicationAsync(string build)
    {
        lock (_androidLock)
        {
            if (_android is { IsFaulted: true } or { IsCanceled: true })
            {
                _android = null;
            }

            return _android ??= RunTimings.TimeAsync("starting the Android check host", () => AndroidCheckApplication.StartAsync(build));
        }
    }

    // Whether the Android check host still answers: no check's end discarded it, and the application itself answers.
    private async Task<bool> IsAnsweringAsync(AndroidCheckApplication application, CancellationToken cancellationToken)
    {
        lock (_androidLock)
        {
            if (ReferenceEquals(application, _discardedAndroid))
            {
                return false;
            }
        }

        return await application.IsAnsweringAsync(cancellationToken).ConfigureAwait(false);
    }

    // The WebView check host running, started where none is or where the last start failed.
    private Task<WebViewApplication> GetStartedWebViewApplicationAsync()
    {
        lock (_webViewLock)
        {
            if (_webView is { IsFaulted: true } or { IsCanceled: true })
            {
                _webView = null;
            }

            return _webView ??= RunTimings.TimeAsync("starting the WebView check host", () => WebViewCheckHost.StartSharedAsync());
        }
    }

    // Whether the WebView check host still answers: no check's end discarded it, its process runs, its browser is connected, and its
    // first web view, where it was found, still renders interactively, answering in time.
    private async Task<bool> IsAnsweringAsync(WebViewApplication application, CancellationToken cancellationToken)
    {
        lock (_webViewLock)
        {
            if (ReferenceEquals(application, _discardedWebView))
            {
                return false;
            }
        }

        if (application.HasStopped)
        {
            return false;
        }

        try
        {
            return _webViewControl is null || await WebViewCheckHost.IsRenderingAsync(_webViewControl, "A").WaitAsync(WebViewApplication.PageAnswerTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
        {
            return false;
        }
    }

    // A context's page, watched for the policy violations it raises and for the connections the machine doesn't make it, the engine's
    // texts for which are connectionFailures; the context closes where watching or opening fails, so no page of it stays open, and once
    // the check that opened it passes its limit. The check acts through a context whose closing lets a reading of its pages finish first,
    // and a check that fails tells what Forma logged in the consoles of its pages and the requests they made that never finished.
    private static async Task<(IBrowserContext Context, IPage Page)> OpenPageAsync(IBrowserContext context, string[] connectionFailures)
    {
        var stopWatchingRequests = DescribeUnfinishedRequestsOnFailure(context);
        var end = CheckLifetime.AddEnd("its browser context", () => { stopWatchingRequests(); return context.CloseAsync(); }, () => context.Pages);
        var logged = new System.Collections.Concurrent.ConcurrentQueue<string>();
        context.Console += (_, message) => logged.Enqueue(message.Text);
        LibraryLog.DescribeOnFailure("its pages", () => logged);

        try
        {
            await PolicyViolations.WatchAsync(context).ConfigureAwait(false);
            var page = await context.NewPageAsync().ConfigureAwait(false);
            WatchConnectionFailures(page, connectionFailures);

            if (IsVisible && context.Browser?.BrowserType.Name == BrowserType.Chromium)
            {
                await ChromiumWindows.MaximizeAsync(page).ConfigureAwait(false);
            }

            return (CheckContext.Create(context, end), page);
        }
        catch (Exception exception)
        {
            await CheckLifetime.EndAfterFailureAsync(end, exception).ConfigureAwait(false);

            throw;
        }
    }

    // Whether a host answers at its ready address, whatever it answers, before the token ends the wait; a connection it refuses is no
    // answer.
    private static async Task<bool> AnswersAsync(HttpClient client, Uri readyAddress, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(readyAddress, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    // Runs each disposal in turn from the one at index, every one of them whatever an earlier one throws.
    private static async ValueTask DisposeInTurnAsync(IReadOnlyList<Func<ValueTask>> disposals, int index = 0)
    {
        if (index == disposals.Count)
        {
            return;
        }

        try
        {
            await disposals[index]().ConfigureAwait(false);
        }
        finally
        {
            await DisposeInTurnAsync(disposals, index + 1).ConfigureAwait(false);
        }
    }

    // Has a failure of the check running now name each request the context's pages made that neither finished nor failed before the
    // context began to close, the oldest first, with how long it had been on its way, so a load the browser never answered, a module a
    // command imports for the first time among them, reads apart from an action the page never took. Returns what stops the watch, as
    // the context begins to close, since closing it ends every request still on its way.
    private static Action DescribeUnfinishedRequestsOnFailure(IBrowserContext context)
    {
        var unfinished = new System.Collections.Concurrent.ConcurrentDictionary<IRequest, long>();
        long? stoppedAt = null;
        context.Request += Start;
        context.RequestFinished += End;
        context.RequestFailed += End;

        CheckLifetime.AddFailureDescription(() => unfinished.ToArray() is { Length: > 0 } requests
            ? $"Its pages made requests that never finished:{Environment.NewLine}{string.Join(Environment.NewLine, requests.OrderBy(entry => entry.Value).Select(entry => string.Create(CultureInfo.InvariantCulture, $"{entry.Key.Method} {entry.Key.Url}, on its way for {Stopwatch.GetElapsedTime(entry.Value, stoppedAt ?? Stopwatch.GetTimestamp()).TotalSeconds:F1} s")))}"
            : null);

        return () =>
        {
            stoppedAt ??= Stopwatch.GetTimestamp();
            context.Request -= Start;
            context.RequestFinished -= End;
            context.RequestFailed -= End;
        };

        void Start(object? sender, IRequest request)
        {
            unfinished[request] = Stopwatch.GetTimestamp();
        }

        void End(object? sender, IRequest request)
        {
            unfinished.TryRemove(request, out _);
        }
    }

    // Writes the machine's TCP connections to the check's output the first time one of the page's requests fails with one of failures,
    // the engine's texts for a connection the machine didn't make, as one it refuses once its ports are spent, so the check says what
    // held them.
    private static void WatchConnectionFailures(IPage page, string[] failures)
    {
        var output = TestContext.Current.TestOutputHelper;
        var hasDescribed = 0;

        page.RequestFailed += (_, request) =>
        {
            if (request.Failure is not { } failure
                || !failures.Any(connectionFailure => failure.Contains(connectionFailure, StringComparison.Ordinal))
                || Interlocked.Exchange(ref hasDescribed, 1) == 1)
            {
                return;
            }

            string connections;

            try
            {
                connections = DescribeTcpConnections();
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or FormatException or NetworkInformationException)
            {
                connections = $"The machine's TCP ports couldn't be described: {exception.Message}";
            }

            try
            {
                output?.WriteLine($"The request for {request.Url} failed with {request.Failure}. {connections}");
            }
            catch (InvalidOperationException)
            {
                // The check has ended, and its output with it.
            }
        };
    }

    // The machine's TCP connections: how many are in each state, and the remote ports the most of them wait in TIME_WAIT on; on
    // Windows, also the ports a connection's port can come from and those bound to no connection, which the connections leave out.
    private static string DescribeTcpConnections()
        => OperatingSystem.IsWindows() ? $"{DescribeConnectionStates()} {DescribeWindowsPorts()}" : DescribeConnectionStates();

    // How many of the machine's TCP connections are in each state, and the remote ports the most of them wait in TIME_WAIT on.
    private static string DescribeConnectionStates()
    {
        var connections = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections();
        var states = connections
            .GroupBy(connection => connection.State)
            .OrderByDescending(group => group.Count())
            .Select(group => $"{group.Count()} {group.Key}");
        var waitingPorts = connections
            .Where(connection => connection.State == TcpState.TimeWait)
            .GroupBy(connection => connection.RemoteEndPoint.Port)
            .OrderByDescending(group => group.Count())
            .Take(5)
            .Select(group => $"{group.Count()} on port {group.Key}");

        return $"The machine's TCP connections: {string.Join(", ", states)}; in TIME_WAIT, {string.Join(", ", waitingPorts)}.";
    }

    // The TCP ports of Windows' dynamic range less the ranges it excludes, and the ports bound to no connection, by the processes
    // holding the most of them, as netsh and netstat report them.
    private static string DescribeWindowsPorts()
    {
        var range = Regex.Matches(ReadCommand("netsh", "int ipv4 show dynamicport tcp"), @":\s*(?<number>\d+)");
        var excluded = Regex.Matches(ReadCommand("netsh", "int ipv4 show excludedportrange protocol=tcp"), @"^\s*(?<start>\d+)\s+(?<end>\d+)", RegexOptions.Multiline);
        var bound = ReadCommand("netstat", "-anoq -p TCP")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(fields => fields.Length == 5 && fields[3] == "BOUND")
            .GroupBy(fields => fields[4])
            .OrderByDescending(group => group.Count())
            .ToList();
        var holders = bound.Take(3).Select(group => $"{group.Count()} by {GetProcessName(group.Key)}");

        if (range.Count < 2)
        {
            return $"Windows' dynamic port range couldn't be read; {bound.Sum(group => group.Count())} ports are bound to no connection ({string.Join(", ", holders)}).";
        }

        var start = int.Parse(range[0].Groups["number"].Value, CultureInfo.InvariantCulture);
        var end = start + int.Parse(range[1].Groups["number"].Value, CultureInfo.InvariantCulture) - 1;
        var excludedCount = excluded
            .Select(match => (Start: int.Parse(match.Groups["start"].Value, CultureInfo.InvariantCulture), End: int.Parse(match.Groups["end"].Value, CultureInfo.InvariantCulture)))
            .Sum(exclusion => Math.Max(0, Math.Min(exclusion.End, end) - Math.Max(exclusion.Start, start) + 1));

        return $"Windows' dynamic ports are {start} to {end}, {excludedCount} of them excluded; {bound.Sum(group => group.Count())} ports are bound to no connection ({string.Join(", ", holders)}).";
    }

    // What command writes to its output, run with arguments.
    private static string ReadCommand(string command, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(command, arguments) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })
            ?? throw new InvalidOperationException($"{command} didn't start.");
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return output;
    }

    // The name of the process whose id is processId, or the id where the process has ended.
    private static string GetProcessName(string processId)
    {
        try
        {
            using var process = Process.GetProcessById(int.Parse(processId, CultureInfo.InvariantCulture));

            return $"{process.ProcessName} ({processId})";
        }
        catch (ArgumentException)
        {
            return $"process {processId}, ended";
        }
    }

    // Writes to the output of the check running now, where one is.
    private static void WriteOutput(string message)
    {
        try
        {
            TestContext.Current.TestOutputHelper?.WriteLine(message);
        }
        catch (InvalidOperationException)
        {
            // The check has ended, and its output with it.
        }
    }

    private static string GetFolder(string variable, string fallback)
    {
        var folder = Path.GetFullPath(Environment.GetEnvironmentVariable(variable) ?? Path.Combine(RepositoryFolder.Find(), fallback));

        return Directory.Exists(folder)
            ? folder
            : throw new InvalidOperationException($"{folder} holds no publish; the gate's browser step publishes it first.");
    }

    // A host started for the checks: where it listens, where it answers once ready, and the process it runs in, none for the standalone
    // app, which runs in the checks' own.
    private sealed record StartedHost(Uri Address, Uri? ReadyAddress, WebHostProcess? Process)
    {
        public bool HasExited
            => Process?.HasExited == true;

        public string GetOutput(int count)
            => Process?.GetOutput(count) ?? string.Empty;
    }

    // A host the checks share. It starts as the first check asks for it, and each check asking is handed it once it is making progress
    // and holds it until the check ends, when it lets go of it once the host is again known to make progress. A host makes progress
    // while it answers at its ready address, whatever it answers, or finishes a request, which its log says, so one slowed by a busy
    // machine, however long one answer takes, goes on taking checks, and one that takes requests and finishes none makes none; it has
    // stopped once its process has exited, or once it has done neither for the stall window, the deadline the run keeps for a page
    // that has stopped. A host that has stopped takes no new check, and each check it was
    // handed fails naming it beside the check's own failure; one that exited starts anew for the next check that asks, and one still
    // running is stopped once the last check on it has ended, and started anew for the checks waiting for it. One probe of a host's
    // progress runs at a time, which every check asking for it or letting go of it meanwhile waits for. A check on another host never
    // waits for it, and a check whose own host stopped, asking for it again, fails at once rather than waiting for itself.
    private sealed class SharedHost(string name, Func<Task<StartedHost>> start, HttpClient client)
    {
        // How long a host may go neither answering nor finishing a request before it counts as stopped: the deadline the run keeps for
        // a page that has stopped.
        public static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

        private readonly Lock _lock = new();
        private readonly Dictionary<string, Task<StartedHost>> _checksOnHost = new(StringComparer.Ordinal);
        private Task<StartedHost>? _start;
        private Task<StartedHost>? _stopped;
        private TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private (Task<StartedHost> Starting, Task<bool> IsMakingProgress)? _probe;

        // The host's start now, which the fixture's disposal waits for.
        public Task Starting
        {
            get
            {
                lock (_lock)
                {
                    return _start ?? Task.CompletedTask;
                }
            }
        }

        public async Task<Uri> GetAddressAsync(CancellationToken cancellationToken)
        {
            var checkId = TestContext.Current.Test?.UniqueID;

            while (true)
            {
                Task<StartedHost>? starting = null;
                Task? draining = null;

                lock (_lock)
                {
                    if (_stopped is { } stopped)
                    {
                        if (checkId is not null && _checksOnHost.TryGetValue(checkId, out var held) && ReferenceEquals(held, stopped))
                        {
                            throw new InvalidOperationException($"The host behind {name} stopped making progress while the check ran on it.");
                        }

                        if (IsHeld(stopped))
                        {
                            draining = _drained.Task;
                        }
                        else
                        {
                            _stopped = null;
                            _start = Task.Run(() => RestartAsync(stopped));
                        }
                    }

                    if (draining is null)
                    {
                        starting = _start ??= Task.Run(start);
                    }
                }

                if (draining is not null)
                {
                    await draining.WaitAsync(cancellationToken).ConfigureAwait(false);

                    continue;
                }

                StartedHost host;

                try
                {
                    host = await starting!.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Forget(starting!);

                    throw;
                }

                if (!await ProbeAsync(starting, host).WaitAsync(cancellationToken).ConfigureAwait(false))
                {
                    StopTakingChecks(starting, host);

                    continue;
                }

                if (checkId is not null && Hold(starting, checkId))
                {
                    CheckLifetime.OnCompleted(() => Release(checkId, starting, host));

                    if (host.Process is { } process)
                    {
                        var heldFrom = process.LineCount;
                        LibraryLog.DescribeOnFailure($"the host behind {name}", () => process.GetLinesAfter(heldFrom));
                    }
                }

                return host.Address;
            }
        }

        // Whether the host is making progress, by the probe running now or one started for the asking, where the host is the one
        // taking checks; a host that stopped makes none.
        private Task<bool> ProbeAsync(Task<StartedHost> starting, StartedHost host)
        {
            lock (_lock)
            {
                if (_probe is not { } probe || !ReferenceEquals(probe.Starting, starting) || probe.IsMakingProgress.IsCompleted)
                {
                    probe = (starting, Task.Run(() => IsMakingProgressAsync(host)));
                    _probe = probe;
                }

                return probe.IsMakingProgress;
            }
        }

        // Whether the host makes progress: it answers at its ready address, whatever it answers, or finishes a request, before the stall
        // window passes with neither. A host whose process exited makes none, a host the check loop keeps, whose log the checks don't
        // read, makes progress while it answers, and the standalone app, in the checks' own process, always does.
        private async Task<bool> IsMakingProgressAsync(StartedHost host)
        {
            if (host.ReadyAddress is not { } readyAddress)
            {
                return true;
            }

            using var stall = new CancellationTokenSource(StallTimeout);

            if (host.Process is not { } process)
            {
                return await AnswersAsync(client, readyAddress, stall.Token).ConfigureAwait(false);
            }

            if (process.HasExited)
            {
                return false;
            }

            var finished = process.WaitForFinishedRequestAsync(stall.Token);
            var answered = AnswersAsync(client, readyAddress, stall.Token);
            var first = await Task.WhenAny(finished, answered).ConfigureAwait(false);
            var hasAnswered = first == answered && await answered.ConfigureAwait(false);

            // A host that refused the connection may still finish a request it took before, as one does whose process is about to exit.
            if (first == answered && !hasAnswered)
            {
                await finished.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            return !process.HasExited && (hasAnswered || finished.IsCompletedSuccessfully);
        }


        // The host takes no new check, and each check it was handed is told so, under the lock a check letting go of the host takes, so a
        // check that finds the host stopped as it ends has its failure already; one that exited starts anew for the next check asking,
        // and one still running once the last check on it has ended.
        private void StopTakingChecks(Task<StartedHost> starting, StartedHost host)
        {
            string[] checksOnHost;
            var hasExited = host.HasExited;
            var stop = hasExited
                ? $"The host behind {name} exited"
                : $"The host behind {name} neither answered at {host.ReadyAddress} nor finished a request for {StallTimeout.TotalSeconds} seconds";
            var restart = hasExited ? "another starts in its place" : "it starts anew once the checks on it have ended";
            var output = $"It last wrote:{Environment.NewLine}{host.GetOutput(40)}";

            lock (_lock)
            {
                if (!ReferenceEquals(_start, starting))
                {
                    return;
                }

                _start = null;
                checksOnHost = [.. _checksOnHost.Where(check => ReferenceEquals(check.Value, starting)).Select(check => check.Key)];

                if (!hasExited)
                {
                    _stopped = starting;
                    _drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                    if (checksOnHost.Length == 0)
                    {
                        _drained.TrySetResult();
                    }
                }

                foreach (var checkId in checksOnHost)
                {
                    CheckLifetime.RecordFailure(checkId, $"{stop} while the check ran on it, so {restart}. {output}");
                }
            }

            WriteOutput($"{stop}, so it takes no new check, and {restart}; {checksOnHost.Length} checks were on it. {output}");
        }

        // The host that stopped making progress is stopped, with every process it started, and another starts in its place.
        private async Task<StartedHost> RestartAsync(Task<StartedHost> stopped)
        {
            if ((await stopped.ConfigureAwait(false)).Process is { } process)
            {
                await process.DisposeAsync().ConfigureAwait(false);
            }

            return await start().ConfigureAwait(false);
        }

        // The check holds the host until it ends, where the host it was handed is the one taking checks now.
        private bool Hold(Task<StartedHost> starting, string checkId)
        {
            lock (_lock)
            {
                return ReferenceEquals(_start, starting) && _checksOnHost.TryAdd(checkId, starting);
            }
        }

        // Whether a check still holds the host the start gave.
        private bool IsHeld(Task<StartedHost> starting)
            => _checksOnHost.Values.Any(held => ReferenceEquals(held, starting));

        // The check that ended lets go of the host once the host, still taking checks, is known to be making progress, so a check that
        // ran on it as it stopped fails naming it; the last check to let go of a host that stopped lets its restart go on. The wait is
        // the check's end's own, which no token ends.
        private void Release(string checkId, Task<StartedHost> starting, StartedHost host)
        {
            bool isTakingChecks;

            lock (_lock)
            {
                isTakingChecks = ReferenceEquals(_start, starting);
            }

            if (isTakingChecks && !ProbeAsync(starting, host).GetAwaiter().GetResult())
            {
                StopTakingChecks(starting, host);
            }

            lock (_lock)
            {
                if (_checksOnHost.Remove(checkId) && _stopped is { } stopped && !IsHeld(stopped))
                {
                    _drained.TrySetResult();
                }
            }
        }

        // Lets go of a start, which the next check asking starts anew, where no other check asking did first.
        private bool Forget(Task<StartedHost> starting)
        {
            lock (_lock)
            {
                if (!ReferenceEquals(_start, starting))
                {
                    return false;
                }

                _start = null;

                return true;
            }
        }
    }

    // A browser the checks share: launched as the first check asks for it, and launched anew where its launch failed or where it
    // disconnected, as one that crashed has, which the asking check's output says; a check that had a page in it when it went fails on
    // its own. A check's cancellation token ends its wait for a launch, which goes on for the checks after it.
    private sealed class SharedBrowser(string name, Func<Task<IBrowser>> launch)
    {
        private readonly Lock _lock = new();
        private readonly List<Task<IBrowser>> _launches = [];
        private Task<IBrowser>? _launch;

        public async Task<IBrowser> GetAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                Task<IBrowser> launching;

                lock (_lock)
                {
                    if (_launch is null)
                    {
                        _launch = launch();
                        _launches.Add(_launch);
                    }

                    launching = _launch;
                }

                IBrowser browser;

                try
                {
                    browser = await launching.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch when (launching.IsFaulted || launching.IsCanceled)
                {
                    Forget(launching);

                    throw;
                }

                if (browser.IsConnected)
                {
                    return browser;
                }

                if (Forget(launching))
                {
                    WriteOutput($"{name} disconnected, so another launches in its place.");
                }
            }
        }

        // Every browser launched closes, the ones that disconnected among them.
        public async ValueTask CloseAsync()
        {
            List<Task<IBrowser>> launches;

            lock (_lock)
            {
                launches = [.. _launches];
            }

            foreach (var launching in launches)
            {
                await ((Task)launching).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

                if (launching.IsCompletedSuccessfully)
                {
                    await (await launching.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        // Lets go of a launch, which the next check asking starts anew, where no other check asking did first.
        private bool Forget(Task<IBrowser> launching)
        {
            lock (_lock)
            {
                if (!ReferenceEquals(_launch, launching))
                {
                    return false;
                }

                _launch = null;

                return true;
            }
        }
    }
}
