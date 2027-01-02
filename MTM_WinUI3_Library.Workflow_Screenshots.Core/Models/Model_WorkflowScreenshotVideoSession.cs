namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>The lifecycle state of a video capture session.</summary>
public enum Enum_WorkflowScreenshotVideoSessionState
{
    Idle,
    Armed,
    WaitingForHostAction,
    Recording,
    Paused,
    Finalizing,
}

/// <summary>Where a host action came from; only <see cref="HostUiAutomation"/> may start a recording.</summary>
public enum Enum_WorkflowScreenshotHostActionKind
{
    HostUiAutomation,
    ToolbarButton,
    InternalWindow,
}

/// <summary>A host action observed for a specific video session generation.</summary>
public sealed record Model_WorkflowScreenshotHostAction(
    long Generation,
    Enum_WorkflowScreenshotHostActionKind Kind);

public sealed record Model_WorkflowScreenshotVideoArmResult(
    bool Success,
    string? Error,
    string? WorkflowName,
    Model_WorkflowScreenshotWorkflowPaths? Paths,
    long Generation)
{
    /// <summary>Failure or cleanup code; empty when the arm succeeded cleanly.</summary>
    public string ErrorCode { get; init; } = string.Empty;

    /// <summary>Honest cleanup notice when the held previous take could not be removed.</summary>
    public string CleanupNotice { get; init; } = string.Empty;

    /// <summary>Location of held data that remains on disk; empty when nothing is left behind.</summary>
    public string LeftoverPath { get; init; } = string.Empty;

    public static Model_WorkflowScreenshotVideoArmResult Rejected(string error) =>
        new(false, error, null, null, 0);

    public static Model_WorkflowScreenshotVideoArmResult Rejected(string errorCode, string error) =>
        new(false, error, null, null, 0) { ErrorCode = errorCode };

    public static Model_WorkflowScreenshotVideoArmResult Armed(
        string workflowName,
        Model_WorkflowScreenshotWorkflowPaths paths,
        long generation) =>
        new(true, null, workflowName, paths, generation);
}

public enum Enum_WorkflowScreenshotVideoTransition
{
    None,
    Armed,
    WaitingForHostAction,
    RecordingStarted,
    Paused,
    Resumed,
    Finalized,
    Rejected,
}

/// <summary>The outcome of one call on the video session; a rejected call never changes state.</summary>
public sealed record Model_WorkflowScreenshotVideoEventResult(
    Enum_WorkflowScreenshotVideoTransition Transition,
    Enum_WorkflowScreenshotVideoSessionState State,
    string? Error = null)
{
    public bool Accepted => Transition != Enum_WorkflowScreenshotVideoTransition.Rejected;
}

public enum Enum_WorkflowScreenshotVideoStopReason
{
    ManualStop,
    WorkflowCompleted,
    EncoderFailed,
    RecordedWindowLost,
}

/// <summary>The result of finalizing one video take.</summary>
public sealed record Model_WorkflowScreenshotVideoFinalizeResult(
    Enum_WorkflowScreenshotWorkflowCompletion Completion,
    bool HasVideoFile,
    string? WorkflowName,
    string? VideoFileName,
    string? OutputPath,
    long DurationMs,
    int FrameCount,
    string? Error)
{
    public bool Success => Completion == Enum_WorkflowScreenshotWorkflowCompletion.Completed;
}

public sealed record Model_WorkflowScreenshotVideoEncoderRequest(
    string OutputPath,
    double FrameRate);

public sealed record Model_WorkflowScreenshotVideoEncodeResult(
    bool Succeeded,
    int Width,
    int Height,
    double FrameRate,
    long DurationMs,
    string? Error)
{
    /// <summary>
    /// Frames offered while the encoder queue was full and dropped; reported on success and failure.
    /// </summary>
    public int DroppedFrames { get; init; }

    /// <summary>
    /// Samples repeated from the previous frame to cover skipped slots; reported on success and failure.
    /// </summary>
    public int DuplicatedFrames { get; init; }
}
