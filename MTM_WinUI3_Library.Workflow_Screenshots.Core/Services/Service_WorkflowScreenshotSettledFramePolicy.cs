using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Settled-frame policy: decides when a window's capture run has settled. Consecutive frames are
/// compared over the whole frame, a change of at most 0.05 percent counts as a match, and five
/// consecutive matching frames settle the run (the first frame counts as one). Runs are kept per
/// window handle and timed from an injected time provider.
/// </summary>
public sealed class Service_WorkflowScreenshotSettledFramePolicy
{
    public const double TolerancePercent = 0.05;

    public const int RequiredMatchingFrames = 5;

    public const int MaxAttempts = 20;

    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    public const int MinimumDelayMs = 100;

    public const int MaximumDelayMs = 5000;

    private readonly IService_WorkflowScreenshotSettledFrameComparer _comparer;
    private readonly TimeProvider _timeProvider;
    private readonly object _sync = new();
    private readonly Dictionary<IntPtr, SettlingRun> _runs = new();
    private long _generation;

    public Service_WorkflowScreenshotSettledFramePolicy(
        IService_WorkflowScreenshotSettledFrameComparer? comparer = null,
        TimeProvider? timeProvider = null)
    {
        _comparer = comparer ?? new Service_WorkflowScreenshotSettledFrameComparer();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Starts (or restarts) a settling run for a window at the given settle delay, clamped to
    /// 100 to 5000 ms, and returns the generation token the following observations must carry.
    /// </summary>
    public long Begin(IntPtr window, int settleDelayMs)
    {
        lock (_sync)
        {
            var generation = ++_generation;
            _runs[window] = new SettlingRun
            {
                Generation = generation,
                StartedAt = _timeProvider.GetUtcNow(),
                Delay = TimeSpan.FromMilliseconds(Math.Clamp(settleDelayMs, MinimumDelayMs, MaximumDelayMs)),
            };
            return generation;
        }
    }

    /// <summary>
    /// Observes one captured frame for a window and returns the run decision. The frame array is
    /// kept by reference for the next comparison and as the candidate, so pass a fresh array per
    /// capture and do not mutate it afterwards.
    /// </summary>
    public Model_WorkflowScreenshotSettleDecision Observe(IntPtr window, long generation, byte[]? framePng)
    {
        lock (_sync)
        {
            if (!_runs.TryGetValue(window, out var run) || run.Generation != generation)
            {
                return new Model_WorkflowScreenshotSettleDecision
                {
                    Outcome = Enum_WorkflowScreenshotSettleOutcome.Superseded,
                };
            }

            var elapsed = _timeProvider.GetUtcNow() - run.StartedAt;
            if (elapsed < TimeSpan.Zero)
            {
                elapsed = TimeSpan.Zero;
            }

            run.FrameCount++;
            if (framePng is not { Length: > 0 })
            {
                run.Streak = 0;
                run.Previous = null;
            }
            else
            {
                if (run.Previous is null)
                {
                    run.Streak = 1;
                }
                else
                {
                    var changedPercent = _comparer.CompareChangedPercent(run.Previous, framePng);
                    run.Streak = changedPercent is { } percent && percent <= TolerancePercent
                        ? run.Streak + 1
                        : 1;
                }

                run.Previous = framePng;
                run.Candidate = framePng;
            }

            if (framePng is { Length: > 0 } && run.Streak >= RequiredMatchingFrames)
            {
                _runs.Remove(window);
                return new Model_WorkflowScreenshotSettleDecision
                {
                    Outcome = Enum_WorkflowScreenshotSettleOutcome.Settled,
                    Candidate = run.Candidate,
                    FrameCount = run.FrameCount,
                    Elapsed = elapsed,
                };
            }

            if (run.FrameCount >= MaxAttempts)
            {
                _runs.Remove(window);
                return new Model_WorkflowScreenshotSettleDecision
                {
                    Outcome = Enum_WorkflowScreenshotSettleOutcome.TimedOut,
                    Candidate = run.Candidate,
                    FrameCount = run.FrameCount,
                    Elapsed = elapsed,
                    Warning = true,
                };
            }

            if (elapsed + run.Delay > TimeLimit)
            {
                _runs.Remove(window);
                return new Model_WorkflowScreenshotSettleDecision
                {
                    Outcome = Enum_WorkflowScreenshotSettleOutcome.TimedOut,
                    Candidate = run.Candidate,
                    FrameCount = run.FrameCount,
                    Elapsed = TimeLimit,
                    Warning = true,
                };
            }

            return new Model_WorkflowScreenshotSettleDecision
            {
                Outcome = Enum_WorkflowScreenshotSettleOutcome.Continue,
                Candidate = run.Candidate,
                FrameCount = run.FrameCount,
                Elapsed = elapsed,
                NextDelay = run.Delay,
            };
        }
    }

    /// <summary>Drops the run for a window; later callbacks for its generation are superseded.</summary>
    public void Cancel(IntPtr window)
    {
        lock (_sync)
        {
            _runs.Remove(window);
        }
    }

    /// <summary>Drops a closed window's run so a reused handle starts fresh.</summary>
    public void Forget(IntPtr window) => Cancel(window);

    /// <summary>Drops every run, for example when a capture session stops.</summary>
    public void Reset()
    {
        lock (_sync)
        {
            _runs.Clear();
        }
    }

    /// <summary>Returns true while a settling run is active for the window.</summary>
    public bool IsRunning(IntPtr window)
    {
        lock (_sync)
        {
            return _runs.ContainsKey(window);
        }
    }

    private sealed class SettlingRun
    {
        public long Generation { get; init; }

        public DateTimeOffset StartedAt { get; init; }

        public TimeSpan Delay { get; init; }

        public int FrameCount { get; set; }

        public int Streak { get; set; }

        public byte[]? Previous { get; set; }

        public byte[]? Candidate { get; set; }
    }
}
