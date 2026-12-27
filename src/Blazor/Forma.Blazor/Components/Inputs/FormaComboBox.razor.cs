namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Blazor.Components.Feedback;
using Forma.Blazor.Components.Interaction;
using Forma.Blazor.Components.Virtualization;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Css;
using Forma.Framework.Events;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;

using Microsoft.AspNetCore.Components;

/// <summary>A form input choosing one value from a list that narrows as the reader types, which can take the typed text as a value the list doesn't hold.</summary>
/// <typeparam name="TValue">The value the input binds.</typeparam>
/// <remarks>
/// The bound value, the field's text and the option the list holds active are three states. Typing changes the text, which narrows
/// the list and makes its first option that can be chosen the active one; the arrows move the active option. Only choosing an option,
/// adding one, or leaving the field on text that names exactly one option that can be chosen commits a value; leaving on any other text
/// restores the committed value's label, and leaving on no text clears a value that can be empty. A value bound from outside while the
/// reader edits replaces the edit.
/// </remarks>
public sealed partial class FormaComboBox<TValue> : FormaInputBase<TValue>, IDisableable
{
    private const string NextAction = "combobox.next";
    private const string PreviousAction = "combobox.previous";
    private const string ChooseAction = "combobox.choose";
    private const string RestoreAction = "combobox.restore";

    // The vertical arrows open the list and move through it; Enter takes the active option only while the list is open, leaving it to
    // the form otherwise. The first Escape is the popover's, which closes the list; one on the closed list restores the committed text.
    private static readonly InputProfile ClosedProfile = new()
    {
        InputRoutes =
        [
            new InputRoute(NextAction, new KeyBinding("ArrowDown")),
            new InputRoute(PreviousAction, new KeyBinding("ArrowUp")),
        ],
    };

    // The keys the field's routes take in, which the router holds from the page's start until the field's registration answers.
    private static readonly string? RouteKeys = InputRegistration.GetRouteKeys(ClosedProfile);

    private static readonly InputProfile EditedClosedProfile = new()
    {
        InputRoutes =
        [
            new InputRoute(NextAction, new KeyBinding("ArrowDown")),
            new InputRoute(PreviousAction, new KeyBinding("ArrowUp")),
            new InputRoute(RestoreAction, new KeyBinding("Escape")),
        ],
    };

    private static readonly InputProfile OpenProfile = new()
    {
        InputRoutes =
        [
            new InputRoute(NextAction, new KeyBinding("ArrowDown")),
            new InputRoute(PreviousAction, new KeyBinding("ArrowUp")),
            new InputRoute(ChooseAction, new KeyBinding("Enter")),
        ],
    };

    // How long typing pauses before the host is asked for the options matching it.
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    private static readonly FocusWatchOptions FocusOptions = new();

    // Whether a value can be empty, which leaving the field on no text makes it.
    private static readonly bool CanBeEmpty = default(TValue) is null;

    // Whether an option's value posts as text the server's form binding reads back, which a statically rendered page's own list needs.
    private static readonly bool IsPostable = FormValue.IsPostable<TValue>();

    /// <summary>The options the list offers, in the order it shows them while nothing is typed.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SelectOption<TValue>> Options { get; set; } = default!;

    /// <summary>The field's label.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>Whether the field is marked as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Whether the field is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the field is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Whether the field is read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>The text shown in the field while it holds none.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>The greatest number of characters the field accepts.</summary>
    [Parameter] public int MaxLength { get; set; } = 256;

    /// <summary>The label a value no option holds goes by, where null uses the value's own text in the culture.</summary>
    [Parameter] public Func<TValue, string>? ValueLabel { get; set; }

    /// <summary>Creates the option for text no option names, which the field then commits, or answers null to refuse it.</summary>
    /// <remarks>The list offers to add typed text only where the factory is set. The field commits the option it answers and shows its label for as long as it holds the option's value, whether or not <see cref="Options"/> comes to hold the option.</remarks>
    [Parameter] public Func<string, Task<SelectOption<TValue>?>>? OptionFactory { get; set; }

