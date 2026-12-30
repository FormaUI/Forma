namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Css;
using Forma.Framework.Suggestions;

using Microsoft.AspNetCore.Components;

/// <summary>A multi-line text field, with a running character count it can show.</summary>
public sealed partial class FormaTextArea : FormaInputBase<string?>
{
    /// <summary>The floating label text.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>Whether the field is marked as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Whether the text area is read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>The number of visible lines.</summary>
    [Parameter] public int Rows { get; set; } = 3;

    /// <summary>The greatest number of characters the field accepts.</summary>
    [Parameter] public int? MaxLength { get; set; }

    /// <summary>Whether the field shows a running character count in its end corner.</summary>
    [Parameter] public bool ShowCharacterCount { get; set; }

    /// <summary>When the value reaches the component, as each character is typed or as the field commits its edit.</summary>
    [Parameter] public TextUpdate UpdateOn { get; set; }

    /// <summary>The provider of the suggestions the field offers as the reader types one of its triggers.</summary>
    [Parameter] public ISuggestionProvider? Suggestions { get; set; }

    /// <summary>The content standing inside the area at the start of the strip along its bottom, such as a small button, the count standing at the strip's end and every line clear of the strip.</summary>
    [Parameter] public RenderFragment? EndContent { get; set; }

    private DomTextEdits _edits = default!;
    private ISuggestionProvider? _offeredSuggestions;
    private CompositeSuggestionProvider? _suggestionProvider;

    private FormaSuggestionList? SuggestionList { get; set; }

    // A statically rendered field offers nothing, rendering as a field with no provider does.
    private bool IsOffering
        => _suggestionProvider is not null && RendererInfo.IsInteractive;

    private string SuggestionListId
        => $"{ElementId}-suggestions";

    private string CountId
        => $"{ElementId}-count";

    private string CountValueId
        => $"{ElementId}-count-value";

    // The value the area renders, which a render never writes back over the reader's typing.
    private string? ShownText
        => _edits.GetShownText(CurrentValueAsString);

    private TextEditOptions EditOptions
        => new() { SendsOnInput = UpdateOn is TextUpdate.Input, MaxLength = MaxLength, CountOutputId = ShowCharacterCount ? CountValueId : null };

    // UTF-16 code units, which is what the browser's own maxlength counts.
    private int CharacterCount
        => CurrentValue?.Length ?? 0;

    // The count follows the typing in the browser, whichever way the value reaches the component, so the count rendered is the text the area
    // renders and a render never writes back an older count.
    private string CountText
    {
        get
        {
            var count = (ShownText?.Length ?? 0).ToString(Context.CultureState.Culture);

            return MaxLength is { } maxLength ? $"{count} / {maxLength.ToString(Context.CultureState.Culture)}" : count;
        }
    }

    // The count spelled out for assistive technology.
    private string CountLabel
    {
        get
        {
            var characters = CharacterCount;

            return MaxLength is { } allowedLength
                ? L["{Characters} of {Allowed} characters", characters, allowedLength]
                : L["[$ plural; one: # character; other: # characters; $]", characters];
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _edits = new DomTextEdits(Context.DomEngine, CurrentValueAsString, HandleTextChangedAsync);
        JoinForm(_edits.SettleAsync);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);
        ArgumentOutOfRangeException.ThrowIfLessThan(Rows, 1);

        if (!Enum.IsDefined(UpdateOn))
        {
            throw new ArgumentOutOfRangeException(nameof(UpdateOn), UpdateOn, null);
        }

        if (MaxLength is { } maxLength)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);
        }

        if (!ReferenceEquals(Suggestions, _offeredSuggestions))
        {
            _suggestionProvider = Suggestions is null ? null : new CompositeSuggestionProvider(Suggestions);
            _offeredSuggestions = Suggestions;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _edits.SyncAsync(RootElement, CurrentValueAsString, EditOptions);

        // A read-only field offers nothing, and one made so closes its list.
        if (IsOffering && SuggestionList is { } suggestionList && !IsDisposed)
        {
            await suggestionList.SyncAsync(RootElement, shouldOffer: !ReadOnly);
        }
    }

    private Task HandleTextChangedAsync(TextChange change)
    {
        ReportTextFault(change.IsFaulted, change.IsRefused ? L["Your text is longer than this field accepts. Shorten it to try again."] : L["Your text couldn't be confirmed. Try again to send it as it is."]);

        // The browser alone keeps a reader out of a read-only area, so an edit that reaches one is refused.
        if (ReadOnly)
        {
            DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);

            return Task.CompletedTask;
        }

        CurrentValueAsString = change.Text;
        StateHasChanged();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-field-input")
            .Add("forma-textarea")
            .Add("forma-textarea-counting", ShowCharacterCount)
            .Add("forma-textarea-end-content", EndContent is not null);

    /// <inheritdoc />
    protected override void BuildDescribedBy(ICollection<string> ids)
    {
        if (ShowCharacterCount)
        {
            ids.Add(CountId);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _edits.DisposeAsync();

        await base.DisposeAsyncCore();
    }

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, out string? result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        result = value;
        validationErrorMessage = null;
        return true;
    }
}
