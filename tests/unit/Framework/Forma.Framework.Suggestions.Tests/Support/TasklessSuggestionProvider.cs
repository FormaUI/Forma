namespace Forma.Framework.Suggestions.Tests.Support;

/// <summary>A provider that answers each search with no task.</summary>
public sealed class TasklessSuggestionProvider : ISuggestionProvider
{
    /// <inheritdoc />
    public IReadOnlyList<string> Triggers { get; } = ["@"];

    /// <inheritdoc />
    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
        => null!;
}
