namespace Forma.Framework.Suggestions;

/// <summary>The suggestions a provider found for a search, and how many match it in all.</summary>
/// <param name="Suggestions">The suggestions found, in the order the list shows them.</param>
public sealed record SuggestionMatches(IReadOnlyList<Suggestion> Suggestions)
{
    /// <summary>The suggestions found, in the order the list shows them.</summary>
    public IReadOnlyList<Suggestion> Suggestions { get; } = Suggestions ?? throw new ArgumentNullException(nameof(Suggestions));

    /// <summary>How many suggestions match the search in all, where null means the list shows them all.</summary>
    public int? TotalCount
    {
        get;
        init
        {
            if (value is { } totalCount)
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(totalCount, Suggestions.Count, nameof(TotalCount));
            }

            field = value;
        }
    }
}
