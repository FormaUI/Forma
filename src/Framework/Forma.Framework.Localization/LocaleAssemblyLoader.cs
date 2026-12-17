namespace Forma.Framework.Localization;

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using Forma.Framework.Localization.Files;

using Microsoft.Extensions.Logging;

/// <summary>Reads what an application's build recorded of its locales: the locale packs it was built against, from the <see cref="LocalePackAttribute"/>s its build wrote into it, the applications whose files it reads, itself and each one a <see cref="LocaleReferenceAttribute"/> names, and the formats its locale files are written in, each one a <see cref="LocaleFileFormatReferenceAttribute"/> names.</summary>
public static class LocaleAssemblyLoader
{
    /// <summary>The name of every pack the assembly was built against, in the order the attributes were written, each named once.</summary>
    /// <param name="assembly">The assembly whose build stamped the names.</param>
    public static IReadOnlyList<string> GetPackNames(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return [.. assembly
            .GetCustomAttributes<LocalePackAttribute>()
            .Select(pack => pack.AssemblyName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>The assemblies an application's build recorded its locales in: the entry assembly where its build marked it with <see cref="LocaleApplicationAttribute"/>, and otherwise each loaded assembly its build marked, then the entry assembly where the runtime names one.</summary>
    /// <remarks>
    /// The entry assembly goes unmarked where something else starts the application, as a test runner starts one it hosts,
    /// and is absent where a native host does, as .NET for Android's and for iOS's do.
    /// </remarks>
    /// <param name="entry">The assembly the runtime started the application from.</param>
    /// <param name="loadedAssemblies">The assemblies loaded into the application.</param>
    public static IReadOnlyList<Assembly> GetApplicationAssemblies(Assembly? entry, IEnumerable<Assembly> loadedAssemblies)
    {
        ArgumentNullException.ThrowIfNull(loadedAssemblies);

        if (entry is not null && IsApplication(entry))
        {
            return [entry];
        }

        var applications = loadedAssemblies.Where(assembly => assembly != entry && IsApplication(assembly));

        return entry is null ? [.. applications] : [.. applications, entry];
    }

    /// <summary>The applications whose files the application reads: each one its attributes name, loaded by name, in their order, then the application itself.</summary>
    /// <param name="application">The assembly whose build recorded them.</param>
    /// <param name="logger">Where a named assembly that cannot be loaded is reported.</param>
    public static IReadOnlyList<Assembly> LoadHostLocaleAssemblies(Assembly application, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(logger);

        var assemblies = new List<Assembly>();
        foreach (var name in application.GetCustomAttributes<LocaleReferenceAttribute>().Select(host => host.AssemblyName).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal))
        {
            if (TryLoad(name, reason => LocalizationLog.HostLocaleAssemblyNotLoaded(logger, name, reason)) is { } assembly && !assemblies.Contains(assembly))
            {
                assemblies.Add(assembly);
            }
        }

        // A dynamic assembly embeds no resources a source could list.
        if (!application.IsDynamic && !assemblies.Contains(application))
        {
            assemblies.Add(application);
        }

        return assemblies;
    }

    /// <summary>The packs the assembly was built against, loaded by name.</summary>
    /// <param name="assembly">The assembly whose build stamped the names.</param>
    /// <param name="logger">Where a pack that cannot be loaded is reported.</param>
    public static IReadOnlyList<Assembly> LoadPacks(Assembly assembly, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(logger);

        var packs = new List<Assembly>();
        foreach (var name in GetPackNames(assembly))
        {
            if (TryLoad(name, reason => LocalizationLog.LocalePackNotLoaded(logger, name, reason)) is { } pack)
            {
                packs.Add(pack);
            }
        }

        return packs;
    }

    /// <summary>The formats the application's locale files are written in, one created for each type its attributes name, in their order, each type once.</summary>
    /// <param name="application">The assembly whose build recorded them.</param>
    /// <exception cref="InvalidOperationException">A recorded type can't be loaded, isn't a locale file format, can't be created, or reads files of another extension than its declaration gave.</exception>
    public static IReadOnlyList<ILocaleFileFormat> CreateFormats(Assembly application)
    {
        ArgumentNullException.ThrowIfNull(application);

        var formats = new Dictionary<Type, ILocaleFileFormat>();
        foreach (var reference in ReadFormatReferences(application))
        {
            var implementationType = reference.ImplementationType;
            if (!formats.TryGetValue(implementationType, out var format))
            {
                format = Create(application, implementationType);
                formats.Add(implementationType, format);
            }

            // The build embedded the files ending in the recorded extension, so the format reads that extension or none of them.
            if (!string.Equals(format.Extension, reference.Extension, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"'{application.GetName().Name}' records the locale file format '{implementationType.FullName}' for the extension '{reference.Extension}', and the format's own extension is '{format.Extension}'. The format's LocaleFileFormat item gives the extension its Extension does.");
            }
        }

        return [.. formats.Values];
    }

    // The formats the application records, whose types the runtime loads as it reads them, so a format whose assembly the
    // application wasn't deployed with is refused here.
    private static LocaleFileFormatReferenceAttribute[] ReadFormatReferences(Assembly application)
    {
        try
        {
            return [.. application.GetCustomAttributes<LocaleFileFormatReferenceAttribute>()];
        }
        catch (Exception exception) when (exception is FileNotFoundException or FileLoadException or BadImageFormatException or TypeLoadException)
        {
            throw new InvalidOperationException($"'{application.GetName().Name}' records a locale file format whose type can't be loaded: {exception.Message} The application carries the format's assembly once it references the format's package.", exception);
        }
    }

    // Creates a recorded format through its public parameterless constructor.
    private static ILocaleFileFormat Create(Assembly application, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type implementationType)
    {
        if (!typeof(ILocaleFileFormat).IsAssignableFrom(implementationType))
        {
            throw new InvalidOperationException($"'{application.GetName().Name}' records '{implementationType.FullName}' as a locale file format, which doesn't implement '{nameof(ILocaleFileFormat)}'.");
        }

        if (implementationType.IsAbstract || implementationType.ContainsGenericParameters || implementationType.GetConstructor(Type.EmptyTypes) is null)
        {
            throw new InvalidOperationException($"'{application.GetName().Name}' records the locale file format '{implementationType.FullName}', which has no public parameterless constructor to create it through.");
        }

        try
        {
            return (ILocaleFileFormat)Activator.CreateInstance(implementationType)!;
        }
        catch (TargetInvocationException exception)
        {
            throw new InvalidOperationException($"'{application.GetName().Name}' records the locale file format '{implementationType.FullName}', whose constructor threw.", exception.InnerException ?? exception);
        }
    }

    // Whether the assembly's build marked it as an application.
    private static bool IsApplication(Assembly assembly)
        => assembly.IsDefined(typeof(LocaleApplicationAttribute), inherit: false);

    // Loads the named assembly, reporting why one can't be loaded.
    private static Assembly? TryLoad(string name, Action<string> reportNotLoaded)
    {
        try
        {
            return Assembly.Load(new AssemblyName(name));
        }
        catch (Exception exception) when (exception is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            reportNotLoaded(exception.Message);

            return null;
        }
    }
}
