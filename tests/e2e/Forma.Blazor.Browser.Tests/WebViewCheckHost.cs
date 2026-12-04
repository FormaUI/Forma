namespace Forma.Blazor.Browser.Tests;

using Forma.Tests.Shared;

/// <summary>The WebView check host, the Blazor Hybrid application whose native windows each render the components to a web view named for the order it opened in.</summary>
/// <remarks>The gate publishes it on Windows, the one platform WebView2 runs on, and names its folder in <c>FORMA_BROWSER_WEBVIEW</c>.</remarks>
public static class WebViewCheckHost
{
    // Whether a page is the one of the web view a name names, rendering interactively.
    private const string RenderingState = "name => document.querySelector('#web-view')?.textContent === name && document.querySelector('#runtime')?.textContent === 'WebView True'";

    /// <summary>Starts a check host of the check running now's own, which stops should the check pass its limit, skipping the check where WebView2 can't run.</summary>
    /// <param name="environment">The environment variables the check host starts with beside its own, by name.</param>
    /// <returns>The application, its first web view <c>A</c> opening.</returns>
    public static async Task<WebViewApplication> StartAsync(IReadOnlyDictionary<string, string>? environment = null)
    {
        var application = await StartApplicationAsync(environment, TestContext.Current.CancellationToken).ConfigureAwait(false);
        CheckLifetime.AddEnd("its WebView check host", () => application.DisposeAsync().AsTask());

        return application;
    }

    /// <summary>Starts a check host that outlives the check that asks for it, as the one the component checks share, skipping the check where WebView2 can't run.</summary>
    /// <param name="environment">The environment variables the check host starts with beside its own, by name.</param>
    /// <returns>The application, its first web view <c>A</c> opening.</returns>
    public static Task<WebViewApplication> StartSharedAsync(IReadOnlyDictionary<string, string>? environment = null)
        => StartApplicationAsync(environment, CancellationToken.None);

    /// <summary>The address of the check host's blank page, which Blazor never starts on, under the name of the web view <paramref name="name"/> names, which the web view is found by.</summary>
    /// <param name="name">The web view's name.</param>
    /// <returns>The address, from the check host's root.</returns>
    public static string GetBlankPath(string name)
        => $"/blank.html#{name}";

    /// <summary>Finds the page of the check host's web view <paramref name="name"/> names, once it renders interactively.</summary>
    /// <param name="application">The check host.</param>
    /// <param name="name">The web view's name, <c>A</c> for the first.</param>
    /// <returns>The web view's page.</returns>
    public static Task<IPage> GetWebViewAsync(this WebViewApplication application, string name)
    {
        ArgumentNullException.ThrowIfNull(application);

        return application.FindWebViewAsync(RenderingState, name, $"named {name} rendered interactively", cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Whether <paramref name="page"/> is the page of the check host's web view <paramref name="name"/> names, rendering interactively.</summary>
    /// <param name="page">The page asked.</param>
    /// <param name="name">The web view's name, <c>A</c> for the first.</param>
    /// <returns>Whether it is.</returns>
    /// <exception cref="PlaywrightException">The page closed or crashed.</exception>
    public static async Task<bool> IsRenderingAsync(IPage page, string name)
    {
        ArgumentNullException.ThrowIfNull(page);

        return await page.EvaluateAsync<bool>(RenderingState, name).ConfigureAwait(false);
    }

    /// <summary>Finds the page of the check host's web view <paramref name="name"/> names, once it shows the blank page <see cref="GetBlankPath"/> gives it.</summary>
    /// <param name="application">The check host.</param>
    /// <param name="name">The web view's name.</param>
    /// <returns>The web view's page.</returns>
    public static Task<IPage> GetBlankWebViewAsync(this WebViewApplication application, string name)
    {
        ArgumentNullException.ThrowIfNull(application);

        return application.FindWebViewAsync("path => location.href.endsWith(path)", GetBlankPath(name), $"named {name} at its blank page", cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Waits until the native window of the check host's web view <paramref name="name"/> names has closed, as Windows reports the application's windows changing.</summary>
    /// <param name="application">The check host.</param>
    /// <param name="name">The web view's name.</param>
    /// <returns>A task that completes once the native window is gone.</returns>
    public static async Task WaitForWindowClosedAsync(this WebViewApplication application, string name)
    {
        ArgumentNullException.ThrowIfNull(application);

        var title = $"Forma WebView check {name}";
        using var events = await NativeWindowEvents.WatchAsync(application.ProcessId).ConfigureAwait(false);
        await events.WaitAsync(
            () => !NativeWindows.Find(application.ProcessId).Any(window => NativeWindows.GetTitle(window) == title),
            () => $"The native window of the web view {name} didn't close; the application shows {string.Join(", ", NativeWindows.Find(application.ProcessId).Select(NativeWindows.GetTitle))}",
            TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Opens the check host's second web view, <c>B</c>, from its first, <c>A</c>, once both render interactively.</summary>
    /// <param name="application">The check host.</param>
    /// <returns>The two web views' pages, the first's ahead.</returns>
    public static async Task<(IPage First, IPage Second)> OpenTwoWebViewsAsync(this WebViewApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        var first = await application.GetWebViewAsync("A").ConfigureAwait(false);
        await first.Locator("#open").ClickAsync().ConfigureAwait(false);
        var second = await application.GetWebViewAsync("B").ConfigureAwait(false);

        return (first, second);
    }

    // The check host, started from its publish, which FORMA_BROWSER_WEBVIEW names, or the gate's; the token ends the start.
    private static Task<WebViewApplication> StartApplicationAsync(IReadOnlyDictionary<string, string>? environment, CancellationToken cancellationToken)
        => WebViewApplication.StartAsync(Environment.GetEnvironmentVariable("FORMA_BROWSER_WEBVIEW") ?? Path.Combine(RepositoryFolder.Find(), "artifacts", "browser", "webview"), "Forma.Blazor.Browser.WebView", environment, cancellationToken);
}
