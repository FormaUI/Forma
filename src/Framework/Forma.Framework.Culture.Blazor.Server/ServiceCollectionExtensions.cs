namespace Forma.Framework.Culture.Blazor.Server;

using Forma.Framework.Culture.Browser.Interop;

using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>Registers the culture services an Interactive Server host needs.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the culture state, its registration with the page's culture coordinator, the switch that requests through the coordinator, the policy the page publishes for it, the circuit handler that applies the state before every inbound activity and registers it with each connection, and the address the reader asked for where a request rendering a page was re-executed.</summary>
    /// <param name="services">The collection to register into.</param>
    /// <param name="policy">How a switch persists the pair it accepts; <see langword="null"/> takes <see cref="CultureSwitchPolicy.Default"/>.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddFormaCultureServerIntegration(this IServiceCollection services, CultureSwitchPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpContextAccessor();
        services.TryAddSingleton<IRequestedAddressSource>(provider => new RequestedAddressSource(provider.GetRequiredService<IHttpContextAccessor>()));
        services.AddFormaCultureSwitchPolicy(policy);
        services.AddFormaCultureCoordination();
        services.TryAddScoped<ICultureSwitch>(provider => new CoordinatedCultureSwitch(provider.GetRequiredService<CultureCoordinatorRegistration>(), provider.GetService<ICultureAddressing>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<CircuitHandler, CultureCircuitHandler>(provider => new CultureCircuitHandler(provider.GetRequiredService<ICultureState>(), provider.GetRequiredService<CultureCoordinatorRegistration>())));

        return services;
    }
}
