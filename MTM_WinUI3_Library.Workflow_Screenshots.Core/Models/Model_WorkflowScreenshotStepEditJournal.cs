namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>One screenshot step row read from the manifest for listing.</summary>
public sealed class Model_WorkflowScreenshotStepListRow
{
    public int StepNumber { get; init; }

    public string FileName { get; init; } = string.Empty;

    public string? StepName { get; init; }

    public Enum_WorkflowScreenshotCaptureTrigger Trigger { get; init; }

    public DateTimeOffset CapturedAtUtc { get; init; }
}

/// <summary>Result of listing the screenshot steps of a workflow.</summary>
public sealed class Model_WorkflowScreenshotStepListResult
{
    public bool Success { get; init; }

    public string ErrorCode { get; init; } = string.Empty;

    public string ErrorMessage { get; init; } = string.Empty;

    public string? WorkflowName { get; init; }

    public IReadOnlyList<Model_WorkflowScreenshotStepListRow> Steps { get; init; } = [];

    public static Model_WorkflowScreenshotStepListResult Ok(
        string? workflowName,
        IReadOnlyList<Model_WorkflowScreenshotStepListRow> steps) =>
        new() { Success = true, WorkflowName = workflowName, Steps = steps };

    public static Model_WorkflowScreenshotStepListResult Fail(string errorCode, string errorMessage) =>
        new() { Success = false, ErrorCode = errorCode, ErrorMessage = errorMessage };
}

/// <summary>
/// Durable record of one step edit: the planned raw and annotated moves or removals, and the
/// original text of every metadata file the operation rewrites, so a failed or interrupted
/// operation can be rolled back.
/// </summary>
public sealed class Model_WorkflowScreenshotStepEditJournal
{
    public const int CurrentSchemaVersion = 1;
    public const string PlannedPhase = "Planned";
    public const string StagedPhase = "Staged";

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string OperationId { get; set; } = string.Empty;

    public string WorkflowName { get; set; } = string.Empty;

    public string Operation { get; set; } = string.Empty;

    /// <summary>"Planned" before every entry sits at its temporary name; "Staged" after the staged move completes.</summary>
    public string Phase { get; set; } = PlannedPhase;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public List<Model_WorkflowScreenshotStepEditEntry> Entries { get; set; } = [];

    public List<Model_WorkflowScreenshotStepEditRewrite> Rewrites { get; set; } = [];
}

/// <summary>
/// One file move or removal inside the workflow folder: the original path, the final path
/// (empty for a deleted step file) and the unique temporary path the file travels through.
/// </summary>
public sealed class Model_WorkflowScreenshotStepEditEntry
{
    public string From { get; set; } = string.Empty;

    public string To { get; set; } = string.Empty;

    public string Temp { get; set; } = string.Empty;

    public Enum_WorkflowScreenshotRenameRole Role { get; set; }
}

/// <summary>
/// One metadata file rewritten by a step edit, keeping the exact original text for rollback and
/// the exact new text written during the staging phase.
/// </summary>
public sealed class Model_WorkflowScreenshotStepEditRewrite
{
    public string Path { get; set; } = string.Empty;

    public string OriginalContent { get; set; } = string.Empty;

    public string NewContent { get; set; } = string.Empty;
}
