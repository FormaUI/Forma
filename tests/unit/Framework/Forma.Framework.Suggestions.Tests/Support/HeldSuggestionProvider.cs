namespace Forma.Framework.Suggestions.Tests.Support;

/// <summary>A provider whose answer to each search the test holds until it answers, fails or cancels it.</summary>
/// <param name="triggers">The triggers the provider names.</param>
public sealed class HeldSuggestionProvider(params string[] triggers) : ISuggestionProvider
{
    private readonly List<(SuggestionSearch Search, CancellationToken CancellationToken, TaskCompletionSource<SuggestionMatches> Answer)> _searches = [];

    /// <inheritdoc />
    public IReadOnlyList<string> Triggers { get; } = triggers;

    /// <inheritdoc />
    public string? Title { get; init; }

    /// <summary>The searches the provider was asked, in order.</summary>
    public IReadOnlyList<SuggestionSearch> Searches
        => [.. _searches.Select(search => search.Search)];

    /// <summary>The token the latest search was handed.</summary>
    public CancellationToken CancellationToken
        => _searches[^1].CancellationToken;

    /// <inheritdoc />
    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        var answer = new TaskCompletionSource<SuggestionMatches>();
        _searches.Add((search, cancellationToken, answer));

        return answer.Task;
    }

    /// <summary>Answers the latest search with the suggestions.</summary>
    public void Answer(params Suggestion[] suggestions)
        => Answer(new SuggestionMatches(suggestions));

    /// <summary>Answers the latest search with the matches.</summary>
    public void Answer(SuggestionMatches matches)
        => _searches[^1].Answer.SetResult(matches);

    /// <summary>Answers each search not yet settled with no suggestions.</summary>
    public void AnswerEach()
    {
        foreach (var (_, _, answer) in _searches)
        {
            answer.TrySetResult(new SuggestionMatches([]));
        }
    }

    /// <summary>Fails the latest search with the exception.</summary>
    public void Fail(Exception exception)
        => _searches[^1].Answer.SetException(exception);

    /// <summary>Cancels the latest search as the token it was handed asks.</summary>
    public void Cancel()
        => _searches[^1].Answer.SetCanceled(CancellationToken);
}
