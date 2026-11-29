namespace Forma.Blazor;

using Forma.Framework.Culture.Blazor.WebView;
using Forma.Framework.Themes.Browser.Interop;
using Forma.Framework.Themes.WebView;

using Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Forma in a Blazor Hybrid application.</summary>
public static class WebViewServiceCollectionExtensions
{
    /// <summary>Registers Forma UI services and integrates them with the Blazor Hybrid host.</summary>
    /// <remarks>Whatever the application registered first stays in place. It registers the culture's and the theme's WebView halves.</remarks>
    /// <param name="services">The collection to register into.</param>
    /// <param name="configure">Sets the WebView integration's options.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddFormaWebViewIntegration(this IServiceCollection services, Action<WebViewIntegrationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new WebViewIntegrationOptions();
        configure?.Invoke(options);

        // Ahead of the neutral registration, so the culture's and the theme's states and switches are the application's.
        services.AddFormaCultureWebViewIntegration(options.CultureArrangement);
        services.AddFormaThemeWebViewIntegration();

        // The theme picker's registration in each web view's scope, which leaves the application's switch in place.
        services.AddFormaThemeCoordination();

        return services.AddFormaUIServices(options.InputRouting);
    }
}
