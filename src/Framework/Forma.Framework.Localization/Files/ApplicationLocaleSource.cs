namespace Forma.Framework.Localization.Files;

using System.Reflection;

/// <summary>The locale files an application embeds for other assemblies' types, known by their resource names beneath the application's root, each starting with the name of the assembly whose strings it holds.</summary>
/// <param name="application">The application the files are embedded in.</param>
/// <param name="formats">The formats the files are written in, each file read through the format whose extension its name ends with.</param>
/// <param name="rootNamespaces">The root namespace each assembly's own config declares, by the assembly's name.</param>
/// <remarks>
/// The application's names begin where its own files' do, at the folder its own config sits in or, where it has none, at
/// the root namespace its build names its files under, which the build records on <see cref="LocaleApplicationAttribute"/>,
/// or at its name, so <c>.locales/es/Forma.Blazor/Components/Bars.json</c> in its project reads for <c>Forma.Blazor</c> as
/// a pack's file of that name does, and they leave out the folder of locale files its own config names, as its build
/// embeds them from. An assembly's folder is laid out by the root namespace the assembly's own config declares.
/// </remarks>
public sealed class ApplicationLocaleSource(Assembly application, IReadOnlyList<ILocaleFileFormat> formats, Func<string, string?> rootNamespaces) : LocaleSource(formats)
{
    private readonly Assembly _application = application ?? throw new ArgumentNullException(nameof(application));
    private readonly string _applicationName = application.GetName().Name ?? string.Empty;
    private readonly Func<string, string?> _rootNamespaces = rootNamespaces ?? throw new ArgumentNullException(nameof(rootNamespaces));
    private readonly EmbeddedLocaleSource _ownFiles = new(application, formats);
    private string? _namesPrefix;
    private string? _localesDir;

    /// <summary>Creates a source of the files an application embeds in one format for other assemblies' types.</summary>
    /// <param name="application">The application the files are embedded in.</param>
    /// <param name="format">The format the files are written in.</param>
    /// <param name="rootNamespaces">The root namespace each assembly's own config declares, by the assembly's name.</param>
    public ApplicationLocaleSource(Assembly application, ILocaleFileFormat format, Func<string, string?> rootNamespaces)
        : this(application, [format ?? throw new ArgumentNullException(nameof(format))], rootNamespaces)
    {
    }

    /// <inheritdoc />
    protected override bool NamesStartWithAssemblyName
        => true;

    // The application's own config is read once, at the first name asked for.
    private string NamesPrefix
        => _namesPrefix ??= GetNamesRoot() is { Length: > 0 } namesRoot ? namesRoot + Path.AltDirectorySeparatorChar : string.Empty;

    // Where the application's names begin: where its config puts them or, where it has none, where its build named its files,
    // or at its name.
    private string GetNamesRoot()
        => !_ownFiles.HasConfig(_applicationName) && _application.GetCustomAttribute<LocaleApplicationAttribute>() is { } mark
            ? mark.RootNamespace
            : _ownFiles.GetRootDir(_applicationName);

    private string LocalesDir
        => _localesDir ??= _ownFiles.GetLocalesDir(_applicationName);

    /// <inheritdoc />
    protected override IEnumerable<string> EnumerateNames()
    {
        var namesPrefix = NamesPrefix;

        return _application.GetManifestResourceNames()
            .Where(name => name.StartsWith(namesPrefix, StringComparison.Ordinal))
            .Select(name => name[namesPrefix.Length..]);
    }

    /// <inheritdoc />
    protected override string GetDefaultRootDir(string assemblyName)
        => assemblyName;

    // An assembly's config is embedded in the assembly, and the application's folder for it follows only the root namespace it
    // declares, its folder of locale files being the application's own.
    /// <inheritdoc />
    protected override (string Folder, LocaleConfig Config)? GetConfig(string assemblyName)
        => (assemblyName, new LocaleConfig(_rootNamespaces(assemblyName), null, LocalesDir, null));

    /// <inheritdoc />
    protected override string GetDisplayName(string name)
        => $"{_applicationName}/{NamesPrefix}{name}";

    /// <inheritdoc />
    protected override Stream? OpenFile(string name)
        => _application.GetManifestResourceStream(NamesPrefix + name);
}
