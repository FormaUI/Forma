namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Css;
using Forma.Framework.Suggestions;

using Microsoft.AspNetCore.Components;

/// <summary>The list of suggestions a text field offers at the caret, with the status that says what it holds.</summary>
/// <remarks>
/// The browser finds the stretch the reader types after a trigger, opens the list beside it, moves the active option and writes the
/// suggestion accepted. The list asks its provider for each search the browser sends, and renders the answer only where its search is
/// still the latest of the session open, whatever the provider did with the token it was handed; the listbox names the search revision
/// it was rendered for, so the browser takes its options as actionable only once they answer the latest search. A new session's first
/// search clears the answer of the one before it, and a field that stops offering clears what the list holds.
/// </remarks>
public sealed partial class FormaSuggestionList : FormaComponentBase
{
    private DomTextSuggestions _suggestions = default!;
    private CompositeSuggestionProvider? _askedProvider;
    private TextSuggestionSearch? _search;
    private Answer? _answer;

    /// <summary>The id of the list, from which the ids of its parts derive.</summary>
    [Parameter, EditorRequired] public string ListId { get; set; } = default!;

    /// <summary>The provider the list asks for the suggestions of each search.</summary>
    [Parameter, EditorRequired] public CompositeSuggestionProvider Provider { get; set; } = default!;

    /// <summary>The greatest number of characters the field accepts, which marks a suggestion that would lengthen it past them unavailable.</summary>
    [Parameter] public int? MaxLength { get; set; }

    /// <summary>Readies the field for the suggestions found, before the list shows them.</summary>
    [Parameter] public Func<IReadOnlyList<Suggestion>, CancellationToken, Task>? PrepareSuggestionsAsync { get; set; }

    /// <summary>Whether a session of the list is open, its latest search asked or answered.</summary>
    internal bool IsOpen
        => _search is not null && !IsDisposed;

    private ElementReference ListElement { get; set; }

    private string ListboxId
        => $"{ListId}-listbox";

    private string ListboxClass
        => new CssClassBuilder()
            .Add("forma-suggestion-listbox")
            .Add("has-icons", _answer?.HasIcons is true)
            .ToString();

    // The answer to the latest search is on its way.
    private bool IsSearching
        => _search is { } search && !ReferenceEquals(_answer?.Search, search);

    private bool HasMoreMatches
        => _answer is { } answer && answer.TotalCount > answer.Count;

    private string MoreMatchesText
        => L["Showing {Shown} of {Total} matches. Type more to narrow them.", FormatCount(_answer?.Count ?? 0), FormatCount(_answer?.TotalCount ?? 0)];

    // What the panel says beside its options: that the first answer is on its way, that nothing matches, or that more match than it shows.
    private string? PanelNote
        => _answer is not { Count: > 0 }
            ? (IsSearching ? L["Searching…"] : _answer is not null ? L["No matches"] : null)
            : HasMoreMatches ? MoreMatchesText : null;

    // What the list holds as it opens and narrows, spoken without the active option, which the field's active descendant speaks.
    private string? StatusText
        => IsSearching
            ? L["Searching…"]
            : _answer is not { } answer
                ? null
                : answer.Count == 0
                    ? L["No matches"]
                    : HasMoreMatches
                        ? MoreMatchesText
                        : L["[$ plural; one: # suggestion; other: # suggestions; $]", answer.Count];

