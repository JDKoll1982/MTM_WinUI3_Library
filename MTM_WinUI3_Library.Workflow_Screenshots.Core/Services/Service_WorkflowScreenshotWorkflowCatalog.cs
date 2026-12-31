using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Safe, read-only discovery of workflow folders under the resolved output root. Folders are
/// listed sorted by name; linked or escaping folders are skipped with diagnostics, and malformed
/// manifests are reported visibly without hiding the workflow.
/// </summary>
public sealed class Service_WorkflowScreenshotWorkflowCatalog
{
    public Model_WorkflowScreenshotWorkflowListResult List(string repoRoot, string? outputFolderRelativePath = null)
    {
        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
        {
            return new Model_WorkflowScreenshotWorkflowListResult
            {
                Diagnostics = ["The repository root could not be resolved, so workflows cannot be listed."],
            };
        }

        var diagnostics = new List<string>();
        string outputRoot;
        try
        {
            var relative = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath);
            outputRoot = Path.GetFullPath(Path.Combine(Path.GetFullPath(repoRoot), relative));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new Model_WorkflowScreenshotWorkflowListResult
            {
                Diagnostics = [$"The output folder path is invalid: {ex.Message}"],
            };
        }

        if (!Directory.Exists(outputRoot))
        {
            if (File.Exists(outputRoot))
            {
                diagnostics.Add($"The output folder path is a file, not a folder: {outputRoot}");
            }

            return new Model_WorkflowScreenshotWorkflowListResult { Diagnostics = diagnostics };
        }

        List<string> directories;
        try
        {
            directories = Directory.EnumerateDirectories(outputRoot).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Model_WorkflowScreenshotWorkflowListResult
            {
                Diagnostics = [$"The output folder could not be read: {ex.Message}"],
            };
        }

        var summaries = new List<Model_WorkflowScreenshotWorkflowSummary>();
        foreach (var directory in directories)
        {
            var folderName = Path.GetFileName(directory);
            if (string.Equals(
                folderName,
                Service_WorkflowScreenshotWorkflowDeletion.StagingFolderName,
                StringComparison.OrdinalIgnoreCase))
            {
                // The private holding folder is library data, never a workflow or a diagnostic.
                continue;
            }

            if (!Helper_WorkflowScreenshotName.TryNormalize(folderName, out var normalized, out var nameError))
            {
                diagnostics.Add($"Skipped folder \"{folderName}\": {nameError}");
                continue;
            }

            if (!IsDirectChildWithoutLinks(outputRoot, directory, out var safetyError))
            {
                diagnostics.Add($"Skipped folder \"{folderName}\": {safetyError}");
                continue;
            }

            summaries.Add(ReadSummary(directory, normalized, diagnostics));
        }

        return new Model_WorkflowScreenshotWorkflowListResult
        {
            Workflows = summaries
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Name, StringComparer.Ordinal)
                .ToList(),
            Diagnostics = diagnostics,
        };
    }

    public static bool IsDirectChildWithoutLinks(string outputRoot, string directory, out string error)
    {
        error = string.Empty;
        var fullRoot = Path.GetFullPath(outputRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullDirectory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var parent = Path.GetDirectoryName(fullDirectory);
        if (parent is null || !string.Equals(parent, fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            error = "the folder is not a direct child of the output root.";
            return false;
        }

        try
        {
            var attributes = File.GetAttributes(fullDirectory);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                error = "linked folders are not followed.";
                return false;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"the folder could not be inspected: {ex.Message}";
            return false;
        }

        return true;
    }

    private static Model_WorkflowScreenshotWorkflowSummary ReadSummary(
        string directory,
        string normalizedName,
        List<string> diagnostics)
    {
        var manifestPath = Path.Combine(directory, Helper_WorkflowScreenshotName.GetManifestFileName(normalizedName));
        Model_WorkflowScreenshotManifest? manifest = null;
        var hasManifest = File.Exists(manifestPath);
        var localDiagnostics = new List<string>();
        DateTimeOffset? lastFileWrite = null;

        if (hasManifest)
        {
            try
            {
                var info = new FileInfo(manifestPath);
                lastFileWrite = info.LastWriteTimeUtc;
                manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath);
                if (manifest is null)
                {
                    localDiagnostics.Add("The manifest is empty.");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                localDiagnostics.Add($"The manifest could not be read: {ex.Message}");
            }
        }
        else
        {
            localDiagnostics.Add("No manifest file was found; the workflow is shown as a legacy run.");
        }

        if (manifest is not null)
        {
            if (!string.Equals(manifest.WorkflowName, normalizedName, StringComparison.Ordinal))
            {
                localDiagnostics.Add(
                    $"The manifest workflowName \"{manifest.WorkflowName}\" does not match the folder name.");
            }

            if (manifest.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video && manifest.Video is null)
            {
                localDiagnostics.Add("The video manifest has no video metadata.");
            }
        }

        diagnostics.AddRange(localDiagnostics.Select(message => $"{normalizedName}: {message}"));
        var isLegacy = manifest is null
            || manifest.SchemaVersion <= Model_WorkflowScreenshotManifest.LegacySchemaVersion;
        var lastActivity = manifest is null
            ? lastFileWrite
            : MaxTimestamp(manifest.EndedAtUtc, manifest.WorkflowCompletedAtUtc, manifest.StartedAtUtc, manifest);
        var mode = manifest?.CaptureMode ?? Enum_WorkflowScreenshotCaptureMode.Screenshots;

        return new Model_WorkflowScreenshotWorkflowSummary
        {
            Name = normalizedName,
            DirectoryPath = directory,
            CaptureMode = mode,
            Completion = manifest?.Completion ?? Enum_WorkflowScreenshotWorkflowCompletion.Incomplete,
            StepCount = manifest?.Steps.Count ?? 0,
            VideoCount = manifest?.Video is not null ? 1 : 0,
            LastActivityUtc = lastActivity,
            Notes = manifest?.Notes,
            IsLegacy = isLegacy,
            ManifestFileName = Helper_WorkflowScreenshotName.GetManifestFileName(normalizedName),
            ActivityFileName = Helper_WorkflowScreenshotName.GetActivityLogFileName(normalizedName),
            ControlsFileName = Helper_WorkflowScreenshotName.GetControlsFileName(normalizedName),
            ReviewFileName = Helper_WorkflowScreenshotName.GetReviewSidecarFileName(normalizedName),
            AnnotationFileName = Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(normalizedName),
            VideoFileName = mode == Enum_WorkflowScreenshotCaptureMode.Video
                ? Helper_WorkflowScreenshotName.GetVideoFileName(normalizedName)
                : string.Empty,
            HasManifest = hasManifest,
            Diagnostics = localDiagnostics,
        };
    }

    private static DateTimeOffset? MaxTimestamp(
        DateTimeOffset? endedAtUtc,
        DateTimeOffset? completedAtUtc,
        DateTimeOffset startedAtUtc,
        Model_WorkflowScreenshotManifest manifest)
    {
        var candidates = new List<DateTimeOffset> { startedAtUtc };
        if (endedAtUtc is { } ended)
        {
            candidates.Add(ended);
        }

        if (completedAtUtc is { } completed)
        {
            candidates.Add(completed);
        }

        var lastCapture = manifest.Steps
            .Where(step => step.CapturedAtUtc != default)
            .Select(step => step.CapturedAtUtc)
            .DefaultIfEmpty()
            .Max();
        if (lastCapture != default)
        {
            candidates.Add(lastCapture);
        }

        if (manifest.Video?.EndedAtUtc is { } videoEnded)
        {
            candidates.Add(videoEnded);
        }

        return candidates.Max();
    }
}
