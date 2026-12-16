namespace Forma.Framework.Localization.Files;

/// <summary>Names a locale file format an assembly ships, and the extension its files carry, to a tool reading the assembly's metadata.</summary>
/// <remarks>The localization package's build writes it into the assembly for each <c>LocaleFileFormat</c> item its project file declares. The format is public, implements <see cref="ILocaleFileFormat"/> and has a public parameterless constructor; a tool creates it and inspects through it where it implements <see cref="ILocaleFileInspector"/>.</remarks>
/// <param name="implementationType">The format's type.</param>
/// <param name="extension">The extension the format's files carry, its <see cref="ILocaleFileFormat.Extension"/>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class LocaleFileFormatAttribute(Type implementationType, string extension) : Attribute
{
    /// <summary>The format's type.</summary>
    public Type ImplementationType { get; } = implementationType;

    /// <summary>The extension the format's files carry, with its leading dot.</summary>
    public string Extension { get; } = extension;
}
