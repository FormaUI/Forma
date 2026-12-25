namespace Forma.Framework.Browser.Interop.Text;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components;

/// <summary>The suggestions a text field offers at the caret: the searches the browser sends as the reader types after a trigger, and the end of each session.</summary>
/// <remarks>
/// The browser finds the stretch the reader types after a trigger, sends its search once the stretch stands unchanged for a pause, moves the
/// active option and writes the suggestion accepted itself. Each search is handed to the search handler with a token that the session's next
/// search, or the session's end, cancels. A search for a session that has ended or been passed, or at a revision the field's searches have
/// passed, is dropped; one whose trigger isn't among the options' or whose text holds more characters than a search text does is refused. A
/// session ends as the reader dismisses its list or accepts a suggestion, and as <see cref="DismissAsync"/> closes the list, each handed to
/// the end handler; a registration the browser replaces or releases closes its list there, and its session passes unheard.
/// </remarks>
public sealed class DomTextSuggestions : IAsyncDisposable, IDomRegistrationHost<TextSuggestionOptions>
{
    // The most characters a search text holds, each a Unicode scalar value.
    private const int MaximumSearchLength = 64;

    private static readonly DomCapability<TextSuggestionOptions> SuggestionCapability = new(DomRoots.Engine, "suggestions", DescribeSuggestions)
    {
        DeclaresRoutes = static _ => true,
    };

    private readonly DomSession _session;
    private readonly DomRegistration<TextSuggestionOptions> _registration;
    private readonly Func<TextSuggestionSearch, CancellationToken, Task> _searchHandler;
    private readonly Func<Task> _endHandler;
    private IReadOnlyList<string> _triggers = [];
    private TextSuggestionSearch? _search;
    private CancellationTokenSource? _searchCancellation;
    private int _passedSession;
    private int _passedRevision;

    /// <summary>Creates the suggestions of a text field, offered through <paramref name="engine"/>, handing each search to <paramref name="searchHandler"/> and each session's end to <paramref name="endHandler"/>, which follow the field once synced with its element.</summary>
    public DomTextSuggestions(DomEngine engine, Func<TextSuggestionSearch, CancellationToken, Task> searchHandler, Func<Task> endHandler)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(searchHandler);
        ArgumentNullException.ThrowIfNull(endHandler);

