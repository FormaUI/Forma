namespace Forma.Blazor.Browser.Tests;

using System.Text.RegularExpressions;

/// <summary>What the culture checks read off a page: the document's language and direction, whether a panel turned interactive, and which runtimes are registered with its culture coordinator.</summary>
public static class CulturePages
{
    // How long a failure's description waits for the page, which answers no script while its main thread is held.
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    // Whether the culture coordinator names the runtime among those registered as expected, and where it doesn't, those it names.
    private const string RegistrationState = """
        ([runtime, isRegistered]) => {
            const registered = document.documentElement.getAttribute('data-forma-culture-registered');

            return (registered ?? '').split(' ').includes(runtime) === isRegistered
                ? { isReached: true }
                : { isReached: false, description: `its <html> names ${registered === null ? 'no runtime' : registered} registered` };
        }
        """;

    /// <summary>Clicks <paramref name="link"/> and waits until the page's address matches <paramref name="address"/>, failing with the address the page started at, the one the link leads to, the one it reached and the document it shows there.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="link">The link followed.</param>
    /// <param name="address">The address the page lands at, from its scheme on.</param>
    /// <returns>A task that completes once the page stands at the address.</returns>
    public static async Task FollowLinkAsync(IPage page, ILocator link, Regex address)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(link);

        var start = page.Url;
        var target = await link.EvaluateAsync<string>("link => link.href").ConfigureAwait(false);
        await link.ClickAsync().ConfigureAwait(false);

        try
        {
            await Assertions.Expect(page).ToHaveURLAsync(address).ConfigureAwait(false);
        }
        catch (PlaywrightException exception)
        {
            Assert.Fail($"{exception.Message}{Environment.NewLine}The link from {start} to {target} reached {page.Url}, whose page {await DescribeLandingAsync(page).ConfigureAwait(false)}");
        }
    }

    /// <summary>The document's language and direction, as <c>he/rtl</c>.</summary>
    /// <param name="page">The page read.</param>
    /// <returns>The language and the direction.</returns>
    public static Task<string> GetDocumentAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync<string>("() => `${document.documentElement.lang}/${document.documentElement.dir}`");
    }

    /// <summary>Expects the document's language and direction to be <paramref name="document"/> as it stands, failing with its address, its heading and its culture marker where they aren't.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="document">The language and the direction, as <c>he/rtl</c>.</param>
    /// <returns>A task that completes once the document is read.</returns>
    public static async Task ExpectDocumentAsync(IPage page, string document)
    {
        ArgumentNullException.ThrowIfNull(page);

        var shown = await GetDocumentAsync(page).ConfigureAwait(false);

        if (shown != document)
        {
            Assert.Fail($"The document at {page.Url} reads {shown} where {document} was expected; its page {await DescribeLandingAsync(page).ConfigureAwait(false)}");
        }
    }

    /// <summary>Waits until the document's language and direction are <paramref name="document"/>.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="document">The language and the direction, as <c>he/rtl</c>.</param>
    /// <param name="timeout">How long to wait, in milliseconds, where a failure's description waits less; the run's deadline for a page that has stopped where none is given.</param>
    /// <returns>A task that completes once the document holds them.</returns>
    public static async Task WaitForDocumentAsync(IPage page, string document, float? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        try
        {
            await page.WaitForFunctionAsync("expected => `${document.documentElement.lang}/${document.documentElement.dir}` === expected", document, new() { Timeout = timeout }).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"The document didn't read {document}: {await DescribeDocumentAsync(page).ConfigureAwait(false)}", exception);
        }
    }

    // The document's language and direction, and the UI culture of the marker it started from, which a page whose coordinator never
    // started lacks.
    private static async Task<string> DescribeDocumentAsync(IPage page)
    {
        try
        {
            return await ReadAsync(page, "() => `it reads ${document.documentElement.lang}/${document.documentElement.dir}, and its culture marker names ${document.head.querySelector('meta[name=\"forma-culture\"]')?.getAttribute('data-ui-culture') ?? 'nothing, since the page carries none'}`").ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return $"it didn't answer a script within {ReadTimeout.TotalSeconds} s, its main thread held";
        }
        catch (PlaywrightException exception)
        {
            return $"it couldn't be read: {exception.Message}";
        }
    }

    // The heading of the check page shown, which names it, beside its document's language, direction and culture marker.
    private static async Task<string> DescribeLandingAsync(IPage page)
    {
        try
        {
            var heading = await ReadAsync(page, "() => document.getElementById('page')?.textContent ?? 'none'").ConfigureAwait(false);

            return $"is headed {heading}; {await DescribeDocumentAsync(page).ConfigureAwait(false)}";
        }
        catch (TimeoutException)
        {
            return $"didn't answer a script within {ReadTimeout.TotalSeconds} s, its main thread held";
        }
        catch (PlaywrightException exception)
        {
            return $"couldn't be read: {exception.Message}";
        }
    }

    // What the page's script answers, within the read timeout.
    private static Task<string> ReadAsync(IPage page, string expression)
        => page.EvaluateAsync<string>(expression).WaitAsync(ReadTimeout);

    /// <summary>Waits until the Server's culture panel on the page is interactive and its circuit's culture state is registered with the page's coordinator, which a switch the panel requests goes through.</summary>
    /// <param name="page">The page read.</param>
    /// <returns>A task that completes once the panel is interactive and its circuit registered.</returns>
    public static async Task WaitForPanelAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        await Assertions.Expect(page.Locator("#interactive")).ToHaveTextAsync("True").ConfigureAwait(false);
        await WaitForRegistrationAsync(page, "server").ConfigureAwait(false);
    }

    /// <summary>Waits until the page's culture coordinator names <paramref name="runtime"/> among the runtimes whose culture states are registered with it, or, where <paramref name="isRegistered"/> is <see langword="false"/>, no longer names it, for as long as the page goes on changing.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="runtime">The runtime, <c>server</c> or <c>webassembly</c>.</param>
    /// <param name="isRegistered">Whether the runtime is to be registered.</param>
    /// <returns>A task that completes once the coordinator names the runtime as expected.</returns>
    /// <remarks>The coordinator names a runtime in <c>data-forma-culture-registered</c> on <c>&lt;html&gt;</c> from the moment its state has adopted the page's pair until it is released, as a circuit is once the client closes it.</remarks>
    public static Task WaitForRegistrationAsync(IPage page, string runtime, bool isRegistered = true)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(runtime);

        return ComponentChecks.WaitForPageStateAsync(
            page,
            RegistrationState,
            new object[] { runtime, isRegistered },
            $"The page's culture coordinator didn't {(isRegistered ? "name" : "let go of")} the {runtime} runtime's registration");
    }
}
