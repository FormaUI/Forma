namespace Forma.Framework.Localization.Files;

/// <summary>A format that inspects a locale file through the parser its read uses, keeping the file as written.</summary>
public interface ILocaleFileInspector
{
    /// <summary>Inspects a locale file.</summary>
    /// <param name="stream">The file's content.</param>
    /// <param name="fileName">The file's name.</param>
    /// <param name="cultureName">The culture the file's name gives it, or null where none is known, which leaves the culture the file declares unchecked.</param>
    LocaleFileInspection Inspect(Stream stream, string fileName, string? cultureName);
}
