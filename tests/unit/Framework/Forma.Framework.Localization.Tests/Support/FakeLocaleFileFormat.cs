namespace Forma.Framework.Localization.Tests.Support;

using Forma.Framework.Localization.Files;

/// <summary>A locale file format that hands back the file registered under the name it is read under.</summary>
/// <param name="extension">The extension the format's files carry.</param>
public sealed class FakeLocaleFileFormat(string extension = ".fake") : ILocaleFileFormat
{
    /// <summary>The files, each keyed by the name it is read under.</summary>
    public Dictionary<string, LocaleFile> Files { get; } = new(StringComparer.Ordinal);

    /// <summary>The names the format read files under, in order.</summary>
    public List<string> Reads { get; } = [];

    /// <inheritdoc />
    public string Extension => extension;

    /// <inheritdoc />
    public LocaleFile Read(Stream stream, string fileName, string cultureName)
    {
        Reads.Add(fileName);

        return Files[fileName];
    }
}
