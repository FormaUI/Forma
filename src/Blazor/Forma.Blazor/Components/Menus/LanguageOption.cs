namespace Forma.Blazor.Components.Menus;

using System.Globalization;

/// <summary>A language a language picker offers: the host's value for it, its culture, its name, and how much of the editor's text is written in it.</summary>
/// <typeparam name="TValue">The host's value for a language.</typeparam>
/// <param name="Value">The host's value for the language.</param>
/// <param name="Culture">The language's culture, whose language and direction its name is drawn in.</param>
/// <param name="Name">The language's name, written in the language itself.</param>
/// <param name="Fill">How much of the editor's text is written in the language.</param>
public sealed record LanguageOption<TValue>(TValue Value, CultureInfo Culture, string Name, LanguageFill Fill)
{
    /// <summary>Whether the editor's text in the language is read-only.</summary>
    public bool IsReadOnly { get; init; }
}
