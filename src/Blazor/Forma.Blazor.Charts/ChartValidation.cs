namespace Forma.Blazor.Components.Charts;

using System.Globalization;

/// <summary>The rules every chart's parameters keep.</summary>
internal static class ChartValidation
{
    /// <summary>The most series a chart draws, as many as its colors, dashes and markers tell apart.</summary>
    public const int MaximumSeriesCount = 4;

    /// <summary>The most marks a chart's points carry, as many as its marks' shapes tell apart.</summary>
    public const int MaximumMarkCount = 4;

    /// <summary>The largest magnitude a chart's value takes, which leaves its scale room to round out to an even step within a double.</summary>
    public const double MaximumMagnitude = 1e300;

    /// <summary>The earliest time a chart takes, which leaves thirteen months of periods and its zone's clock within the calendar.</summary>
    public static readonly DateTimeOffset EarliestTime = new(3, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The time a chart's times fall before, which leaves a period and a year of labels after them within the calendar.</summary>
    public static readonly DateTimeOffset LatestTime = new(9998, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Checks a chart's title, its one to four named series and their times and values, and its threshold.</summary>
    public static void Validate(string title, IReadOnlyList<ChartSeries> series, ChartThreshold? threshold)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title, "Title");
        ArgumentNullException.ThrowIfNull(series, "Series");
        ArgumentOutOfRangeException.ThrowIfZero(series.Count, "Series");
        ArgumentOutOfRangeException.ThrowIfGreaterThan(series.Count, MaximumSeriesCount, "Series");

        foreach (var entry in series)
        {
            ArgumentNullException.ThrowIfNull(entry, "Series");
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Name, "Series");
            ArgumentNullException.ThrowIfNull(entry.Points, "Series");

            foreach (var point in entry.Points)
            {
                if (point.Value is { } value && !IsWithinScale(value))
                {
                    throw new ArgumentException(
                        string.Create(CultureInfo.InvariantCulture, $"A point's value is a finite number of magnitude at most {MaximumMagnitude:E0}, or null for no data; the point of {entry.Name} at {point.Time:O} holds {value}."),
                        nameof(series));
                }

                if (!IsWithinCalendar(point.Time))
                {
                    throw new ArgumentException(
                        string.Create(CultureInfo.InvariantCulture, $"A point's time falls from {EarliestTime:O} up to {LatestTime:O}; the point of {entry.Name} at {point.Time:O} falls outside it."),
                        nameof(series));
                }
            }
        }

        if (series.SelectMany(entry => entry.Points).Select(point => point.Mark).OfType<ChartMark>().Distinct().Count() > MaximumMarkCount)
        {
            throw new ArgumentException($"A chart's points carry at most {MaximumMarkCount} marks, as many as their shapes tell apart.", nameof(series));
        }

        if (threshold is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(threshold.Label, "Threshold");

            if (!IsWithinScale(threshold.Value))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"A threshold's value is a finite number of magnitude at most {MaximumMagnitude:E0}."), nameof(threshold));
            }
        }
    }

    /// <summary>Checks that a start belongs to a span, that a span ends no earlier than it starts, and that both fall within the times a chart takes.</summary>
    public static void ValidateSpan(ChartRange range, DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is { } startTime && !IsWithinCalendar(startTime))
        {
            throw new ArgumentOutOfRangeException(nameof(start), startTime, string.Create(CultureInfo.InvariantCulture, $"A chart's start falls from {EarliestTime:O} up to {LatestTime:O}."));
        }

        if (end is { } endTime && !IsWithinCalendar(endTime))
        {
            throw new ArgumentOutOfRangeException(nameof(end), endTime, string.Create(CultureInfo.InvariantCulture, $"A chart's end falls from {EarliestTime:O} up to {LatestTime:O}."));
        }

        if (start is not null && range is not ChartRange.Span)
        {
            throw new ArgumentException("A chart starts where its fixed range does, so a start belongs to a span alone.", nameof(start));
        }

        if (start is { } spanStart && end is { } spanEnd && spanEnd < spanStart)
        {
            throw new ArgumentException("A span ends no earlier than it starts.", nameof(end));
        }
    }

    /// <summary>Checks that a band lies between two different series of a chart's <paramref name="seriesCount"/>.</summary>
    public static void ValidateBand(ChartBand? band, int seriesCount)
    {
        if (band is not { } bandSeries)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(bandSeries.LowerSeriesIndex, "Band");
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bandSeries.LowerSeriesIndex, seriesCount, "Band");
        ArgumentOutOfRangeException.ThrowIfNegative(bandSeries.UpperSeriesIndex, "Band");
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bandSeries.UpperSeriesIndex, seriesCount, "Band");

        if (bandSeries.LowerSeriesIndex == bandSeries.UpperSeriesIndex)
        {
            throw new ArgumentException("A band lies between two different series.", nameof(band));
        }
    }

    private static bool IsWithinScale(double value)
        => double.IsFinite(value) && Math.Abs(value) <= MaximumMagnitude;

    private static bool IsWithinCalendar(DateTimeOffset time)
        => time >= EarliestTime && time < LatestTime;
}
