namespace Forma.Framework.Localization.Runtime;

using System.Collections.Frozen;
using System.Globalization;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Files;

/// <summary>A locale reading the strings for one resource location from its locale files.</summary>
/// <param name="context">The cache, source language, plural rules and options the factory's locales share.</param>
/// <param name="location">The resource location the strings are read for.</param>
/// <param name="boundCulture">The culture that formats the values, or <see langword="null"/> to read the current one.</param>
/// <param name="boundUICulture">The culture that chooses the strings, or <see langword="null"/> to read the current one.</param>
internal sealed class StringLocale(LocaleContext context, ResourceLocation location, CultureInfo? boundCulture = null, CultureInfo? boundUICulture = null) : IStringLocale
{
    // What a bound locale read for its UI culture and each culture it falls back to, nearest first, each read on first use.
    private readonly FrozenDictionary<string, ResourceEntry>?[] _boundEntries = new FrozenDictionary<string, ResourceEntry>?[CountCultures(boundUICulture)];

    private CultureInfo Culture
        => boundCulture ?? CultureInfo.CurrentCulture;

    private CultureInfo UICulture
        => boundUICulture ?? CultureInfo.CurrentUICulture;

    /// <inheritdoc />
    public LocalizedText this[string name]
    {
        get
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            return Render(name, []);
        }
    }

    /// <inheritdoc />
    public LocalizedText this[string name, params ReadOnlySpan<object?> values]
    {
        get
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            return Render(name, LocalizedFormat.Bind(name, values));
        }
    }

    /// <inheritdoc />
    public LocalizedPattern Resolve(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        LocalizedArgument[] arguments = [];

        return Resolve(name, arguments);
    }

    /// <inheritdoc />
    public LocalizedPattern Resolve(string name, params object?[] values)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(values);

        return Resolve(name, LocalizedFormat.Bind(name, values));
    }

    /// <inheritdoc />
    public IEnumerable<LocalizedText> GetAllStrings(bool includeParentCultures)
    {
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        var uiCulture = UICulture;
        var index = 0;
        for (var culture = uiCulture; culture.Name.Length != 0; culture = culture.Parent, index++)
        {
            foreach (var entry in Read(uiCulture, culture, index))
            {
                if (seenKeys.Add(entry.Key))
                {
                    yield return new LocalizedText(entry.Key, entry.Value.Format, ResourceNotFound: false, location.BaseName);
                }
            }

            if (!includeParentCultures)
            {
                yield break;
            }
        }
    }

    /// <inheritdoc />
    public IStringLocale WithCulture(CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);

        return new StringLocale(context, location, culture, uiCulture);
    }

    // The key is looked up and falls back as the text it stands for, with its escape removed. A localized text that can't be
    // evaluated is a translator's mistake, which gives way to the key's own text; the key's own is the code's, and throws.
    private LocalizedText Render(string name, LocalizedArgument[] arguments)
    {
        var key = LocalizationSchema.Unescape(name);
        var isFound = Find(name, key, out var entry);

        if (IsLocalized(isFound, entry))
        {
            try
            {
                return new LocalizedText(name, LocalizedFormat.Render(Evaluate(entry.Format, isLocalized: true, arguments), arguments, Culture, UICulture), ResourceNotFound: false, location.BaseName);
            }
            catch (Exception exception) when (exception is FormatException or InvalidOperationException)
            {
                context.ReportNotEvaluated(location, name, UICulture, exception);
                isFound = false;
            }
        }

        return new LocalizedText(name, LocalizedFormat.Render(Evaluate(isFound ? entry.Format : key, isLocalized: false, arguments), arguments, Culture, UICulture), !isFound, location.BaseName);
    }

    // A pattern's holes are filled where it is shown, so a localized text is filled once here, to give way to the key's own
    // text before a mistake in it reaches that place.
    private LocalizedPattern Resolve(string name, LocalizedArgument[] arguments)
    {
        var key = LocalizationSchema.Unescape(name);
        var isFound = Find(name, key, out var entry);

        if (IsLocalized(isFound, entry))
        {
            try
            {
                var format = Evaluate(entry.Format, isLocalized: true, arguments);
                _ = LocalizedFormat.Render(format, arguments, Culture, UICulture);

                return new LocalizedPattern(name, format, arguments, ResourceNotFound: false, location.BaseName);
            }
            catch (Exception exception) when (exception is FormatException or InvalidOperationException)
            {
                context.ReportNotEvaluated(location, name, UICulture, exception);
                isFound = false;
            }
        }

        return new LocalizedPattern(name, Evaluate(isFound ? entry.Format : key, isLocalized: false, arguments), arguments, !isFound, location.BaseName);
    }

    // The entry the key resolves to in the UI culture, checked by the diagnostics the options run and required where they require it.
    private bool Find(string name, string key, out ResourceEntry entry)
    {
        var uiCulture = UICulture;
        var isFound = TryFind(key, uiCulture, out entry);

        if (context.Diagnostics is { } diagnostics)
        {
            Diagnose(diagnostics, name, key, uiCulture, isFound);
        }

        if (!isFound && context.Options.RequireMatchingLocalization && !context.IsSourceLanguage(uiCulture))
        {
            throw new LocalizationNotFoundException(
                $"'{location.BaseName}' doesn't carry a localization of '{name}' for '{uiCulture.Name}'.");
        }

        return isFound;
    }

    // The UI culture's own lookup stands for it, and every other culture the diagnostics check resolves the key the same way.
    private void Diagnose(LocaleDiagnostics diagnostics, string name, string key, CultureInfo uiCulture, bool isFound)
    {
        if (!isFound && !context.IsSourceLanguage(uiCulture))
        {
            diagnostics.ReportMissing(location, name, uiCulture);
        }

        foreach (var culture in diagnostics.Cultures)
        {
            if (string.Equals(culture.Name, uiCulture.Name, StringComparison.Ordinal) || context.IsSourceLanguage(culture))
            {
                continue;
            }

            // A file another culture can't read is reported, and leaves the text of the reader's culture as it is.
            try
            {
                if (!TryFind(key, culture, out _))
                {
                    diagnostics.ReportMissing(location, name, culture);
                }
            }
            catch (LocaleFileException exception)
            {
                diagnostics.ReportUnread(location, culture, exception);
            }
        }
    }

    // A format that is the key itself is source-language text.
    private static bool IsLocalized(bool isFound, ResourceEntry entry)
        => isFound && !entry.IsSourceText;

    // Plural rules follow the language the text is written in, and the count is formatted as the holes are.
    private string Evaluate(string format, bool isLocalized, IReadOnlyList<LocalizedArgument> arguments)
        => context.ExpressionEvaluator.Evaluate(
            format,
            isLocalized ? UICulture : context.SourceCulture,
            Culture,
            arguments);

    // The entry a key resolves to in a culture: the culture's own, or the nearest culture it falls back to that holds one.
    private bool TryFind(string key, CultureInfo uiCulture, out ResourceEntry entry)
    {
        var index = 0;
        for (var culture = uiCulture; culture.Name.Length != 0; culture = culture.Parent, index++)
        {
            if (Read(uiCulture, culture, index).TryGetValue(key, out entry))
            {
                return true;
            }
        }

        entry = default;

        return false;
    }

    // A bound locale keeps what it read for each culture its UI culture falls back through, so a later lookup doesn't read them again.
    private FrozenDictionary<string, ResourceEntry> Read(CultureInfo uiCulture, CultureInfo culture, int index)
        => boundUICulture is null || !ReferenceEquals(uiCulture, boundUICulture)
            ? context.Cache.Read(location, culture)
            : _boundEntries[index] ??= context.Cache.Read(location, culture);

    private static int CountCultures(CultureInfo? uiCulture)
    {
        var count = 0;
        for (var culture = uiCulture; culture is not null && culture.Name.Length != 0; culture = culture.Parent)
        {
            count++;
        }

        return count;
    }
}
