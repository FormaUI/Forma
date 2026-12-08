namespace Forma.Tests.Hosts;

/// <summary>The arguments every Chromium the checks start runs with, a web view's among them, which pin what the browser would otherwise take from the machine and its network.</summary>
public static class ChromiumArguments
{
    /// <summary>The rule that resolves no address for the host Chromium downloads its spelling dictionaries from, so the browser holds no dictionary and checks no spelling in a page's renderer.</summary>
    /// <remarks>
    /// Chrome on Linux checks spelling with the dictionary it downloaded, on a page's main thread, so a text area holding megabytes of words
    /// it doesn't know holds that thread for minutes, and whether it does depends on whether the download had arrived.
    /// </remarks>
    public const string NoSpellingDictionary = "--host-resolver-rules=MAP redirector.gvt1.com ~NOTFOUND";

    /// <summary>The switch that keeps Chromium on Windows connecting from the port the system assigns, rather than one it picks at random.</summary>
    /// <remarks>
    /// Chromium on Windows 11 and Windows Server 2025 binds a random local port before it connects, and a port the system still holds, as one
    /// of the many a check's closed connections leave waiting, fails the request with <c>net::ERR_NO_BUFFER_SPACE</c>. Playwright's own
    /// switches disable the feature in a Chromium it launches, where a second <c>--disable-features</c> would replace them, so a web view
    /// alone takes this one, merged with the features it disables itself.
    /// </remarks>
    public const string NoTcpPortRandomization = "--disable-features=TcpPortRandomizationWin";
}
