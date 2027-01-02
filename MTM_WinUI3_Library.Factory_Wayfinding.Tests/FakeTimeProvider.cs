namespace MTM_WinUI3_Library.Factory_Wayfinding.Tests;

/// <summary>
/// Deterministic clock for the freshness tests. A timer fires only when <see cref="Advance"/>
/// moves the clock to its due moment, so an age limit is crossed without sleeping or a real timer.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider, IDisposable
{
    private const int MaximumFiresPerAdvance = 1000;

    private readonly object _gate = new();
    private readonly List<FakeTimer> _timers = [];
    private DateTimeOffset _utcNow;

    public FakeTimeProvider()
        : this(DateTimeOffset.UnixEpoch)
    {
    }

    public FakeTimeProvider(DateTimeOffset start)
    {
        _utcNow = start;
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _utcNow;
        }
    }

    /// <summary>Moves the clock without firing any due timer, for future stamps and backwards clocks.</summary>
    public void SetUtcNow(DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            _utcNow = utcNow;
        }
    }

    /// <summary>
    /// Moves the clock in order to each due timer moment, invokes that callback with
    /// <see cref="GetUtcNow"/> equal to the due moment, then continues to the target.
    /// </summary>
    public void Advance(TimeSpan delta)
    {
        if (delta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), delta, "Advance only moves the clock forward.");
        }

        DateTimeOffset target;
        lock (_gate)
        {
            target = _utcNow + delta;
        }

        for (var fires = 0; ; fires++)
        {
            if (fires >= MaximumFiresPerAdvance)
            {
                throw new InvalidOperationException("A timer kept rescheduling itself at or before the current moment.");
            }

            FakeTimer? due = null;
            DateTimeOffset dueAt = default;
            lock (_gate)
            {
                foreach (var timer in _timers)
                {
                    if (timer.DueAt is not { } at || at > target)
                    {
                        continue;
                    }

                    if (due is null || at < dueAt)
                    {
                        due = timer;
                        dueAt = at;
                    }
                }

                if (due is not null)
                {
                    if (dueAt > _utcNow)
                    {
                        _utcNow = dueAt;
                    }

                    due.ClearDue();
                }
            }

            if (due is null)
            {
                break;
            }

            due.Fire();
        }

        lock (_gate)
        {
            if (target > _utcNow)
            {
                _utcNow = target;
            }
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new FakeTimer(this, callback, state);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Stops every timer so a later advance fires nothing.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var timer in _timers)
            {
                timer.Stop();
            }

            _timers.Clear();
        }
    }

    private sealed class FakeTimer : ITimer
    {
        private static readonly TimeSpan MaximumDueTime = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);

        private readonly FakeTimeProvider _owner;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private bool _disposed;

        public FakeTimer(FakeTimeProvider owner, TimerCallback callback, object? state)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
        }

        public DateTimeOffset? DueAt { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (period != Timeout.InfiniteTimeSpan)
            {
                throw new NotSupportedException("FakeTimeProvider schedules one-shot timers only.");
            }

            if (dueTime > MaximumDueTime)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(dueTime),
                    dueTime,
                    "The due time exceeds the maximum a timer accepts.");
            }

            lock (_owner._gate)
            {
                if (_disposed)
                {
                    return false;
                }

                DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : _owner._utcNow + dueTime;
            }

            return true;
        }

        public void Dispose()
        {
            lock (_owner._gate)
            {
                Stop();
                _owner._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        public void Stop()
        {
            _disposed = true;
            DueAt = null;
        }

        public void ClearDue() => DueAt = null;

        public void Fire() => _callback(_state);
    }
}
