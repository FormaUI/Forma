namespace Forma.Blazor.Features.Localization;

using Forma.Framework.Localization;

/// <summary>Forma's language notice: some texts use gender-specific forms, as each language's grammar asks, and are meant for everyone.</summary>
public sealed class FormaLanguageNotice
{
    private FormaLanguageNotice()
    {
    }

    /// <summary>The notice, localized in the cultures in force when it is shown.</summary>
    public static LocalizableText Text { get; } = LocalizableText.For<FormaLanguageNotice>("For readability and in accordance with the grammatical conventions of each language, some content may use gender-specific forms. Unless the context indicates otherwise, such wording is intended to include everyone, regardless of gender.");
}
