namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;

using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>A bounded numeric input rendered as a native range slider, with its current value shown beside the label.</summary>
public sealed partial class FormaSlider<TValue> : FormaInputBase<TValue>, IDisableable where TValue : struct, INumber<TValue>
{
    /// <summary>The slider's label.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>The lowest value the slider can reach.</summary>
    [Parameter, EditorRequired] public TValue Min { get; set; }

    /// <summary>The highest value the slider can reach.</summary>
    [Parameter, EditorRequired] public TValue Max { get; set; }

    /// <summary>The increment a drag or arrow key moves the value by.</summary>
    [Parameter] public TValue Step { get; set; } = TValue.One;

    /// <summary>A short suffix shown after the value, such as "px", "%" or "s".</summary>
    [Parameter] public string? Unit { get; set; }

    /// <summary>Whether the slider is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the slider is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    // The visible reading, hidden from assistive technology, which hears the input's own value text.
    private string DisplayValue
        => Unit is null
            ? CurrentValue.ToString(null, Context.CultureState.Culture)
            : $"{CurrentValue.ToString(null, Context.CultureState.Culture)}{Unit}";

    // The reading with its unit, where null leaves the input's native value to be announced.
    private string? AriaValueText
        => Unit is null ? null : DisplayValue;

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Min, Max, nameof(Min));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Step, TValue.Zero);
    }

    // The HTML min, max and step attributes take an invariant number.
    private static string FormatInvariant(TValue value)
        => value.ToString(null, CultureInfo.InvariantCulture);

    /// <inheritdoc />
    protected override string? FormatValueAsString(TValue value)
        => FormatInvariant(value);

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-slider");

    // A range input holds a number between its bounds, so a value outside them is refused and the slider keeps its own.
    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, out TValue result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        // A slider showing its reason stays reachable, so a value from it is the reader's own, and the browser alone keeps a reader from any
        // other disabled slider; either keeps its value whatever reaches it.
        if (Disabled)
        {
            if (!ShowsDisabledReason)
            {
                DisableableLog.EventRefused(Context.Logger, Context.RuntimeId);
            }

            result = CurrentValue;
            validationErrorMessage = null;
            return true;
        }

        if (TValue.TryParse(value, CultureInfo.InvariantCulture, out var parsedValue) && TValue.IsFinite(parsedValue) && parsedValue >= Min && parsedValue <= Max)
        {
            result = parsedValue;
        }
        else
        {
            SliderLog.ValueRefused(Context.Logger, Context.RuntimeId);
            result = CurrentValue;
        }

        validationErrorMessage = null;
        return true;
    }
}
