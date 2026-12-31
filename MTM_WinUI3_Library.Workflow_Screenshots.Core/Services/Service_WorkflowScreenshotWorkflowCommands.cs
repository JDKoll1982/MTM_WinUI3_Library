using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Shared workflow management command layer used by the toolbar menu, the management window and
/// programmatic host callers. Every operation validates the target (path escape, linked folders,
/// unowned folders), acquires the per-output-root writer lock and rechecks the active session
/// state immediately before making any change.
/// </summary>
public sealed class Service_WorkflowScreenshotWorkflowCommands
{
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly Service_WorkflowScreenshotManifestStore _manifestStore;
    private readonly Service_WorkflowScreenshotWorkflowCatalog _catalog;
    private readonly TimeProvider _timeProvider;

    public Service_WorkflowScreenshotWorkflowCommands(
        Service_WorkflowScreenshotWorkspace? workspace = null,
        Service_WorkflowScreenshotManifestStore? manifestStore = null,
        Service_WorkflowScreenshotWorkflowCatalog? catalog = null,
        TimeProvider? timeProvider = null)
    {
        _workspace = workspace ?? new Service_WorkflowScreenshotWorkspace();
        _manifestStore = manifestStore ?? new Service_WorkflowScreenshotManifestStore();
        _catalog = catalog ?? new Service_WorkflowScreenshotWorkflowCatalog();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Model_WorkflowScreenshotWorkflowListResult List(string repoRoot, string? outputFolderRelativePath = null) =>
        _catalog.List(repoRoot, outputFolderRelativePath);

    public async Task<Model_WorkflowScreenshotManagementResult> DeleteAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error);
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out var nameError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidName", nameError);
        }

        if (isSessionActive?.Invoke() == true)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "SessionActive",
                "A capture or recording session is active. Stop it before managing workflows.");
        }

        IDisposable gate;
        try
        {
            gate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(
                repoRoot,
                outputFolderRelativePath,
                cancellationToken: cancellationToken);
        }
        catch (WorkflowScreenshotOutputLockedException ex)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("Busy", ex.Message);
        }

        using (gate)
        {
            // Recheck busy state at execution, after the lock is held.
            if (isSessionActive?.Invoke() == true)
            {
                return Model_WorkflowScreenshotManagementResult.Fail(
                    "SessionActive",
                    "A capture or recording session is active. Stop it before managing workflows.");
            }

            if (!TryResolveOwnedTarget(outputRoot, normalized, forDestructiveWrite: true, out var directory, out var targetError))
            {
                return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError);
            }

            try
            {
                Directory.Delete(directory, recursive: true);
                return Model_WorkflowScreenshotManagementResult.Ok(normalized);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("DeleteFailed", ex.Message);
            }
        }
    }

    public async Task<Model_WorkflowScreenshotManagementResult> RenameAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        string newName,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error);
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out var nameError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidName", nameError);
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(newName, out var normalizedNew, out var newNameError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidName", newNameError);
        }

        if (string.Equals(normalized, normalizedNew, StringComparison.Ordinal))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("SameName", "Choose a different workflow name.");
        }

        if (isSessionActive?.Invoke() == true)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "SessionActive",
                "A capture or recording session is active. Stop it before managing workflows.");
        }

        IDisposable gate;
        try
        {
            gate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(
                repoRoot,
                outputFolderRelativePath,
                cancellationToken: cancellationToken);
        }
        catch (WorkflowScreenshotOutputLockedException ex)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("Busy", ex.Message);
        }

        using (gate)
        {
            if (isSessionActive?.Invoke() == true)
            {
                return Model_WorkflowScreenshotManagementResult.Fail(
                    "SessionActive",
                    "A capture or recording session is active. Stop it before managing workflows.");
            }

            if (!TryResolveOwnedTarget(outputRoot, normalized, forDestructiveWrite: true, out var sourceDirectory, out var targetError))
            {
                return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError);
            }

            var destination = Path.Combine(outputRoot, normalizedNew);
            if (Directory.Exists(destination) || File.Exists(destination))
            {
                return Model_WorkflowScreenshotManagementResult.Fail(
                    "TargetExists",
                    $"A workflow named \"{normalizedNew}\" already exists.");
            }

            try
            {
                RenameWorkflowFiles(sourceDirectory, destination, normalized, normalizedNew);
                return Model_WorkflowScreenshotManagementResult.Ok(normalizedNew);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("RenameFailed", ex.Message);
            }
        }
    }

    public async Task<Model_WorkflowScreenshotManagementResult> EditDetailsAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        string? newName,
        string? notes,
        Enum_WorkflowScreenshotWorkflowCompletion? completion,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error);
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out var nameError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidName", nameError);
        }

        var effectiveName = normalized;
        if (!string.IsNullOrWhiteSpace(newName)
            && !string.Equals(newName.Trim(), normalized, StringComparison.Ordinal))
        {
            var rename = await RenameAsync(
                repoRoot,
                outputFolderRelativePath,
                normalized,
                newName.Trim(),
                isSessionActive,
                cancellationToken).ConfigureAwait(false);
            if (!rename.Success)
            {
                return rename;
            }

            effectiveName = rename.WorkflowName ?? newName.Trim();
        }

        if (isSessionActive?.Invoke() == true)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "SessionActive",
                "A capture or recording session is active. Stop it before managing workflows.");
        }

        IDisposable gate;
        try
        {
            gate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(
                repoRoot,
                outputFolderRelativePath,
                cancellationToken: cancellationToken);
        }
        catch (WorkflowScreenshotOutputLockedException ex)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("Busy", ex.Message);
        }

        using (gate)
        {
            if (!TryResolveOwnedTarget(outputRoot, effectiveName, forDestructiveWrite: false, out var directory, out var targetError))
            {
                return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError);
            }

            var manifestPath = Path.Combine(directory, Helper_WorkflowScreenshotName.GetManifestFileName(effectiveName));
            Model_WorkflowScreenshotManifest? manifest;
            try
            {
                manifest = _manifestStore.Load(manifestPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            }

            if (manifest is null)
            {
                return Model_WorkflowScreenshotManagementResult.Fail(
                    "ManifestMissing",
                    "This legacy workflow has no manifest, so its details cannot be edited.");
            }

            manifest.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (completion is { } newCompletion)
            {
                var now = _timeProvider.GetUtcNow();
                manifest.Completion = newCompletion;
                switch (newCompletion)
                {
                    case Enum_WorkflowScreenshotWorkflowCompletion.Completed:
                        manifest.WorkflowCompletedAtUtc ??= now;
                        break;
                    case Enum_WorkflowScreenshotWorkflowCompletion.InProgress:
                        manifest.WorkflowCompletedAtUtc = null;
                        manifest.EndedAtUtc = null;
                        break;
                    case Enum_WorkflowScreenshotWorkflowCompletion.Incomplete:
                        manifest.WorkflowCompletedAtUtc = null;
                        manifest.EndedAtUtc ??= now;
                        break;
                }
            }

            try
            {
                _manifestStore.Save(manifestPath, manifest);
                return Model_WorkflowScreenshotManagementResult.Ok(effectiveName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("SaveFailed", ex.Message);
            }
        }
    }

    /// <summary>Validates that a workflow can be resumed: owned screenshot workflow and no active session.</summary>
    public async Task<Model_WorkflowScreenshotManagementResult> ValidateResumeAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        var (result, directory) = await ValidateReadOperationAsync(
            repoRoot,
            outputFolderRelativePath,
            workflowName,
            isSessionActive,
            cancellationToken).ConfigureAwait(false);
        if (!result.Success || directory is null)
        {
            return result;
        }

        var manifestPath = Path.Combine(directory, Helper_WorkflowScreenshotName.GetManifestFileName(result.WorkflowName!));
        Model_WorkflowScreenshotManifest? manifest;
        try
        {
            manifest = _manifestStore.Load(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
        }

        if (manifest?.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "VideoResumeUnsupported",
                "Resume capture is available for screenshot workflows only.");
        }

        return Model_WorkflowScreenshotManagementResult.Ok(result.WorkflowName);
    }

    /// <summary>Validates an operation against an owned workflow without changing files.</summary>
    public async Task<(Model_WorkflowScreenshotManagementResult Result, string? Directory)> ValidateReadOperationAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return (Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error), null);
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out var nameError))
        {
            return (Model_WorkflowScreenshotManagementResult.Fail("InvalidName", nameError), null);
        }

        if (isSessionActive?.Invoke() == true)
        {
            return (Model_WorkflowScreenshotManagementResult.Fail(
                "SessionActive",
                "A capture or recording session is active. Stop it before managing workflows."), null);
        }

        IDisposable gate;
        try
        {
            gate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(
                repoRoot,
                outputFolderRelativePath,
                cancellationToken: cancellationToken);
        }
        catch (WorkflowScreenshotOutputLockedException ex)
        {
            return (Model_WorkflowScreenshotManagementResult.Fail("Busy", ex.Message), null);
        }

        using (gate)
        {
            if (!TryResolveOwnedTarget(outputRoot, normalized, forDestructiveWrite: false, out var directory, out var targetError))
            {
                return (Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError), null);
            }

            return (Model_WorkflowScreenshotManagementResult.Ok(normalized), directory);
        }
    }

    private bool TryGetOutputRoot(string repoRoot, string? outputFolderRelativePath, out string outputRoot, out string error)
    {
        outputRoot = string.Empty;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
        {
            error = "The repository root could not be resolved.";
            return false;
        }

        try
        {
            var relative = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath);
            outputRoot = Path.GetFullPath(Path.Combine(Path.GetFullPath(repoRoot), relative));
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = ex.Message;
            return false;
        }
    }

    private bool TryResolveOwnedTarget(
        string outputRoot,
        string normalizedName,
        bool forDestructiveWrite,
        out string directory,
        out string error)
    {
        directory = string.Empty;
        error = string.Empty;
        string candidate;
        try
        {
            var fullRoot = Path.GetFullPath(outputRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            candidate = Path.GetFullPath(Path.Combine(fullRoot, normalizedName));
            if (!candidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                error = "The workflow path escapes the output folder.";
                return false;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = ex.Message;
            return false;
        }

        if (!Directory.Exists(candidate))
        {
            error = File.Exists(candidate)
                ? "The workflow path is a file, not a workflow folder."
                : $"The workflow \"{normalizedName}\" was not found.";
            return false;
        }

        if (!Service_WorkflowScreenshotWorkflowCatalog.IsDirectChildWithoutLinks(outputRoot, candidate, out var safetyError))
        {
            error = $"Refused \"{normalizedName}\": {safetyError}";
            return false;
        }

        var manifestPath = Path.Combine(candidate, Helper_WorkflowScreenshotName.GetManifestFileName(normalizedName));
        if (File.Exists(manifestPath))
        {
            try
            {
                var manifest = _manifestStore.Load(manifestPath);
                if (manifest is not null
                    && !string.IsNullOrWhiteSpace(manifest.WorkflowName)
                    && !string.Equals(manifest.WorkflowName, normalizedName, StringComparison.Ordinal))
                {
                    error = $"Refused \"{normalizedName}\": the manifest belongs to workflow \"{manifest.WorkflowName}\".";
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                if (forDestructiveWrite)
                {
                    error = $"Refused \"{normalizedName}\": the manifest could not be read ({ex.Message}).";
                    return false;
                }
            }
        }
        else if (forDestructiveWrite)
        {
            // A folder without a manifest is an unowned destructive target.
            error = $"Refused \"{normalizedName}\": the folder has no workflow manifest.";
            return false;
        }

        directory = candidate;
        return true;
    }

    private void RenameWorkflowFiles(string sourceDirectory, string destinationDirectory, string oldName, string newName)
    {
        Directory.Move(sourceDirectory, destinationDirectory);

        var renames = new (string OldFile, string NewFile)[]
        {
            (Helper_WorkflowScreenshotName.GetManifestFileName(oldName), Helper_WorkflowScreenshotName.GetManifestFileName(newName)),
            (Helper_WorkflowScreenshotName.GetActivityLogFileName(oldName), Helper_WorkflowScreenshotName.GetActivityLogFileName(newName)),
            (Helper_WorkflowScreenshotName.GetControlsFileName(oldName), Helper_WorkflowScreenshotName.GetControlsFileName(newName)),
            (Helper_WorkflowScreenshotName.GetReviewSidecarFileName(oldName), Helper_WorkflowScreenshotName.GetReviewSidecarFileName(newName)),
            (Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(oldName), Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(newName)),
            (Helper_WorkflowScreenshotName.GetVideoFileName(oldName), Helper_WorkflowScreenshotName.GetVideoFileName(newName)),
        };
        foreach (var (oldFile, newFile) in renames)
        {
            var source = Path.Combine(destinationDirectory, oldFile);
            if (File.Exists(source))
            {
                File.Move(source, Path.Combine(destinationDirectory, newFile), overwrite: false);
            }
        }

        foreach (var folder in new[] { "raw", "annotated" })
        {
            var path = Path.Combine(destinationDirectory, folder);
            if (!Directory.Exists(path))
            {
                continue;
            }

            var prefix = oldName + "-";
            foreach (var file in Directory.EnumerateFiles(path, oldName + "-*", SearchOption.TopDirectoryOnly))
            {
                var fileName = Path.GetFileName(file);
                if (!fileName.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var renamed = newName + fileName[oldName.Length..];
                File.Move(file, Path.Combine(path, renamed), overwrite: false);
            }
        }

        var manifestPath = Path.Combine(destinationDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(newName));
        if (File.Exists(manifestPath))
        {
            var manifest = _manifestStore.Load(manifestPath);
            if (manifest is not null)
            {
                manifest.WorkflowName = newName;
                manifest.ActivityFileName = Helper_WorkflowScreenshotName.GetActivityLogFileName(newName);
                foreach (var step in manifest.Steps)
                {
                    step.FileName = RenameEmbeddedName(step.FileName, oldName, newName);
                }

                _manifestStore.Save(manifestPath, manifest);
            }
        }

        var activityPath = Path.Combine(destinationDirectory, Helper_WorkflowScreenshotName.GetActivityLogFileName(newName));
        if (File.Exists(activityPath))
        {
            try
            {
                var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
                    File.ReadAllText(activityPath),
                    WorkflowScreenshotJson.Options);
                if (activity is not null)
                {
                    activity.WorkflowName = newName;
                    WriteAtomic(activityPath, JsonSerializer.Serialize(activity, WorkflowScreenshotJson.Options));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Leave an unreadable activity log untouched; later cards harden rename recovery.
            }
        }

        var reviewPath = Path.Combine(destinationDirectory, Helper_WorkflowScreenshotName.GetReviewSidecarFileName(newName));
        if (File.Exists(reviewPath))
        {
            try
            {
                var sidecar = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
                    File.ReadAllText(reviewPath),
                    WorkflowScreenshotJson.Options);
                if (sidecar is not null)
                {
                    sidecar.WorkflowName = newName;
                    foreach (var frame in sidecar.Frames)
                    {
                        frame.Source = RenameEmbeddedName(frame.Source, oldName, newName);
                        frame.Output = string.IsNullOrEmpty(frame.Output) ? frame.Output : RenameEmbeddedName(frame.Output, oldName, newName);
                    }

                    WriteAtomic(reviewPath, JsonSerializer.Serialize(sidecar, WorkflowScreenshotJson.Options));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Leave an unreadable review sidecar untouched.
            }
        }

        var annotationPath = Path.Combine(destinationDirectory, Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(newName));
        if (File.Exists(annotationPath))
        {
            try
            {
                var spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
                    File.ReadAllText(annotationPath),
                    WorkflowScreenshotJson.Options);
                if (spec is not null)
                {
                    if (string.Equals(spec.Workflow, oldName, StringComparison.Ordinal))
                    {
                        spec.Workflow = newName;
                    }

                    foreach (var image in spec.Images)
                    {
                        image.Source = RenameEmbeddedName(image.Source, oldName, newName);
                        image.Output = string.IsNullOrEmpty(image.Output) ? image.Output : RenameEmbeddedName(image.Output, oldName, newName);
                    }

                    WriteAtomic(annotationPath, JsonSerializer.Serialize(spec, WorkflowScreenshotJson.Options));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Leave an unreadable annotation spec untouched.
            }
        }
    }

    private static string RenameEmbeddedName(string value, string oldName, string newName)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var fileName = Path.GetFileName(value);
        if (!fileName.StartsWith(oldName, StringComparison.Ordinal))
        {
            return value;
        }

        var directory = Path.GetDirectoryName(value);
        var renamed = newName + fileName[oldName.Length..];
        return string.IsNullOrEmpty(directory) ? renamed : Path.Combine(directory, renamed);
    }

    private static void WriteAtomic(string filePath, string content)
    {
        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, content);
            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup.
            }
        }
    }
}
