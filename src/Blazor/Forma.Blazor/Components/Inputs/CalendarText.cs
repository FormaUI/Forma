namespace Forma.Blazor.Components.Inputs;

using System.Globalization;

/// <summary>Dates written in a culture's own format.</summary>
internal static class CalendarText
{
    /// <summary>The date written in the culture's format, or in a Gregorian copy of it where the date lies past the culture's calendar, as a date before 622 does for the Persian calendar or one after 2077 does for the Um al-Qura calendar.</summary>
    public static string FormatDate(DateTime date, string format, CultureInfo culture)
    {
        var dateFormat = culture.DateTimeFormat;

        if (date >= dateFormat.Calendar.MinSupportedDateTime && date <= dateFormat.Calendar.MaxSupportedDateTime)
        {
            return date.ToString(format, dateFormat);
        }

        // Every culture offers the Gregorian calendar among its own.
        var gregorianFormat = (DateTimeFormatInfo)dateFormat.Clone();
        gregorianFormat.Calendar = culture.OptionalCalendars.OfType<GregorianCalendar>().First();

        return date.ToString(format, gregorianFormat);
    }
}
