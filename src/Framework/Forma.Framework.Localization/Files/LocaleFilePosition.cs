namespace Forma.Framework.Localization.Files;

/// <summary>A place in a locale file.</summary>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Column">The column, counted from 1 in UTF-16 code units.</param>
public readonly record struct LocaleFilePosition(int Line, int Column);
