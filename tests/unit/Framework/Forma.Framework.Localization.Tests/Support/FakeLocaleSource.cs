namespace Forma.Framework.Localization.Tests.Support;

using Forma.Framework.Localization.Files;

/// <summary>A locale source over files and configs held in memory, each named by its folders joined with slashes and rooted at a folder named for the assembly.</summary>
/// <param name="formats">The formats, each holding its own files.</param>
public sealed class FakeLocaleSource(params FakeLocaleFileFormat[] formats) : LocaleSource(formats)
{
    private readonly FakeLocaleFileFormat[] _formats = formats;

    /// <summary>Creates an empty locale source.</summary>
    public FakeLocaleSource()
        : this(new FakeLocaleFileFormat())
    {
    }

    /// <summary>The first format's locale files, each keyed by its name.</summary>
    public Dictionary<string, LocaleFile> Files => _formats[0].Files;

    /// <summary>The config files, each keyed by its name.</summary>
    public Dictionary<string, LocaleConfig> Configs { get; } = new(StringComparer.Ordinal);

    /// <summary>The names of files the source lists that cannot be read.</summary>
    public HashSet<string> Malformed { get; } = [with(StringComparer.Ordinal)];

    /// <summary>The names opened so far, in order.</summary>
    public List<string> Requests { get; } = [];

    /// <inheritdoc />
    protected override IEnumerable<string> EnumerateNames()
        => _formats.SelectMany(format => format.Files.Keys).Concat(Malformed).Concat(Configs.Keys);

    /// <inheritdoc />
    protected override string GetDefaultRootDir(string assemblyName)
        => assemblyName;

    /// <inheritdoc />
    protected override Stream? OpenFile(string name)
    {
        Requests.Add(name);

        return _formats.Any(format => format.Files.ContainsKey(name)) || Malformed.Contains(name) ? new MemoryStream() : null;
    }

    /// <inheritdoc />
    protected override LocaleFile? ReadFile(string name, string cultureName)
        => Malformed.Contains(name) ? throw new LocaleFileException($"'{name}' is not a locale file.") : base.ReadFile(name, cultureName);

    /// <inheritdoc />
    protected override LocaleConfig ReadConfig(string name)
        => Configs[name];
}
