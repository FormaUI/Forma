namespace Forma.Blazor.Components.Inputs;

using System.Globalization;

using Forma.Blazor.Models;

/// <summary>One culture's calendar over a bounded range of months.</summary>
/// <remarks>
/// The range holds only whole months the calendar supports, so a date past either end of a calendar's support, as one before 1900 or after
/// 2077 is for the Um al-Qura calendar, is drawn in the calendar's first or last whole month. Each month is reckoned from a date rather
/// than from a year and month number, so a calendar with eras, as the Japanese one has, keeps the era the date falls in.
/// </remarks>
internal sealed class CalendarMonthRange
{
    private const int DefaultYearRadius = 10;

    private readonly Calendar _calendar;
    private readonly DateTimeFormatInfo _dateFormat;

    // The first and last months the calendar supports whole.
    private readonly DateOnly _firstWholeMonth;
    private readonly DateOnly _lastWholeMonth;

    private CalendarMonthRange(Calendar calendar, DateTimeFormatInfo format, DateOnly? minDate, DateOnly? maxDate, DateOnly today, DateRange? shownDates)
    {
        _calendar = calendar;
        _dateFormat = format;
        _firstWholeMonth = GetFirstWholeMonth();
        _lastWholeMonth = GetLastWholeMonth();

        var lastWholeDay = _lastWholeMonth.AddDays(GetDaysInMonth(_lastWholeMonth) - 1);

        // A side with no bound reaches ten years past whichever lies furthest that way: today, the other bound or the dates shown.
        var earliestDate = Earliest(Earliest(today, maxDate ?? today), shownDates?.Start ?? today);
        var latestDate = Latest(Latest(today, minDate ?? today), shownDates?.End ?? today);

        MinYear = Math.Clamp(minDate?.Year ?? earliestDate.Year - DefaultYearRadius, _firstWholeMonth.Year, _lastWholeMonth.Year);
        MaxYear = Math.Clamp(maxDate?.Year ?? latestDate.Year + DefaultYearRadius, _firstWholeMonth.Year, _lastWholeMonth.Year);

        var minReference = Latest(Earliest(minDate ?? new DateOnly(MinYear, 1, 1), lastWholeDay), _firstWholeMonth);
        var maxReference = Latest(Earliest(maxDate ?? new DateOnly(MaxYear, 12, 1), lastWholeDay), _firstWholeMonth);

        MinMonth = GetMonthStart(minReference);
        MaxMonth = GetMonthStart(maxReference);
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

    /// <summary>The first day of the calendar month holding the given date.</summary>
    public DateOnly GetMonthStart(DateOnly date)
        => date.AddDays(1 - GetDayOfMonth(date));

    /// <summary>Gets the first day of the given month of the calendar year holding the given date, where the calendar supports that month whole.</summary>
    public bool TryGetMonthStart(DateOnly date, int calendarMonth, out DateOnly monthStart)
    {
        var year = GetYear(date);
        monthStart = GetMonthStart(date);

        while (GetMonth(monthStart) is var month && month != calendarMonth)
        {
            var isForward = month < calendarMonth;

            if (isForward ? monthStart >= _lastWholeMonth : monthStart <= _firstWholeMonth)
            {
                return false;
            }

            monthStart = isForward ? monthStart.AddDays(GetDaysInMonth(monthStart)) : GetMonthStart(monthStart.AddDays(-1));

            if (GetYear(monthStart) != year)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The month after the given one, or the last month where the range ends there.</summary>
    public DateOnly GetNextMonth(DateOnly monthStart)
        => monthStart < MaxMonth ? monthStart.AddDays(GetDaysInMonth(monthStart)) : MaxMonth;

    /// <summary>The month before the given one, or the first month where the range starts there.</summary>
    public DateOnly GetPreviousMonth(DateOnly monthStart)
        => monthStart > MinMonth ? GetMonthStart(monthStart.AddDays(-1)) : MinMonth;

    /// <summary>How many months the calendar year holding the given date has.</summary>
    public int GetMonthsInYear(DateOnly date)
        => _calendar.GetMonthsInYear(GetYear(date), GetEra(date));

    /// <summary>The name, in the culture's own words, of the given month of the calendar year holding the given date.</summary>
    /// <remarks>
    /// The name is formatted from the month's first day: the culture's month-name table is the 13-month
    /// leap-year one, so on a calendar whose common year is shorter, as the Hebrew calendar's is without
    /// Adar II, indexing the table by month number would name every month past the missing slot wrongly.
    /// A month the calendar doesn't support whole, which the calendar never draws, takes the table's name.
    /// </remarks>
    public string GetMonthName(DateOnly date, int calendarMonth)
        => TryGetMonthStart(date, calendarMonth, out var monthStart)
            ? monthStart.ToDateTime(TimeOnly.MinValue).ToString("MMMM", _dateFormat)
            : _dateFormat.GetMonthName(calendarMonth);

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
        var count = GetDaysInMonth(monthStart);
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

    private int GetEra(DateOnly date)
        => _calendar.GetEra(date.ToDateTime(TimeOnly.MinValue));

    private int GetDaysInMonth(DateOnly date)
        => _calendar.GetDaysInMonth(GetYear(date), GetMonth(date), GetEra(date));

    // The month holding the calendar's first date, or the one after it where that date falls past the month's first day.
    private DateOnly GetFirstWholeMonth()
    {
        var firstDate = DateOnly.FromDateTime(_calendar.MinSupportedDateTime);
        var dayOfMonth = GetDayOfMonth(firstDate);

        return dayOfMonth == 1 ? firstDate : firstDate.AddDays(GetDaysInMonth(firstDate) - dayOfMonth + 1);
    }

    // The month holding the calendar's last date, or the one before it where that date falls short of the month's last day.
    private DateOnly GetLastWholeMonth()
    {
        var lastDate = DateOnly.FromDateTime(_calendar.MaxSupportedDateTime);
        var monthStart = GetMonthStart(lastDate);

        return monthStart.DayNumber + GetDaysInMonth(monthStart) - 1 > lastDate.DayNumber ? GetMonthStart(monthStart.AddDays(-1)) : monthStart;
    }
}
