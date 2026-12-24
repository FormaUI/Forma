namespace Forma.Blazor.Browser.Tests;

/// <summary>A page's touch screen, which a check drags a finger across as a phone's screen sends a finger's touches.</summary>
/// <remarks>
/// The touches go to the page through Chromium's DevTools protocol, so the browser pans what a finger's drag pans, as its
/// <c>touch-action</c> rules allow, where a script's scroll ignores them. A page whose pointer is fine is given a touch screen Chromium
/// emulates, which also turns its pointer coarse.
/// </remarks>
public sealed class TouchScreen
{
    // The moves a drag reaches the page in, as a finger's travel reaches it in steps.
    private const int DragSteps = 12;

    private readonly ICDPSession _session;

    private TouchScreen(ICDPSession session)
    {
        _session = session;
    }

    /// <summary>Opens the touch screen of <paramref name="page"/>: the page's own where its pointer is coarse, and one Chromium emulates where it's fine.</summary>
    /// <param name="page">A page of Chromium or of a Chromium web view.</param>
    /// <returns>The touch screen.</returns>
    public static async Task<TouchScreen> OpenAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var session = await page.Context.NewCDPSessionAsync(page).ConfigureAwait(false);

        if (!await page.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches").ConfigureAwait(false))
        {
            await session.SendAsync("Emulation.setTouchEmulationEnabled", new Dictionary<string, object> { ["enabled"] = true, ["maxTouchPoints"] = 1 }).ConfigureAwait(false);
        }

        return new TouchScreen(session);
    }

    /// <summary>Drags a finger from the middle of <paramref name="target"/> by the distance given, and lifts it.</summary>
    /// <param name="target">The element the finger lands on.</param>
    /// <param name="x">The distance across, in CSS pixels, positive to the right.</param>
    /// <param name="y">The distance down, in CSS pixels, positive downward.</param>
    /// <returns>A task that completes once the finger is lifted.</returns>
    public async Task DragAsync(ILocator target, float x, float y)
    {
        ArgumentNullException.ThrowIfNull(target);

        var box = await target.BoundingBoxAsync().ConfigureAwait(false)
            ?? throw new InvalidOperationException($"{target} draws no box for a finger to land on.");
        var startX = box.X + (box.Width / 2);
        var startY = box.Y + (box.Height / 2);

        await TouchAsync("touchStart", [new Dictionary<string, object> { ["x"] = startX, ["y"] = startY }]).ConfigureAwait(false);

        for (var step = 1; step <= DragSteps; step++)
        {
            await TouchAsync("touchMove", [new Dictionary<string, object> { ["x"] = startX + (x * step / DragSteps), ["y"] = startY + (y * step / DragSteps) }]).ConfigureAwait(false);
        }

        await TouchAsync("touchEnd", []).ConfigureAwait(false);
    }

    // Sends a touch of the type given with the points still on the screen.
    private async Task TouchAsync(string type, Dictionary<string, object>[] points)
        => await _session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object> { ["type"] = type, ["touchPoints"] = points }).ConfigureAwait(false);
}
