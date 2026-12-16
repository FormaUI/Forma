namespace Contoso.Localization.Lines;

using Forma.Framework.Localization.Files;

/// <summary>Reads locale files written as lines of a key, an equals sign and the key's text, the file's $localization entry among them.</summary>
public sealed class LinesLocaleFileFormat : ILocaleFileFormat
{
    /// <inheritdoc />
    public string Extension => ".lines";

    /// <inheritdoc />
    public LocaleFile Read(Stream stream, string fileName, string cultureName)
    {
        using var reader = new StreamReader(stream);
        var entries = new List<KeyValuePair<string, string?>>();

        foreach (var line in reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.Split('=', 2) is [var key, var text] && key != "$localization")
            {
                entries.Add(new(key, text));
            }
        }

        return new LocaleFile(new LocaleSection([], entries));
    }
}
