namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>A color field pairing a swatch trigger with a hex value, optionally including an alpha channel.</summary>
public sealed partial class FormaColorPicker : FormaInputBase<string>
{
    /// <summary>The field's label.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>Whether the picker shows an alpha (opacity) slider and accepts 8-digit hex values.</summary>
    [Parameter] public bool ShowAlpha { get; set; }

    private DomTextEdits _edits = default!;

    // Whether the field rejected the text last committed, and the color it held then, which a different color bound to the field replaces.
    private bool _isCommitRejected;
    private string? _valueWhenRejected;

    // Whether the field is reading the color bound to it, which it takes as it is.
    private bool _isTakingBoundValue;

    // The hex value the field renders, which a render never writes back over the reader's typing.
    private string? ShownText
        => _edits.GetShownText(CurrentValueAsString);

    private int MaxLength
        => ShowAlpha ? 9 : 7;

    // The hex value reaches the component as the reader commits it, as the field's change does.
    private TextEditOptions EditOptions
        => new() { MaxLength = MaxLength };

    // The swatch's color input holds a color as the platform's simple color, in lowercase, which WebKit keeps as written. It and the
    // opacity read the color the picker holds, never text it couldn't read as one.
    private string RgbHex => CurrentValue?.Length >= 7 && int.TryParse(CurrentValue.AsSpan(1, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
        ? string.Create(CultureInfo.InvariantCulture, $"#{rgb:x6}")
        : "#000000";

    private string FieldName
        => DisplayName ?? Label;

    private int AlphaPercent => CurrentValue?.Length == 9 && int.TryParse(CurrentValue.AsSpan(7, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var alpha)
        ? (int)Math.Round(alpha / 255.0 * 100)
        : 100;

    // The swatch's color input and the opacity slider change the color through the component, which a static render doesn't run, and
    // stand disabled beside a hex field the host disables.
    private bool AreColorControlsDisabled
        => !RendererInfo.IsInteractive || AdditionalAttributes?.GetValueOrDefault("disabled") is not (null or false);

    // The swatch shows the color the picker holds, never text it couldn't read as one.
    private string? SwatchStyle
        => CurrentValue is { } color && IsValidHex(color) ? $"background-color: {color}" : null;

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

        if (_isCommitRejected && !string.Equals(Value, _valueWhenRejected, StringComparison.Ordinal))
        {
            TakeBoundValue();
        }
    }

    // Ends a commit the field rejected, whose text and message the base keeps until it reads text it accepts, with the color bound since.
    private void TakeBoundValue()
    {
        _isTakingBoundValue = true;

        try
        {
            CurrentValueAsString = Value;
        }
        finally
        {
            _isTakingBoundValue = false;
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
        => _edits.SyncAsync(RootElement, CurrentValueAsString, EditOptions);

    private Task HandleTextChangedAsync(TextChange change)
    {
        ReportTextFault(change.IsFaulted, change.IsRefused ? L["Your text is longer than this field accepts. Shorten it to try again."] : L["Your text couldn't be confirmed. Try again to send it as it is."]);
        CurrentValueAsString = change.Text;
        StateHasChanged();

        return Task.CompletedTask;
    }

    private void HandleNativeInput(string? rgb)
    {
        if (rgb is null)
        {
            return;
        }

        if (ShowAlpha)
        {
            var alphaSuffix = CurrentValue?.Length == 9 ? CurrentValue[7..9] : "FF";
            CurrentValueAsString = rgb + alphaSuffix;
        }
        else
        {
            CurrentValueAsString = rgb;
        }
    }

    private void HandleAlphaInput(int percent)
    {
        var alpha = (int)Math.Round(percent / 100.0 * 255);
        CurrentValueAsString = $"{RgbHex}{alpha:X2}";
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-field-input")
            .Add("forma-color-picker-hex-input");

    /// <inheritdoc />
    protected override bool TryParseValueFromString(
        string? value,
        out string result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (_isTakingBoundValue || (value is not null && IsValidHex(value)))
        {
            _isCommitRejected = false;
            result = value!;
            validationErrorMessage = null;
            return true;
        }

        _isCommitRejected = true;
        _valueWhenRejected = Value;
        result = CurrentValue ?? "#000000";
        validationErrorMessage = L["The {Field} field must be a hex color.", FieldName];
        return false;
    }

    private bool IsValidHex(string value) =>
        value.Length is 7 or 9 &&
        (value.Length != 9 || ShowAlpha) &&
        value[0] == '#' &&
        value[1..].All(char.IsAsciiHexDigit);

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _edits.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
