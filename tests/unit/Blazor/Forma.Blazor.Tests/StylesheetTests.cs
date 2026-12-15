namespace Forma.Blazor.Tests;

using System.Text.RegularExpressions;

using Forma.Tests.Shared;

/// <summary>Every stylesheet the repository ships, read from its source.</summary>
public sealed partial class StylesheetTests
{
    [Fact]
    public void Should_keep_an_outline_forced_colors_draws_in_every_focus_rule()
    {
        // Arrange — forced colors drops a focus ring's shadow and draws a transparent outline in a system color, so only
        // a focus rule that keeps an outline stays visible there.
        var root = RepositoryFolder.Find();

        // Act
        var rulesWithoutOutline = EnumerateStylesheets(Path.Combine(root, "src"))
            .SelectMany(file => FindFocusRulesWithoutOutline(root, file))
            .ToList();

        // Assert
        Assert.True(
            rulesWithoutOutline.Count == 0,
            $"These focus rules remove the outline; give each `outline: var(--focus-ring-width) solid transparent` instead:{Environment.NewLine}{string.Join(Environment.NewLine, rulesWithoutOutline)}");
    }

    private static IEnumerable<string> EnumerateStylesheets(string sources)
        => Directory.EnumerateFiles(sources, "*.css", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(folder => folder is "bin" or "obj" or "node_modules"))
            .Order(StringComparer.Ordinal);

    // Each innermost rule whose selector takes a focus state and whose declarations remove the outline, as its file and selector.
    private static IEnumerable<string> FindFocusRulesWithoutOutline(string root, string file)
    {
        var text = Comment().Replace(File.ReadAllText(file), string.Empty);
        var path = Path.GetRelativePath(root, file).Replace('\\', '/');

        return Rule().Matches(text)
            .Where(rule => rule.Groups["selector"].Value.Contains(":focus", StringComparison.Ordinal) && NoOutline().IsMatch(rule.Groups["declarations"].Value))
            .Select(rule => $"{path} | {Whitespace().Replace(rule.Groups["selector"].Value.Trim(), " ")}");
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?<selector>[^{};]+)\{(?<declarations>[^{}]*)\}")]
    private static partial Regex Rule();

    [GeneratedRegex(@"(^|;)\s*outline(-style)?\s*:\s*(none|0)\s*(!important\s*)?(;|$)")]
    private static partial Regex NoOutline();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
