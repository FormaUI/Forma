namespace Forma.Framework.Suggestions.Tests.Support;

/// <summary>A provider that throws its failure as it is asked, before it answers a task.</summary>
/// <param name="failure">The failure the provider throws.</param>
public sealed class ThrowingSuggestionProvider(Exception failure) : ISuggestionProvider
{
    /// <inheritdoc />
    public IReadOnlyList<string> Triggers { get; } = ["@"];

    /// <inheritdoc />
    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
        => throw failure;
}
