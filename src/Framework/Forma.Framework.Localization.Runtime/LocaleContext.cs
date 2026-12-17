namespace Forma.Framework.Localization.Runtime;

using System.Collections.Concurrent;
using System.Globalization;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Language;

using Microsoft.Extensions.Logging;

/// <summary>The state shared by every locale a factory creates.</summary>
/// <param name="Cache">The cache the locales read their entries through.</param>
/// <param name="SourceCulture">The culture the keys are written in.</param>
/// <param name="ExpressionEvaluator">The evaluator resolving a plural or gender expression.</param>
/// <param name="Options">The settings the factory was created with.</param>
/// <param name="Diagnostics">The checks the locales run on every lookup, or null where the options leave lookups unchecked.</param>
/// <param name="Logger">The logger a localized text that can't be evaluated is reported through.</param>
internal sealed record LocaleContext(
    ResourceCache Cache,
    CultureInfo SourceCulture,
    LocaleExpressionEvaluator ExpressionEvaluator,
    LocalizationOptions Options,
    LocaleDiagnostics? Diagnostics,
    ILogger Logger)
{
    private readonly string _sourceLanguageName = GetLanguageName(SourceCulture);
    private readonly ConcurrentDictionary<(ResourceLocation Location, string Key, string CultureName), byte> _reportedTexts = new();

    /// <summary>Reports, once for each key and culture, a localized text that can't be evaluated, whose key's own text is shown in its place.</summary>
    /// <param name="location">The location the key was looked up for.</param>
    /// <param name="name">The key as the lookup wrote it.</param>
    /// <param name="culture">The culture the text was looked up in.</param>
    /// <param name="exception">What evaluating the text found wrong.</param>
    public void ReportNotEvaluated(ResourceLocation location, string name, CultureInfo culture, Exception exception)
    {
        if (_reportedTexts.TryAdd((location, name, culture.Name), 0))
        {
            LocalizationRuntimeLog.TextNotEvaluated(Logger, culture.Name, name, location.TypeName, exception.Message);
        }
    }

    /// <summary>Whether a culture shows the keys themselves as its text: a culture of the source language, or the invariant culture, which locale files aren't written for.</summary>
    public bool IsSourceLanguage(CultureInfo culture)
        => culture.Name.Length == 0 || string.Equals(GetLanguageName(culture), _sourceLanguageName, StringComparison.Ordinal);

    // A culture's language is the one among it and its parents that the invariant culture parents.
    private static string GetLanguageName(CultureInfo culture)
    {
        var language = culture;
        while (language.Parent.Name.Length != 0)
        {
            language = language.Parent;
        }

        return language.Name;
    }
}
