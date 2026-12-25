namespace Forma.Blazor.Showcase.Features.Suggestions;

using System.Globalization;

using Forma.Framework.Suggestions;

/// <summary>Dynamic tags a host fills in as it sends a text, suggested where their text or label holds what the reader typed.</summary>
/// <param name="group">The name of the group the tags are listed in, in the reader's language.</param>
/// <param name="tags">The tags, each described by the value it stands for now, in the reader's language.</param>
internal sealed class ShowcaseTagSuggestions(Func<string> group, Func<IReadOnlyList<Suggestion>> tags) : ISuggestionProvider
{
    /// <inheritdoc />
    public IReadOnlyList<string> Triggers { get; } = ["@"];

    /// <inheritdoc />
    public string? Group
        => group();

    /// <inheritdoc />
    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);

        var compareInfo = CultureInfo.InvariantCulture.CompareInfo;
        var matching = tags().Where(tag => compareInfo.IndexOf(tag.Text, search.Text, CompareOptions.IgnoreCase) >= 0 || compareInfo.IndexOf(tag.Label, search.Text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

        return Task.FromResult(new SuggestionMatches([.. matching]));
    }
}