    /// <inheritdoc />
    protected override void OnInitialized()
        => _suggestions = new DomTextSuggestions(Context.DomEngine, HandleSearchAsync, HandleEndAsync);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ListId);
        ArgumentNullException.ThrowIfNull(Provider);
    }

    // Another provider's answers stand for no search of the session open, so its list closes.
    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (_askedProvider is not null && !ReferenceEquals(_askedProvider, Provider))
        {
            await _suggestions.DismissAsync();
        }

        _askedProvider = Provider;
    }

    /// <summary>Brings the list in step with its field: <paramref name="field"/> offering the provider's suggestions while <paramref name="shouldOffer"/>, committing an acceptance at once where <paramref name="commitsAcceptance"/>.</summary>
    internal async Task SyncAsync(ElementReference field, bool shouldOffer, bool commitsAcceptance = false)
    {
        if (IsDisposed)
        {
            return;
        }

        await _suggestions.SyncAsync(field, new TextSuggestionOptions { Triggers = Provider.Triggers, List = ListElement, CommitsAcceptance = commitsAcceptance }, shouldOffer);

        // A field that stops offering has closed its list in the browser and passed its session, so the list says nothing more of what
        // it held, whatever answered before the session passed.
        if (!shouldOffer && !IsDisposed && (_search is not null || _answer is not null))
        {
            _search = null;
            _answer = null;
            StateHasChanged();
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The provider failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task HandleSearchAsync(TextSuggestionSearch search, CancellationToken cancellationToken)
    {
        if (_answer is { } previous && previous.Search.Session != search.Session)
        {
            _answer = null;
        }

        _search = search;
        StateHasChanged();

        var provider = Provider;
        SuggestionMatches matches;

        try
        {
            matches = await provider.FindSuggestionsAsync(new SuggestionSearch(search.Trigger, search.Text), cancellationToken);

            if (PrepareSuggestionsAsync is { } prepareSuggestionsAsync && _suggestions.IsCurrent(search))
            {
                await prepareSuggestionsAsync(matches.Suggestions, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
            return;
        }

        // An answer can still arrive once a later search, the session's end or another provider has passed this one.
        if (!_suggestions.IsCurrent(search) || !ReferenceEquals(provider, Provider))
        {
            return;
        }

        _answer = Answer.Of(search, matches, MaxLength);
        StateHasChanged();
    }

    private Task HandleEndAsync()
    {
        _search = null;
        _answer = null;
        StateHasChanged();

        return Task.CompletedTask;
    }

    private string FormatCount(int count)
        => count.ToString("N0", Context.CultureState.Culture);

    private string GetHeadingId(int position)
        => $"{ListId}-group-{position}";

    private string GetOptionId(int index)
        => $"{ListId}-option-{index}";

    private string GetLabelId(int index)
        => $"{GetOptionId(index)}-label";

    private string GetDescriptionId(int index)
        => $"{GetOptionId(index)}-description";

    private string GetIconLabelId(int index)
        => $"{GetOptionId(index)}-icon-label";

    private string? GetOptionDescribedBy(SuggestionRow row)
    {
        var hasDescription = row.Suggestion.Description is not null || row.IsTooLong;
        var hasIconLabel = row.Suggestion.IconLabel is not null;

        return (hasDescription, hasIconLabel) switch
        {
            (true, true) => $"{GetDescriptionId(row.Index)} {GetIconLabelId(row.Index)}",
            (true, false) => GetDescriptionId(row.Index),
            (false, true) => GetIconLabelId(row.Index),
            _ => null,
        };
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _suggestions.DisposeAsync();
        await base.DisposeAsyncCore();
    }

    /// <summary>The answer to a search, its suggestions in runs of one group each, in the order the provider merged them.</summary>
    private sealed record Answer(TextSuggestionSearch Search, IReadOnlyList<SuggestionRun> Runs, int Count, int TotalCount, bool HasIcons)
    {
        // A suggestion that would lengthen the field past its maximum is unavailable: the stretch it replaces gives back its own length.
        public static Answer Of(TextSuggestionSearch search, SuggestionMatches matches, int? maxLength)
        {
            var suggestions = matches.Suggestions;
            var lengthBeside = search.FieldLength - (search.Trigger.Length + search.Text.Length);
            List<SuggestionRun> runs = [];
            List<SuggestionRow> rows = [];
            var hasGroupBefore = false;

            for (var index = 0; index < suggestions.Count; index++)
            {
                var suggestion = suggestions[index];
                var isTooLong = maxLength is { } maximum && lengthBeside + suggestion.Text.Length > maximum;
                rows.Add(new SuggestionRow(suggestion, index, suggestions.Count, isTooLong));

                if (index + 1 == suggestions.Count || !string.Equals(suggestions[index + 1].Group, suggestion.Group, StringComparison.Ordinal))
                {
                    runs.Add(new SuggestionRun(suggestion.Group, runs.Count, rows, FollowsGroup: suggestion.Group is null && hasGroupBefore));
                    hasGroupBefore = suggestion.Group is not null;
                    rows = [];
                }
            }

            return new Answer(search, runs, suggestions.Count, matches.TotalCount ?? suggestions.Count, suggestions.Any(suggestion => suggestion.Icon is not null));
        }
    }

    /// <summary>Suggestions standing together in one group, or in none, at a position among the runs of the list.</summary>
    private sealed record SuggestionRun(string? Group, int Position, IReadOnlyList<SuggestionRow> Rows, bool FollowsGroup);

    /// <summary>A suggestion the list shows, at its index among the list's suggestions, which number <paramref name="SetSize"/> in all.</summary>
    private sealed record SuggestionRow(Suggestion Suggestion, int Index, int SetSize, bool IsTooLong);
}
