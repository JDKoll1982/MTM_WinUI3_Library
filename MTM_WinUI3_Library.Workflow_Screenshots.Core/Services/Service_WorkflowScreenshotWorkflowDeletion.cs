using System.Text;
using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Raised by the internal boundary hook to simulate the process dying mid-operation: no rollback
/// runs so the durable journal can be exercised by a later recovery pass.
/// </summary>
internal sealed class WorkflowScreenshotDeletionInterruptedException : Exception
{
    public WorkflowScreenshotDeletionInterruptedException(string boundary)
        : base($"The delete or start over was interrupted at {boundary}.")
    {
    }
}

/// <summary>
/// Shared scoped deletion engine for Delete and Start Over. The caller keeps the guards, the live
/// session check and the per-output-root writer lock; this engine validates the confirmed request
/// against the folder resolved under that lock, journals the operation, moves the owned folder to a
/// private holding folder on the same volume and only then retires or restores it.
/// </summary>
public sealed class Service_WorkflowScreenshotWorkflowDeletion
{
    internal const string JournalFileName = ".mtm-delete.journal.json";
    internal const string StagingFolderName = ".mtm-staging";

    private readonly TimeProvider _timeProvider;

    public Service_WorkflowScreenshotWorkflowDeletion(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    internal Action<string>? BoundaryHook { get; set; }

    /// <summary>
    /// Validates the confirmed request and resolves the owned workflow folder for a destructive
    /// action. Returns the folder to act on, or the refusal that leaves everything unchanged.
    /// </summary>
    public Model_WorkflowScreenshotDeletionResult ResolveTarget(
        string outputRoot,
        string requiredAction,
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? request,
        out string directory)
    {
        directory = string.Empty;
        if (!TryGetRoot(outputRoot, out var root, out var rootError))
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.InvalidOutputRootCode, rootError);
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out var nameError))
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.InvalidNameCode, nameError);
        }

        if (request is null || !request.Confirmed)
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.ConfirmationRequiredCode,
                "This action changes or removes a workflow folder. Confirm the exact workflow and folder first.");
        }

        var requestAction = NormalizeAction(request.Action);
        var expectedAction = NormalizeAction(requiredAction);
        if (requestAction is null || !string.Equals(requestAction, expectedAction, StringComparison.Ordinal))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.ConfirmationMismatchCode,
                $"The confirmed action \"{request.Action}\" does not match the requested action.");
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(request.WorkflowName, out var requestName, out _)
            || !string.Equals(requestName, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.ConfirmationMismatchCode,
                $"The confirmed workflow \"{request.WorkflowName}\" does not match \"{normalized}\".");
        }

        string candidate;
        try
        {
            candidate = Path.GetFullPath(Path.Combine(root, normalized))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.UnownedTargetCode, ex.Message);
        }

        if (!string.Equals(Path.GetDirectoryName(candidate), root, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(candidate), normalized, StringComparison.Ordinal))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.UnownedTargetCode,
                $"Refused \"{normalized}\": the workflow path escapes the output folder.");
        }

        if (!TryNormalizeFullPath(request.ExpectedFolderPath, out var expected))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.ConfirmationMismatchCode,
                "The confirmed folder path is not a valid folder path.");
        }

        if (!string.Equals(expected, candidate, StringComparison.OrdinalIgnoreCase))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.ConfirmationMismatchCode,
                $"The confirmed folder \"{request.ExpectedFolderPath}\" no longer matches the workflow folder \"{candidate}\".");
        }

        if (!Directory.Exists(candidate))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.TargetMissingCode,
                $"The workflow \"{normalized}\" folder no longer exists at \"{candidate}\".");
        }

        if (!Service_WorkflowScreenshotWorkflowCatalog.IsDirectChildWithoutLinks(root, candidate, out var safetyError))
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.UnownedTargetCode, $"Refused \"{normalized}\": {safetyError}");
        }

        if (HasLinkedPath(candidate, out var linkedPath))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.UnownedTargetCode,
                $"Refused \"{normalized}\": the workflow contains a linked path ({linkedPath}).");
        }

        var manifestPath = Path.Combine(candidate, Helper_WorkflowScreenshotName.GetManifestFileName(normalized));
        if (!File.Exists(manifestPath))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.UnownedTargetCode,
                $"Refused \"{normalized}\": the folder has no workflow manifest.");
        }

        try
        {
            var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath);
            if (manifest is not null
                && !string.IsNullOrWhiteSpace(manifest.WorkflowName)
                && !string.Equals(manifest.WorkflowName, normalized, StringComparison.Ordinal))
            {
                return Fail(
                    Model_WorkflowScreenshotDeletionResult.UnownedTargetCode,
                    $"Refused \"{normalized}\": the manifest belongs to workflow \"{manifest.WorkflowName}\".");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.UnownedTargetCode,
                $"Refused \"{normalized}\": the manifest could not be read ({ex.Message}).");
        }

        directory = candidate;
        return Model_WorkflowScreenshotDeletionResult.Ok();
    }

    private static Model_WorkflowScreenshotDeletionResult Fail(string code, string message) =>
        Model_WorkflowScreenshotDeletionResult.Failed(code, message);

    /// <summary>
    /// Writes the Planned journal and moves the owned folder into the private holding folder on
    /// the same volume. The visible workflow folder is never deleted in place.
    /// </summary>
    public Model_WorkflowScreenshotDeletionResult Stage(
        string outputRoot,
        string requiredAction,
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? request)
    {
        var resolved = ResolveTarget(outputRoot, requiredAction, workflowName, request, out var directory);
        if (!resolved.Success)
        {
            return resolved;
        }

        TryGetRoot(outputRoot, out var root, out _);
        Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out _);
        var operationId = Guid.NewGuid().ToString("N");
        var stagingRoot = Path.Combine(root, StagingFolderName);
        var holdingPath = Path.Combine(stagingRoot, operationId);
        var journalPath = Path.Combine(root, JournalFileName);
        var stage = new Model_WorkflowScreenshotDeletionStage(
            root,
            normalized,
            operationId,
            directory,
            holdingPath,
            journalPath);
        var journal = new Model_WorkflowScreenshotDeletionJournal
        {
            SchemaVersion = Model_WorkflowScreenshotDeletionJournal.CurrentSchemaVersion,
            OperationId = operationId,
            Action = NormalizeAction(requiredAction) ?? requiredAction,
            WorkflowName = normalized,
            OriginalFolderPath = directory,
            HoldingPath = holdingPath,
            Phase = Model_WorkflowScreenshotDeletionJournal.PlannedPhase,
            ReplacementPrepared = false,
            CreatedAtUtc = _timeProvider.GetUtcNow(),
        };

        var journalWritten = false;
        try
        {
            Boundary("before-journal");
            WriteJournal(journalPath, journal);
            journalWritten = true;
            Boundary("after-journal");

            Directory.CreateDirectory(stagingRoot);
            Boundary("before-stage");
            Directory.Move(directory, holdingPath);
            Boundary("after-stage");

            journal.Phase = Model_WorkflowScreenshotDeletionJournal.HeldPhase;
            WriteJournal(journalPath, journal);
            Boundary("after-held-journal");
            return Model_WorkflowScreenshotDeletionResult.Ok(stage);
        }
        catch (WorkflowScreenshotDeletionInterruptedException ex)
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.DeleteFailedCode, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (Directory.Exists(holdingPath) && !Directory.Exists(directory))
            {
                TryMoveDirectory(holdingPath, directory);
            }

            if (Directory.Exists(holdingPath))
            {
                return new Model_WorkflowScreenshotDeletionResult
                {
                    Success = false,
                    ErrorCode = Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                    ErrorMessage = $"The \"{normalized}\" workflow folder could not be staged or put back ({ex.Message}). The journal was kept; run recovery again.",
                    CleanupNotice = $"The \"{normalized}\" workflow folder remains at \"{holdingPath}\".",
                    LeftoverPath = holdingPath,
                };
            }

            TryRemoveEmptyDirectory(stagingRoot);
            if (journalWritten)
            {
                TryDeleteFile(journalPath);
            }

            return Fail(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"The \"{normalized}\" workflow folder could not be moved to the holding folder ({ex.Message}); nothing changed.");
        }
    }

    /// <summary>
    /// Records the replacement as prepared and removes the held previous take. A held copy that
    /// cannot be removed is reported honestly with its leftover location while the ready new take
    /// stays visible; the journal is kept so the next management action retries the removal.
    /// </summary>
    public Model_WorkflowScreenshotDeletionResult CommitReplacement(Model_WorkflowScreenshotDeletionStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var replacementManifestPath = Path.Combine(
            stage.OriginalFolderPath,
            Helper_WorkflowScreenshotName.GetManifestFileName(stage.WorkflowName));
        if (!Directory.Exists(stage.OriginalFolderPath) || !File.Exists(replacementManifestPath))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"The \"{stage.WorkflowName}\" replacement is not in place, so the held previous take was not removed.");
        }

        var journal = BuildPreparedJournal(stage, Model_WorkflowScreenshotDestructiveRequest.StartOverAction);

        try
        {
            Boundary("before-commit");
            WriteJournal(stage.JournalPath, journal);
        }
        catch (WorkflowScreenshotDeletionInterruptedException ex)
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.DeleteFailedCode, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"The replacement could not be recorded as prepared ({ex.Message}).");
        }

        try
        {
            Boundary("after-commit-journal");
            Boundary("before-remove-held");
            Directory.Delete(stage.HoldingPath, recursive: true);
            Boundary("after-remove-held");
        }
        catch (WorkflowScreenshotDeletionInterruptedException ex)
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                $"{ex.Message} The next management action finishes removing the held copy.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Model_WorkflowScreenshotDeletionResult.Cleanup(
                $"The previous \"{stage.WorkflowName}\" take could not be removed and is still held at \"{stage.HoldingPath}\": {ex.Message}",
                stage.HoldingPath);
        }

        ReduceStagingRoot(stage.OutputRoot);
        TryDeleteFile(stage.JournalPath);
        Boundary("after-cleanup");
        return Model_WorkflowScreenshotDeletionResult.Ok();
    }

    /// <summary>
    /// Removes any partial replacement and moves the held previous take back to its original
    /// folder. A restore that cannot finish keeps the journal and reports the leftover location.
    /// </summary>
    public Model_WorkflowScreenshotDeletionResult Restore(Model_WorkflowScreenshotDeletionStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        try
        {
            Boundary("before-restore");
            if (Directory.Exists(stage.OriginalFolderPath))
            {
                Directory.Delete(stage.OriginalFolderPath, recursive: true);
            }

            if (Directory.Exists(stage.HoldingPath))
            {
                Boundary("before-move-back");
                Directory.Move(stage.HoldingPath, stage.OriginalFolderPath);
                Boundary("after-move-back");
            }

            ReduceStagingRoot(stage.OutputRoot);
            TryDeleteFile(stage.JournalPath);
            Boundary("after-restore");
            return Model_WorkflowScreenshotDeletionResult.Ok();
        }
        catch (WorkflowScreenshotDeletionInterruptedException ex)
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.DeleteFailedCode, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Model_WorkflowScreenshotDeletionResult
            {
                Success = false,
                ErrorCode = Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                ErrorMessage = $"The \"{stage.WorkflowName}\" workflow could not be restored ({ex.Message}).",
                CleanupNotice = $"The previous \"{stage.WorkflowName}\" take is still held at \"{stage.HoldingPath}\": {ex.Message}",
                LeftoverPath = Directory.Exists(stage.HoldingPath) ? stage.HoldingPath : stage.OriginalFolderPath,
            };
        }
    }

    /// <summary>
    /// Deletes an owned workflow through the staged holding folder: journal, stage, remove the
    /// held copy and clear the journal. A failed move leaves nothing changed; a failed removal
    /// moves the held copy back and reports the cleanup failure honestly.
    /// </summary>
    public Model_WorkflowScreenshotDeletionResult Delete(
        string outputRoot,
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? request)
    {
        var staged = Stage(
            outputRoot,
            Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
            workflowName,
            request);
        if (!staged.Success)
        {
            return staged;
        }

        var stage = staged.Stage!;
        Exception? removalFailure = null;
        try
        {
            Boundary("before-remove-held");
            EnsureHeldCopyIsRemovable(stage.HoldingPath);
        }
        catch (WorkflowScreenshotDeletionInterruptedException ex)
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.DeleteFailedCode, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            removalFailure = ex;
        }

        // Mark the removal as committed before anything inside the held copy is deleted, so an
        // interruption mid-removal finishes the removal instead of putting a partial copy back.
        if (removalFailure is null)
        {
            try
            {
                WriteJournal(
                    stage.JournalPath,
                    BuildPreparedJournal(stage, Model_WorkflowScreenshotDestructiveRequest.DeleteAction));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                removalFailure = ex;
            }
        }

        var removalStarted = false;
        if (removalFailure is null)
        {
            try
            {
                removalStarted = true;
                Boundary("before-delete-held");
                Directory.Delete(stage.HoldingPath, recursive: true);
                Boundary("after-remove-held");
            }
            catch (WorkflowScreenshotDeletionInterruptedException ex)
            {
                return Fail(
                    Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                    $"{ex.Message} The next management action finishes removing the held copy.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                removalFailure = ex;
            }
        }

        if (removalFailure is not null)
        {
            var restored = Restore(stage);
            if (restored.Success)
            {
                var notice = removalStarted
                    ? $"The held copy of \"{stage.WorkflowName}\" could not be removed completely ({removalFailure.Message}); the remaining files were moved back to \"{stage.OriginalFolderPath}\"."
                    : $"The held copy of \"{stage.WorkflowName}\" could not be removed ({removalFailure.Message}); the workflow was restored unchanged at \"{stage.OriginalFolderPath}\".";
                return new Model_WorkflowScreenshotDeletionResult
                {
                    Success = false,
                    ErrorCode = Model_WorkflowScreenshotDeletionResult.CleanupFailedCode,
                    ErrorMessage = $"The \"{stage.WorkflowName}\" workflow could not be fully removed ({removalFailure.Message}), so it was moved back to \"{stage.OriginalFolderPath}\".",
                    CleanupNotice = notice,
                };
            }

            return new Model_WorkflowScreenshotDeletionResult
            {
                Success = false,
                ErrorCode = Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                ErrorMessage = $"The \"{stage.WorkflowName}\" workflow could not be removed ({removalFailure.Message}) and the restore could not finish ({restored.ErrorMessage}).",
                CleanupNotice = restored.CleanupNotice,
                LeftoverPath = restored.LeftoverPath,
            };
        }

        ReduceStagingRoot(stage.OutputRoot);
        TryDeleteFile(stage.JournalPath);
        Boundary("after-cleanup");
        return Model_WorkflowScreenshotDeletionResult.Ok();
    }

    private static void EnsureHeldCopyIsRemovable(string holdingPath)
    {
        foreach (var directory in Directory.EnumerateDirectories(holdingPath, "*", SearchOption.AllDirectories))
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReadOnly) != 0)
            {
                throw new UnauthorizedAccessException($"The folder \"{directory}\" is read-only.");
            }
        }

        foreach (var file in Directory.EnumerateFiles(holdingPath, "*", SearchOption.AllDirectories))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)
            {
                throw new UnauthorizedAccessException($"The file \"{file}\" is read-only.");
            }

            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
    }

    private Model_WorkflowScreenshotDeletionJournal BuildPreparedJournal(
        Model_WorkflowScreenshotDeletionStage stage,
        string action) => new()
        {
            SchemaVersion = Model_WorkflowScreenshotDeletionJournal.CurrentSchemaVersion,
            OperationId = stage.OperationId,
            Action = action,
            WorkflowName = stage.WorkflowName,
            OriginalFolderPath = stage.OriginalFolderPath,
            HoldingPath = stage.HoldingPath,
            Phase = Model_WorkflowScreenshotDeletionJournal.ReplacementPreparedPhase,
            ReplacementPrepared = true,
            CreatedAtUtc = _timeProvider.GetUtcNow(),
        };

    /// <summary>
    /// Recovers an interrupted delete or start over from its durable journal. Progress is derived
    /// from both the journal phase and the file system, so a crash between a move and a journal
    /// update still resolves and a second pass changes nothing.
    /// </summary>
    public Model_WorkflowScreenshotDeletionResult Recover(string outputRoot)
    {
        if (!TryGetRoot(outputRoot, out var root, out var rootError))
        {
            return Fail(Model_WorkflowScreenshotDeletionResult.InvalidOutputRootCode, rootError);
        }

        var journalPath = Path.Combine(root, JournalFileName);
        if (!File.Exists(journalPath))
        {
            return Model_WorkflowScreenshotDeletionResult.Ok();
        }

        Model_WorkflowScreenshotDeletionJournal? journal;
        try
        {
            journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotDeletionJournal>(
                File.ReadAllText(journalPath),
                WorkflowScreenshotJson.Options);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                $"The delete journal could not be read ({ex.Message}). It was kept as {JournalFileName}.");
        }

        if (!IsValidJournal(journal, root))
        {
            return Fail(
                Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                $"The delete journal is not a valid record for this output root. It was kept as {JournalFileName}.");
        }

        var original = journal!.OriginalFolderPath;
        var holding = journal.HoldingPath;
        var prepared = journal.ReplacementPrepared
            || string.Equals(journal.Phase, Model_WorkflowScreenshotDeletionJournal.ReplacementPreparedPhase, StringComparison.OrdinalIgnoreCase);
        var originalExists = Directory.Exists(original);
        var holdingExists = Directory.Exists(holding);
        try
        {
            if (prepared)
            {
                // The replacement was ready: finish removing the held copy and clear the journal.
                if (holdingExists)
                {
                    Directory.Delete(holding, recursive: true);
                }
            }
            else if (holdingExists && originalExists)
            {
                // Preparation never completed: drop the partial replacement and restore the previous take.
                Directory.Delete(original, recursive: true);
                Directory.Move(holding, original);
            }
            else if (holdingExists)
            {
                Directory.Move(holding, original);
            }

            // Otherwise neither a held take nor a pending replacement remains: the journal is stale.
            ReduceStagingRoot(root);
            File.Delete(journalPath);
            return Model_WorkflowScreenshotDeletionResult.Ok();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Model_WorkflowScreenshotDeletionResult
            {
                Success = false,
                ErrorCode = Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                ErrorMessage = $"Recovery of workflow \"{journal.WorkflowName}\" could not finish ({ex.Message}). The journal was kept; run recovery again.",
                CleanupNotice = $"Held data for \"{journal.WorkflowName}\" remains at \"{holding}\": {ex.Message}",
                LeftoverPath = Directory.Exists(holding) ? holding : original,
            };
        }
    }

    /// <summary>True when a durable delete journal file exists under the output root.</summary>
    public bool HasPendingJournal(string outputRoot)
    {
        if (!TryGetRoot(outputRoot, out var root, out _))
        {
            return false;
        }

        return File.Exists(Path.Combine(root, JournalFileName));
    }

    private static bool IsValidJournal(Model_WorkflowScreenshotDeletionJournal? journal, string root)
    {
        if (journal is null
            || journal.SchemaVersion != Model_WorkflowScreenshotDeletionJournal.CurrentSchemaVersion
            || NormalizeAction(journal.Action) is null
            || !Helper_WorkflowScreenshotName.TryNormalize(journal.WorkflowName, out var workflowName, out _)
            || !string.Equals(workflowName, journal.WorkflowName, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(journal.OperationId)
            || string.IsNullOrWhiteSpace(journal.OriginalFolderPath)
            || string.IsNullOrWhiteSpace(journal.HoldingPath))
        {
            return false;
        }

        if (!TryNormalizeFullPath(journal.OriginalFolderPath, out var original)
            || !string.Equals(Path.GetDirectoryName(original), root, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(original), journal.WorkflowName, StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryNormalizeFullPath(journal.HoldingPath, out var holding)
            || !string.Equals(Path.GetDirectoryName(holding), Path.Combine(root, StagingFolderName), StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(holding), journal.OperationId, StringComparison.Ordinal))
        {
            return false;
        }

        return string.Equals(journal.Phase, Model_WorkflowScreenshotDeletionJournal.PlannedPhase, StringComparison.OrdinalIgnoreCase)
            || string.Equals(journal.Phase, Model_WorkflowScreenshotDeletionJournal.HeldPhase, StringComparison.OrdinalIgnoreCase)
            || string.Equals(journal.Phase, Model_WorkflowScreenshotDeletionJournal.ReplacementPreparedPhase, StringComparison.OrdinalIgnoreCase);
    }

    private void Boundary(string name) => BoundaryHook?.Invoke(name);

    private static string? NormalizeAction(string? action)
    {
        var value = (action ?? string.Empty).Trim();
        if (string.Equals(value, Model_WorkflowScreenshotDestructiveRequest.DeleteAction, StringComparison.OrdinalIgnoreCase))
        {
            return Model_WorkflowScreenshotDestructiveRequest.DeleteAction;
        }

        if (string.Equals(value, Model_WorkflowScreenshotDestructiveRequest.StartOverAction, StringComparison.OrdinalIgnoreCase))
        {
            return Model_WorkflowScreenshotDestructiveRequest.StartOverAction;
        }

        return null;
    }

    private static bool TryGetRoot(string outputRoot, out string root, out string error)
    {
        root = string.Empty;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(outputRoot))
        {
            error = "The output root could not be resolved.";
            return false;
        }

        try
        {
            root = Path.GetFullPath(outputRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool TryNormalizeFullPath(string? path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            normalized = Path.GetFullPath(path.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static void WriteJournal(string journalPath, Model_WorkflowScreenshotDeletionJournal journal)
    {
        var json = JsonSerializer.Serialize(journal, WorkflowScreenshotJson.Options);
        var tempPath = journalPath + "." + journal.OperationId + ".tmp";
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, journalPath, overwrite: true);
        }
        finally
        {
            TryDeleteFile(tempPath);
        }
    }

    private static void ReduceStagingRoot(string outputRoot) =>
        TryRemoveEmptyDirectory(Path.Combine(outputRoot, StagingFolderName));

    private static void TryRemoveEmptyDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory, recursive: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty holding root that cannot be removed is retried by the next operation.
        }
    }

    private static void TryMoveDirectory(string source, string destination)
    {
        try
        {
            if (Directory.Exists(source) && !Directory.Exists(destination))
            {
                Directory.Move(source, destination);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The journal keeps the operation recoverable when the move back fails.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup; the durable journal remains recoverable.
        }
    }

    private static bool HasLinkedPath(string directory, out string linkedPath)
    {
        linkedPath = string.Empty;
        try
        {
            var pending = new Stack<string>();
            pending.Push(directory);
            while (pending.Count > 0)
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(pending.Pop()))
                {
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        linkedPath = Path.GetRelativePath(directory, entry);
                        return true;
                    }

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        pending.Push(entry);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            linkedPath = ex.Message;
            return true;
        }

        return false;
    }
}
