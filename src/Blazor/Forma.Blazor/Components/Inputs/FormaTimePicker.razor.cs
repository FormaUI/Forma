namespace Forma.Blazor.Components.Inputs;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Framework.Browser;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>A field for a time of day, typed as the formatting culture writes it or chosen from a list of suggested times.</summary>
/// <typeparam name="TValue">The time the field binds, a <see cref="TimeOnly"/> or a nullable one.</typeparam>
public sealed partial class FormaTimePicker<TValue> : FormaInputBase<TValue>, IDisableable
{
    // The form a chosen time takes between the list and the base's parsing, the same in every culture and to the tick.
    private const string RoundTripFormat = "HH:mm:ss.FFFFFFF";

    private static readonly TimeSpan DefaultListInterval = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MinListInterval = TimeSpan.FromSeconds(1);

    /// <summary>The field's label and accessible name.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>Whether a time that can be empty is marked as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Whether the field is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the field is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Whether the field is read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>The earliest time the field accepts, which begins the range and the steps.</summary>
    [Parameter] public TimeOnly? Min { get; set; }

    /// <summary>The latest time the field accepts, earlier than <see cref="Min"/> for a range across midnight.</summary>
    [Parameter] public TimeOnly? Max { get; set; }

    /// <summary>The distance the times the field accepts lie apart, counted from <see cref="Min"/> or from midnight.</summary>
    [Parameter] public TimeSpan? Step { get; set; }

    /// <summary>The distance the suggested times lie apart.</summary>
    [Parameter] public TimeSpan? ListInterval { get; set; }

    private static readonly bool IsNullable = typeof(TValue) == typeof(TimeOnly?);

    private IReadOnlyList<TimeOnly> _suggestions = [];
    private (TimeOnly? Min, TimeOnly? Max, TimeSpan Interval)? _suggestionsSource;

    // The edit in progress and the value it began over, which a different value bound to the field replaces.
    private readonly TextDraft _draft = new();
    private TValue? _valueWhenDrafted;

    // Whether the field is reading the time bound to it, which it takes as it is.
    private bool _isTakingBoundValue;

    private FormaTimeBox? Box { get; set; }

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    /// <inheritdoc />
    public override ElementReference RootElement
    {
        get => Box?.InputElement ?? default;
        protected set { }
    }

    private bool IsRequired
        => Required || !IsNullable;

    private TimeOnly? Time
        => (TimeOnly?)(object?)Value;

    // The list's own interval, or each step, or half an hour. A step shorter than the list's shortest interval counts as the fewest whole
    // steps that reach it, so the list holds a time for each second of a day at most.
    private TimeSpan EffectiveListInterval
        => ListInterval ?? (Step is { } step ? GetListInterval(step) : DefaultListInterval);

    // Seconds show wherever the time, a limit or a distance has them, so 09:30:45 never reads as 09:30.
    private bool HasSeconds
        => HasSecondsIn(Time) || HasSecondsIn(Min) || HasSecondsIn(Max)
            || (Step is { } step && step.Ticks % TimeSpan.TicksPerMinute != 0)
            || EffectiveListInterval.Ticks % TimeSpan.TicksPerMinute != 0;

    private string FieldName
        => DisplayName ?? Label;

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (typeof(TValue) != typeof(TimeOnly) && !IsNullable)
        {
            throw new InvalidOperationException($"{nameof(FormaTimePicker<TValue>)} binds a {nameof(TimeOnly)} or a nullable one, not a {typeof(TValue).Name}.");
        }

        JoinForm(SettleEditsAsync);

