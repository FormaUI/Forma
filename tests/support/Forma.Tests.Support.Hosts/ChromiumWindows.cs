namespace Forma.Tests.Hosts;

using Microsoft.Playwright;

/// <summary>The windows a visible Chromium opens for the checks' pages.</summary>
public static class ChromiumWindows
{
    /// <summary>Maximizes the window showing <paramref name="page"/>, so it fills the screen's work area, the page keeping the viewport its context gives it.</summary>
    /// <remarks>
    /// Chromium opens each new window a step further down and right than the one before, which carries a run's windows off the screen once it
    /// has opened a context for enough checks; a maximized window fills the work area wherever the one before it stood. The page reports its
    /// context's viewport as the screen, so the system, which knows the work area, sizes the window rather than the page.
    /// </remarks>
    /// <param name="page">A page of a visible Chromium.</param>
    public static async Task MaximizeAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var session = await page.Context.NewCDPSessionAsync(page).ConfigureAwait(false);

        try
        {
            var window = await session.SendAsync("Browser.getWindowForTarget").ConfigureAwait(false)
                ?? throw new InvalidOperationException("Chromium answered no window for the page.");
            var bounds = new Dictionary<string, object> { ["windowState"] = "maximized" };

            await session.SendAsync("Browser.setWindowBounds", new Dictionary<string, object> { ["windowId"] = window.GetProperty("windowId").GetInt32(), ["bounds"] = bounds }).ConfigureAwait(false);
        }
        finally
        {
            await session.DetachAsync().ConfigureAwait(false);
        }
    }
}
