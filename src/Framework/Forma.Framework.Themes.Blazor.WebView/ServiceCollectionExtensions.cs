namespace Forma.Framework.Themes.Blazor.WebView;

using Forma.Framework.Themes.Browser.Interop;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

/// <summary>Registers the theme services a Blazor Hybrid application needs.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the application's theme state, its theme coordinator, which orders every switch across the web views and keeps each accepted choice in the application's store, the application's switch, and the web views' themes, which each platform's web view attaches to.</summary>
    /// <remarks>The state, the coordinator, the switch and the web views' themes are the application's, one for every web view; the application's store, where the host registers one, is read as the coordinator is first resolved, so a host registers it once for the application, as a singleton.</remarks>
    /// <param name="services">The collection to register into.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddFormaThemeWebViewIntegration(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddLogging();

        // Ahead of the component library's registrations, which then keep these.
        services.AddFormaThemeState(ServiceLifetime.Singleton);
        services.TryAddSingleton(provider => new ApplicationThemeCoordinator(
            provider.GetRequiredService<IThemeState>(),
            provider.GetRequiredService<ThemeRegistry>(),
            provider.GetRequiredService<ILogger<ApplicationThemeCoordinator>>(),
            provider.GetService<IThemePreferenceStore>()));
        services.TryAddSingleton<IThemeSwitch>(provider => new ApplicationThemeSwitch(provider.GetRequiredService<ApplicationThemeCoordinator>()));
        services.TryAddSingleton(provider => new WebViewThemes(
            provider.GetRequiredService<ApplicationThemeCoordinator>(),
            provider.GetService<TimeProvider>() ?? TimeProvider.System,
            provider.GetRequiredService<ILogger<WebViewThemes>>()));
        services.AddFormaThemeCoordination();

        return services;
    }
}
