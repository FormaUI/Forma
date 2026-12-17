namespace Forma.Blazor.Components.Inputs;

using System.Globalization;

using Forma.Blazor.Models;

/// <summary>One culture's calendar over a bounded range of months.</summary>
internal sealed class CalendarMonthRange
{
    private const int DefaultYearRadius = 10;

    private readonly Calendar _calendar;
    private readonly DateTimeFormatInfo _dateFormat;

    private CalendarMonthRange(Calendar calendar, DateTimeFormatInfo format, DateOnly? minDate, DateOnly? maxDate, DateOnly today, DateRange? shownDates)
    {
        _calendar = calendar;
        _dateFormat = format;

        // A side with no bound reaches ten years past whichever lies furthest that way: today, the other bound or the dates shown.
        var earliestDate = Earliest(Earliest(today, maxDate ?? today), shownDates?.Start ?? today);
        var latestDate = Latest(Latest(today, minDate ?? today), shownDates?.End ?? today);

        MinYear = minDate?.Year ?? Math.Max(earliestDate.Year - DefaultYearRadius, DateOnly.MinValue.Year);
        MaxYear = maxDate?.Year ?? Math.Min(latestDate.Year + DefaultYearRadius, DateOnly.MaxValue.Year);

        var minReference = minDate ?? new DateOnly(MinYear, 1, 1);
        var maxReference = maxDate ?? new DateOnly(MaxYear, 12, 1);

        MinMonth = GetMonthStart(GetYear(minReference), GetMonth(minReference));
        MaxMonth = GetMonthStart(GetYear(maxReference), GetMonth(maxReference));
    }

    /// <summary>Creates the month range on a culture's calendar, or on its non-Gregorian calendar where one is asked for. A side with no bound reaches ten years past <paramref name="today"/>, or past the other bound or the dates shown where they lie further that way.</summary>
    public static CalendarMonthRange Create(CultureInfo culture, bool useNonGregorianMonths, DateOnly? minDate, DateOnly? maxDate, DateOnly today, DateRange? shownDates = null)
    {
        var calendar = useNonGregorianMonths
            ? (culture.OptionalCalendars.FirstOrDefault(candidate => candidate is not GregorianCalendar)
               ?? culture.DateTimeFormat.Calendar)
            : culture.DateTimeFormat.Calendar;

        var format = culture.DateTimeFormat;

        if (useNonGregorianMonths && calendar is not GregorianCalendar)
        {
            format = (DateTimeFormatInfo)culture.DateTimeFormat.Clone();
            format.Calendar = calendar;
        }

        return new CalendarMonthRange(calendar, format, minDate, maxDate, today, shownDates);
    }

    private static DateOnly Earliest(DateOnly first, DateOnly second)
        => first < second ? first : second;

    private static DateOnly Latest(DateOnly first, DateOnly second)
        => first > second ? first : second;

    /// <summary>The first Gregorian year the range reaches.</summary>
    public int MinYear { get; }

    /// <summary>The last Gregorian year the range reaches.</summary>
    public int MaxYear { get; }

    /// <summary>The first month the range holds.</summary>
    public DateOnly MinMonth { get; }

    /// <summary>The last month the range holds.</summary>
    public DateOnly MaxMonth { get; }

    /// <summary>The weekday the grid's first column carries.</summary>
    public DayOfWeek FirstDayOfWeek
        => _dateFormat.FirstDayOfWeek;

    /// <summary>The calendar's year holding the given date.</summary>
    public int GetYear(DateOnly date)
        => _calendar.GetYear(date.ToDateTime(TimeOnly.MinValue));

    /// <summary>The calendar's month holding the given date.</summary>
    public int GetMonth(DateOnly date)
        => _calendar.GetMonth(date.ToDateTime(TimeOnly.MinValue));

    /// <summary>The day of the month the given date falls on.</summary>
    public int GetDayOfMonth(DateOnly date)
        => _calendar.GetDayOfMonth(date.ToDateTime(TimeOnly.MinValue));

    /// <summary>The first day of the given calendar month.</summary>
    public DateOnly GetMonthStart(int calendarYear, int calendarMonth)
        => DateOnly.FromDateTime(_calendar.ToDateTime(calendarYear, calendarMonth, 1, 0, 0, 0, 0));

    /// <summary>The date the given number of calendar months away.</summary>
    public DateOnly AddMonths(DateOnly date, int months)
        => DateOnly.FromDateTime(_calendar.AddMonths(date.ToDateTime(TimeOnly.MinValue), months));

    /// <summary>How many months the given calendar year holds.</summary>
    public int GetMonthsInYear(int calendarYear)
        => _calendar.GetMonthsInYear(calendarYear);

    /// <summary>The month's name in the culture's own words.</summary>
    /// <remarks>
    /// The name is formatted from the month's first day: the culture's month-name table is the 13-month
    /// leap-year one, so on a calendar whose common year is shorter, as the Hebrew calendar's is without
    /// Adar II, indexing the table by month number would name every month past the missing slot wrongly.
    /// </remarks>
    public string GetMonthName(int calendarYear, int calendarMonth)
        => GetMonthStart(calendarYear, calendarMonth).ToDateTime(TimeOnly.MinValue).ToString("MMMM", _dateFormat);

    /// <summary>The abbreviated weekday name of the grid column at the given offset.</summary>
    public string GetDayAbbreviation(int columnOffset)
        => _dateFormat.AbbreviatedDayNames[((int)FirstDayOfWeek + columnOffset) % 7];

    /// <summary>The date spelled out in full.</summary>
    public string GetDayLabel(DateOnly date)
        => date.ToDateTime(TimeOnly.MinValue).ToString("D", _dateFormat);

    /// <summary>The given month pulled inside the range.</summary>
    public DateOnly Clamp(DateOnly month)
    {
        if (month < MinMonth)
        {
            return MinMonth;
        }

        if (month > MaxMonth)
        {
            return MaxMonth;
        }

        return month;
    }

    /// <summary>The month's day cells in grid order, with a null for each leading blank.</summary>
    public List<DateOnly?> GetDayCells(DateOnly monthStart)
    {
        var count = _calendar.GetDaysInMonth(GetYear(monthStart), GetMonth(monthStart));
        var leadingBlanks = ((int)monthStart.DayOfWeek - (int)FirstDayOfWeek + 7) % 7;

        var days = new List<DateOnly?>(leadingBlanks + count);

        for (var i = 0; i < leadingBlanks; i++)
        {
            days.Add(null);
        }

        for (var offset = 0; offset < count; offset++)
        {
            days.Add(monthStart.AddDays(offset));
        }

        return days;
    }
}
