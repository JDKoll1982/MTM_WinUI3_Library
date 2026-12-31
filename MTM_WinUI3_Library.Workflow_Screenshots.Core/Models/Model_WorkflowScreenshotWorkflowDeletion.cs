namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>
/// The confirmed identity of one destructive workflow target: the action, the exact workflow name
/// and the exact full folder path the operator saw before confirming.
/// </summary>
public sealed record Model_WorkflowScreenshotDestructiveRequest(
    string Action,
    string WorkflowName,
    string ExpectedFolderPath,
    bool Confirmed = false)
{
    public const string DeleteAction = "Delete";

    public const string StartOverAction = "StartOver";
}

/// <summary>
/// Durable record of one unfinished delete or start over, written to the output root before the
/// first filesystem change so the next management action can finish or roll it back.
/// </summary>
public sealed class Model_WorkflowScreenshotDeletionJournal
{
    public const int CurrentSchemaVersion = 1;

    public const string PlannedPhase = "Planned";

    public const string HeldPhase = "Held";

    public const string ReplacementPreparedPhase = "ReplacementPrepared";

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string OperationId { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string WorkflowName { get; set; } = string.Empty;

    public string OriginalFolderPath { get; set; } = string.Empty;

    public string HoldingPath { get; set; } = string.Empty;

    public string Phase { get; set; } = PlannedPhase;

    public bool ReplacementPrepared { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>
/// In-memory handle returned by <c>Stage</c> and passed back to commit the replacement or restore
/// the held previous take.
/// </summary>
public sealed record Model_WorkflowScreenshotDeletionStage(
    string OutputRoot,
    string WorkflowName,
    string OperationId,
    string OriginalFolderPath,
    string HoldingPath,
    string JournalPath);

/// <summary>Outcome of one call on the shared staged deletion service.</summary>
public sealed class Model_WorkflowScreenshotDeletionResult
{
    public const string InvalidOutputRootCode = "InvalidOutputRoot";

    public const string InvalidNameCode = "InvalidName";

    public const string SessionActiveCode = "SessionActive";

    public const string BusyCode = "Busy";

    public const string UnownedTargetCode = "UnownedTarget";

    public const string DeleteFailedCode = "DeleteFailed";

    public const string ConfirmationRequiredCode = "ConfirmationRequired";

    public const string ConfirmationMismatchCode = "ConfirmationMismatch";

    public const string TargetMissingCode = "TargetMissing";

    public const string CleanupFailedCode = "CleanupFailed";

    public const string DeleteRecoveryRequiredCode = "DeleteRecoveryRequired";

    public bool Success { get; init; }

    public string ErrorCode { get; init; } = string.Empty;

    public string ErrorMessage { get; init; } = string.Empty;

    public string CleanupNotice { get; init; } = string.Empty;

    public string LeftoverPath { get; init; } = string.Empty;

    public Model_WorkflowScreenshotDeletionStage? Stage { get; init; }

    public static Model_WorkflowScreenshotDeletionResult Ok(Model_WorkflowScreenshotDeletionStage? stage = null) =>
        new() { Success = true, Stage = stage };

    public static Model_WorkflowScreenshotDeletionResult Failed(string errorCode, string errorMessage) =>
        new() { Success = false, ErrorCode = errorCode, ErrorMessage = errorMessage };

    public static Model_WorkflowScreenshotDeletionResult Cleanup(string notice, string leftoverPath) =>
        new() { Success = true, CleanupNotice = notice, LeftoverPath = leftoverPath };
}
