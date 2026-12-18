namespace Forma.Blazor.Components.Inputs;

using System.Globalization;

using Forma.Blazor.Models;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

/// <summary>A calendar of one or two months side by side that highlights a date range and reports the day a reader picks or hovers.</summary>
public sealed partial class FormaCalendar : FormaComponentBase
{
    /// <summary>How many months stand side by side, one or two.</summary>
    [Parameter] public int MonthCount { get; set; } = 1;

    /// <summary>The dates drawn as chosen, a single day or a span.</summary>
    [Parameter] public DateRange? Highlight { get; set; }

    /// <summary>The earliest selectable date.</summary>
    [Parameter] public DateOnly? MinDate { get; set; }

    /// <summary>The latest selectable date.</summary>
    [Parameter] public DateOnly? MaxDate { get; set; }

    /// <summary>Whether months come from the culture's non-Gregorian calendar, such as the Hebrew calendar for <c>he</c>.</summary>
    [Parameter] public bool UseNonGregorianMonths { get; set; }

    /// <summary>Raised with the day a reader picks.</summary>
    [Parameter] public EventCallback<DateOnly> OnDaySelected { get; set; }

    /// <summary>Raised with the day the pointer crosses.</summary>
    [Parameter] public EventCallback<DateOnly> OnDayHovered { get; set; }

    [Inject] private TimeProvider Clock { get; set; } = default!;

    private DateOnly _leftMonth;
    private DateOnly _rightMonth;
    private CalendarMonthRange _calendarMonthRange = default!;

    private bool ShowsTwoMonths
        => MonthCount == 2;

    private CultureInfo Culture => Context.CultureState.Culture;
    private string TextDirection => Context.CultureState.IsRightToLeft ? "rtl" : "ltr";

    // The day the clock stands at in its time zone.
    private DateOnly Today
        => DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(MonthCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MonthCount, 2);

        _calendarMonthRange = CalendarMonthRange.Create(Culture, UseNonGregorianMonths, MinDate, MaxDate, Today, Highlight);

