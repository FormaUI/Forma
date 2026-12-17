namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Feedback;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>A form input choosing one of a few mutually exclusive options, each named and all shown at once, in a column or in a row that wraps.</summary>
/// <typeparam name="TValue">The value the input binds.</typeparam>
/// <remarks>
/// Each option is the browser's own radio button, all of them sharing one name, so the group is one stop in the tab order, the arrow keys
/// move through it choosing as they go in the reading direction, and a statically rendered form posts the option chosen.
/// </remarks>
public sealed partial class FormaRadioGroup<TValue> : FormaInputBase<TValue>, IDisableable
{
    // Whether an option's value posts as text the server's form binding reads back, which a statically rendered form needs.
    private static readonly bool IsPostable = FormValue.IsPostable<TValue>();

    /// <summary>The options the group offers, in the order it shows them.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SelectOption<TValue>> Options { get; set; } = default!;

    /// <summary>The group's label, which names it as a legend does.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>How the options are laid out.</summary>
    [Parameter] public RadioGroupLayout Layout { get; set; }

    /// <summary>Whether the field is marked as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Whether the field is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the field is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    private ElementReference[] _optionElements = [];

    private FormaField? FieldContainer { get; set; }

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    /// <inheritdoc />
    public override ElementReference RootElement
    {
        get => FieldContainer?.RootElement ?? default;
        protected set { }
    }

    // The name the options share, which makes them one group: the one a form posts the value under, or the group's own.
    private string GroupName
        => ControlName ?? $"{ElementId}-options";

    // A statically rendered group whose values can't post offers nothing to choose.
    private bool IsGroupDisabled
        => Disabled || (!RendererInfo.IsInteractive && !IsPostable);

    private bool IsInvalid
        => EditContext is { } editContext && editContext.GetValidationMessages(FieldIdentifier).Any();

    private string OptionsClass
        => new CssClassBuilder()
            .Add("forma-radio-group-options")
            .Add("forma-radio-group-options-row", Layout == RadioGroupLayout.Row)
            .ToStringOrNull()!;

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Options);
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);

        if (!Enum.IsDefined(Layout))
        {
            throw new ArgumentOutOfRangeException(nameof(Layout), Layout, null);
        }

        if (_optionElements.Length != Options.Count)
        {
            // An option still drawn keeps the element it was given, which the renderer hands over once.
            Array.Resize(ref _optionElements, Options.Count);
        }
    }

    private bool IsChosen(SelectOption<TValue> option)
        => EqualityComparer<TValue>.Default.Equals(option.Value, CurrentValue);

    // An option the group or the option itself disables with a reason stays reachable, so its reader learns why, and refuses the press
    // that would choose it, the arrow keys' among them.
    private bool IsRefused(SelectOption<TValue> option)
        => ShowsDisabledReason || option.ShowsDisabledReason;

    // An option disabled on its own stays enabled while it is the one chosen, so a form still posts it.
    private bool HasDisabledAttribute(SelectOption<TValue> option)
        => !IsRefused(option) && (IsGroupDisabled || (option.IsDisabled && !IsChosen(option)));

    private string GetOptionId(int index)
        => $"{ElementId}-option-{index}";

    private string GetOptionIconLabelId(int index)
        => $"{ElementId}-option-{index}-icon-label";

    private string GetOptionReasonId(int index)
        => DisabledReasons.GetTooltipId(GetOptionId(index));

    // The ids an option is described by: the group's own, then its icon's label, then the tooltip giving the reason it can't be chosen.
    private string? GetOptionDescribedBy(SelectOption<TValue> option, int index)
    {
        var ids = new[]
        {
            DescribedBy,
            option.IconLabel is null ? null : GetOptionIconLabelId(index),
            option.ShowsDisabledReason ? GetOptionReasonId(index) : null,
        }.OfType<string>().ToList();

        return ids.Count > 0 ? string.Join(' ', ids) : null;
    }

    private string GetOptionClass(SelectOption<TValue> option)
        => new CssClassBuilder()
            .Add("forma-radio-group-option")
            .Add("forma-radio-group-option-disabled", IsRefused(option) || HasDisabledAttribute(option))
            .ToStringOrNull()!;

    private void Choose(SelectOption<TValue> option)
    {
        if (!IsRefused(option) && !HasDisabledAttribute(option))
        {
            CurrentValue = option.Value;
        }
    }

    // The option chosen takes the focus, or the first that can be chosen where none is, as the tab key would land.
    /// <inheritdoc />
    protected override async ValueTask<bool> FocusControlAsync(bool preventScroll)
    {
        var index = Options.ToList().FindIndex(IsChosen);

        if (index < 0)
        {
            index = Options.ToList().FindIndex(option => !HasDisabledAttribute(option));
        }

        if (index < 0 || _optionElements[index].Id is null)
        {
            return false;
        }

        await _optionElements[index].FocusAsync(preventScroll);

        return true;
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-radio-group");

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
}
