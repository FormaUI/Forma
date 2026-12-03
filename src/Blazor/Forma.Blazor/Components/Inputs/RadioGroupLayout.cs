namespace Forma.Blazor.Components.Inputs;

/// <summary>How a <see cref="FormaRadioGroup{TValue}"/> lays out its options.</summary>
public enum RadioGroupLayout
{
    /// <summary>Options one beneath the next.</summary>
    Column,

    /// <summary>Options one beside the next along the reading direction, wrapping onto further rows.</summary>
    Row,
}
