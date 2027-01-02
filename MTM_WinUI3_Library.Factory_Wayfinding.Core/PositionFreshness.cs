namespace MTM_WinUI3_Library.Factory_Wayfinding.Core;

/// <summary>
/// Holds one window's latest offered reading per source and reports which reading is current at the
/// clock's instant through <see cref="PositionPolicy.Resolve"/>, re-evaluating on a clock-driven timer
/// so an out-of-date reading stops being current with no further sample. One instance belongs to one
/// window; nothing is logged, written or shared between instances.
/// </summary>
public sealed class PositionFreshnessResolver : IDisposable
{
    private static readonly TimeSpan MaximumTimerDue = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);

    private readonly TimeProvider _clock;
    private readonly double _maximumGpsAccuracyMetres;
    private readonly Dictionary<Source, PositionSample> _held = [];
    private readonly object _gate = new();
    private ITimer? _timer;
    private PositionSample? _reportedOutcome;
    private bool _disposed;

    /// <summary>Creates the resolver for one window.</summary>
    /// <param name="clock">The window's clock; every age decision reads this clock.</param>
    /// <param name="maximumGpsAccuracyMetres">The accuracy ceiling the origin policy already uses.</param>
    public PositionFreshnessResolver(TimeProvider clock, double maximumGpsAccuracyMetres = 50d)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (!double.IsFinite(maximumGpsAccuracyMetres) || maximumGpsAccuracyMetres <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumGpsAccuracyMetres),
                maximumGpsAccuracyMetres,
                "The maximum GPS accuracy must be a finite positive number of metres.");
        }

        _clock = clock;
        _maximumGpsAccuracyMetres = maximumGpsAccuracyMetres;
    }

    /// <summary>
    /// Raised on the clock's timer path when a timer evaluation changes <see cref="Current"/>.
    /// It runs outside the state lock; the owner marshals it onto the window's own path.
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>The source that suppresses every other source, or <see langword="null"/> for automatic selection.</summary>
    public Source? PinnedSource
    {
        get
        {
            lock (_gate)
            {
                return PinnedSourceCore;
            }
        }
    }

    /// <summary>The reading the window should show now, or <see langword="null"/> when none is valid.</summary>
    public PositionSample? Current
    {
        get
        {
            lock (_gate)
            {
                return _disposed ? null : CurrentCore();
            }
        }
    }

    /// <summary>
    /// Stores the sample as its source's held reading, replacing any earlier held reading for that
    /// source, re-evaluates, reschedules and returns <see cref="Current"/>. Raises no event.
    /// </summary>
    public PositionSample? Offer(PositionSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            _held[sample.Source] = sample;
            return EvaluateLocked();
        }
    }

    /// <summary>
    /// Drops the source's reading at once, releases a pin on that source, re-evaluates, reschedules
    /// and returns <see cref="Current"/>. Raises no event.
    /// </summary>
    public PositionSample? ReportLoss(Source source)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            _held.Remove(source);
            if (PinnedSourceCore == source)
            {
                PinnedSourceCore = null;
            }

            return EvaluateLocked();
        }
    }

    /// <summary>
    /// Pins a source, or clears the pin with <see langword="null"/>, then re-evaluates, reschedules
    /// and returns <see cref="Current"/>. Raises no event.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="source"/> is not a defined position source.</exception>
    public PositionSample? Pin(Source? source)
    {
        if (source is not null && !Enum.IsDefined(source.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(source),
                source,
                "The pinned source must be a defined position source.");
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            PinnedSourceCore = source;
            return EvaluateLocked();
        }
    }

    /// <summary>Drops every reading and the pin and stops the timer. Raises no event.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _held.Clear();
            PinnedSourceCore = null;
            _reportedOutcome = null;
            ScheduleLocked();
        }
    }

    /// <summary>Resets the resolver, disposes its timer and refuses further work.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _held.Clear();
            PinnedSourceCore = null;
            _reportedOutcome = null;
            _timer?.Dispose();
            _timer = null;
        }
    }

    private Source? PinnedSourceCore { get; set; }

    private PositionSample? CurrentCore() =>
        PositionPolicy.Resolve(_held.Values, _clock.GetUtcNow(), PinnedSourceCore, _maximumGpsAccuracyMetres);

    private PositionSample? EvaluateLocked()
    {
        _reportedOutcome = CurrentCore();
        ScheduleLocked();
        return _reportedOutcome;
    }

    private void OnTimer(object? state)
    {
        var changed = false;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            var next = CurrentCore();
            if (!Equals(next, _reportedOutcome))
            {
                _reportedOutcome = next;
                changed = true;
            }

            ScheduleLocked();
        }

        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ScheduleLocked()
    {
        var now = _clock.GetUtcNow();
        var hasDue = false;
        var earliest = DateTimeOffset.MaxValue;
        foreach (var reading in _held.Values)
        {
            if (NextEvaluation(reading, now) is { } due && due < earliest)
            {
                earliest = due;
                hasDue = true;
            }
        }

        var dueTime = hasDue ? earliest - now : Timeout.InfiniteTimeSpan;
        if (dueTime > MaximumTimerDue)
        {
            dueTime = MaximumTimerDue;
        }

        if (_timer is null)
        {
            if (hasDue)
            {
                _timer = _clock.CreateTimer(OnTimer, null, dueTime, Timeout.InfiniteTimeSpan);
            }

            return;
        }

        _timer.Change(dueTime, Timeout.InfiniteTimeSpan);
    }

    private static DateTimeOffset? NextEvaluation(PositionSample reading, DateTimeOffset now)
    {
        if (PositionPolicy.MaximumAge(reading.Source) is not TimeSpan limit)
        {
            return null;
        }

        if (reading.Timestamp > now)
        {
            return reading.Timestamp;
        }

        if (reading.Timestamp > DateTimeOffset.MaxValue - limit - TimeSpan.FromTicks(1))
        {
            return null;
        }

        var expiresAt = reading.Timestamp + limit + TimeSpan.FromTicks(1);
        return expiresAt > now ? expiresAt : null;
    }
}
