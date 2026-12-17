namespace Forma.Framework.Localization.Files;

using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;

/// <summary>The locale files embedded in one assembly, in the assembly itself or in a culture's satellite assembly, known by their resource names.</summary>
/// <param name="assembly">The assembly the files are embedded in.</param>
/// <param name="formats">The formats the files are written in, each file read through the format whose extension its name ends with.</param>
public sealed class EmbeddedLocaleSource(Assembly assembly, IReadOnlyList<ILocaleFileFormat> formats) : LocaleSource(formats)
{
    private readonly Assembly _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
    private readonly ConcurrentDictionary<string, SatelliteResource> _satelliteResources = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string[]> _satelliteNames = new(StringComparer.Ordinal);

    /// <summary>Creates a source of the files an assembly embeds in one format.</summary>
    /// <param name="assembly">The assembly the files are embedded in.</param>
    /// <param name="format">The format the files are written in.</param>
    public EmbeddedLocaleSource(Assembly assembly, ILocaleFileFormat format)
        : this(assembly, [format ?? throw new ArgumentNullException(nameof(format))])
    {
    }

    /// <inheritdoc />
    protected override IEnumerable<string> EnumerateNames()
        => _assembly.GetManifestResourceNames();

    // A file the SDK moved into the culture's satellite assembly is named there without its culture, which sat just before the
    // extension; one its item named keeps the name it was given, culture and all.
    /// <inheritdoc />
    protected override IEnumerable<string> EnumerateCultureNames(string cultureName)
        => _satelliteNames.GetOrAdd(cultureName, ListSatelliteNames);

    /// <inheritdoc />
    protected override string GetDefaultRootDir(string assemblyName)
        => assemblyName;

    // The build puts a namespace at the front of every resource name, so a type outside the root namespace is spelled from the start.
    /// <inheritdoc />
    protected override string GetRootDirOutsideRootNamespace(string rootDir)
        => string.Empty;

    /// <inheritdoc />
    protected override Stream? OpenFile(string name)
        => _assembly.GetManifestResourceStream(name)
            ?? (_satelliteResources.TryGetValue(name, out var resource) ? resource.Satellite.GetManifestResourceStream(resource.Name) : null);

    private string[] ListSatelliteNames(string cultureName)
    {
        if (GetSatellite(cultureName) is not { } satellite)
        {
            return [];
        }

        var names = new List<string>();
        foreach (var resourceName in satellite.GetManifestResourceNames())
        {
            if (GetFormat(resourceName) is not { } format)
            {
                continue;
            }

            // A name holding another culture is that culture's file, which this satellite doesn't carry.
            var withoutExtension = resourceName[..^format.Extension.Length];
            var name = GetCulture(withoutExtension) switch
            {
                null => $"{withoutExtension}.{cultureName}{format.Extension}",
                var culture when string.Equals(culture, cultureName, StringComparison.Ordinal) => resourceName,
                _ => null,
            };

            if (name is null)
            {
                continue;
            }

            _satelliteResources[name] = new SatelliteResource(satellite, resourceName);
            names.Add(name);
        }

        return [.. names];
    }

    // The culture a name holds: its first part that is one.
    private static string? GetCulture(string name)
        => LocaleFileNames.Split(name).FirstOrDefault(part => LocaleFileNames.IsCulture(part));

    // A satellite the runtime finds but can't load, as one that isn't a valid assembly, holds no file a lookup can read, as a
    // missing one holds none.
    private Assembly? GetSatellite(string cultureName)
    {
        try
        {
            return _assembly.GetSatelliteAssembly(CultureInfo.GetCultureInfo(cultureName));
        }
        catch (Exception exception) when (exception is FileNotFoundException or FileLoadException or BadImageFormatException or CultureNotFoundException)
        {
            return null;
        }
    }

    private readonly record struct SatelliteResource(Assembly Satellite, string Name);
}
