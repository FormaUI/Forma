namespace Forma.Blazor.Showcase.Features.Suggestions;

using Forma.Blazor.Showcase.Features.Members;
using Forma.Framework.Icons;
using Forma.Framework.Suggestions;

/// <summary>The Showcase's members, suggested as mentions of their handles and searched as a host's database would be.</summary>
/// <param name="group">The name of the group the members are listed in, in the reader's language.</param>
/// <param name="describe">The team of the member a value numbers, in the reader's language.</param>
internal sealed class ShowcaseMemberSuggestions(Func<string> group, Func<int, string> describe) : ISuggestionProvider
{
    /// <inheritdoc />
    public IReadOnlyList<string> Triggers { get; } = ["@"];

    /// <inheritdoc />
    public string? Group
        => group();

    /// <inheritdoc />
    public async Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);

        // A handle's dot stands for the space in the member's name.
        var matches = await ShowcaseMemberDirectory.SearchAsync(search.Text.Replace('.', ' '), cancellationToken).ConfigureAwait(false);

        return new SuggestionMatches([.. matches.Options.Select(member => new Suggestion(GetHandle(member.Label), member.Label) { Description = describe(member.Value), Icon = Glyph.User })])
        {
            TotalCount = matches.TotalCount,
        };
    }

    // A member's handle is the name, its space a dot, so each member's is its own.
    private static string GetHandle(string name)
        => $"@{name.Replace(' ', '.')}";
}
