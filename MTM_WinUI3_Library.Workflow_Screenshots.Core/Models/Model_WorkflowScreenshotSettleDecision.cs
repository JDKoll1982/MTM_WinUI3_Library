namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>
/// Outcome of observing one frame in a settling run. In-memory only; never serialized.
/// </summary>
public enum Enum_WorkflowScreenshotSettleOutcome
{
    /// <summary>The run is still active; wait the returned delay and sample again.</summary>
    Continue,

    /// <summary>Five consecutive frames matched; the candidate is the settled frame.</summary>
    Settled,

    /// <summary>Twenty attempts or the ten second limit ended the run; the last valid candidate is returned with a warning.</summary>
    TimedOut,

    /// <summary>The callback belongs to a restarted, cancelled or finished run and changed nothing.</summary>
    Superseded,
}

/// <summary>
/// Transient result of one observation of a settling run. In-memory only: the candidate frame is
/// never serialized or written by the policy.
/// </summary>
public sealed class Model_WorkflowScreenshotSettleDecision
{
    public Enum_WorkflowScreenshotSettleOutcome Outcome { get; init; } = Enum_WorkflowScreenshotSettleOutcome.Superseded;

    /// <summary>The single latest valid candidate frame, or null when none was captured or the outcome is superseded.</summary>
    public byte[]? Candidate { get; init; }

    public int FrameCount { get; init; }

    public TimeSpan Elapsed { get; init; }

    public TimeSpan NextDelay { get; init; }

    public bool Warning { get; init; }

    public bool HasCandidate => Candidate is { Length: > 0 };
}
