using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotCaptureOutcome>))]
public enum Enum_WorkflowScreenshotCaptureOutcome
{
    Saved,
    BelowThreshold,
    Unavailable,
    Failed,
    Canceled,
    Inactive,
    Superseded,
}

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotWorkflowCompletion>))]
public enum Enum_WorkflowScreenshotWorkflowCompletion
{
    InProgress,
    Completed,
    Incomplete,
}

public sealed record Model_WorkflowScreenshotStepOutcome(
    Enum_WorkflowScreenshotCaptureOutcome Outcome,
    Model_WorkflowScreenshotCaptureResult? Capture,
    string? Error)
{
    public bool IsSaved => Outcome == Enum_WorkflowScreenshotCaptureOutcome.Saved;
}

public sealed record Model_WorkflowScreenshotReconcileResult(
    int RemovedTempFiles,
    int MovedUnmatchedFiles,
    IReadOnlyList<string> MissingManifestFiles);
