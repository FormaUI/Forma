namespace Forma.Framework.Browser.Blazor.Server;

using Forma.Framework.Browser.Interop;
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;

/// <summary>Registers the browser services an Interactive Server host needs.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the browser services and the circuit handler that renews a circuit's connection as it comes back, refreshing its observations and its text fields' edits.</summary>
    /// <param name="services">The collection to register into.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddFormaBrowserServerIntegration(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddFormaBrowserServices();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<CircuitHandler, BrowserCircuitHandler>(provider => new BrowserCircuitHandler(JSConnection.Get(provider.GetRequiredService<IJSRuntime>()), provider.GetRequiredService<DomBridge>())));

        return services;
    }
}
