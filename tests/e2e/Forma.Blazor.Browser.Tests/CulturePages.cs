namespace Forma.Blazor.Browser.Tests;

using System.Text.RegularExpressions;

/// <summary>What the culture checks read off a page: the document's language and direction, and whether a panel turned interactive.</summary>
public static class CulturePages
{
    // How long a failure's description waits for the page, which answers no script while its main thread is held.
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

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
            await Assertions.Expect(page).ToHaveURLAsync(address, new() { Timeout = 30000 }).ConfigureAwait(false);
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
    /// <param name="timeout">How long to wait, in milliseconds.</param>
    /// <returns>A task that completes once the document holds them.</returns>
    public static async Task WaitForDocumentAsync(IPage page, string document, float timeout = 15000)
    {
        ArgumentNullException.ThrowIfNull(page);

        try
        {
            await page.WaitForFunctionAsync("expected => `${document.documentElement.lang}/${document.documentElement.dir}` === expected", document, new() { Timeout = timeout }).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"The document didn't read {document} within {timeout} ms: {await DescribeDocumentAsync(page).ConfigureAwait(false)}", exception);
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

    /// <summary>Waits until the Server's culture panel on the page is interactive.</summary>
    /// <param name="page">The page read.</param>
    /// <returns>A task that completes once the panel is interactive.</returns>
    public static async Task WaitForPanelAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        await Assertions.Expect(page.Locator("#interactive")).ToHaveTextAsync("True", new() { Timeout = 30000 }).ConfigureAwait(false);
    }
}
