namespace Forma.Blazor.Components.Inputs;

using System.Globalization;

/// <summary>Reads a time of day as a culture writes it.</summary>
internal static class TimeReader
{
    /// <summary>Reads the time <paramref name="text"/> writes in <paramref name="culture"/>.</summary>
    /// <remarks>
    /// The culture's own short and long patterns are tried first, each with an hour of one digit or of two, and the general reading after
    /// them. The general reading stops at a literal a pattern writes between the hour and the minutes, so it takes Canadian French's
    /// <c>21 h 30</c> for 21:00.
    /// </remarks>
    /// <param name="text">The text, with no space around it.</param>
    /// <param name="culture">The culture the text is written in.</param>
    /// <param name="time">The time the text writes.</param>
    /// <returns>Whether the text writes a time.</returns>
    public static bool TryRead(string text, CultureInfo culture, out TimeOnly time)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);

        var format = culture.DateTimeFormat;
        string[] patterns =
        [
            format.ShortTimePattern,
            format.LongTimePattern,
            GetShortHourPattern(format.ShortTimePattern),
            GetShortHourPattern(format.LongTimePattern),
        ];

        return TimeOnly.TryParseExact(text, patterns, culture, DateTimeStyles.None, out time)
            || TimeOnly.TryParse(text, culture, DateTimeStyles.None, out time);
    }

    // The pattern with its hour written in as few digits as it has, which a reader types where the culture pads it.
    private static string GetShortHourPattern(string pattern)
        => pattern.Replace("HH", "H", StringComparison.Ordinal).Replace("hh", "h", StringComparison.Ordinal);
}
