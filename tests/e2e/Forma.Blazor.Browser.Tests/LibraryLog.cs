namespace Forma.Blazor.Browser.Tests;

using System.Text.RegularExpressions;

/// <summary>What Forma logged on what a check ran on, which a failed check tells: the failures it absorbs, at <c>Debug</c>, among it.</summary>
internal static partial class LibraryLog
{
    /// <summary>Has a failure of the check running now end with the lines of Forma's own among those <paramref name="lines"/> answers <paramref name="source"/> wrote while it ran.</summary>
    /// <param name="source">What wrote the lines, as a failure names it, such as <c>its page</c>.</param>
    /// <param name="lines">The lines <paramref name="source"/> wrote while the check ran, read once the check has failed.</param>
    public static void DescribeOnFailure(string source, Func<IEnumerable<string>> lines)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(lines);

        CheckLifetime.AddFailureDescription(() => lines().Where(line => LibraryLine().IsMatch(line)).ToList() is { Count: > 0 } logged
            ? $"While the check ran, Forma logged on {source}:{Environment.NewLine}{string.Join(Environment.NewLine, logged)}"
            : null);
    }

    // A line a console logger writes for one of Forma's categories, its level's four letters ahead of the category, as "dbug: Forma.".
    [GeneratedRegex(@"^\w{4}: Forma\.")]
    private static partial Regex LibraryLine();
}
