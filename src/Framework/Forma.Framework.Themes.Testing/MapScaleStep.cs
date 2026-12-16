namespace Forma.Framework.Themes.Testing;

using System.Globalization;

/// <summary>Two adjacent steps of the map's scale, the second held to a least lightness further from the flat backdrop than the first.</summary>
public sealed record MapScaleStep
{
    /// <summary>The color scheme the steps are drawn in.</summary>
    public required ColorSchemes Scheme { get; init; }

    /// <summary>The token of the step nearer the flat backdrop: the land color or a step of the map's scale.</summary>
    public required string First { get; init; }

    /// <summary>The token of the step of the map's scale after it.</summary>
    public required string Second { get; init; }

    /// <summary>How much further the second step's lightness in OKLab stands from the flat backdrop's than the first's, times 100.</summary>
    public required double Distance { get; init; }

    /// <summary>The least distance the steps are held to.</summary>
    public required double Target { get; init; }

    /// <summary>Whether the distance meets the target.</summary>
    public bool Meets
        => Distance >= Target;

    /// <inheritdoc />
    public override string ToString()
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{First} to {Second}, {ColorSchemeNames.Of(Scheme)}: {Distance:0.0} further from the backdrop {(Meets ? "meets" : "misses")} {Target:0.#}");
}
