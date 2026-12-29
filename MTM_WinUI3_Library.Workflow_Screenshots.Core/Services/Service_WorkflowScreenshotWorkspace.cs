using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Resolves and manages the workflow screenshot output folders under a repository root.
/// </summary>
public sealed class Service_WorkflowScreenshotWorkspace
{
    public Model_WorkflowScreenshotWorkflowPaths GetPaths(
        string repoRoot,
        string workflowName,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowName);

        var fullRoot = Path.GetFullPath(repoRoot);
        var relative = NormalizeRelativeOutputPath(outputFolderRelativePath);
        var workflowDirectory = Path.Combine(fullRoot, relative, workflowName);
        var rawDirectory = Path.Combine(workflowDirectory, "raw");
        var annotatedDirectory = Path.Combine(workflowDirectory, "annotated");

        return new Model_WorkflowScreenshotWorkflowPaths(
            fullRoot,
            workflowDirectory,
            rawDirectory,
            annotatedDirectory,
            Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(workflowName)),
            Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(workflowName)));
    }

    public bool WorkflowExists(
        string repoRoot,
        string workflowName,
        string? outputFolderRelativePath = null)
    {
        var paths = GetPaths(repoRoot, workflowName, outputFolderRelativePath);
        return Directory.Exists(paths.WorkflowDirectory);
    }

    public void DeleteWorkflow(
        string repoRoot,
        string workflowName,
        string? outputFolderRelativePath = null)
    {
        var paths = GetPaths(repoRoot, workflowName, outputFolderRelativePath);
        if (Directory.Exists(paths.WorkflowDirectory))
        {
            Directory.Delete(paths.WorkflowDirectory, recursive: true);
        }
    }

    public static string NormalizeRelativeOutputPath(string? outputFolderRelativePath)
    {
        var value = (outputFolderRelativePath ?? Model_WorkflowScreenshotSettings.DefaultOutputFolderRelativePath)
            .Trim()
            .Replace('/', Path.DirectorySeparatorChar)
            .Trim(Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value) || value.Contains("..", StringComparison.Ordinal))
        {
            value = Model_WorkflowScreenshotSettings.DefaultOutputFolderRelativePath
                .Replace('/', Path.DirectorySeparatorChar);
        }

        return value;
    }
}
