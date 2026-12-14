namespace Forma.Framework.Localization.Files;

/// <summary>A locale file as written, what its format found wrong with it, and whether the runtime accepts it.</summary>
/// <param name="Members">The root's members, in the order the file writes them.</param>
/// <param name="Findings">What the format found wrong with the file, in the order the read ranks it.</param>
/// <param name="IsComplete">Whether parsing reached the file's end.</param>
/// <param name="Acceptance">Whether the runtime accepts the file under the culture inspected.</param>
/// <param name="File">The file the read returns, where the runtime accepts it.</param>
public sealed record LocaleFileInspection(
    IReadOnlyList<LocaleFileMember> Members,
    IReadOnlyList<LocaleFileFinding> Findings,
    bool IsComplete,
    LocaleFileAcceptance Acceptance,
    LocaleFile? File);
