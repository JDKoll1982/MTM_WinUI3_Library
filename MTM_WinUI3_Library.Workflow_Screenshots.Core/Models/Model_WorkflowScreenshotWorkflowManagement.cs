namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>
/// One discovered workflow folder under the resolved output root, with its manifest metadata,
/// sidecar file names and any visible discovery diagnostics.
/// </summary>
public sealed class Model_WorkflowScreenshotWorkflowSummary
{
    public string Name { get; init; } = string.Empty;

    public string DirectoryPath { get; init; } = string.Empty;

    public Enum_WorkflowScreenshotCaptureMode CaptureMode { get; init; } =
        Enum_WorkflowScreenshotCaptureMode.Screenshots;

    public Enum_WorkflowScreenshotWorkflowCompletion Completion { get; init; } =
        Enum_WorkflowScreenshotWorkflowCompletion.InProgress;

    public int StepCount { get; init; }

    public int VideoCount { get; init; }

    public DateTimeOffset? LastActivityUtc { get; init; }

    public string? Notes { get; init; }

    public bool IsLegacy { get; init; }

    public string ManifestFileName { get; init; } = string.Empty;

    public string ActivityFileName { get; init; } = string.Empty;

    public string ControlsFileName { get; init; } = string.Empty;

    public string ReviewFileName { get; init; } = string.Empty;

    public string AnnotationFileName { get; init; } = string.Empty;

    public string VideoFileName { get; init; } = string.Empty;

    public bool HasManifest { get; init; }

    public IReadOnlyList<string> Diagnostics { get; init; } = [];
}

/// <summary>
/// Result of listing workflows: entries sorted by name plus visible diagnostics for missing roots,
/// skipped linked folders and malformed data.
/// </summary>
public sealed class Model_WorkflowScreenshotWorkflowListResult
{
    public IReadOnlyList<Model_WorkflowScreenshotWorkflowSummary> Workflows { get; init; } = [];

    public IReadOnlyList<string> Diagnostics { get; init; } = [];

    public static Model_WorkflowScreenshotWorkflowListResult Empty { get; } = new();
}

/// <summary>
/// Result of a workflow management operation (rename, delete, edit details, edit steps, resume).
/// </summary>
public sealed class Model_WorkflowScreenshotManagementResult
{
    public bool Success { get; init; }

    public string ErrorCode { get; init; } = string.Empty;

    public string ErrorMessage { get; init; } = string.Empty;

    public string? WorkflowName { get; init; }

    /// <summary>Honest cleanup notice when a staged copy could not be removed; empty otherwise.</summary>
    public string CleanupNotice { get; init; } = string.Empty;

    /// <summary>Location of held data that remains on disk; empty when nothing is left behind.</summary>
    public string LeftoverPath { get; init; } = string.Empty;

    public static Model_WorkflowScreenshotManagementResult Ok(string? workflowName = null) =>
        new() { Success = true, WorkflowName = workflowName };

    public static Model_WorkflowScreenshotManagementResult Fail(string errorCode, string errorMessage) =>
        new() { Success = false, ErrorCode = errorCode, ErrorMessage = errorMessage };

    public static Model_WorkflowScreenshotManagementResult Fail(
        string errorCode,
        string errorMessage,
        string cleanupNotice,
        string leftoverPath) =>
        new()
        {
            Success = false,
            ErrorCode = errorCode,
            ErrorMessage = errorMessage,
            CleanupNotice = cleanupNotice,
            LeftoverPath = leftoverPath,
        };
}

/// <summary>
/// One step edit request: the 0-based manifest index, the operation name (<see cref="RenameOperation"/>,
/// <see cref="MoveUpOperation"/>, <see cref="MoveDownOperation"/> or <see cref="DeleteOperation"/>),
/// the new step name for a rename, and the confirmation flag required for deletion.
/// </summary>
public sealed record Model_WorkflowScreenshotStepEditRequest(
    int StepIndex,
    string Operation,
    string? NewStepName = null,
    bool Confirmed = false)
{
    public const string RenameOperation = "Rename";

    public const string MoveUpOperation = "MoveUp";

    public const string MoveDownOperation = "MoveDown";

    public const string DeleteOperation = "Delete";
}

public sealed class WorkflowScreenshotManagementException : IOException
{
    public WorkflowScreenshotManagementException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public string ErrorCode { get; }
}

public sealed class WorkflowScreenshotOutputLockedException : IOException
{
    public WorkflowScreenshotOutputLockedException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
