namespace Forma.Framework.Themes.Blazor.WebView;

/// <summary>The application's switch under Blazor Hybrid, which requests each change of the application's theme coordinator, so a component in any web view and the host's native code switch through one entry point.</summary>
/// <param name="coordinator">The application's theme coordinator.</param>
internal sealed class ApplicationThemeSwitch(ApplicationThemeCoordinator coordinator) : IThemeSwitch
{
    /// <inheritdoc />
    /// <remarks>
    /// The switch is accepted at once, and completes once every subscriber of the state has been notified and the application's store holds it
    /// or a newer choice; each web view's documents follow it on the web view's own thread. A theme that isn't registered fails at once with
    /// <see cref="InvalidOperationException"/>, before anything changes, and a store's write that fails fails the switch with the store's
    /// exception, the choice staying accepted.
    /// </remarks>
    public Task SwitchAsync(ThemeChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        return coordinator.SwitchAsync(choice);
    }
}
