namespace Forma.Blazor.Components.Charts;

using System.Globalization;

/// <summary>A chart's one value scale, from zero or the lowest value beneath it to the highest value above it, rounded out to even steps.</summary>
internal sealed class ChartScale
{
    private const int FinestResolutionExponent = -10;
    private const int CoarsestResolutionExponent = 15;

    private ChartScale(double minimum, double maximum, double step)
    {
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        Ticks = [.. Enumerable.Range(0, (int)Math.Round((maximum - minimum) / step) + 1).Select(index => Math.Round(minimum + (index * step), 10))];
    }

    /// <summary>The scale's lowest value, at the plot's baseline edge.</summary>
    public double Minimum { get; }

    /// <summary>The scale's highest value, at the plot's far edge.</summary>
    public double Maximum { get; }

    /// <summary>The value between two gridlines.</summary>
    public double Step { get; }

    /// <summary>The values a gridline stands at, from the lowest up.</summary>
    public IReadOnlyList<double> Ticks { get; }

    /// <summary>Creates the scale reaching <paramref name="lowest"/> and <paramref name="highest"/>, and zero where <paramref name="includesZero"/>, in up to four even steps that <paramref name="valueFormat"/> writes apart in <paramref name="culture"/>.</summary>
    /// <remarks>
    /// A step is one, two, two and a half or five times a power of ten, the smallest of those at least a quarter of the span that is a whole
    /// multiple of the format's resolution: the smallest power of ten, from 10^-10 to 10^15, that the format writes apart from the scale's
    /// magnitude when added to it, or 10^-10 where it writes none apart, the magnitude being the largest power of ten within the larger end's
    /// size. A format of whole numbers therefore steps by whole numbers, and a format of significant figures by the figures it writes, so every
    /// gridline's label names its own value. A scale of one value alone reaches a tenth of it either side, and one of zero alone reaches 1.
    /// Values too close for a step to tell apart stand on one gridline, and the scale reaches a step above it.
    /// </remarks>
    public static ChartScale Create(double lowest, double highest, bool includesZero, string valueFormat, CultureInfo culture)
    {
        var minimum = includesZero ? Math.Min(0, lowest) : lowest;
        var maximum = includesZero ? Math.Max(0, highest) : highest;

        if (maximum <= minimum)
        {
            var reach = minimum == 0 ? 1 : Math.Abs(minimum) / 10;
            (minimum, maximum) = includesZero && minimum == 0 ? (0, 1) : (minimum - reach, maximum + reach);
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(Math.Abs(minimum), Math.Abs(maximum)))));
        var step = GetStep((maximum - minimum) / 4, GetResolution(magnitude, valueFormat, culture));

        var lower = Math.Floor(Math.Round(minimum / step, 10)) * step;
        var upper = Math.Ceiling(Math.Round(maximum / step, 10)) * step;

        return new ChartScale(lower, upper > lower ? upper : lower + step, step);
    }

    /// <summary>Where <paramref name="value"/> stands between the scale's lowest and highest values, from 0 to 1.</summary>
    public double GetFraction(double value)
        => (value - Minimum) / (Maximum - Minimum);

    // The smallest power of ten the format writes apart when added to the scale's magnitude, so a format of significant figures
    // steps by the figures it writes there, as a format of decimal places steps by its places.
    private static double GetResolution(double magnitude, string valueFormat, CultureInfo culture)
    {
        var written = magnitude.ToString(valueFormat, culture);

        for (var exponent = FinestResolutionExponent; exponent <= CoarsestResolutionExponent; exponent++)
        {
            var resolution = Math.Pow(10, exponent);

            if (!string.Equals((magnitude + resolution).ToString(valueFormat, culture), written, StringComparison.Ordinal))
            {
                return resolution;
            }
        }

        return Math.Pow(10, FinestResolutionExponent);
    }

    private static double GetStep(double roughStep, double resolution)
    {
        if (roughStep <= resolution)
        {
            return resolution;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(roughStep)));
        var fraction = roughStep / magnitude;
        var writesTenthsOfMagnitude = Math.Round(magnitude / resolution) >= 10;
        var multiple = fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 2.5 && writesTenthsOfMagnitude ? 2.5 : fraction <= 5 ? 5 : 10;

        return multiple * magnitude;
    }
}
