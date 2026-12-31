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
    private readonly Service_WorkflowScreenshotWorkflowRename _rename;
    private readonly Service_WorkflowScreenshotWorkflowStepEditor _stepEditor;
    private readonly Service_WorkflowScreenshotWorkflowDeletion _deletion;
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
        _rename = new Service_WorkflowScreenshotWorkflowRename(_timeProvider);
        _stepEditor = new Service_WorkflowScreenshotWorkflowStepEditor(_timeProvider);
        _deletion = new Service_WorkflowScreenshotWorkflowDeletion(_timeProvider);
    }

    internal Action<string>? RenameBoundaryHook
    {
        get => _rename.BoundaryHook;
        set => _rename.BoundaryHook = value;
    }

    internal Action<string>? StepEditBoundaryHook
    {
        get => _stepEditor.BoundaryHook;
        set => _stepEditor.BoundaryHook = value;
    }

    internal Action<string>? DeletionBoundaryHook
    {
        get => _deletion.BoundaryHook;
        set => _deletion.BoundaryHook = value;
    }

    public Model_WorkflowScreenshotWorkflowListResult List(string repoRoot, string? outputFolderRelativePath = null)
    {
        RecoverPendingDeleteBestEffort(repoRoot, outputFolderRelativePath);
        return _catalog.List(repoRoot, outputFolderRelativePath);
    }

    /// <summary>
    /// Rolls back or finishes a pending delete journal left behind by an interrupted operation on
    /// this output folder, under the same writer lock and session check as every other command.
    /// </summary>
    public async Task<Model_WorkflowScreenshotManagementResult> RecoverPendingDeleteAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error);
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

            var recovered = _deletion.Recover(outputRoot);
            return recovered.Success
                ? Model_WorkflowScreenshotManagementResult.Ok()
                : MapDeletionResult(recovered);
        }
    }

    private void RecoverPendingDeleteBestEffort(string repoRoot, string? outputFolderRelativePath)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out _))
        {
            return;
        }

        if (!_deletion.HasPendingJournal(outputRoot))
        {
            return;
        }

        if (!Service_WorkflowScreenshotOutputLock.TryAcquire(repoRoot, outputFolderRelativePath, out var gate))
        {
            return;
        }

        using (gate)
        {
            _deletion.Recover(outputRoot);
        }
    }

    public async Task<Model_WorkflowScreenshotManagementResult> DeleteAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? confirmation,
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

            var recovery = _deletion.Recover(outputRoot);
            if (!recovery.Success)
            {
                return MapDeletionResult(recovery);
            }

            var deleted = _deletion.Delete(outputRoot, normalized, confirmation);
            return deleted.Success
                ? Model_WorkflowScreenshotManagementResult.Ok(normalized)
                : MapDeletionResult(deleted);
        }
    }

    private static Model_WorkflowScreenshotManagementResult MapDeletionResult(
        Model_WorkflowScreenshotDeletionResult result) =>
        Model_WorkflowScreenshotManagementResult.Fail(
            result.ErrorCode,
            result.ErrorMessage,
            result.CleanupNotice,
            result.LeftoverPath);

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

            var deletionRecovery = _deletion.Recover(outputRoot);
            if (!deletionRecovery.Success)
            {
                return MapDeletionResult(deletionRecovery);
            }

            var recovery = _rename.Recover(outputRoot);
            if (!recovery.Success)
            {
                return recovery;
            }

            var stepRecovery = _stepEditor.Recover(outputRoot);
            if (!stepRecovery.Success)
            {
                return stepRecovery;
            }

            if (!TryResolveOwnedTarget(outputRoot, normalized, forDestructiveWrite: true, out var sourceDirectory, out var targetError))
            {
                return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError);
            }

            return _rename.Rename(outputRoot, sourceDirectory, normalized, normalizedNew);
        }
    }

    /// <summary>
    /// Rolls back a rename journal left behind by an interrupted operation on this output folder,
    /// under the same writer lock and session check as every other management command.
    /// </summary>
    public async Task<Model_WorkflowScreenshotManagementResult> RecoverPendingRenameAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error);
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

            return _rename.Recover(outputRoot);
        }
    }

    /// <summary>Lists the screenshot steps of an owned workflow in manifest order.</summary>
    public async Task<Model_WorkflowScreenshotStepListResult> ListStepsAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        var validation = await ValidateReadOperationAsync(
            repoRoot,
            outputFolderRelativePath,
            workflowName,
            isSessionActive,
            cancellationToken).ConfigureAwait(false);
        if (!validation.Result.Success || validation.Directory is null)
        {
            return Model_WorkflowScreenshotStepListResult.Fail(
                validation.Result.ErrorCode,
                validation.Result.ErrorMessage);
        }

        return _stepEditor.List(validation.Directory, validation.Result.WorkflowName!);
    }

    /// <summary>Applies one step edit request to an owned screenshot workflow under the writer lock.</summary>
    /// <summary>
    /// Rolls back a pending step edit journal left behind by an interrupted operation on this
    /// output folder, under the same writer lock and session check as every other command.
    /// </summary>
    public async Task<Model_WorkflowScreenshotManagementResult> RecoverPendingStepEditAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetOutputRoot(repoRoot, outputFolderRelativePath, out var outputRoot, out var error))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", error);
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

            return _stepEditor.Recover(outputRoot);
        }
    }

    public async Task<Model_WorkflowScreenshotManagementResult> EditStepsAsync(
        string repoRoot,
        string? outputFolderRelativePath,
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request,
        Func<bool>? isSessionActive,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditInvalidMap",
                "A step edit request is required.");
        }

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
            if (isSessionActive?.Invoke() == true)
            {
                return Model_WorkflowScreenshotManagementResult.Fail(
                    "SessionActive",
                    "A capture or recording session is active. Stop it before managing workflows.");
            }

            var deleteRecovery = _deletion.Recover(outputRoot);
            if (!deleteRecovery.Success)
            {
                return MapDeletionResult(deleteRecovery);
            }

            var renameRecovery = _rename.Recover(outputRoot);
            if (!renameRecovery.Success)
            {
                return renameRecovery;
            }

            var stepRecovery = _stepEditor.Recover(outputRoot);
            if (!stepRecovery.Success)
            {
                return stepRecovery;
            }

            if (!TryResolveOwnedTarget(outputRoot, normalized, forDestructiveWrite: true, out var directory, out var targetError))
            {
                return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError);
            }

            return _stepEditor.Edit(outputRoot, directory, normalized, request);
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

        var normalizedNew = normalized;
        if (!string.IsNullOrWhiteSpace(newName)
            && !Helper_WorkflowScreenshotName.TryNormalize(newName, out normalizedNew, out var newNameError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidName", newNameError);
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

            var deletionRecovery = _deletion.Recover(outputRoot);
            if (!deletionRecovery.Success)
            {
                return MapDeletionResult(deletionRecovery);
            }

            var renameRecovery = _rename.Recover(outputRoot);
            if (!renameRecovery.Success)
            {
                return renameRecovery;
            }

            var stepRecovery = _stepEditor.Recover(outputRoot);
            if (!stepRecovery.Success)
            {
                return stepRecovery;
            }

            if (!TryResolveOwnedTarget(outputRoot, normalized, forDestructiveWrite: false, out var directory, out var targetError))
            {
                return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", targetError);
            }

            var effectiveName = normalized;
            var manifestPath = Path.Combine(directory, Helper_WorkflowScreenshotName.GetManifestFileName(effectiveName));
            if (!TryLoadDetailsManifest(manifestPath, out var manifest, out var loadFailure))
            {
                return loadFailure;
            }

            if (!string.Equals(normalizedNew, normalized, StringComparison.Ordinal))
            {
                var rename = _rename.Rename(outputRoot, directory, normalized, normalizedNew);
                if (!rename.Success)
                {
                    return rename;
                }

                effectiveName = rename.WorkflowName ?? normalizedNew;
                if (!TryResolveOwnedTarget(outputRoot, effectiveName, forDestructiveWrite: false, out var renamedDirectory, out var renamedError))
                {
                    return Model_WorkflowScreenshotManagementResult.Fail("UnownedTarget", renamedError);
                }

                directory = renamedDirectory;
                manifestPath = Path.Combine(directory, Helper_WorkflowScreenshotName.GetManifestFileName(effectiveName));
                if (!TryLoadDetailsManifest(manifestPath, out manifest, out loadFailure))
                {
                    return loadFailure;
                }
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
                        manifest.EndedAtUtc ??= now;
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

        if (manifest is null)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "ManifestMissing",
                $"The workflow \"{result.WorkflowName}\" has no manifest.");
        }

        if (manifest.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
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
            var recovery = _deletion.Recover(outputRoot);
            if (!recovery.Success)
            {
                return (MapDeletionResult(recovery), null);
            }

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

    private bool TryLoadDetailsManifest(
        string manifestPath,
        out Model_WorkflowScreenshotManifest manifest,
        out Model_WorkflowScreenshotManagementResult failure)
    {
        manifest = null!;
        failure = Model_WorkflowScreenshotManagementResult.Ok();
        Model_WorkflowScreenshotManifest? loaded;
        try
        {
            loaded = _manifestStore.Load(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            return false;
        }

        if (loaded is null)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "ManifestMissing",
                "This legacy workflow has no manifest, so its details cannot be edited.");
            return false;
        }

        manifest = loaded;
        return true;
    }
}
