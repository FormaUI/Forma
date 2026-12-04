namespace Forma.Blazor.Browser.Tests;

// The one place a check focuses a control or presses a key on it, each once the control stands in the state the check expects of it,
// since Playwright's own focus and press wait for no state of the element.
public static partial class ComponentChecks
{
    /// <summary>Focuses <paramref name="control"/> once it is enabled, as a control whose keys a script answers is once that script has attached.</summary>
    /// <param name="control">The control.</param>
    /// <returns>A task that completes once the control is focused.</returns>
    /// <remarks>A control focused while it stands disabled takes no focus, so the keys pressed after it would reach whatever holds the focus instead. In an early run, a control standing disabled has the page's scripts released first, since a reader waits for it to answer, while one enabled already is focused as the scripts are held.</remarks>
    public static async Task FocusWhenEnabledAsync(ILocator control)
    {
        await WaitForEnabledAsync(control).ConfigureAwait(false);
        await control.FocusAsync().ConfigureAwait(false);
    }

    /// <summary>Presses <paramref name="key"/> on <paramref name="control"/> once it is enabled, as a control whose keys a script answers is once that script has attached.</summary>
    /// <param name="control">The control.</param>
    /// <param name="key">The key, or a combination of keys, as Playwright names them.</param>
    /// <returns>A task that completes once the key is pressed.</returns>
    /// <remarks>A key pressed on a control while it stands disabled reaches nothing. In an early run, a control standing disabled has the page's scripts released first, since a reader waits for it to answer, while one enabled already takes the key as the scripts are held.</remarks>
    public static async Task PressWhenEnabledAsync(ILocator control, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await WaitForEnabledAsync(control).ConfigureAwait(false);
        await control.PressAsync(key).ConfigureAwait(false);
    }

    /// <summary>Focuses <paramref name="control"/> once it stands disabled with a reason, which keeps it in reach of the keyboard.</summary>
    /// <param name="control">The control.</param>
    /// <returns>A task that completes once the control is focused.</returns>
    public static async Task FocusDisabledAsync(ILocator control)
    {
        ArgumentNullException.ThrowIfNull(control);

        await Assertions.Expect(control).ToBeDisabledAsync().ConfigureAwait(false);
        await control.FocusAsync().ConfigureAwait(false);
    }

    /// <summary>Presses <paramref name="key"/> on <paramref name="control"/> once it stands disabled with a reason, which keeps it in reach of the keyboard and refuses what the key would do.</summary>
    /// <param name="control">The control.</param>
    /// <param name="key">The key, or a combination of keys, as Playwright names them.</param>
    /// <returns>A task that completes once the key is pressed.</returns>
    public static async Task PressDisabledAsync(ILocator control, string key)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await Assertions.Expect(control).ToBeDisabledAsync().ConfigureAwait(false);
        await control.PressAsync(key).ConfigureAwait(false);
    }

    // Waits until the control is enabled, releasing an early run's scripts first where it stands disabled, since what it waits for is
    // theirs to draw.
    private static async Task WaitForEnabledAsync(ILocator control)
    {
        ArgumentNullException.ThrowIfNull(control);

        if (!await control.IsEnabledAsync().ConfigureAwait(false))
        {
            await ScriptHold.ReleaseAsync(control.Page).ConfigureAwait(false);
        }

        await Assertions.Expect(control).ToBeEnabledAsync().ConfigureAwait(false);
    }
}
