namespace Forma.Framework.Themes.Blazor.WebView.Maui;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.Hosting;

/// <summary>Registers what attaches MAUI's web views to the application's theme choice.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the attachment of every MAUI web view to the application's theme choice, made as each web view starts, before its first navigation, and the application's store read as the application starts.</summary>
    /// <param name="services">The collection to register into.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddFormaThemeMauiIntegration(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddEnumerable(ServiceDescriptor.Transient<IMauiInitializeService, MauiWebViewThemes>(_ => new MauiWebViewThemes()));

        return services;
    }
}
