namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

public sealed record Model_WorkflowScreenshotWorkflowPaths(
    string RepoRoot,
    string WorkflowDirectory,
    string RawDirectory,
    string AnnotatedDirectory,
    string ManifestFilePath,
    string AnnotationSpecFilePath,
    string ActivityLogFilePath);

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
    public static Model_WorkflowScreenshotSessionStartResult Failed(string error) =>
        new(false, error, null, null);

    public static Model_WorkflowScreenshotSessionStartResult Succeeded(
        Model_WorkflowScreenshotWorkflowPaths paths,
        string workflowName) => new(true, string.Empty, paths, workflowName);
}

public sealed record Model_WorkflowScreenshotCaptureResult(
    Model_WorkflowScreenshotStep Step,
    string FilePath);
