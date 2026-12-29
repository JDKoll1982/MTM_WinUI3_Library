namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

public sealed class Model_WorkflowScreenshotLibraryOptions
{
    /// <summary>Application name written into the manifest. Defaults to the host window title.</summary>
    public string? AppName { get; set; }
}

public sealed record Model_WorkflowScreenshotWorkspaceState(
    bool RepoRootResolved,
    string? RepoRoot,
    string RepoRootSource,
    string RepoRootDetail,
    string ProposedWorkflowName,
    bool NameValid,
    string NameError,
    string? WorkflowDirectory,
    bool WorkflowExists);
