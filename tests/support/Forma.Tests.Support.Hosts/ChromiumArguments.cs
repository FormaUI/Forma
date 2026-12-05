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
}
