namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

public sealed record Model_WorkflowScreenshotWorkflowPaths(
    string RepoRoot,
    string WorkflowDirectory,
    string RawDirectory,
    string AnnotatedDirectory,
    string ManifestFilePath,
    string AnnotationSpecFilePath,
    string ActivityLogFilePath)
{
    /// <summary>Root-level silent MP4 for a video workflow; empty when no video path is applicable.</summary>
    public string VideoFilePath { get; init; } = string.Empty;

    /// <summary>Root-level semantic interaction log control descriptor companion.</summary>
    public string ControlsFilePath { get; init; } = string.Empty;
}

public sealed record Model_WorkflowScreenshotRepoRootResolution(
    string? RepoRoot,
    string Source,
    string Detail)
{
    public bool IsResolved => !string.IsNullOrWhiteSpace(RepoRoot);
}

public sealed record Model_WorkflowScreenshotSessionStartResult(
    bool Success,
    string Error,
    Model_WorkflowScreenshotWorkflowPaths? Paths,
    string? WorkflowName)
{
    /// <summary>Failure code when the start was refused; empty for older failures.</summary>
    public string ErrorCode { get; init; } = string.Empty;

    /// <summary>Honest cleanup notice when the held previous take could not be removed.</summary>
    public string CleanupNotice { get; init; } = string.Empty;

    /// <summary>Location of held data that remains on disk; empty when nothing is left behind.</summary>
    public string LeftoverPath { get; init; } = string.Empty;

    public static Model_WorkflowScreenshotSessionStartResult Failed(string error) =>
        new(false, error, null, null);

    public static Model_WorkflowScreenshotSessionStartResult Failed(string errorCode, string error) =>
        new(false, error, null, null) { ErrorCode = errorCode };

    public static Model_WorkflowScreenshotSessionStartResult Succeeded(
        Model_WorkflowScreenshotWorkflowPaths paths,
        string workflowName) => new(true, string.Empty, paths, workflowName);
}

public sealed record Model_WorkflowScreenshotCaptureResult(
    Model_WorkflowScreenshotStep Step,
    string FilePath);
