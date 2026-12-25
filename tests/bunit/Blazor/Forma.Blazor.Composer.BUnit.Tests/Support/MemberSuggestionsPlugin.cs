namespace Forma.Blazor.Composer.BUnit.Tests.Support;

using Forma.Framework.Composer.Plugins;
using Forma.Framework.Suggestions;

/// <summary>A composer's feature plugin that suggests, after "@", each of its members whose name begins with what the reader typed.</summary>
public sealed class MemberSuggestionsPlugin(string id, params string[] members) : IComposerFeaturePlugin, ISuggestionProvider
{
    /// <summary>Every search the plugin was asked, in order.</summary>
    public List<SuggestionSearch> Searches { get; } = [];

    /// <inheritdoc />
    public string Id
        => id;

    /// <inheritdoc />
    public IReadOnlyList<string> Triggers
        => ["@"];

    /// <inheritdoc />
    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    /// <inheritdoc />
    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);

        Searches.Add(search);

        return Task.FromResult(new SuggestionMatches([.. members.Where(member => member.StartsWith(search.Text, StringComparison.Ordinal)).Select(member => new Suggestion($"@{member}", member))]));
    }
}
