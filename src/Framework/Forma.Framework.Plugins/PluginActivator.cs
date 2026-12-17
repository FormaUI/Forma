namespace Forma.Framework.Plugins;

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

/// <summary>Builds one owner's plugins from its registrations, resolving what each constructor asks for.</summary>
internal static class PluginActivator
{
    public static PluginScope<TPlugin> Activate<TPlugin>(
        IReadOnlyList<PluginRegistration<TPlugin>> registrations,
        IServiceProvider services)
        where TPlugin : class, IPlugin
    {
        // The same plugin registered in two places is two plugins, each with its own options.
        var builtPlugins = new Dictionary<PluginRegistration<TPlugin>, TPlugin>();
        var registrationsInProgress = new HashSet<PluginRegistration<TPlugin>>();

        try
        {
            foreach (var registration in registrations)
            {
                Build(registration, registrations, services, builtPlugins, registrationsInProgress);
            }
        }
        catch
        {
            DisposeBuilt(registrations, builtPlugins);
            throw;
        }

        // A plugin built as another's constructor argument can be built before its owner, so owners are named once every
        // plugin is built.
        var instances = new Dictionary<PluginRegistration<TPlugin>, PluginInstance<TPlugin>>();

        PluginInstance<TPlugin> GetInstance(PluginRegistration<TPlugin> registration)
        {
            if (!instances.TryGetValue(registration, out var instance))
            {
                instance = new PluginInstance<TPlugin>
                {
                    Plugin = builtPlugins[registration],
                    Owner = registration.Owner is { } owner && builtPlugins.ContainsKey(owner) ? GetInstance(owner) : null,
                    IsAutonomous = registration.Factory is not null,
                };
                instances[registration] = instance;
            }

            return instance;
        }

        return new PluginScope<TPlugin>([.. registrations.Select(GetInstance)]);
    }

    // What activation built before a plugin failed is disposed where it disposes without being awaited.
    private static void DisposeBuilt<TPlugin>(
        IReadOnlyList<PluginRegistration<TPlugin>> registrations,
        Dictionary<PluginRegistration<TPlugin>, TPlugin> builtPlugins)
        where TPlugin : class, IPlugin
    {
        foreach (var registration in registrations)
        {
            if (registration.Factory is null && builtPlugins.TryGetValue(registration, out var plugin) && plugin is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    private static TPlugin Build<TPlugin>(
        PluginRegistration<TPlugin> registration,
        IReadOnlyList<PluginRegistration<TPlugin>> registrations,
        IServiceProvider services,
        Dictionary<PluginRegistration<TPlugin>, TPlugin> builtPlugins,
        HashSet<PluginRegistration<TPlugin>> registrationsInProgress)
        where TPlugin : class, IPlugin
    {
        if (builtPlugins.TryGetValue(registration, out var already))
        {
            return already;
        }

        if (!registrationsInProgress.Add(registration))
        {
            throw new InvalidOperationException(
                $"{registration.PluginType.Name} takes a plugin that takes it back, so neither can be built; break the cycle by having one of them ask for what it needs at the point it is used instead.");
        }

        TPlugin plugin;

        if (registration.Factory is { } factory)
        {
            registrationsInProgress.Remove(registration);
            plugin = factory(services);
        }
        else
        {
            var constructor = GetConstructor(registration.PluginType);
            var arguments = constructor
                .GetParameters()
                .Select(parameter => Resolve(parameter, registration, registrations, services, builtPlugins, registrationsInProgress))
                .ToArray();

            registrationsInProgress.Remove(registration);
            plugin = (TPlugin)constructor.Invoke(arguments);
        }

        builtPlugins[registration] = plugin;

        return plugin;
    }

    private static object? Resolve<TPlugin>(
        ParameterInfo parameter,
        PluginRegistration<TPlugin> registration,
        IReadOnlyList<PluginRegistration<TPlugin>> registrations,
        IServiceProvider services,
        Dictionary<PluginRegistration<TPlugin>, TPlugin> builtPlugins,
        HashSet<PluginRegistration<TPlugin>> registrationsInProgress)
        where TPlugin : class, IPlugin
    {
        // A plugin registered beside this one is one instance, shared by everything that takes it.
        if (GetSupplier(parameter.ParameterType, registration, registrations) is { } supplier)
        {
            return Build(supplier, registrations, services, builtPlugins, registrationsInProgress);
        }

        if (registration.OptionsType == parameter.ParameterType)
        {
            var options = Activator.CreateInstance(registration.OptionsType)!;

            registration.Configure?.Invoke(options);

            return options;
        }

        if (services.GetService(parameter.ParameterType) is { } service)
        {
            return service;
        }

        if (parameter.HasDefaultValue)
        {
            return parameter.DefaultValue;
        }

        throw new InvalidOperationException(
            $"{registration.PluginType.Name} takes a {parameter.ParameterType.Name} called '{parameter.Name}' that nothing can supply: no plugin registered beside it is one, the registration configured no options of that type, the host registered no such service, and the parameter has no default.");
    }

    private static PluginRegistration<TPlugin>? GetSupplier<TPlugin>(
        Type parameterType,
        PluginRegistration<TPlugin> registration,
        IReadOnlyList<PluginRegistration<TPlugin>> registrations)
        where TPlugin : class, IPlugin
    {
        // The nearest owner implementing the contract answers before the first registration that does.
        for (var owner = registration.Owner; owner is not null; owner = owner.Owner)
        {
            if (parameterType.IsAssignableFrom(owner.PluginType))
            {
                return owner;
            }
        }

        return registrations.FirstOrDefault(candidate => parameterType.IsAssignableFrom(candidate.PluginType));
    }

    private static ConstructorInfo GetConstructor([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type pluginType)
    {
        var constructors = pluginType.GetConstructors();

        return constructors.Length == 1
            ? constructors[0]
            : throw new InvalidOperationException(
                $"{pluginType.Name} offers {constructors.Length} public constructors where activation needs exactly one, so there is no way to tell which describes the plugin.");
    }
}
