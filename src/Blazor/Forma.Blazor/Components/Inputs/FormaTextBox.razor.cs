namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Css;
using Forma.Framework.Suggestions;

using Microsoft.AspNetCore.Components;

/// <summary>A single-line text input, bare or inside a labeled field.</summary>
public sealed partial class FormaTextBox : FormaInputBase<string?>, IDisableable
{
    private static readonly AutofillWatchOptions AutofillOptions = new();

    private IDomObservation<AutofillWatchOptions, AutofillState>? _autofillState;
    private bool _isAutofilled;
    private DomTextEdits _edits = default!;
    private ISuggestionProvider? _offeredSuggestions;
    private CompositeSuggestionProvider? _suggestionProvider;

    /// <summary>The placeholder text shown when the input is empty.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>The floating label of the field the box sits in.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>Whether the field is marked as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Whether the text box is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the text box is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Whether the text box is read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>What kind of text the box holds and how an agent assists typing it.</summary>
    [Parameter] public TextBoxOptions Options { get; set; } = TextBoxOptions.Default;

    /// <summary>How wide the box stands, where null fills the space it is given.</summary>
    [Parameter] public CssLength? Width { get; set; }

    /// <summary>The provider of the suggestions the box offers as the reader types one of its triggers.</summary>
    [Parameter] public ISuggestionProvider? Suggestions { get; set; }

    /// <summary>The content standing inside the box at its inline end, such as a small button, beside the text, the placeholder and the label, which stop short of it whatever its width.</summary>
    [Parameter] public RenderFragment? EndContent { get; set; }

    private FormaSuggestionList? SuggestionList { get; set; }

    private bool HasLabel
        => !string.IsNullOrWhiteSpace(Label);

    // A statically rendered box offers nothing, rendering as a box with no provider does.
    private bool IsOffering
        => _suggestionProvider is not null && RendererInfo.IsInteractive;

    private string SuggestionListId
        => $"{ElementId}-suggestions";

    /// <inheritdoc />
    protected override bool HasFieldContainer
        => HasLabel || HasDescription;

    // The value the box renders, which a render never writes back over the reader's typing.
    private string? ShownText
        => _edits.GetShownText(CurrentValueAsString);

    private TextEditOptions EditOptions
        => new() { SendsOnInput = Options.UpdateOn is TextUpdate.Input, MaxLength = Options.MaxLength };

    // The floating label takes the placeholder's place over a labeled box.
    private string? EffectivePlaceholder
        => HasLabel ? " " : Placeholder;

    private string TypeValue
        => Options.Type switch
        {
            TextInputType.Email => "email",
            TextInputType.Tel => "tel",
            TextInputType.Url => "url",
            _ => "text",
        };

    private string? InputModeValue
        => Options.InputMode switch
        {
            TextInputMode.None => "none",
            TextInputMode.Text => "text",
            TextInputMode.Numeric => "numeric",
            TextInputMode.Fractional => "decimal",
            TextInputMode.Tel => "tel",
            TextInputMode.Search => "search",
            TextInputMode.Email => "email",
            TextInputMode.Url => "url",
            _ => null,
        };

    private string? EnterKeyHintValue
        => Options.EnterKeyHint switch
        {
            TextEnterKeyHint.Enter => "enter",
            TextEnterKeyHint.Done => "done",
            TextEnterKeyHint.Go => "go",
            TextEnterKeyHint.Next => "next",
            TextEnterKeyHint.Previous => "previous",
            TextEnterKeyHint.Search => "search",
            TextEnterKeyHint.Send => "send",
            _ => null,
        };

    private string? AutoCapitalizeValue
        => Options.AutoCapitalize switch
        {
            TextAutoCapitalize.None => "none",
            TextAutoCapitalize.Sentences => "sentences",
            TextAutoCapitalize.Words => "words",
            TextAutoCapitalize.Characters => "characters",
            _ => null,
        };

    private string? SpellCheckValue
        => Options.SpellCheck is { } spellCheck ? (spellCheck ? "true" : "false") : null;

    // A labeled box's width sizes the field wrapper, which is what occupies the row.
    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    private string? FieldStyle
        => HasLabel ? WidthDeclaration : null;

