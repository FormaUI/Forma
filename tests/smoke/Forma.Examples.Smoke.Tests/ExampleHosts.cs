namespace Forma.Examples.Smoke.Tests;

using Forma.Tests.Shared;

/// <summary>The example hosts the smoke checks drive, published from Forma's packages: the Web Apps running on ports of their own choosing, the Blazor Hybrid applications' publishes, and the browser the Web Apps' pages open in.</summary>
/// <remarks>The gate's browser step publishes every example and names their folder in <c>FORMA_BROWSER_EXAMPLES</c>, the Blazor Hybrid ones on Windows alone, the one platform WebView2 runs on; <c>FORMA_BROWSER_VISIBLE</c> opens a visible window instead of a headless one. A Web App that exited, or the browser once it disconnected, starts anew for the next check that opens a page, whose output says so.</remarks>
public sealed class ExampleHosts : IAsyncLifetime
{
    // Whether the browser opens visible windows rather than headless ones.
    private static readonly bool IsVisible = Environment.GetEnvironmentVariable("FORMA_BROWSER_VISIBLE") is not null;

    private readonly Dictionary<string, WebHostProcess> _webApps = new(StringComparer.Ordinal);
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    /// <summary>The folder each example host was published to a folder of its own in.</summary>
    public string ExamplesFolder { get; } = Path.GetFullPath(Environment.GetEnvironmentVariable("FORMA_BROWSER_EXAMPLES") ?? Path.Combine(RepositoryFolder.Find(), "artifacts", "browser", "examples"));

    /// <inheritdoc />
    /// <remarks>Every check's expectations wait 30 seconds, one deadline for the run set before any check runs, a guard against a page that stopped
    /// rather than a limit on a slow one.</remarks>
    public async ValueTask InitializeAsync()
    {
        Assertions.SetDefaultExpectTimeout(30000);

        if (!Directory.Exists(ExamplesFolder))
        {
            throw new InvalidOperationException($"{ExamplesFolder} holds no publish; the gate's browser step publishes it first.");
        }

        try
        {
            foreach (var name in (string[])["Coordinated", "Independent"])
            {
                _webApps[name] = await StartWebAppAsync(name).ConfigureAwait(false);
            }

            _playwright = await Playwright.CreateAsync().ConfigureAwait(false);
            _browser = await LaunchBrowserAsync().ConfigureAwait(false);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(false);

            throw;
        }
    }

    /// <summary>Opens the page of the Web App example <paramref name="name"/> names, in a context of its own, which closes where the page fails to open.</summary>
    /// <param name="name">The example's name, its project's without the <c>Forma.Examples</c> prefix.</param>
    /// <returns>The page and the context that owns it.</returns>
    /// <exception cref="AggregateException">The page failed to open and its context failed to close; it holds both failures.</exception>
    public async Task<(IBrowserContext Context, IPage Page)> OpenPageAsync(string name)
    {
        var webApp = await GetWebAppAsync(name).ConfigureAwait(false);
        var context = await (await GetBrowserAsync().ConfigureAwait(false)).NewContextAsync(new() { BaseURL = webApp.Address.ToString() }).ConfigureAwait(false);

        try
        {
            var page = await context.NewPageAsync().ConfigureAwait(false);

            if (IsVisible)
            {
                await ChromiumWindows.MaximizeAsync(page).ConfigureAwait(false);
            }

            await PageNavigations.GotoAsync(page, string.Empty).ConfigureAwait(false);

            return (context, page);
        }
        catch (Exception exception)
        {
            try
            {
                await context.CloseAsync().ConfigureAwait(false);
            }
            catch (Exception closeFailure)
            {
                throw new AggregateException(exception, closeFailure);
            }

            throw;
        }
    }

    /// <summary>Starts the Blazor Hybrid example <paramref name="name"/> names from its publish, keeping its settings in <paramref name="settingsFolder"/>, skipping the check where WebView2 can't run.</summary>
    /// <param name="name">The example's name, its project's without the <c>Forma.Examples</c> prefix.</param>
    /// <param name="settingsFolder">The folder the example keeps its settings in, the culture among them, which the example reads from <c>FORMA_EXAMPLE_SETTINGS</c>.</param>
    /// <returns>The application, its first web view opening.</returns>
    public Task<WebViewApplication> StartApplicationAsync(string name, string settingsFolder)
        => WebViewApplication.StartAsync(Path.Combine(ExamplesFolder, name), $"Forma.Examples.{name}", new Dictionary<string, string> { ["FORMA_EXAMPLE_SETTINGS"] = settingsFolder }, TestContext.Current.CancellationToken);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_browser is not null)
            {
                await _browser.DisposeAsync().ConfigureAwait(false);
                _browser = null;
            }

            _playwright?.Dispose();
            _playwright = null;
        }
        finally
        {
            foreach (var webApp in _webApps.Values)
            {
                await webApp.DisposeAsync().ConfigureAwait(false);
            }

            _webApps.Clear();
        }
    }

    // Chrome, in a headless window or a visible one.
    private Task<IBrowser> LaunchBrowserAsync()
        => _playwright!.Chromium.LaunchAsync(new()
        {
            Channel = "chrome",
            Headless = !IsVisible,
            Args = [ChromiumArguments.NoSpellingDictionary],
        });

    // The browser, launched anew where the one before it disconnected, as one that crashed has.
    private async Task<IBrowser> GetBrowserAsync()
    {
        if (_browser is { IsConnected: false } disconnected)
        {
            TestContext.Current.TestOutputHelper?.WriteLine("Chrome disconnected, so another launches in its place.");
            await disconnected.DisposeAsync().ConfigureAwait(false);
            _browser = await LaunchBrowserAsync().ConfigureAwait(false);
        }

        return _browser!;
    }

    // A Web App answers its page alone, as a host built from the README does.
    private Task<WebHostProcess> StartWebAppAsync(string name)
        => WebHostProcess.StartAsync(Path.Combine(ExamplesFolder, name), $"Forma.Examples.{name}.dll", string.Empty);

    // The Web App running, started anew where the one before it exited; the checks run one at a time, so no other check is on it.
    private async Task<WebHostProcess> GetWebAppAsync(string name)
    {
        var webApp = _webApps[name];

        if (webApp.HasExited)
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"The {name} example exited, so another starts in its place. It last wrote:{Environment.NewLine}{webApp.GetOutput(40)}");
            await webApp.DisposeAsync().ConfigureAwait(false);
            webApp = await StartWebAppAsync(name).ConfigureAwait(false);
            _webApps[name] = webApp;
        }

        return webApp;
    }
}