        base.OnInitialized();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);

        if (Step is { } step)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(step, TimeSpan.Zero, nameof(Step));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(step, TimeSpan.FromDays(1), nameof(Step));
        }

        if (ListInterval is { } interval)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(interval, MinListInterval, nameof(ListInterval));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(interval, TimeSpan.FromDays(1), nameof(ListInterval));

            if (Step is { } stepWithin && interval.Ticks % stepWithin.Ticks != 0)
            {
                throw new ArgumentException($"{nameof(ListInterval)} ({interval}) must be a whole number of {nameof(Step)}s ({stepWithin}), so every suggested time is one the field accepts.", nameof(ListInterval));
            }
        }

        var source = (Min, Max, EffectiveListInterval);

        if (_suggestionsSource != source)
        {
            _suggestionsSource = source;
            _suggestions = CreateSuggestions(Min, Max, EffectiveListInterval);
        }

        if (_draft.IsInProgress && !EqualityComparer<TValue>.Default.Equals(Value, _valueWhenDrafted))
        {
            _draft.Clear();
            TakeBoundValue();
        }
    }

    // Ends a commit the field rejected, whose text and message the base keeps until it reads text it accepts, with the time bound since.
    private void TakeBoundValue()
    {
        _isTakingBoundValue = true;

        try
        {
            CurrentValueAsString = FormatValueAsString(Value);
        }
        finally
        {
            _isTakingBoundValue = false;
        }
    }

    private static TimeSpan GetListInterval(TimeSpan step)
        => step >= MinListInterval ? step : TimeSpan.FromTicks((MinListInterval.Ticks + step.Ticks - 1) / step.Ticks * step.Ticks);

    // The suggested times from the range's start, or midnight, to its end, round midnight where the range runs across it.
    private static TimeOnly[] CreateSuggestions(TimeOnly? min, TimeOnly? max, TimeSpan interval)
    {
        var start = min ?? TimeOnly.MinValue;
        var span = max is { } end
            ? (end.Ticks - start.Ticks + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay
            : TimeSpan.TicksPerDay - 1 - start.Ticks;
        var count = (int)(span / interval.Ticks) + 1;

        return [.. Enumerable.Range(0, count).Select(index => start.Add(TimeSpan.FromTicks(interval.Ticks * index)))];
    }

    private static bool HasSecondsIn(TimeOnly? time)
        => time is { } value && value.Second != 0;

    private string FormatTime(TimeOnly time)
        => time.ToString(HasSeconds ? "T" : "t", Context.CultureState.Culture);

    // The box is there once the picker has rendered; before that it holds no edits to wait for.
    private Task<bool> SettleEditsAsync()
        => Box?.SettleEditsAsync() ?? Task.FromResult(true);

    private void HandleTextFaultChanged(TextChange change)
        => ReportTextFault(change.IsFaulted, change.IsRefused ? L["Your text is longer than this field accepts. Shorten it to try again."] : L["Your text couldn't be confirmed. Try again to send it as it is."]);

    // Takes the text the reader typed into the edit in progress, which begins over the value bound to the field.
    private void Draft(string? text)
    {
        if (!_draft.IsInProgress)
        {
            _valueWhenDrafted = Value;
        }

        _draft.Edit(text, Context.CultureState.Culture);
    }

    private void HandleChange(string? text)
    {
        Draft(text);
        CurrentValueAsString = text;

        // Empty text clears a time that can be empty without being read, which ends the edit as a read does.
        if (IsNullable && string.IsNullOrEmpty(text))
        {
            _draft.Clear();
        }
    }

    private void HandleChoose(TimeOnly time)
    {
        _draft.Clear();
        CurrentValueAsString = time.ToString(RoundTripFormat, CultureInfo.InvariantCulture);
    }

    // Inside the range, inclusive at both ends; a range whose end comes before its start runs through midnight.
    private bool IsInRange(TimeOnly time)
        => (Min, Max) switch
        {
            ({ } min, { } max) when min <= max => time >= min && time <= max,
            ({ } min, { } max) => time >= min || time <= max,
            ({ } min, null) => time >= min,
            (null, { } max) => time <= max,
            _ => true,
        };

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-field-input")
            .Add("forma-time-picker-input");

    /// <inheritdoc />
    protected override string? FormatValueAsString(TValue? value)
        => (TimeOnly?)(object?)value is { } time ? FormatTime(time) : null;

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, out TValue result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (_isTakingBoundValue)
        {
            result = Value!;
            validationErrorMessage = null;

            return true;
        }

        validationErrorMessage = Read(value, out result);

        if (validationErrorMessage is null)
        {
            _draft.Clear();

            return true;
        }

        Draft(value);

        return false;
    }

    // The time the text writes, read in the culture of the edit in progress, or why the field cannot take it.
    private string? Read(string? value, out TValue result)
    {
        result = default!;

        if (string.IsNullOrWhiteSpace(value))
        {
            return IsNullable ? null : L["The {Field} field is required.", FieldName];
        }

        var text = value.Trim();

        if (!TimeOnly.TryParseExact(text, RoundTripFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            && !TimeReader.TryRead(text, _draft.Culture ?? Context.CultureState.Culture, out time))
        {
            return L["The {Field} field must be a time.", FieldName];
        }

        if (!IsInRange(time))
        {
            return (Min, Max) switch
            {
                ({ } min, { } max) => L["The {Field} field must be between {Earliest} and {Latest}.", FieldName, FormatTime(min), FormatTime(max)],
                ({ } min, null) => L["The {Field} field must be {Earliest} or later.", FieldName, FormatTime(min)],
                _ => L["The {Field} field must be {Latest} or earlier.", FieldName, FormatTime(Max!.Value)],
            };
        }

        // A time off the step names the two times either side of it that the step reaches, or the earlier alone where the later lies past
        // the field's range.
        if (Step is { } step)
        {
            var origin = Min ?? TimeOnly.MinValue;
            var offset = (time.Ticks - origin.Ticks + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay;
            var remainder = offset % step.Ticks;

            if (remainder != 0)
            {
                var earlierTime = time.Add(TimeSpan.FromTicks(-remainder));
                var laterTime = earlierTime.Add(step);

                return IsInRange(laterTime)
                    ? L["The {Field} field must be {Earlier} or {Later}.", FieldName, FormatTime(earlierTime), FormatTime(laterTime)]
                    : L["The {Field} field must be {Latest} or earlier.", FieldName, FormatTime(earlierTime)];
            }
        }

        result = (TValue)(object)time;

        return null;
    }
}
