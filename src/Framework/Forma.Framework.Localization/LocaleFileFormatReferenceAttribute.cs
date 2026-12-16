namespace Forma.Framework.Localization;

using System.Diagnostics.CodeAnalysis;

/// <summary>Names a locale file format an application's build records, which the runtime reads the application's locale files and its libraries' through.</summary>
/// <remarks>The localization package's build writes it into an application for each format reaching the application, from the format's <c>LocaleFileFormat</c> item, so the application references the format's assembly and trimming keeps the type's constructor.</remarks>
/// <param name="implementationType">The format's type, which implements <see cref="Files.ILocaleFileFormat"/>.</param>
/// <param name="extension">The extension the format's declaration gives its files, which is the format's own <see cref="Files.ILocaleFileFormat.Extension"/>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class LocaleFileFormatReferenceAttribute([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type implementationType, string extension) : Attribute
{
    /// <summary>The format's type, which implements <see cref="Files.ILocaleFileFormat"/>.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
    public Type ImplementationType { get; } = implementationType;

    /// <summary>The extension the format's declaration gives its files, with its leading dot.</summary>
    public string Extension { get; } = extension;
}
