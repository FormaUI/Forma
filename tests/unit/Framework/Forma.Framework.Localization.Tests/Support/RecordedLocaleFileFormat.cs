namespace Forma.Framework.Localization.Tests.Support;

using Forma.Framework.Localization.Files;

/// <summary>A locale file format created through its parameterless constructor, as the runtime creates one a build records.</summary>
public sealed class RecordedLocaleFileFormat : ILocaleFileFormat
{
    /// <inheritdoc />
    public string Extension => ".recorded";

    /// <inheritdoc />
    public LocaleFile Read(Stream stream, string fileName, string cultureName)
        => new(LocaleSections.CreateEntries());
}
