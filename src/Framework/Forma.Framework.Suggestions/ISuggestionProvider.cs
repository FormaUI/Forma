namespace Forma.Framework.Suggestions;

/// <summary>A host's source of the suggestions a field offers at the caret as a trigger is typed.</summary>
public interface ISuggestionProvider
{
    /// <summary>The characters that open the list, each one character of Unicode's punctuation or symbol categories.</summary>
    IReadOnlyList<string> Triggers { get; }

    /// <summary>The name of the group the list shows the provider's suggestions in.</summary>
    string? Group
        => null;

    /// <summary>Finds the suggestions for what the reader typed after a trigger.</summary>
    /// <param name="search">The trigger and the search text.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken);
}
