namespace Forma.LocaleFileFormats.Integration.Tests.Support;

/// <summary>What a command answered: its exit code and everything it wrote, its output and then its errors.</summary>
/// <param name="ExitCode">The command's exit code.</param>
/// <param name="Output">Everything the command wrote.</param>
public sealed record CommandResult(int ExitCode, string Output);
