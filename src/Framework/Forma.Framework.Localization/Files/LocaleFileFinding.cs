namespace Forma.Framework.Localization.Files;

/// <summary>Something a format found wrong with a locale file.</summary>
/// <param name="Id">The finding's identifier, dotted, its first segment naming what produced it, such as <c>Json.ValueNotText</c>.</param>
/// <param name="Kind">What the finding is.</param>
/// <param name="RefusesFile">Whether the runtime refuses the file for it.</param>
/// <param name="Message">What is wrong, as the read words it.</param>
/// <param name="Span">Where it is written.</param>
public sealed record LocaleFileFinding(string Id, LocaleFileFindingKind Kind, bool RefusesFile, string Message, LocaleFileSpan Span);
