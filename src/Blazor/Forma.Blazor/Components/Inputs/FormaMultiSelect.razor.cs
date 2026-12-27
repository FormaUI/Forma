namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Buttons;
using Forma.Blazor.Components.Feedback;
using Forma.Blazor.Components.Interaction;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>A field for picking several values from a searchable checkbox list, showing the chosen values as removable tags under it.</summary>
public sealed partial class FormaMultiSelect<TValue> : FormaInputBase<List<TValue>>, IDisableable
    where TValue : notnull
{
    /// <summary>The options offered in the dropdown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SelectOption<TValue>> Options { get; set; } = default!;

    /// <summary>The field's label.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>Whether the field is marked as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Text shown in the trigger when nothing is selected.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>Whether the dropdown offers an "add new" action for search text no option matches.</summary>
    [Parameter] public bool AllowAdd { get; set; }

    /// <summary>Raised with the current search text when the "add new" action is used.</summary>
    [Parameter] public EventCallback<string> OnAddNew { get; set; }

    /// <summary>The label a value no option holds goes by, where null uses the value's own text in the culture.</summary>
    [Parameter] public Func<TValue, string>? ValueLabel { get; set; }

    /// <summary>Finds the options matching the text the reader typed in the list's search.</summary>
    /// <remarks>
    /// Asked once typing pauses, with a token a later edit cancels. While text is typed, the list shows the options the search answers
    /// in place of those of <see cref="Options"/>, which it shows while nothing is, says where more match than it answered, and offers to
    /// add the text only where none of them is named by it. An option chosen from them is shown for the value it carries.
    /// </remarks>
    [Parameter] public Func<string, CancellationToken, Task<SelectOptionMatches<TValue>>>? OptionSearch { get; set; }

    /// <summary>Whether the field is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the field is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    // Whether a value posts as text the server's form binding reads back, which a statically rendered page's own list needs.
    private static readonly bool IsPostable = FormValue.IsPostable<TValue>();

    // How long typing pauses before the host is asked for the options matching it.
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    private string _searchText = "";
    private ElementReference _anchorElement;

    // The options the search answered for the text it was asked about, which the list shows while the search holds that text, and the
    // search under way.
    private string? _searchedText;
    private SelectOptionMatches<TValue>? _matches;
    private CancellationTokenSource? _searchCancellation;

    // The options chosen from a search, shown for the values they carry.
    private readonly Dictionary<TValue, SelectOption<TValue>> _heldOptions = [];

    // Each tag's remove button by the tag's position, and the position of the tag a reader removed, whose heir takes the focus once the
    // tags are drawn again.
    private readonly Dictionary<int, FormaButton> _tagRemoveButtons = [];
    private int? _removedTagIndex;

    // The field an option checkbox names to the input base, bound to nothing.
    private bool OptionSelection { get; }
    private FormaSearchBox SearchBox { get; set; } = default!;
    private FormaPopover Popover { get; set; } = default!;

    // A multi-select a statically rendered form posts chooses in the browser's own list.
    private bool IsNative
        => !RendererInfo.IsInteractive && IsPostable;

    private string PopoverId
        => $"{ElementId}-popover";

    private string RequiredId
        => $"{ElementId}-required";

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    private bool IsOpen
        => Popover is { IsOpen: true };

    private bool IsTriggerDisabled
        => Disabled || !RendererInfo.IsInteractive;

    private SearchBoxOptions SearchOptions
        => new() { Placeholder = L["Search"].Value, DebounceDelay = OptionSearch is null ? TimeSpan.Zero : SearchDelay };

    private List<TValue> SelectedValues
        => Value ?? [];

    // Whether the search text is one the search is asked about, which typed text is while the field has a search.
    private bool IsSearched
        => OptionSearch is not null && !string.IsNullOrWhiteSpace(_searchText);

    // The search's answer for the text the search holds is on its way.
    private bool IsSearching
        => IsSearched && (_matches is null || _searchedText != _searchText);

    // The options the search answered for the text the search holds, none while its answer is on its way.
    private IReadOnlyList<SelectOption<TValue>> FoundOptions
        => _matches is { } matches && _searchedText == _searchText ? matches.Options : [];

    // More options match the text the search holds than the search answered.
    private bool HasMoreMatches
        => IsSearched && !IsSearching && _matches is { HasMore: true };

    // The options every word typed matches, ignoring case and accents, in the order a reader looks for them, as the combo box ranks its own,
    // or those the search found for it.
    private IReadOnlyList<SelectOption<TValue>> FilteredOptions
        => IsSearched ? FoundOptions : QueryRanking.Rank(Options, option => option.Label, null, _searchText, Context.CultureState.UICulture);

    private bool CanAddSearchText
        => AllowAdd
        && !string.IsNullOrWhiteSpace(_searchText)
        && !IsSearching
        && !Options.Concat(FoundOptions).Any(option => QueryRanking.IsSameName(option.Label, _searchText, Context.CultureState.UICulture));

    private string TriggerText
    {
        get
        {
            var selectedCount = SelectedValues.Count;

            return selectedCount == 0
                ? Placeholder ?? L["Select Options"]
                : L["{Selected} selected", selectedCount];
        }
    }

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);
        ArgumentNullException.ThrowIfNull(Options);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_removedTagIndex is { } removedIndex)
        {
            _removedTagIndex = null;
            await FocusRemovedTagHeirAsync(removedIndex);
        }
    }

    private string MoreMatchesText
        => L["Showing {Shown} of {Total} matches. Type more to narrow them.", FormatCount(_matches?.Options.Count ?? 0), FormatCount(_matches?.TotalCount ?? 0)];

    private string FormatCount(int count)
        => count.ToString("N0", Context.CultureState.Culture);

    private SelectOption<TValue>? FindOption(TValue value)
        => Options.FirstOrDefault(o => EqualityComparer<TValue>.Default.Equals(o.Value, value)) ?? _heldOptions.GetValueOrDefault(value);

    // A value's option label, or the value's own where no option carries it.
    private string GetValueText(TValue value)
        => FindOption(value)?.Label ?? (ValueLabel is { } valueLabel ? valueLabel(value) : Convert.ToString(value, Context.CultureState.Culture) ?? string.Empty);

    private bool IsSelected(SelectOption<TValue> option)
        => SelectedValues.Contains(option.Value);

    private string GetOptionIconLabelId(int index)
        => $"{ElementId}-option-{index}-icon-label";

    // The places of a list of that many entries, by which the list's runs draw them.
    private static int[] GetIndexes(int count)
        => [.. Enumerable.Range(0, count)];

    // A tag's key among the tags' runs: its value, or its place for a value that is none.
    private object GetTagKey(int index)
        => SelectedValues[index] as object ?? index;

    // The browser's own list draws text alone, so an option's text carries what its icon says.
    private static string FormatNativeOptionText(SelectOption<TValue> option)
        => option.IconLabel is { } iconLabel ? $"{option.Label}, {iconLabel}" : option.Label;

    // An option that can't be chosen is never added, though one already chosen can still be taken off.
    private void ToggleOption(SelectOption<TValue> option)
    {
        // A list left open as the field was disabled chooses nothing.
        if (Disabled)
        {
            DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        if (option.IsDisabled && !IsSelected(option))
        {
            return;
        }

        // An option the host's options don't hold is kept, so its tag goes on showing it.
        if (!IsSelected(option) && !Options.Any(known => EqualityComparer<TValue>.Default.Equals(known.Value, option.Value)))
        {
            _heldOptions[option.Value] = option;
        }

        var currentValues = SelectedValues;
        CurrentValue = IsSelected(option)
            ? [.. currentValues.Where(v => !EqualityComparer<TValue>.Default.Equals(v, option.Value))]
            : [.. currentValues, option.Value];
    }

    private void RemoveValue(int index, TValue value)
    {
        if (Disabled)
        {
            DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        _removedTagIndex = index;
        CurrentValue = [.. SelectedValues.Where(v => !EqualityComparer<TValue>.Default.Equals(v, value))];
    }

    // A removed tag hands the focus to the tag that took its place, else the one before it, else the trigger, as the data view hands a
    // removed item's focus on.
    private async Task FocusRemovedTagHeirAsync(int removedIndex)
    {
        var count = SelectedValues.Count;

        if (count == 0)
        {
            await FocusAsync();
            return;
        }

        if (_tagRemoveButtons.TryGetValue(Math.Min(removedIndex, count - 1), out var heir) && heir.RootElement.Id is not null)
        {
            try
            {
                await heir.RootElement.FocusAsync();
            }
            catch (JSDisconnectedException)
            {
                // A circuit gone with the page has no focus to hand on.
            }
        }
    }

    private async Task ToggleAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (IsOpen)
        {
            await Popover.CloseAsync();
            return;
        }

        HandleSearchTextChanged("");
        await Popover.OpenAsync(RootElement);
    }

    private async Task HandleAddNewAsync()
    {
        if (Disabled)
        {
            DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        await OnAddNew.InvokeAsync(_searchText.Trim());
        HandleSearchTextChanged("");
    }

    // A search under way is for text the reader has typed on from.
    private void HandleSearchTextChanged(string text)
    {
        _searchText = text;
        _searchCancellation?.Cancel();
    }

    // The answer stands for the text it was asked about, so one arriving once the reader typed on is dropped.
    private async Task HandleSearchAsync(string text)
    {
        if (OptionSearch is not { } optionSearch || string.IsNullOrWhiteSpace(text) || (_matches is not null && _searchedText == text))
        {
            return;
        }

        // The search superseded keeps its token, which it may still be listening on.
        if (_searchCancellation is { } supersededCancellation)
        {
            await supersededCancellation.CancelAsync();
        }

        var searchCancellation = new CancellationTokenSource();
        _searchCancellation = searchCancellation;
        SelectOptionMatches<TValue> matches;

        try
        {
            matches = await optionSearch(text, searchCancellation.Token)
                ?? throw new InvalidOperationException($"{nameof(OptionSearch)} answered no {nameof(SelectOptionMatches<TValue>)} for \"{text}\".");
        }
        catch (OperationCanceledException) when (searchCancellation.IsCancellationRequested)
        {
            return;
        }

        if (IsDisposed || searchCancellation.IsCancellationRequested || _searchText != text)
        {
            return;
        }

        _searchedText = text;
        _matches = matches;
    }

    private Task FocusSearchAsync()
        => SearchBox.RootElement.FocusAsync().AsTask();

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-field-input")
            .Add("forma-multi-select-trigger");

    /// <inheritdoc />
    protected override void BuildDescribedBy(ICollection<string> ids)
    {
        if (!IsNative && Required)
        {
            ids.Add(RequiredId);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        if (_searchCancellation is not null)
        {
            await _searchCancellation.CancelAsync();
        }

        _searchCancellation?.Dispose();
        _searchCancellation = null;
        await base.DisposeAsyncCore();
    }

    /// <inheritdoc />
    protected override bool TryParseValueFromString(
        string? value,
        out List<TValue> result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = SelectedValues;
        validationErrorMessage = null;
        return true;
    }
}
