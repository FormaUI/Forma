namespace Forma.Blazor.Components.Maps;

using System.Globalization;

/// <summary>The classes a map shades its countries in: the breakpoints between them, and the step of the scale each class takes.</summary>
/// <remarks>
/// Without a host's breakpoints, each breakpoint starts the class at a fifth, two fifths, three fifths and four fifths of the
/// values in order. One that falls on the lowest value its class below would hold moves up to the next value, so a run of equal
/// values stays in one class. Each is rounded to two significant figures and to the smallest power of ten the format writes apart
/// from zero. A breakpoint written as the one before it, or with no value between it and the one before it, is dropped, and so is
/// the last while no value stands at or above it, so every class holds a value.
/// </remarks>
internal sealed class WorldMapScale
{
    /// <summary>The number of steps the scale has.</summary>
    public const int StepCount = 5;

    /// <summary>The most breakpoints a map takes, which part the scale's steps into as many classes.</summary>
    public const int MaximumBreakpointCount = StepCount - 1;

    private const int SignificantFigures = 2;
    private const int FinestResolutionExponent = -10;
    private const int CoarsestResolutionExponent = 15;

    private WorldMapScale(IReadOnlyList<double> breakpoints, IReadOnlyList<int> steps)
    {
        Breakpoints = breakpoints;
        Steps = steps;
    }

    /// <summary>The classes of a map without values: none.</summary>
    public static WorldMapScale Empty { get; } = new([], []);

    /// <summary>The values between the classes, ascending; a value equal to one falls in the class above it.</summary>
    public IReadOnlyList<double> Breakpoints { get; }

    /// <summary>The step of the scale, from 1 nearest the land color to 5 furthest from it, each class takes, in order.</summary>
    public IReadOnlyList<int> Steps { get; }

    /// <summary>Creates the classes of <paramref name="values"/>, from <paramref name="breakpoints"/> where the host gives them and from the values' quantiles otherwise.</summary>
    /// <param name="values">The countries' values.</param>
    /// <param name="breakpoints">The host's breakpoints, ascending.</param>
    /// <param name="valueFormat">The .NET numeric format the map writes its values in.</param>
    /// <param name="culture">The culture the map writes its values in.</param>
    public static WorldMapScale Create(IReadOnlyCollection<double> values, IReadOnlyList<double>? breakpoints, string valueFormat, CultureInfo culture)
    {
        if (values.Count == 0)
        {
            return Empty;
        }

        if (breakpoints is not null)
        {
            return new WorldMapScale(Array.AsReadOnly([.. breakpoints]), SpreadSteps(breakpoints.Count + 1));
        }

        var sorted = values.Order().ToArray();
        var resolutionExponent = GetResolutionExponent(valueFormat, culture);
        var kept = new List<double>();

        for (var quantileIndex = 1; quantileIndex <= MaximumBreakpointCount; quantileIndex++)
        {
            var lower = kept.Count > 0 ? kept[^1] : double.NegativeInfinity;
            var lowest = sorted.FirstOrDefault(value => value >= lower, double.NaN);
            var quantile = sorted[quantileIndex * sorted.Length / StepCount];

            // No value above the last breakpoint leaves no class to part; the last is then dropped below.
            if (double.IsNaN(lowest))
            {
                break;
            }

            if (quantile <= lowest)
            {
                quantile = sorted.FirstOrDefault(value => value > lowest, double.NaN);

                if (double.IsNaN(quantile))
                {
                    break;
                }
            }

            var breakpoint = Round(quantile, resolutionExponent);
            var isWrittenAlike = kept.Count > 0 && string.Equals(lower.ToString(valueFormat, culture), breakpoint.ToString(valueFormat, culture), StringComparison.Ordinal);

            if (!isWrittenAlike && sorted.Any(value => value >= lower && value < breakpoint))
            {
                kept.Add(breakpoint);
            }
        }

        while (kept.Count > 0 && sorted[^1] < kept[^1])
        {
            kept.RemoveAt(kept.Count - 1);
        }

        return new WorldMapScale(kept.AsReadOnly(), SpreadSteps(kept.Count + 1));
    }

    /// <summary>The step of the scale the class holding <paramref name="value"/> takes.</summary>
    public int GetStep(double value)
    {
        var classIndex = 0;

        while (classIndex < Breakpoints.Count && value >= Breakpoints[classIndex])
        {
            classIndex++;
        }

        return Steps[classIndex];
    }

    // The steps a number of classes take, spread across the scale with its first and last among them, a single class the last.
    private static int[] SpreadSteps(int classCount)
        => classCount == 1
            ? [StepCount]
            : [.. Enumerable.Range(0, classCount).Select(classIndex => 1 + (int)Math.Round(classIndex * (StepCount - 1) / (double)(classCount - 1), MidpointRounding.AwayFromZero))];

    // A value rounded to two significant figures, or to the format's resolution where that is coarser.
    private static double Round(double value, int resolutionExponent)
    {
        if (value == 0)
        {
            return 0;
        }

        var exponent = Math.Max((int)Math.Floor(Math.Log10(Math.Abs(value))) - (SignificantFigures - 1), resolutionExponent);

        return exponent < 0
            ? Math.Round(value, Math.Min(-exponent, 15), MidpointRounding.AwayFromZero)
            : Math.Round(value / Math.Pow(10, exponent), MidpointRounding.AwayFromZero) * Math.Pow(10, exponent);
    }

    // The exponent of the smallest power of ten the format writes apart from zero.
    private static int GetResolutionExponent(string valueFormat, CultureInfo culture)
    {
        var zero = 0d.ToString(valueFormat, culture);

        for (var exponent = FinestResolutionExponent; exponent <= CoarsestResolutionExponent; exponent++)
        {
            if (!string.Equals(Math.Pow(10, exponent).ToString(valueFormat, culture), zero, StringComparison.Ordinal))
            {
                return exponent;
            }
        }

        return FinestResolutionExponent;
    }
}