        _session = engine.Session;
        _searchHandler = searchHandler;
        _endHandler = endHandler;
        _registration = new DomRegistration<TextSuggestionOptions>(_session, SuggestionCapability, this, isReleased: engine.IsDisposed);
        _session.AddSuggestionTarget(_registration.Token, this);
    }

    /// <summary>Whether the field's suggestions have been released.</summary>
    public bool IsDisposed
        => _registration.IsDisposed;

    /// <summary>Whether <paramref name="search"/> is the latest search of the session open.</summary>
    public bool IsCurrent(TextSuggestionSearch search)
        => search is not null && ReferenceEquals(search, _search);

    /// <summary>Brings the suggestions in step with the field: <paramref name="element"/> offering them as <paramref name="options"/> set out while <paramref name="shouldOffer"/>.</summary>
    /// <exception cref="ArgumentException">The options name a trigger that is null or empty.</exception>
    public Task SyncAsync(ElementReference element, TextSuggestionOptions options, bool shouldOffer = true)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Triggers, nameof(options));

        foreach (var trigger in options.Triggers)
        {
            ArgumentException.ThrowIfNullOrEmpty(trigger, nameof(options));
        }

        _triggers = options.Triggers;

        return _registration.SyncAsync(element, options, shouldOffer);
    }

    /// <summary>Closes the field's list where it is open, ending its session.</summary>
    public async Task DismissAsync()
    {
        // The session passes before the browser closes its list, so its search stands cancelled whatever it does meanwhile.
        if (IsDisposed || !PassSearch())
        {
            return;
        }

        // The dismissal answers nothing, which reads as null.
        await _registration.TryInvokeAsync("invoke", DomJsonContext.Default.NullableBoolean, createsState: false, _session.RuntimeKey, _registration.Token, _registration.Generation, "dismiss");

        // A session the browser opened while the dismissal was on its way is the one it closed, so it passes too.
        PassSearch();
        await RunEndHandlerAsync();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Releasing the registration passes the session open, cancelling its search, and refuses every search from then on.
        await _registration.DisposeAsync();
        _searchCancellation?.Dispose();
        _searchCancellation = null;
    }

    /// <summary>Takes the search the field sent for <paramref name="session"/> at <paramref name="revision"/>: the trigger, the search text, and the length of the field's text.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A handler's failure is the owner's, logged under it, and leaves later searches to be handled.")]
    internal async Task ReceiveSearchAsync(int session, int revision, string trigger, string text, int fieldLength)
    {
        if (IsDisposed)
        {
            return;
        }

        if (session < 1 || revision < 1 || fieldLength < 0 || !_triggers.Contains(trigger, StringComparer.Ordinal) || text.EnumerateRunes().Count() > MaximumSearchLength)
        {
            DomLog.SearchRefused(_session.Logger, _registration.Token, revision, _session.RuntimeId);
            return;
        }

        // A search for a session that ended, or at a revision the searches have passed, answers nothing the reader still sees.
        if (session <= _passedSession || revision <= _passedRevision || (_search is { } open && session < open.Session))
        {
            return;
        }

        // The search superseded keeps its token, which its handler may still be listening on, and is cancelled once this one stands.
        var supersededCancellation = _searchCancellation;
        var search = _search = new TextSuggestionSearch { Session = session, Revision = revision, Trigger = trigger, Text = text, FieldLength = fieldLength };
        var searchCancellation = _searchCancellation = new CancellationTokenSource();
        _passedRevision = revision;

        if (supersededCancellation is not null)
        {
            await supersededCancellation.CancelAsync();
        }

        if (!IsCurrent(search))
        {
            return;
        }

        try
        {
            await _searchHandler(search, searchCancellation.Token);
        }
        catch (OperationCanceledException) when (searchCancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            DomLog.HandlerFailed(_session.Logger, ex, SuggestionCapability.Name, _registration.Token, _registration.Generation, _session.RuntimeId);
        }
    }

    /// <summary>Takes the end the reader gave <paramref name="session"/> in the browser.</summary>
    internal Task ReceiveEndAsync(int session)
        => session == _search?.Session ? EndAsync() : Task.CompletedTask;

    /// <inheritdoc />
    async Task<bool> IDomRegistrationHost<TextSuggestionOptions>.EstablishAsync(ElementReference element, TextSuggestionOptions options, int generation)
        => await _registration.TryInvokeAsync("attach", DomJsonContext.Default.Boolean, createsState: true, _session.RuntimeKey, _session.Receiver, new DomAttachRequest
        {
            Token = _registration.Token,
            Generation = generation,
            Capability = SuggestionCapability.Name,
            Target = element,
            Options = SuggestionCapability.DescribeOptions(options),
        });

    /// <inheritdoc />
    void IDomRegistrationHost<TextSuggestionOptions>.OnEstablished(int generation)
    {
    }

    /// <inheritdoc />
    void IDomRegistrationHost<TextSuggestionOptions>.OnInvalidated()
        => PassSearch();

    private static SuggestionsDescription DescribeSuggestions(TextSuggestionOptions options)
        => new() { Triggers = options.Triggers, List = options.List, CommitsAcceptance = options.CommitsAcceptance };

    private async Task EndAsync()
    {
        if (PassSearch())
        {
            await RunEndHandlerAsync();
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "A handler's failure is the owner's, logged under it, and leaves later sessions to be handled.")]
    private async Task RunEndHandlerAsync()
    {
        try
        {
            await _endHandler();
        }
        catch (Exception ex)
        {
            DomLog.HandlerFailed(_session.Logger, ex, SuggestionCapability.Name, _registration.Token, _registration.Generation, _session.RuntimeId);
        }
    }

    // Drops the open session's search, cancelling it, so nothing answering it is current; answers whether a session was open.
    private bool PassSearch()
    {
        if (_search is not { } search)
        {
            return false;
        }

        _passedSession = search.Session;
        _search = null;
        _searchCancellation?.Cancel();

        return true;
    }

    /// <summary>The suggestions as the browser reads them: the triggers, the list, and whether an acceptance commits at once.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
    private sealed record SuggestionsDescription
    {
        public required IReadOnlyList<string> Triggers { get; init; }

        public required ElementReference List { get; init; }

        public required bool CommitsAcceptance { get; init; }
    }
}
