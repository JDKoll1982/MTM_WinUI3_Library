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
            Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(workflowName)),
            Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetActivityLogFileName(workflowName)))
        {
            VideoFilePath = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetVideoFileName(workflowName)),
            ControlsFilePath = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetControlsFileName(workflowName)),
        };
    }

    /// <summary>
    /// Returns the paths for the chosen capture mode. Video workflows have no PNG folders, so
    /// <see cref="Model_WorkflowScreenshotWorkflowPaths.RawDirectory"/> and
    /// <see cref="Model_WorkflowScreenshotWorkflowPaths.AnnotatedDirectory"/> stay empty.
    /// </summary>
    public Model_WorkflowScreenshotWorkflowPaths GetPathsForMode(
        string repoRoot,
        string workflowName,
        Enum_WorkflowScreenshotCaptureMode captureMode,
        string? outputFolderRelativePath = null)
    {
        var paths = GetPaths(repoRoot, workflowName, outputFolderRelativePath);
        return captureMode == Enum_WorkflowScreenshotCaptureMode.Video
            ? paths with { RawDirectory = string.Empty, AnnotatedDirectory = string.Empty }
            : paths;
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

    /// <summary>
    /// Returns the requested name when unused, or the next free " - Take N" name when it is taken.
    /// </summary>
    public string? SuggestAvailableWorkflowName(
        string repoRoot,
        string? requestedWorkflowName,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        return Helper_WorkflowScreenshotName.TryGetAvailableTakeName(
            requestedWorkflowName,
            name => WorkflowExists(repoRoot, name, outputFolderRelativePath),
            out var candidate)
            ? candidate
            : null;
    }

    /// <summary>
    /// Repairs the raw folder for a workflow being opened: interrupted temporary files are removed
    /// and raw PNGs absent from the manifest are preserved under <c>raw/unmatched</c>.
    /// </summary>
    public Model_WorkflowScreenshotReconcileResult ReconcileRawFiles(
        string repoRoot,
        string workflowName,
        string? outputFolderRelativePath = null)
    {
        var paths = GetPaths(repoRoot, workflowName, outputFolderRelativePath);
        return ReconcileRawFilesInDirectory(paths.WorkflowDirectory);
    }

    /// <summary>
    /// Repairs the raw folder for an already-resolved workflow directory.
    /// </summary>
    public Model_WorkflowScreenshotReconcileResult ReconcileRawFilesInDirectory(string workflowDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowDirectory);
        var fullDirectory = Path.GetFullPath(workflowDirectory);
        var rawDirectory = Path.Combine(fullDirectory, "raw");
        if (!Directory.Exists(rawDirectory))
        {
            return new Model_WorkflowScreenshotReconcileResult(0, 0, []);
        }

        var removedTemp = 0;
        foreach (var tempFile in Directory.GetFiles(rawDirectory, "*.tmp", SearchOption.TopDirectoryOnly))
        {
            try
            {
                File.Delete(tempFile);
                removedTemp++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A locked temporary file is left for the next reconciliation attempt.
            }
        }

        var workflowName = Path.GetFileName(fullDirectory.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar));
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(
            Path.Combine(fullDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(workflowName)));
        var listed = new HashSet<string>(
            manifest?.Steps.Select(step => step.FileName) ?? [],
            StringComparer.OrdinalIgnoreCase);
        var missing = manifest?.Steps
            .Select(step => step.FileName)
            .Where(fileName => !File.Exists(Path.Combine(rawDirectory, fileName)))
            .ToList() ?? [];

        var unmatchedDirectory = Path.Combine(rawDirectory, "unmatched");
        var moved = 0;
        foreach (var rawFile in Directory.GetFiles(rawDirectory, "*.png", SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(rawFile);
            if (listed.Contains(fileName))
            {
                continue;
            }

            try
            {
                Directory.CreateDirectory(unmatchedDirectory);
                var destination = Path.Combine(unmatchedDirectory, fileName);
                if (File.Exists(destination))
                {
                    var stem = Path.GetFileNameWithoutExtension(fileName);
                    var extension = Path.GetExtension(fileName);
                    destination = Path.Combine(
                        unmatchedDirectory,
                        $"{stem}-{Guid.NewGuid():N}{extension}");
                }

                File.Move(rawFile, destination);
                moved++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Leave a locked unmatched file in place rather than risking data loss.
            }
        }

        return new Model_WorkflowScreenshotReconcileResult(removedTemp, moved, missing);
    }
}
