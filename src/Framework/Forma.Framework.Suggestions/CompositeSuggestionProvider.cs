namespace Forma.Framework.Suggestions;

using System.Buffers;
using System.Runtime.ExceptionServices;
using System.Text;

/// <summary>A provider that asks each of several providers naming the trigger typed, and merges their answers in the order the providers are given.</summary>
/// <remarks>
/// <para>
/// Every provider asked is awaited before the merged answer is made, so its order never depends on which provider answers first. Each
/// provider's suggestions keep their own order, after those of the providers before it. Of the suggestions with the same
/// <see cref="Suggestion.Text"/>, the first stays, with its label and description as its provider gave them, and in its own
/// <see cref="Suggestion.Group"/> or, where it names none, in its provider's <see cref="ISuggestionProvider.Group"/>. The merged
/// <see cref="SuggestionMatches.TotalCount"/> sums, for each provider, its total count or its count of suggestions, and is null where no
/// provider gives a total count.
/// </para>
/// <para>
/// A provider's failure cancels the token the other providers were handed, and once every provider asked has settled, the search throws the
/// first failure. A failure a provider throws as it is asked leaves the providers after it unasked. A provider whose
/// <see cref="ISuggestionProvider.Group"/> is empty or white space fails the search with <see cref="InvalidOperationException"/>. The
/// cancellation of the search's own token throws <see cref="OperationCanceledException"/> once every provider has settled, whatever each
/// answered.
/// </para>
/// </remarks>
public sealed class CompositeSuggestionProvider : ISuggestionProvider
{
    private readonly ISuggestionProvider[] _providers;
    private readonly string[][] _providerTriggers;

    /// <summary>Makes a provider that merges the answers of the providers, each one's triggers checked as it is given.</summary>
    /// <param name="providers">The providers whose answers merge, in the order their suggestions are listed.</param>
    /// <exception cref="ArgumentException">A provider is null, or names a trigger that isn't one character of Unicode's punctuation or symbol categories.</exception>
    public CompositeSuggestionProvider(params IEnumerable<ISuggestionProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        _providers = [.. providers];
        _providerTriggers = new string[_providers.Length][];

        for (var index = 0; index < _providers.Length; index++)
        {
            var provider = _providers[index]
                ?? throw new ArgumentException($"The provider at {index} is null.", nameof(providers));
            var triggers = provider.Triggers
                ?? throw new ArgumentException($"{provider.GetType()} names no {nameof(ISuggestionProvider.Triggers)}.", nameof(providers));

            foreach (var trigger in triggers)
            {
                if (!IsTrigger(trigger))
                {
                    throw new ArgumentException(
                        $"{provider.GetType()} names {(trigger is null ? "a null trigger" : $"the trigger \"{trigger}\"")}, which isn't one character of Unicode's punctuation or symbol categories.",
                        nameof(providers));
                }
            }

            _providerTriggers[index] = [.. triggers];
        }

        Triggers = [.. _providerTriggers.SelectMany(providerTriggers => providerTriggers).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>The triggers the providers name, each once, in the order the providers are given.</summary>
    public IReadOnlyList<string> Triggers { get; }

    /// <inheritdoc />
    public async Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        cancellationToken.ThrowIfCancellationRequested();

        using var searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ExceptionDispatchInfo? firstFailure = null;
        var askedProviders = new List<ISuggestionProvider>(_providers.Length);
        var answers = new List<Task<SuggestionMatches>>(_providers.Length);

        for (var index = 0; index < _providers.Length && !searchCancellation.IsCancellationRequested; index++)
        {
            if (_providerTriggers[index].Contains(search.Trigger, StringComparer.Ordinal))
            {
                askedProviders.Add(_providers[index]);
                answers.Add(AskAsync(_providers[index]));
            }
        }

        SuggestionMatches[] providerMatches;

        try
        {
            providerMatches = await Task.WhenAll(answers).ConfigureAwait(false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested || firstFailure is not null)
        {
            // An answer cancelled by a failure isn't the search's outcome, so the failure that cancelled it is thrown in its place.
            cancellationToken.ThrowIfCancellationRequested();
            firstFailure!.Throw();
            throw;
        }

        cancellationToken.ThrowIfCancellationRequested();

        return Merge(askedProviders, providerMatches);

        async Task<SuggestionMatches> AskAsync(ISuggestionProvider provider)
        {
            try
            {
                var answer = provider.FindSuggestionsAsync(search, searchCancellation.Token)
                    ?? throw new InvalidOperationException($"{provider.GetType()} answered no task for the trigger \"{search.Trigger}\".");
                var matches = await answer.ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"{provider.GetType()} answered no {nameof(SuggestionMatches)} for the trigger \"{search.Trigger}\".");

                if (matches.Suggestions.Any(suggestion => suggestion is null))
                {
                    throw new InvalidOperationException($"{provider.GetType()} answered a null {nameof(Suggestion)} for the trigger \"{search.Trigger}\".");
                }

                return matches;
            }
            catch (Exception exception) when (!searchCancellation.IsCancellationRequested)
            {
                if (Interlocked.CompareExchange(ref firstFailure, ExceptionDispatchInfo.Capture(exception), null) is null)
                {
                    await searchCancellation.CancelAsync().ConfigureAwait(false);
                }

                throw;
            }
        }
    }

    private static SuggestionMatches Merge(List<ISuggestionProvider> askedProviders, SuggestionMatches[] providerMatches)
    {
        var texts = new HashSet<string>(StringComparer.Ordinal);
        var mergedSuggestions = new List<Suggestion>();
        long totalCount = 0;
        var hasTotalCount = false;

        for (var index = 0; index < providerMatches.Length; index++)
        {
            var matches = providerMatches[index];
            var group = GetGroup(askedProviders[index]);

            totalCount += matches.TotalCount ?? matches.Suggestions.Count;
            hasTotalCount |= matches.TotalCount is not null;

            foreach (var suggestion in matches.Suggestions)
            {
                if (texts.Add(suggestion.Text))
                {
                    mergedSuggestions.Add(suggestion.Group is null && group is not null ? suggestion with { Group = group } : suggestion);
                }
            }
        }

        return new SuggestionMatches(mergedSuggestions)
        {
            TotalCount = hasTotalCount ? (int)Math.Min(totalCount, int.MaxValue) : null,
        };
    }

    private static string? GetGroup(ISuggestionProvider provider)
    {
        var group = provider.Group;

        return group is not null && string.IsNullOrWhiteSpace(group)
            ? throw new InvalidOperationException(
                $"{provider.GetType()} names the {nameof(ISuggestionProvider.Group)} \"{group}\", which is empty or white space.")
            : group;
    }

    private static bool IsTrigger(string? trigger)
        => trigger is not null
            && Rune.DecodeFromUtf16(trigger, out var character, out var length) == OperationStatus.Done
            && length == trigger.Length
            && (Rune.IsPunctuation(character) || Rune.IsSymbol(character));
}
