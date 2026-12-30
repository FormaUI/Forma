namespace Forma.Blazor.Browser.Tests;

/// <summary>What the reconnect notice writes in each language a check reads it in, and the check that the texts it shows, the time to the next attempt among them, and their direction are all of one culture.</summary>
internal static class ReconnectNotices
{
    /// <summary>The notice, by the id Blazor finds it by.</summary>
    public const string Selector = "#components-reconnect-modal";

    /// <summary>The set of texts the notice shows, one of a set for each culture it carries.</summary>
    public const string ShownTexts = $"{Selector} [data-forma-reconnect-texts]:not([hidden])";

    /// <summary>What the notice writes in English, left to right.</summary>
    public static ReconnectNoticeTexts English { get; } = new(
        "en",
        "ltr",
        "Connection Interrupted",
        "Reconnecting to the server…",
        "Couldn't reconnect to the server. Check your connection, then retry.",
        "Trying again in 2 seconds.",
        "Retry");

    /// <summary>What the notice writes in Hebrew, right to left, from the Hebrew language pack.</summary>
    public static ReconnectNoticeTexts Hebrew { get; } = new(
        "he",
        "rtl",
        "החיבור נקטע",
        "מתחבר מחדש לשרת…",
        "לא ניתן היה להתחבר מחדש לשרת. בדוק את החיבור ונסה שוב.",
        "ניסיון נוסף בעוד שתי שניות.",
        "נסה שוב");

    /// <summary>What the notice writes in the direction a check reads it in: English left to right, and Hebrew right to left.</summary>
    /// <param name="direction"><c>ltr</c> or <c>rtl</c>.</param>
    /// <returns>The notice's texts.</returns>
    public static ReconnectNoticeTexts InDirection(string direction)
        => direction == "rtl" ? Hebrew : English;

    /// <summary>Expects the notice, reconnecting two seconds before Blazor's next attempt, to show one set of texts, its heading, its message and the time to that attempt in the language the set declares, running in that language's direction, and to be named by its heading.</summary>
    /// <param name="page">The page the notice is open in.</param>
    /// <returns>The texts of the language the set shown declares.</returns>
    public static async Task<ReconnectNoticeTexts> ExpectReconnectingInOneCultureAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var shown = page.Locator(ShownTexts);
        await Assertions.Expect(shown).ToHaveCountAsync(1).ConfigureAwait(false);
        var language = await shown.GetAttributeAsync("lang").ConfigureAwait(false);
        var texts = language?.Split('-')[0] switch
        {
            "en" => English,
            "he" => Hebrew,
            _ => throw new Xunit.Sdk.XunitException($"The notice showed texts in the language '{language}', which the check has no texts for."),
        };

        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = texts.Heading })).ToBeVisibleAsync().ConfigureAwait(false);
        await Assertions.Expect(shown.GetByRole(AriaRole.Heading, new() { Name = texts.Heading })).ToBeVisibleAsync().ConfigureAwait(false);
        await Assertions.Expect(shown.GetByText(texts.Reconnecting)).ToBeVisibleAsync().ConfigureAwait(false);
        await Assertions.Expect(shown.Locator(".forma-reconnect-notice-time")).ToHaveTextAsync(texts.NextAttemptInTwoSeconds).ConfigureAwait(false);
        Assert.Equal(texts.Direction, await shown.EvaluateAsync<string>("texts => getComputedStyle(texts.querySelector('.forma-reconnect-notice-heading')).direction").ConfigureAwait(false));

        return texts;
    }
}

/// <summary>What the reconnect notice writes in one language, and the direction it runs in.</summary>
/// <param name="Language">The language, as <c>en</c>.</param>
/// <param name="Direction"><c>ltr</c> or <c>rtl</c>.</param>
/// <param name="Heading">The heading, which names the notice.</param>
/// <param name="Reconnecting">The message while Blazor reconnects.</param>
/// <param name="Failed">The message once Blazor gives up.</param>
/// <param name="NextAttemptInTwoSeconds">The time to the next attempt, two seconds before it.</param>
/// <param name="Retry">The Retry button's name.</param>
internal sealed record ReconnectNoticeTexts(string Language, string Direction, string Heading, string Reconnecting, string Failed, string NextAttemptInTwoSeconds, string Retry);
