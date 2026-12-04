namespace Forma.Blazor.Browser.Components.Checks;

/// <summary>The clock a check page's components measure time on: the machine's clock until a check holds it, and from then on a clock standing still but where the check advances it, firing each timer made while it is held as the clock reaches its time.</summary>
public sealed class CheckClock : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<HeldTimer> _timers = [];
    private DateTimeOffset _heldAt;
    private long _heldTimestamp;
    private TimeSpan _elapsed;
    private bool _isHeld;

    /// <summary>Whether a check holds the clock.</summary>
    public bool IsHeld
    {
        get
        {
            lock (_lock)
            {
                return _isHeld;
            }
        }
    }

    /// <summary>How far the check has advanced the clock since it held it.</summary>
    public TimeSpan Elapsed
    {
        get
        {
            lock (_lock)
            {
                return _elapsed;
            }
        }
    }

    /// <inheritdoc />
    public override TimeZoneInfo LocalTimeZone
        => System.LocalTimeZone;

    /// <inheritdoc />
    public override long TimestampFrequency
        => System.TimestampFrequency;

    /// <summary>Holds the clock where it stands, so time passes from then on only as the check advances it.</summary>
    public void Hold()
    {
        lock (_lock)
        {
            if (_isHeld)
            {
                return;
            }

            _heldAt = System.GetUtcNow();
            _heldTimestamp = System.GetTimestamp();
            _isHeld = true;
        }
    }

    /// <summary>Advances the held clock by <paramref name="by"/>, firing in the order of their time each timer it holds whose time comes, and each again whose period brings it round within the advance.</summary>
    /// <param name="by">The time advanced.</param>
    public void Advance(TimeSpan by)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);

        TimeSpan end;

        lock (_lock)
        {
            if (!_isHeld)
            {
                throw new InvalidOperationException("The clock advances only once a check holds it.");
            }

            end = _elapsed + by;
        }

        // A timer fires outside the lock, so what it runs can make, change or dispose a timer of the clock's.
        while (TakeDue(end) is { } due)
        {
            due.Callback(due.State);
        }
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _isHeld ? _heldAt + _elapsed : System.GetUtcNow();
        }
    }

    /// <inheritdoc />
    public override long GetTimestamp()
    {
        lock (_lock)
        {
            return _isHeld ? _heldTimestamp + (long)(_elapsed.Ticks * ((double)TimestampFrequency / TimeSpan.TicksPerSecond)) : System.GetTimestamp();
        }
    }

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);

        lock (_lock)
        {
            if (!_isHeld)
            {
                return System.CreateTimer(callback, state, dueTime, period);
            }

            var timer = new HeldTimer(this, callback, state);
            timer.Schedule(dueTime, period);

            return timer;
        }
    }

    // Takes the held timer whose time comes first, no later than the end, moving the clock to its time and scheduling it again where it
    // has a period; once none is left, the clock stands at the end.
    private HeldTimer? TakeDue(TimeSpan end)
    {
        lock (_lock)
        {
            var due = _timers.Where(timer => timer.DueAt <= end).MinBy(timer => timer.DueAt);

            if (due is null)
            {
                _elapsed = end;

                return null;
            }

            if (due.DueAt > _elapsed)
            {
                _elapsed = due.DueAt;
            }

            if (due.Period > TimeSpan.Zero)
            {
                due.DueAt = _elapsed + due.Period;
            }
            else
            {
                _timers.Remove(due);
            }

            return due;
        }
    }

    // A timer made while the clock is held, firing as the check advances the clock to its time.
    private sealed class HeldTimer(CheckClock clock, TimerCallback callback, object? state) : ITimer
    {
        private bool _isDisposed;

        public TimerCallback Callback { get; } = callback;

        public object? State { get; } = state;

        public TimeSpan DueAt { get; set; }

        public TimeSpan Period { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._lock)
            {
                if (_isDisposed)
                {
                    return false;
                }

                Schedule(dueTime, period);

                return true;
            }
        }

        public void Dispose()
        {
            lock (clock._lock)
            {
                _isDisposed = true;
                clock._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();

            return ValueTask.CompletedTask;
        }

        // Schedules the timer its due time after where the clock stands, an infinite due time leaving it unscheduled, and a period of
        // zero or infinity firing it once; the clock's lock is held.
        public void Schedule(TimeSpan dueTime, TimeSpan period)
        {
            clock._timers.Remove(this);
            Period = period == Timeout.InfiniteTimeSpan ? TimeSpan.Zero : period;

            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                return;
            }

            DueAt = clock._elapsed + dueTime;
            clock._timers.Add(this);
        }
    }
}