    /// <summary>Finds the options matching the text the reader typed.</summary>
    /// <remarks>
    /// Asked once typing pauses, with a token a later edit cancels. While text is typed, the list shows the options the search answers
    /// in place of those of <see cref="Options"/>, which it shows while nothing is, says where more match than it answered, and offers to
    /// add the text only where none of them is named by it. An option chosen from them is shown for the value it carries.
    /// </remarks>
    [Parameter] public Func<string, CancellationToken, Task<SelectOptionMatches<TValue>>>? OptionSearch { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    [Inject] private IDebounceable Debouncer { get; set; } = default!;

    private InputRegistration _inputRegistration = default!;
    private DomTextEdits _edits = default!;
    private IDomObservation<FocusWatchOptions, FocusState>? _focusState;
    private ElementReference _anchorElement;
    private bool _isWithin;
    private bool _isOutside;

    // The edit in progress: the text typed, the value it began over, which a different value bound from outside replaces.
    private bool _isEdited;
    private string? _text;
    private TValue? _valueWhenEdited;

    // The entry the list holds active, by its place in the list, and the entries as last ranked, for the text, options and culture
    // they were ranked for.
    private int _activeIndex = -1;

    // The list on its way to showing, the field taking its keys ahead of it.
    private bool _isOpening;

    private IReadOnlyList<ListEntry> _entries = [];
    private (string? Text, bool IsEdited, IReadOnlyList<SelectOption<TValue>>? Options, CultureInfo? Culture, bool CanAdd, SelectOptionMatches<TValue>? Matches) _entriesSource;

    // The options the search answered for the text it was asked about, which the list shows while the field holds that text.
    private string? _searchedText;
    private SelectOptionMatches<TValue>? _matches;

    // The option a search found or a factory answered, shown for the value it carries until the host's options hold it.
    private SelectOption<TValue>? _heldOption;
    private bool _isAdding;
    private string? _announcement;

    private FormaPopover Popover { get; set; } = default!;

    private FormaVirtualize<ListEntry>? Virtualizer { get; set; }

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    private bool IsOpen
        => Popover is { IsOpen: true };

    // Each edit reaches the component as it's typed, so the list narrows with every key.
    private TextEditOptions EditOptions
        => new() { SendsOnInput = true, MaxLength = MaxLength };

    private bool IsNative
        => !RendererInfo.IsInteractive && IsPostable;

    // A statically rendered field that can't post its value offers nothing to edit.
    private bool IsFieldDisabled
        => Disabled || !RendererInfo.IsInteractive;

    private SelectOption<TValue>? CommittedOption
        => FindCommittedOption();

    // The committed value's label, or the value itself where no option carries it.
    private string CommittedText
        => CommittedOption?.Label
            ?? (!IsValueUnnamed ? string.Empty : ValueLabel is { } valueLabel ? valueLabel(Value!) : Convert.ToString(Value, Context.CultureState.Culture) ?? string.Empty);

    // A value set that no option holds.
    private bool IsValueUnnamed
        => CommittedOption is null && !EqualityComparer<TValue>.Default.Equals(Value, default);

    private string FieldText
        => _isEdited ? _text ?? string.Empty : CommittedText;

    // The value the field renders, which a render never writes back over the reader's typing.
    private string? ShownText
        => _edits.GetShownText(FieldText);

    // A read-only field lists the option it holds alone, so it posts its value and offers no other.
    private IReadOnlyList<SelectOption<TValue>> NativeOptions
        => !ReadOnly ? Options : FindCommittedOption() is { } chosenOption ? [chosenOption] : [];

    private string ListId
        => $"{ElementId}-list";

    private string CommittedIconLabelId
        => $"{ElementId}-icon-label";

    private string? ActiveEntryId
        => IsOpen && _activeIndex >= 0 && _activeIndex < Entries.Count ? GetEntryId(_activeIndex) : null;

    // The option the open list holds active.
    private SelectOption<TValue>? ActiveOption
        => IsOpen && _activeIndex >= 0 && _activeIndex < Entries.Count ? Entries[_activeIndex].Option : null;

    // The active entry stays drawn wherever the list scrolls, so the field always names an element that is there.
    private object[] PinnedKeys
        => _activeIndex >= 0 && _activeIndex < Entries.Count ? [Entries[_activeIndex].Key] : [];

    // The list's entries, held until what they're drawn from changes or the parameters arrive again.
    private IReadOnlyList<ListEntry> Entries
    {
        get
        {
            var source = (FieldText, _isEdited, Options, Context.CultureState.UICulture, OptionFactory is not null, _matches);

            if (source != _entriesSource)
            {
                _entriesSource = source;
                _entries = CreateEntries(source.FieldText);
            }

            return _entries;
        }
    }

    // The search's answer for the text the field holds is on its way.
    private bool IsSearching
        => IsSearched(FieldText) && (_matches is null || _searchedText != FieldText);

    // More options match the text the field holds than the search answered.
    private bool HasMoreMatches
        => IsSearched(FieldText) && !IsSearching && _matches is { HasMore: true };

    private string MoreMatchesText
        => L["Showing {Shown} of {Total} matches. Type more to narrow them.", FormatCount(_matches?.Options.Count ?? 0), FormatCount(_matches?.TotalCount ?? 0)];

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);

