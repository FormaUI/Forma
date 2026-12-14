namespace Forma.Framework.Localization.Files;

/// <summary>Where something is written in a locale file.</summary>
/// <param name="Start">The place of its first character.</param>
/// <param name="End">The place just past its last character.</param>
public readonly record struct LocaleFileSpan(LocaleFilePosition Start, LocaleFilePosition End);
