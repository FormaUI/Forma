namespace Forma.Framework.Localization.Files;

/// <summary>One name a locale file writes and the value it gives it, as written.</summary>
/// <param name="Name">The name as the format decodes it, which reserved names are matched against.</param>
/// <param name="Key">The name the runtime keys the member by, its escape removed.</param>
/// <param name="Kind">The kind of value the member is given.</param>
/// <param name="Text">The member's text, where it is text.</param>
/// <param name="Members">A section's own members, in the order the file writes them.</param>
/// <param name="NameSpan">Where the name is written.</param>
/// <param name="ValueSpan">Where the value is written, a section's running over its whole body.</param>
public sealed record LocaleFileMember(
    string Name,
    string Key,
    LocaleFileValueKind Kind,
    string? Text,
    IReadOnlyList<LocaleFileMember> Members,
    LocaleFileSpan NameSpan,
    LocaleFileSpan ValueSpan);