        if (MinDate is { } minDate && MaxDate is { } maxDate)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(minDate, maxDate, nameof(MinDate));
        }

        if (_leftMonth == default)
        {
            ShowHighlightedMonths();
        }
        else
        {
            ReckonShownMonths();
        }
    }

    // A month kept from an earlier render is the one holding it in the calendar now in force, whose months may begin on other days and
    // whose range may end sooner.
    private void ReckonShownMonths()
    {
        _leftMonth = GetShownMonth(_leftMonth);

        if (ShowsTwoMonths)
        {
            _rightMonth = GetShownMonth(_rightMonth);

            if (_leftMonth >= _rightMonth)
            {
                SetPanelMonth(0, _leftMonth);
            }
        }
    }

    // The months first shown: the highlight's last day on the right and its first day on the left, or today.
    private void ShowHighlightedMonths()
    {
        var today = Today;

        if (ShowsTwoMonths)
        {
            var endReference = Highlight?.End ?? today;
            _rightMonth = GetShownMonth(endReference);
            _leftMonth = GetShownMonth(Highlight?.Start ?? endReference);

            if (_leftMonth >= _rightMonth)
            {
                SetPanelMonth(1, _rightMonth);
            }
        }
        else
        {
            _leftMonth = GetShownMonth(Highlight?.Start ?? today);
        }
    }

    // The range's month holding the date, or the range's nearest where the date lies past it.
    private DateOnly GetShownMonth(DateOnly date)
        => _calendarMonthRange.GetMonthStart(_calendarMonthRange.Clamp(date));

    private DateOnly GetPanelMonth(int panelIndex)
        => panelIndex == 0 ? _leftMonth : _rightMonth;

    private bool CanPanelGoPrev(int panelIndex)
        => GetPanelMonth(panelIndex) > (ShowsTwoMonths && panelIndex == 1 ? _calendarMonthRange.GetNextMonth(_calendarMonthRange.MinMonth) : _calendarMonthRange.MinMonth);

    private bool CanPanelGoNext(int panelIndex)
        => GetPanelMonth(panelIndex) < (ShowsTwoMonths && panelIndex == 0 ? _calendarMonthRange.GetPreviousMonth(_calendarMonthRange.MaxMonth) : _calendarMonthRange.MaxMonth);

    private void ShowPreviousPanel(int panelIndex)
    {
        if (CanPanelGoPrev(panelIndex))
        {
            SetPanelMonth(panelIndex, _calendarMonthRange.GetPreviousMonth(GetPanelMonth(panelIndex)));
        }
    }

    private void ShowNextPanel(int panelIndex)
    {
        if (CanPanelGoNext(panelIndex))
        {
            SetPanelMonth(panelIndex, _calendarMonthRange.GetNextMonth(GetPanelMonth(panelIndex)));
        }
    }

    // A month the dropdown doesn't offer, as only a browser sending its own can name, is refused.
    private void OnMonthDropdownChange(int panelIndex, ChangeEventArgs args)
    {
        var panelMonth = GetPanelMonth(panelIndex);

        if (!int.TryParse(args.Value?.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            || month < 1
            || month > _calendarMonthRange.GetMonthsInYear(panelMonth)
            || !_calendarMonthRange.TryGetMonthStart(panelMonth, month, out var monthStart))
        {
            CalendarLog.SelectionRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        SetPanelMonth(panelIndex, monthStart);
    }

    // A year the dropdown doesn't offer, as only a browser sending its own can name, is refused.
    private void OnYearDropdownChange(int panelIndex, ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var gregorianYear) || gregorianYear < _calendarMonthRange.MinYear || gregorianYear > _calendarMonthRange.MaxYear)
        {
            CalendarLog.SelectionRefused(Context.Logger, Context.RuntimeId);

            return;
        }

        // The year selector holds Gregorian years; the calendar year is the one in force at mid-year, or nearest it within the range.
        var midYear = _calendarMonthRange.Clamp(new DateOnly(gregorianYear, 6, 1));
        var calendarMonth = Math.Min(_calendarMonthRange.GetMonth(GetPanelMonth(panelIndex)), _calendarMonthRange.GetMonthsInYear(midYear));
        var month = _calendarMonthRange.TryGetMonthStart(midYear, calendarMonth, out var monthStart) ? monthStart : _calendarMonthRange.GetMonthStart(midYear);

        SetPanelMonth(panelIndex, month);
    }

    // A panel's month stays inside the range, and two panels show two months wherever the range holds them.
    private void SetPanelMonth(int panelIndex, DateOnly month)
    {
        month = _calendarMonthRange.Clamp(month);
        if (panelIndex == 0)
        {
            _leftMonth = month;
            if (ShowsTwoMonths && _leftMonth >= _rightMonth)
            {
                _rightMonth = _calendarMonthRange.GetNextMonth(_leftMonth);
                if (_rightMonth == _leftMonth)
                {
                    _leftMonth = _calendarMonthRange.GetPreviousMonth(_rightMonth);
                }
            }
        }
        else
        {
            _rightMonth = month;
            if (_rightMonth <= _leftMonth)
            {
                _leftMonth = _calendarMonthRange.GetPreviousMonth(_rightMonth);
                if (_leftMonth == _rightMonth)
                {
                    _rightMonth = _calendarMonthRange.GetNextMonth(_leftMonth);
                }
            }
        }
    }

    private Task SelectDayAsync(DateOnly date)
        => IsDayDisabled(date) ? Task.CompletedTask : OnDaySelected.InvokeAsync(date);

    private EventCallback<MouseEventArgs> GetHoverHandler(DateOnly date)
        => OnDayHovered.HasDelegate ? EventCallback.Factory.Create<MouseEventArgs>(this, () => OnDayHovered.InvokeAsync(date)) : default;

    private bool IsDayDisabled(DateOnly date) =>
        (MinDate.HasValue && date < MinDate.Value) ||
        (MaxDate.HasValue && date > MaxDate.Value);

    private static bool IsToday(string dayClasses)
        => dayClasses.Contains("today", StringComparison.Ordinal);

    private static bool IsSelected(string dayClasses)
        => dayClasses.Contains("selected", StringComparison.Ordinal);

    private string GetDayClasses(DateOnly date)
    {
        var today = Today;
        var classes = string.Empty;

        if (date == today)
        {
            classes += " today";
        }

        if (IsDayDisabled(date))
        {
            classes += " unavailable";
        }

        if (Highlight is not { } highlight)
        {
            return classes;
        }

        if (highlight.IsSingleDay)
        {
            if (date == highlight.Start)
            {
                classes += " selected";
            }
        }
        else if (date == highlight.Start)
        {
            classes += " selected start";
        }
        else if (date == highlight.End)
        {
            classes += " selected end";
        }
        else if (highlight.Contains(date))
        {
            classes += " in-range";
        }

        return classes;
    }

    private bool IsYearDisabled(int gregorianYear, int panelIndex)
    {
        for (var month = 1; month <= 12; month++)
        {
            var candidate = new DateOnly(gregorianYear, month, 1);
            if (candidate < _calendarMonthRange.MinMonth || candidate > _calendarMonthRange.MaxMonth)
            {
                continue;
            }

            if (ShowsTwoMonths && panelIndex == 0 && candidate > _calendarMonthRange.GetPreviousMonth(_calendarMonthRange.MaxMonth))
            {
                continue;
            }

            if (ShowsTwoMonths && panelIndex == 1 && candidate < _calendarMonthRange.GetNextMonth(_calendarMonthRange.MinMonth))
            {
                continue;
            }

            return false;
        }
        return true;
    }

    private bool IsMonthDisabled(DateOnly panelMonth, int calendarMonth, int panelIndex)
    {
        if (!_calendarMonthRange.TryGetMonthStart(panelMonth, calendarMonth, out var candidate))
        {
            return true;
        }

        if (candidate < _calendarMonthRange.MinMonth || candidate > _calendarMonthRange.MaxMonth)
        {
            return true;
        }

        if (ShowsTwoMonths && panelIndex == 0 && candidate > _calendarMonthRange.GetPreviousMonth(_calendarMonthRange.MaxMonth))
        {
            return true;
        }

        if (ShowsTwoMonths && panelIndex == 1 && candidate < _calendarMonthRange.GetNextMonth(_calendarMonthRange.MinMonth))
        {
            return true;
        }

        return false;
    }
}