        // The edits start from the text the field is first drawn with, so their first sync has nothing of .NET's own to write over
        // what the reader types the moment the field listens.
        _edits = new DomTextEdits(Context.DomEngine, Options is null ? null : FieldText, HandleTextChangedAsync);
        JoinForm(SettleEditsAsync);

        base.OnInitialized();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Options);
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxLength, 1);

        // A host may change its options in place, so the entries are drawn again from them each time the parameters arrive.
        _entriesSource = default;

        // The options now hold the one held, which they carry from here on.
        if (_heldOption is { } heldOption && Options.Any(option => EqualityComparer<TValue>.Default.Equals(option.Value, heldOption.Value)))
        {
            _heldOption = null;
        }

        if (_isEdited && !EqualityComparer<TValue>.Default.Equals(Value, _valueWhenEdited))
        {
            EndEdit();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (IsNative || !RendererInfo.IsInteractive)
        {
            return;
        }

        // The keys answer as soon as the field is drawn, alongside its edits, which may still be attaching, before its focus is watched.
        await Task.WhenAll(
            _edits.SyncAsync(RootElement, FieldText, EditOptions),
            _inputRegistration.SyncAsync(RootElement, IsOpen || _isOpening ? OpenProfile : _isEdited ? EditedClosedProfile : ClosedProfile));

        // Taken away while its text synced or its keys registered, it has no context left to watch the field through.
        if (IsDisposed)
        {
            return;
        }

        if (firstRender)
        {
            _focusState = await Context.DomWatcher.GetElement(RootElement).Focus.WatchAsync(HandleFocusStateAsync);
        }

        if (_focusState is { } focusState)
        {
            await focusState.SyncAsync(RootElement, FocusOptions);
        }
    }

    // The form reads the field once its text holds every edit, and once that text is resolved as leaving the field resolves it.
    private async Task<bool> SettleEditsAsync()
    {
        var isSettled = await _edits.SettleAsync();

        if (isSettled)
        {
            await InvokeAsync(ResolveEdit);
        }

        return isSettled;
    }

    private SelectOption<TValue>? FindCommittedOption()
        => Options.FirstOrDefault(IsCommitted)
            ?? (_heldOption is { } heldOption && IsCommitted(heldOption) ? heldOption : null);

    private bool IsCommitted(SelectOption<TValue> option)
        => EqualityComparer<TValue>.Default.Equals(option.Value, Value);

    // Whether the text is one the search is asked about, which typed text is while the field has a search.
    private bool IsSearched(string text)
        => OptionSearch is not null && _isEdited && !string.IsNullOrWhiteSpace(text);

    // The options the search answered for the text, none while its answer is on its way.
    private IReadOnlyList<SelectOption<TValue>> GetFoundOptions(string text)
        => _matches is { } matches && _searchedText == text ? matches.Options : [];

    // The options whose label is the text, ignoring case, accents and width and the spaces around it, among the host's options and
    // those the search found for it; the ranking's order plays no part.
    private List<SelectOption<TValue>> FindExactOptions(string text)
        => [.. Options.Concat(IsSearched(text) ? GetFoundOptions(text) : [])
            .Where(option => QueryRanking.IsSameName(option.Label, text, Context.CultureState.UICulture))
            .DistinctBy(option => option.Value)];

    // The options the text ranks, all of them where nothing is typed, or those the search found for it, then the offer to add the text
    // where no option is named by it exactly.
    private List<ListEntry> CreateEntries(string text)
    {
        if (IsSearched(text))
        {
            var foundEntries = GetFoundOptions(text).Select((option, index) => new ListEntry(index, index, option, null)).ToList();

            if (_matches is not null && _searchedText == text && OptionFactory is not null && FindExactOptions(text).Count == 0)
            {
                foundEntries.Add(new ListEntry(foundEntries.Count, -1, null, text.Trim()));
            }

            return foundEntries;
        }

        var isQuery = _isEdited && !string.IsNullOrWhiteSpace(text);
        var indexed = Options.Select((option, index) => (Option: option, Index: index)).ToList();
        var ranked = isQuery
            ? QueryRanking.Rank(indexed, entry => entry.Option.Label, null, text, Context.CultureState.UICulture)
            : indexed;
        var entries = ranked.Select((entry, place) => new ListEntry(place, entry.Index, entry.Option, null)).ToList();

        if (isQuery && OptionFactory is not null && FindExactOptions(text).Count == 0)
        {
            entries.Add(new ListEntry(entries.Count, -1, null, text.Trim()));
        }

        return entries;
    }

    private string FormatCount(int count)
        => count.ToString("N0", Context.CultureState.Culture);

    private string GetEntryId(int index)
        => $"{ElementId}-option-{index}";

    private string GetEntryReasonId(int index)
        => DisabledReasons.GetTooltipId(GetEntryId(index));

    // The ids an entry is described by: its option's icon label, then the tooltip giving the reason it can't be chosen.
    private string? GetEntryDescribedBy(ListEntry entry)
    {
        var iconLabelId = entry.Option?.IconLabel is null ? null : GetEntryIconLabelId(entry.Index);

        return entry.Option is { ShowsDisabledReason: true } ? string.Join(' ', new[] { iconLabelId, GetEntryReasonId(entry.Index) }.OfType<string>()) : iconLabelId;
    }

    private string GetEntryIconLabelId(int index)
        => $"{ElementId}-option-{index}-icon-label";

    private string GetEntryClass(ListEntry entry)
        => new CssClassBuilder()
            .Add("forma-combo-box-option")
            .Add("forma-combo-box-option-active", entry.Index == _activeIndex)
            .Add("forma-combo-box-option-current", entry.Option is { } option && IsCommitted(option))
            .Add("forma-combo-box-option-disabled", entry.Option is { IsDisabled: true } || (entry.AddsText is not null && _isAdding))
            .Add("forma-combo-box-option-add", entry.AddsText is not null)
            .ToStringOrNull()!;

    // The browser's own list draws text alone, so an option's text carries what its icon says.
    private static string FormatNativeOptionText(SelectOption<TValue> option)
        => option.IconLabel is { } iconLabel ? $"{option.Label}, {iconLabel}" : option.Label;

    private static bool CanTake(ListEntry entry)
        => entry.Option is not { IsDisabled: true };

    // The first entry from start, stepping by step, that can be taken; -1 where none can.
    private int FindTakeableIndex(int start, int step)
    {
        var entries = Entries;

        for (var index = start; index >= 0 && index < entries.Count; index += step)
        {
            if (CanTake(entries[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private async Task HandleTextChangedAsync(TextChange change)
    {
        ReportTextFault(change.IsFaulted, change.IsRefused ? L["Your text is longer than this field accepts. Shorten it to try again."] : L["Your text couldn't be confirmed. Try again to send it as it is."]);

        if (ReadOnly || IsFieldDisabled)
        {
            return;
        }

        if (change.Text != FieldText)
        {
            if (!_isEdited)
            {
                _isEdited = true;
                _valueWhenEdited = Value;
            }

            _text = change.Text;
            RequestSearch(change.Text);
            _activeIndex = FindTakeableIndex(0, 1);
            Announce();

            if (!IsOpen && !change.IsCommit && !_isOutside)
            {
                await ShowListAsync();
            }
        }

        // A commit made once the focus is known to have gone resolves the text as leaving does. One made while the focus is within, or
        // before the focus is first reported, as an Enter the field takes before its list's keys reach the router, commits the one
        // option the text names exactly, unless the open list holds another active, and leaves any other text to the action after it.
        if (change.IsCommit && _isOutside)
        {
            if (IsOpen)
            {
                await Popover.CloseAsync();
            }

            ResolveEdit();
        }
        else if (change.IsCommit && _isEdited && !_isAdding && FindNamedOption(_text ?? string.Empty) is { } namedOption
            && (ActiveOption is not { } activeOption || EqualityComparer<TValue>.Default.Equals(activeOption.Value, namedOption.Value)))
        {
            Hold(namedOption);
            Commit(namedOption.Value);

            if (IsOpen)
            {
                await Popover.CloseAsync();
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    // A search for the text supersedes the one before it, and waits for typing to pause.
    private void RequestSearch(string text)
    {
        if (OptionSearch is null)
        {
            return;
        }

        Debouncer.Cancel();
        _searchedText = null;
        _matches = null;

        if (IsSearched(text))
        {
            _ = SearchAfterDelayAsync(text);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The host's search failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task SearchAfterDelayAsync(string text)
    {
        try
        {
            // The delay elapses on the clock's thread, so the search goes back to the renderer to run.
            await Debouncer.DebounceAsync(token => InvokeAsync(() => SearchAsync(text, token)), SearchDelay);
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    // The answer stands for the text it was asked about, so one arriving once the reader typed on is dropped.
    private async Task SearchAsync(string text, CancellationToken cancellationToken)
    {
        if (IsDisposed || OptionSearch is not { } optionSearch || _text != text)
        {
            return;
        }

        var matches = await optionSearch(text, cancellationToken)
            ?? throw new InvalidOperationException($"{nameof(OptionSearch)} answered no {nameof(SelectOptionMatches<TValue>)} for \"{text}\".");

        if (IsDisposed || cancellationToken.IsCancellationRequested || _text != text)
        {
            return;
        }

        _searchedText = text;
        _matches = matches;
        _activeIndex = FindTakeableIndex(0, 1);
        Announce();
        StateHasChanged();
    }

    // Leaving the field closes the list and resolves the text once every edit the field sent before has arrived; a press on the list or
    // the button keeps the focus, so only a move elsewhere leaves, and a first report finding the focus gone from an edited field leaves.
    private Task HandleFocusStateAsync(FocusState state)
        => InvokeAsync(async () =>
        {
            var hasLeft = !state.IsWithin && (_isWithin || (!_isOutside && _isEdited));
            _isWithin = state.IsWithin;
            _isOutside = !state.IsWithin;

            if (!hasLeft)
            {
                return;
            }

            var isSettled = await _edits.SettleAsync();

            // Back in the field while its edits arrived, the reader is still editing.
            if (IsDisposed || _isWithin)
            {
                return;
            }

            if (IsOpen)
            {
                await Popover.CloseAsync();
            }

            if (isSettled)
            {
                ResolveEdit();
            }

            StateHasChanged();
        });

    // Text naming exactly one option that can be chosen commits it, no text clears a value that can be empty, and any other text gives
    // way to the committed value's label; an addition in progress settles the field itself.
    private void ResolveEdit()
    {
        if (!_isEdited || _isAdding)
        {
            return;
        }

        var text = _text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(text) && CanBeEmpty)
        {
            Commit(default!);
            return;
        }

        if (FindNamedOption(text) is { } namedOption)
        {
            Hold(namedOption);
            Commit(namedOption.Value);
            return;
        }

        EndEdit();
    }

    // The one option the text names exactly, where it can be chosen.
    private SelectOption<TValue>? FindNamedOption(string text)
        => FindExactOptions(text) is [{ IsDisabled: false } exactOption] ? exactOption : null;

    // An option the host's options don't hold is kept, so the field goes on showing it for the value it carries.
    private void Hold(SelectOption<TValue> option)
    {
        if (!Options.Any(known => EqualityComparer<TValue>.Default.Equals(known.Value, option.Value)))
        {
            _heldOption = option;
        }
    }

    private void Commit(TValue value)
    {
        EndEdit();
        CurrentValue = value;
    }

    private void EndEdit()
    {
        _isEdited = false;
        _text = null;
        _activeIndex = -1;
        _announcement = null;

        if (OptionSearch is not null)
        {
            Debouncer.Cancel();
            _searchedText = null;
            _matches = null;
        }
    }

    private void Announce()
        => _announcement = IsSearching
            ? L["Searching…"]
            : HasMoreMatches
                ? MoreMatchesText
                : Entries.Count(entry => entry.Option is not null) is var count and > 0
                    ? L["[$ plural; one: # option; other: # options; $]", count]
                    : L["No matches"];

    // A key acts on the list of the text the reader typed, every edit sent ahead of it applied.
    private async Task HandleActionAsync(string action, InputInfo input)
    {
        if (IsFieldDisabled || ReadOnly || !await _edits.SettleAsync() || IsDisposed)
        {
            return;
        }

        switch (action)
        {
            case NextAction when !IsOpen:
                await OpenAsync(isForward: true);
                break;
            case PreviousAction when !IsOpen:
                await OpenAsync(isForward: false);
                break;
            case NextAction:
                await MoveAsync(1);
                break;
            case PreviousAction:
                await MoveAsync(-1);
                break;
            case ChooseAction when IsOpen && _activeIndex >= 0 && _activeIndex < Entries.Count:
                await TakeEntryAsync(Entries[_activeIndex]);
                break;
            case RestoreAction when !IsOpen && _isEdited:
                EndEdit();
                StateHasChanged();
                break;
            default:
                break;
        }
    }

    private Task ToggleAsync()
        => IsOpen ? Popover.CloseAsync() : OpenAsync(isForward: true);

    // The list opens on the committed option, or at the end the key moves from where the field holds none.
    private Task OpenAsync(bool isForward)
    {
        var entries = Entries;
        var committedIndex = _isEdited ? -1 : entries.ToList().FindIndex(entry => entry.Option is { } option && IsCommitted(option));
        _activeIndex = committedIndex >= 0
            ? committedIndex
            : isForward ? FindTakeableIndex(0, 1) : FindTakeableIndex(entries.Count - 1, -1);

        return ShowListAsync();
    }

    // The field takes the open list's keys before the list shows, so Enter on the option the reader sees active takes it.
    private async Task ShowListAsync()
    {
        _isOpening = true;

        try
        {
            await _inputRegistration.SyncAsync(RootElement, OpenProfile);
        }
        finally
        {
            _isOpening = false;
        }

        if (!IsDisposed && !IsOpen)
        {
            await Popover.OpenAsync(RootElement);
        }
    }

    // Moves past the entries that can't be taken, staying at either end.
    private async Task MoveAsync(int step)
    {
        var next = FindTakeableIndex(_activeIndex + step, step);

        if (next < 0)
        {
            return;
        }

        _activeIndex = next;
        StateHasChanged();

        if (Virtualizer is { } virtualizer)
        {
            await virtualizer.ScrollToIndexAsync(_activeIndex);
        }
    }

    private async Task TakeEntryAsync(ListEntry entry)
    {
        // A list left open as the field was disabled or made read-only takes nothing.
        if (IsFieldDisabled || ReadOnly)
        {
            DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        if (entry.Option is { IsDisabled: false } option)
        {
            Hold(option);
            Commit(option.Value);
            await Popover.CloseAsync();
        }
        else if (entry.AddsText is { } text)
        {
            await AddAsync(text);
        }
    }

    // The factory creates the option, and the field alone commits its value; a refused text stays in the field with the list open. Text the
    // reader typed while the factory ran stays in the field, theirs to resolve as any edit is, over the value the addition committed.
    private async Task AddAsync(string text)
    {
        if (_isAdding || OptionFactory is not { } optionFactory)
        {
            return;
        }

        _isAdding = true;
        var textWhenAdding = _text;
        StateHasChanged();

        try
        {
            var option = await optionFactory(text);

            if (IsDisposed)
            {
                return;
            }

            if (option is null)
            {
                _announcement = L["\"{Text}\" wasn't added.", text];
            }
            else if (_isEdited && _text != textWhenAdding)
            {
                _heldOption = option;
                _valueWhenEdited = option.Value;
                CurrentValue = option.Value;
                _announcement = L["\"{Text}\" was added.", option.Label];
            }
            else
            {
                _heldOption = option;
                Commit(option.Value);
                _announcement = L["\"{Text}\" was added.", option.Label];
                await Popover.CloseAsync();
            }
        }
        finally
        {
            _isAdding = false;
        }

        if (!IsDisposed)
        {
            StateHasChanged();
        }
    }

    private void HandleOpenChanged(bool isOpen)
    {
        if (!isOpen)
        {
            _activeIndex = -1;
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-field-input")
            .Add("forma-combo-box-input");

    /// <inheritdoc />
    protected override void BuildDescribedBy(ICollection<string> ids)
    {
        if (!IsNative && !_isEdited && FindCommittedOption() is { IconLabel: not null })
        {
            ids.Add(CommittedIconLabelId);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        Debouncer.Cancel();
        await _edits.DisposeAsync();

        if (_focusState is { } focusState)
        {
            await focusState.DisposeAsync();
        }

        await _inputRegistration.DisposeAsync();
        await base.DisposeAsyncCore();
    }

    /// <inheritdoc />
    protected override bool TryParseValueFromString(
        string? value,
        out TValue result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        // A choice sets the value directly; the current value, which may be empty, stands in for the result.
        result = Value!;
        validationErrorMessage = null;
        return true;
    }

    // An entry of the list: its place, the option it offers and that option's place among the host's, or the text it offers to add.
    private sealed record ListEntry(int Index, int OptionIndex, SelectOption<TValue>? Option, string? AddsText)
    {
        public object Key
            => Option is null ? -1 : OptionIndex;
    }
}
