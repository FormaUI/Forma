namespace Forma.Blazor.BUnit.Tests.Support;

using Forma.Framework.Suggestions;

/// <summary>A suggestion provider that holds its answer to each search until a test gives it one, whatever its token says.</summary>
/// <param name="triggers">The characters that open the list.</param>
public sealed class HeldSuggestionProvider(IReadOnlyList<string> triggers) : ISuggestionProvider
{
    private readonly Lock _lock = new();
    private readonly List<HeldSearch> _searches = [];
    private readonly List<(int Count, TaskCompletionSource Reached)> _waits = [];

    /// <inheritdoc />
    public IReadOnlyList<string> Triggers { get; } = triggers;

    /// <inheritdoc />
    public string? Group { get; init; }

    /// <summary>Every search the provider was asked for, in order.</summary>
    public IReadOnlyList<HeldSearch> Searches
    {
        get
        {
            lock (_lock)
            {
                return [.. _searches];
            }
        }
    }

    /// <inheritdoc />
    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        var heldSearch = new HeldSearch(search, cancellationToken);

        lock (_lock)
        {
            _searches.Add(heldSearch);

            foreach (var wait in _waits.Where(wait => wait.Count <= _searches.Count).ToList())
            {
                _waits.Remove(wait);
                wait.Reached.SetResult();
            }
        }

        return heldSearch.Answer;
    }

    /// <summary>Waits until the provider has been asked for <paramref name="count"/> searches in all, or until <paramref name="sending"/>, the search expected to reach it, ends unasked.</summary>
    public Task WaitForSearchesAsync(int count, Task sending)
        => Task.WhenAny(WaitForCountAsync(count), sending);

    private Task WaitForCountAsync(int count)
    {
        lock (_lock)
        {
            if (_searches.Count >= count)
            {
                return Task.CompletedTask;
            }

            // Asynchronous, so the test resumes off the renderer that asked.
            var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waits.Add((count, reached));

            return reached.Task;
        }
    }

    /// <summary>A search the provider holds, with the token it was handed.</summary>
    public sealed class HeldSearch
    {
        // Plain, so the continuation runs inline where the answer completes it.
        private readonly TaskCompletionSource<SuggestionMatches> _answer = new();

        internal HeldSearch(SuggestionSearch search, CancellationToken cancellationToken)
        {
            Search = search;
            CancellationToken = cancellationToken;
        }

        /// <summary>The trigger and the search text the provider was asked for.</summary>
        public SuggestionSearch Search { get; }

        /// <summary>The token the provider was handed.</summary>
        public CancellationToken CancellationToken { get; }

        internal Task<SuggestionMatches> Answer
            => _answer.Task;

        /// <summary>Answers the search with <paramref name="suggestions"/>, every one that matches it.</summary>
        public void Release(params IReadOnlyList<Suggestion> suggestions)
            => _answer.SetResult(new SuggestionMatches(suggestions));

        /// <summary>Answers the search with <paramref name="matches"/>.</summary>
        public void Release(SuggestionMatches matches)
            => _answer.SetResult(matches);

        /// <summary>Fails the search with <paramref name="exception"/>.</summary>
        public void Fail(Exception exception)
            => _answer.SetException(exception);
    }
}