    // A labeled box and its end content make a row of its field, whose box draws their look; a bare box's wrapper draws it.
    private string WrapperClass
        => HasLabel ? "forma-text-box-wrapper forma-field-row" : "forma-text-box-wrapper";

    // A bare box's width sizes the wrapper holding the box and its end content, so the content stands at the box's end.
    private string? WrapperStyle
        => !HasLabel && WidthDeclaration is { } declaration ? $"{declaration};" : null;

    private string? WidthDeclaration
        => Width is { } width ? $"inline-size: {width}" : null;

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Options);

        if (!Enum.IsDefined(Options.UpdateOn))
        {
            throw new ArgumentOutOfRangeException(nameof(Options), Options.UpdateOn, null);
        }

        if (Options.MinLength is { } minLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(minLength, nameof(Options));
        }

        if (Options.MaxLength is { } maxLength)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1, nameof(Options));

            if (Options.MinLength is { } lowerBound)
            {
                ArgumentOutOfRangeException.ThrowIfGreaterThan(lowerBound, maxLength, nameof(Options));
            }
        }

        // An email box gives a script no caret to find a stretch at or write a suggestion in.
        if (Suggestions is not null && Options.Type is TextInputType.Email)
        {
            throw new InvalidOperationException($"A {nameof(FormaTextBox)} of {nameof(TextInputType)}.{nameof(TextInputType.Email)} can't offer {nameof(Suggestions)}, since an email box has no caret a script can read or write at.");
        }

        if (!ReferenceEquals(Suggestions, _offeredSuggestions))
        {
            _suggestionProvider = Suggestions is null ? null : new CompositeSuggestionProvider(Suggestions);
            _offeredSuggestions = Suggestions;
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _edits = new DomTextEdits(Context.DomEngine, CurrentValueAsString, HandleTextChangedAsync);
        JoinForm(_edits.SettleAsync);
    }

    // Autofill is watched once labeled, keeping the label floated over a browser-filled value; a label can arrive after the first render.
    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _edits.SyncAsync(RootElement, CurrentValueAsString, EditOptions);

        // A disabled or read-only box offers nothing, and one made so closes its list.
        if (IsOffering && SuggestionList is { } suggestionList && !IsDisposed)
        {
            await suggestionList.SyncAsync(RootElement, shouldOffer: !Disabled && !ReadOnly);
        }

        // Taken away while its text synced, it has no context left to watch the field through.
        if (IsDisposed)
        {
            return;
        }

        if (firstRender)
        {
            _autofillState = await Context.DomWatcher.GetElement(RootElement).Text.WatchAutofillAsync(HandleAutofillStateAsync, HasLabel);
        }

        if (_autofillState is { } autofillState)
        {
            await autofillState.SyncAsync(RootElement, AutofillOptions, HasLabel);
        }
    }

    /// <summary>Waits until the box's text holds every edit the reader made before the call.</summary>
    /// <returns>Whether the text holds them.</returns>
    internal Task<bool> SettleEditsAsync()
        => _edits.SettleAsync();

    private Task HandleAutofillStateAsync(AutofillState state)
        => InvokeAsync(() =>
        {
            if (_isAutofilled != state.IsFilled)
            {
                _isAutofilled = state.IsFilled;
                StateHasChanged();
            }
        });

    private Task HandleTextChangedAsync(TextChange change)
    {
        ReportTextFault(change.IsFaulted, change.IsRefused ? L["Your text is longer than this field accepts. Shorten it to try again."] : L["Your text couldn't be confirmed. Try again to send it as it is."]);

        // The browser alone keeps a reader out of a disabled or read-only box, so an edit that reaches one is refused.
        if (Disabled || ReadOnly)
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
            .Add("forma-field-input", HasLabel)
            .Add("has-value", HasLabel && _isAutofilled)
            .Add("forma-text-box", !HasLabel);

    /// <inheritdoc />
    protected override void BuildRootStyle(CssStyleBuilder builder)
    {
        if (!HasLabel && EndContent is null)
        {
            builder.Add("inline-size", Width);
        }
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _edits.DisposeAsync();

        if (_autofillState is { } autofillState)
        {
            await autofillState.DisposeAsync();
        }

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
