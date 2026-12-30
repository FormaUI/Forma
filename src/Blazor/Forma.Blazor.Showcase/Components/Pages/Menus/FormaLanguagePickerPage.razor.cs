namespace Forma.Blazor.Showcase.Components.Pages.Menus;

using System.Globalization;

using Forma.Blazor.Components.Menus;

public sealed partial class FormaLanguagePickerPage
{
    private const string ReadOnlyLanguage = "he";

    // An article's texts in each language: English written whole, Spanish in part, Hebrew not at all.
    private readonly Dictionary<string, ArticleText> _texts = new(StringComparer.Ordinal)
    {
        ["en"] = new() { Title = "Stage 12 Results", Summary = "The breakaway held to the finish." },
        ["es"] = new() { Title = "Resultados de la Etapa 12" },
        ["he"] = new(),
    };

    private string _shownLanguage = "en";
    private string? _author;

    private IReadOnlyList<LanguageOption<string>> EditorLanguages =>
    [
        new("en", CultureInfo.GetCultureInfo("en"), "English", GetFill("en")),
        new("es", CultureInfo.GetCultureInfo("es"), "Español", GetFill("es")),
        new(ReadOnlyLanguage, CultureInfo.GetCultureInfo(ReadOnlyLanguage), "עברית", GetFill(ReadOnlyLanguage)) { IsReadOnly = true },
    ];

    private ArticleText ShownText
        => _texts[_shownLanguage];

    private bool IsShownReadOnly
        => _shownLanguage == ReadOnlyLanguage;

    private string ShownDirection
        => CultureInfo.GetCultureInfo(_shownLanguage).TextInfo.IsRightToLeft ? "rtl" : "ltr";

    private LanguageFill GetFill(string language)
        => (string.IsNullOrEmpty(_texts[language].Title), string.IsNullOrEmpty(_texts[language].Summary)) switch
        {
            (false, false) => LanguageFill.Full,
            (true, true) => LanguageFill.Empty,
            _ => LanguageFill.Partial,
        };

    private sealed class ArticleText
    {
        public string? Title { get; set; }

        public string? Summary { get; set; }
    }
}
