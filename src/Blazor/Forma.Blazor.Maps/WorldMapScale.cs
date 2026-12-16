namespace Forma.Blazor.Components.Maps;

using System.Globalization;

/// <summary>The classes a map shades its countries in: the breakpoints between them, and the step of the scale each class takes.</summary>
/// <remarks>
/// <para>
/// A value is classed as the format writes it: rounded to the smallest power of ten the format writes apart from zero, from the
/// fifteen significant digits a .NET custom format writes from, half away from zero. Values written alike share a class, and a
/// value written as a breakpoint falls in the class above it.
/// </para>
/// <para>
/// Without a host's breakpoints, each class takes an equal share of the values not yet classed, so its breakpoint is the value at
/// that share. Where the class's lowest value runs as far as that share, the run is a class of its own and the breakpoint is the
/// value after it. Each breakpoint is rounded to two significant figures, or to the format's resolution where that is coarser,
/// and up where rounding would leave its class empty. A breakpoint written as the one before it is dropped, and the classes end
/// where no value stands at or above the next breakpoint, so every class holds a value.
/// </para>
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

    // The magnitude past which a double converts to no decimal, and at which fifteen significant digits round to whole numbers.
    private const double LargestRoundedMagnitude = 1e28;

    private readonly int _resolutionExponent;

    private WorldMapScale(IReadOnlyList<double> breakpoints, IReadOnlyList<int> steps, int resolutionExponent)
    {
        Breakpoints = breakpoints;
        Steps = steps;
        _resolutionExponent = resolutionExponent;
    }

    /// <summary>The values between the classes, ascending, each as the format writes it; a value written as one falls in the class above it.</summary>
    public IReadOnlyList<double> Breakpoints { get; }

    /// <summary>The step of the scale, from 1 nearest the land color to 5 furthest from it, each class takes, in order.</summary>
    public IReadOnlyList<int> Steps { get; }

    /// <summary>Creates the classes of <paramref name="values"/>, from <paramref name="breakpoints"/> where the host gives them and from equal shares of the values otherwise.</summary>
    /// <param name="values">The countries' values.</param>
    /// <param name="breakpoints">The host's breakpoints, ascending.</param>
    /// <param name="valueFormat">The .NET numeric format the map writes its values in.</param>
    /// <param name="culture">The culture the map writes its values in.</param>
    public static WorldMapScale Create(IReadOnlyCollection<double> values, IReadOnlyList<double>? breakpoints, string valueFormat, CultureInfo culture)
    {
        var resolutionExponent = GetResolutionExponent(valueFormat, culture);

        if (values.Count == 0)
        {
            return new WorldMapScale([], [], resolutionExponent);
        }

        if (breakpoints is not null)
        {
            return new WorldMapScale(Array.AsReadOnly([.. breakpoints.Select(breakpoint => RoundToResolution(breakpoint, resolutionExponent))]), SpreadSteps(breakpoints.Count + 1), resolutionExponent);
        }

        var written = values.Select(value => RoundToResolution(value, resolutionExponent)).Order().ToArray();
        var kept = new List<double>();
        var classStart = 0;

        for (var classesLeft = StepCount; classesLeft > 1; classesLeft--)
        {
            var lowest = written[classStart];
            var share = written[classStart + ((written.Length - classStart) / classesLeft)];

            // A run of the class's lowest value that reaches its share is a class of its own, ending at the value after it.
            if (share <= lowest)
            {
                var afterRun = Array.FindIndex(written, classStart, value => value > lowest);

                if (afterRun < 0)
                {
                    break;
                }

                share = written[afterRun];
            }

            var breakpoint = RoundAbove(share, lowest, resolutionExponent);

            if (kept.Count > 0 && string.Equals(kept[^1].ToString(valueFormat, culture), breakpoint.ToString(valueFormat, culture), StringComparison.Ordinal))
            {
                continue;
            }

            var nextClassStart = Array.FindIndex(written, classStart, value => value >= breakpoint);

            if (nextClassStart < 0)
            {
                break;
            }

            kept.Add(breakpoint);
            classStart = nextClassStart;
        }

        return new WorldMapScale(kept.AsReadOnly(), SpreadSteps(kept.Count + 1), resolutionExponent);
    }

    /// <summary>The step of the scale the class holding <paramref name="value"/> takes.</summary>
    public int GetStep(double value)
    {
        var written = RoundToResolution(value, _resolutionExponent);
        var classIndex = 0;

        while (classIndex < Breakpoints.Count && written >= Breakpoints[classIndex])
        {
            classIndex++;
        }

        return Steps[classIndex];
    }

    /// <summary>Rounds <paramref name="value"/> to the value the format writes.</summary>
    public double RoundToResolution(double value)
        => RoundToResolution(value, _resolutionExponent);

    // The steps a number of classes take, spread across the scale with its first and last among them, a single class the last.
    private static int[] SpreadSteps(int classCount)
        => classCount == 1
            ? [StepCount]
            : [.. Enumerable.Range(0, classCount).Select(classIndex => 1 + (int)Math.Round(classIndex * (StepCount - 1) / (double)(classCount - 1), MidpointRounding.AwayFromZero))];

    // A value as a .NET custom format writes it at a resolution: its fifteen significant digits, rounded half away from zero.
    private static double RoundToResolution(double value, int resolutionExponent)
    {
        if (Math.Abs(value) >= LargestRoundedMagnitude)
        {
            return value;
        }

        var exact = ToDecimal(value);

        return resolutionExponent < 0
            ? (double)decimal.Round(exact, -resolutionExponent, MidpointRounding.AwayFromZero)
            : (double)(decimal.Round(exact / Power(resolutionExponent), MidpointRounding.AwayFromZero) * Power(resolutionExponent));
    }

    // A breakpoint above a class's lowest value: the share rounded to two significant figures, or to the format's resolution where
    // that is coarser, and rounded up where the nearest would leave the class empty.
    private static double RoundAbove(double share, double lowest, int resolutionExponent)
    {
        if (share == 0 || Math.Abs(share) >= LargestRoundedMagnitude)
        {
            return share;
        }

        var exponent = Math.Max((int)Math.Floor(Math.Log10(Math.Abs(share))) - (SignificantFigures - 1), resolutionExponent);
        var unit = Power(exponent);
        var exact = ToDecimal(share);
        var nearest = (double)(decimal.Round(exact / unit, MidpointRounding.AwayFromZero) * unit);

        return nearest > lowest ? nearest : (double)(decimal.Ceiling(exact / unit) * unit);
    }

    // A value's fifteen significant digits, the digits a .NET custom format rounds from.
    private static decimal ToDecimal(double value)
        => decimal.Parse(value.ToString("E14", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static decimal Power(int exponent)
        => exponent < 0 ? 1m / Power(-exponent) : Enumerable.Repeat(10m, exponent).Aggregate(1m, (product, ten) => product * ten);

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
