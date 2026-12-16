namespace Forma.Framework.Localization.Tests.Support;

using Forma.Framework.Localization.Files;

/// <summary>A locale file format whose constructor throws.</summary>
public sealed class FailingLocaleFileFormat : ILocaleFileFormat
{
    /// <summary>Throws, as a format that can't be created does.</summary>
    public FailingLocaleFileFormat()
    {
        throw new InvalidOperationException("The format can't be created.");
    }

    /// <inheritdoc />
    public string Extension => ".failing";

    /// <inheritdoc />
    public LocaleFile Read(Stream stream, string fileName, string cultureName)
        => new(LocaleSections.CreateEntries());
}
