using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Raised by the internal boundary hook to simulate the process dying mid-edit: rollback is
/// skipped so the durable journal can be exercised by a later recovery pass.
/// </summary>
internal sealed class WorkflowScreenshotStepEditInterruptedException : Exception
{
    public WorkflowScreenshotStepEditInterruptedException(string boundary)
        : base($"The step edit was interrupted at {boundary}.")
    {
    }
}

/// <summary>
/// Lists and edits screenshot workflow steps. The command layer keeps the guards, the session
/// check and the per-output-root writer lock; this engine lists the manifest steps, validates the
/// renumber map, writes a durable journal, stages raw and annotated moves through temporary names,
/// rewrites only structured metadata fields, validates the staged result, commits by removing the
/// journal, rolls back on failure and recovers an interrupted journal.
/// </summary>
public sealed class Service_WorkflowScreenshotWorkflowStepEditor
{
    internal const string JournalFileName = ".mtm-step-edit.journal.json";
    private const string TempPrefix = ".mtm-step-";
    private const int DefaultPadding = 3;

    private static readonly JsonDocumentOptions s_documentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Service_WorkflowScreenshotManifestStore _manifestStore;
    private readonly TimeProvider _timeProvider;

    public Service_WorkflowScreenshotWorkflowStepEditor(TimeProvider? timeProvider = null)
    {
        _manifestStore = new Service_WorkflowScreenshotManifestStore();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    internal Action<string>? BoundaryHook { get; set; }

    /// <summary>Reads the screenshot steps of an owned workflow folder in manifest order.</summary>
    public Model_WorkflowScreenshotStepListResult List(string workflowDirectory, string workflowName)
    {
        if (!TryLoadScreenshotManifest(workflowDirectory, workflowName, out var manifest, out var failure))
        {
            return Model_WorkflowScreenshotStepListResult.Fail(failure.ErrorCode, failure.ErrorMessage);
        }

        var rows = manifest!.Steps
            .Select(step => new Model_WorkflowScreenshotStepListRow
            {
                StepNumber = step.StepNumber,
                FileName = step.FileName,
                StepName = step.StepName,
                Trigger = step.Trigger,
                CapturedAtUtc = step.CapturedAtUtc,
            })
            .ToList();
        return Model_WorkflowScreenshotStepListResult.Ok(workflowName, rows);
    }

    public Model_WorkflowScreenshotManagementResult Edit(
        string outputRoot,
        string workflowDirectory,
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request)
    {
        if (request is null)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditInvalidMap",
                "A step edit request is required.");
        }

        if (!TryGetRoot(outputRoot, out var root, out var rootError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", rootError);
        }

        if (!TryLoadScreenshotManifest(workflowDirectory, workflowName, out var manifest, out var loadFailure))
        {
            return loadFailure;
        }

        var operation = NormalizeOperation(request.Operation);
        if (operation is null)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepOperationUnknown",
                $"The step operation \"{request.Operation}\" is not recognized. Use Rename, MoveUp, MoveDown or Delete.");
        }

        if (string.Equals(operation, Model_WorkflowScreenshotStepEditRequest.RenameOperation, StringComparison.Ordinal))
        {
            if (!TryBuildRenamePlan(root, workflowDirectory, workflowName, manifest!, request, out var renamePlan, out var renameFailure))
            {
                return renameFailure;
            }

            return ExecutePlan(root, workflowDirectory, workflowName, renamePlan!);
        }

        if (!TryBuildStructuralPlan(workflowDirectory, workflowName, manifest!, operation, request, out var plan, out var planFailure))
        {
            return planFailure;
        }

        return ExecutePlan(root, workflowDirectory, workflowName, plan!);
    }

    /// <summary>
    /// Rolls back a pending step edit journal in this output root. Derives progress from the file
    /// system, so a second pass after a completed recovery changes nothing.
    /// </summary>
    public Model_WorkflowScreenshotManagementResult Recover(string outputRoot)
    {
        if (!TryGetRoot(outputRoot, out var root, out var rootError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", rootError);
        }

        var journalPath = Path.Combine(root, JournalFileName);
        if (!File.Exists(journalPath))
        {
            SweepOrphanTemps(root);
            return Model_WorkflowScreenshotManagementResult.Ok();
        }

        Model_WorkflowScreenshotStepEditJournal? journal;
        try
        {
            journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotStepEditJournal>(
                File.ReadAllText(journalPath),
                WorkflowScreenshotJson.Options);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditRecoveryRequired",
                $"The step edit journal could not be read ({ex.Message}). It was kept as {JournalFileName}.");
        }

        if (journal is null
            || journal.SchemaVersion != Model_WorkflowScreenshotStepEditJournal.CurrentSchemaVersion
            || string.IsNullOrWhiteSpace(journal.WorkflowName)
            || journal.Entries is null
            || journal.Rewrites is null
            || !(string.Equals(journal.Phase, Model_WorkflowScreenshotStepEditJournal.PlannedPhase, StringComparison.OrdinalIgnoreCase)
                || string.Equals(journal.Phase, Model_WorkflowScreenshotStepEditJournal.StagedPhase, StringComparison.OrdinalIgnoreCase)))
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditRecoveryRequired",
                $"The step edit journal is not a supported record. It was kept as {JournalFileName}.");
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(journal.WorkflowName, out var normalizedJournalName, out _)
            || !string.Equals(normalizedJournalName, journal.WorkflowName, StringComparison.Ordinal)
            || journal.Entries.Any(entry => entry is null)
            || journal.Rewrites.Any(rewrite => rewrite is null))
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditRecoveryRequired",
                $"The step edit journal is not a supported record. It was kept as {JournalFileName}.");
        }

        var workflowDirectory = Path.Combine(root, journal.WorkflowName);
        if (!Directory.Exists(workflowDirectory))
        {
            TryDeleteFile(journalPath);
            return Model_WorkflowScreenshotManagementResult.Ok();
        }

        try
        {
            Rollback(journal, workflowDirectory);
            TryDeleteFile(journalPath);
            return Model_WorkflowScreenshotManagementResult.Ok(journal.WorkflowName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditRecoveryRequired",
                $"Recovery of workflow \"{journal.WorkflowName}\" could not finish ({ex.Message}). The journal was kept; run recovery again.");
        }
    }

    private Model_WorkflowScreenshotManagementResult ExecutePlan(
        string root,
        string workflowDirectory,
        string workflowName,
        StepEditPlan plan)
    {
        var journalPath = Path.Combine(root, JournalFileName);
        var journalOwned = false;
        try
        {
            Boundary("before-journal");
            if (File.Exists(journalPath))
            {
                return Model_WorkflowScreenshotManagementResult.Fail(
                    "StepEditRecoveryRequired",
                    $"A previous step edit journal is still pending as {JournalFileName}. Recover it before editing again.");
            }

            WriteJournal(journalPath, plan.Journal);
            journalOwned = true;
            Boundary("after-journal");
            StageToTemps(workflowDirectory, plan);
            Boundary("before-phase-update");
            plan.Journal.Phase = Model_WorkflowScreenshotStepEditJournal.StagedPhase;
            WriteJournal(journalPath, plan.Journal, overwrite: true);
            Boundary("after-phase-update");
            RenameToFinal(workflowDirectory, plan);
            RewriteMetadata(workflowDirectory, plan);
            ValidateStaged(workflowDirectory, workflowName, plan);
            Boundary("before-commit");
            File.Delete(journalPath);
            Boundary("after-commit");
            CleanupRemoved(workflowDirectory, plan);
            return Model_WorkflowScreenshotManagementResult.Ok(workflowName);
        }
        catch (WorkflowScreenshotStepEditInterruptedException ex)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("StepEditFailed", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            var rollback = TryRollback(plan.Journal, workflowDirectory, journalPath, journalOwned);
            if (rollback.Success)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("StepEditFailed", ex.Message);
            }

            return Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditRecoveryRequired",
                $"The step edit failed ({ex.Message}) and automatic rollback could not finish ({rollback.ErrorMessage}). The journal was kept for recovery.");
        }
    }

    private Model_WorkflowScreenshotManagementResult TryRollback(
        Model_WorkflowScreenshotStepEditJournal journal,
        string workflowDirectory,
        string journalPath,
        bool journalOwned)
    {
        try
        {
            Rollback(journal, workflowDirectory);
            if (journalOwned)
            {
                TryDeleteFile(journalPath);
            }

            return Model_WorkflowScreenshotManagementResult.Ok();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("StepEditRecoveryRequired", ex.Message);
        }
    }

    private static void SweepOrphanTemps(string root)
    {
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(root))
            {
                if (Path.GetFileName(directory).StartsWith('.'))
                {
                    continue;
                }

                foreach (var folder in new[] { "raw", "annotated" })
                {
                    var folderPath = Path.Combine(directory, folder);
                    if (!Directory.Exists(folderPath))
                    {
                        continue;
                    }

                    foreach (var file in Directory.EnumerateFiles(
                                 folderPath,
                                 TempPrefix + "*.tmp",
                                 SearchOption.TopDirectoryOnly))
                    {
                        TryDeleteFile(file);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of orphaned temporary files.
        }
    }

    private void Rollback(Model_WorkflowScreenshotStepEditJournal journal, string workflowDirectory)
    {
        foreach (var rewrite in journal.Rewrites)
        {
            WriteTextAtomic(Path.Combine(workflowDirectory, ToPlatform(rewrite.Path)), rewrite.OriginalContent);
        }

        if (string.Equals(journal.Phase, Model_WorkflowScreenshotStepEditJournal.StagedPhase, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var entry in journal.Entries)
            {
                if (string.IsNullOrEmpty(entry.To))
                {
                    continue;
                }

                var temp = Path.Combine(workflowDirectory, ToPlatform(entry.Temp));
                var to = Path.Combine(workflowDirectory, ToPlatform(entry.To));
                if (!File.Exists(temp) && File.Exists(to))
                {
                    File.Move(to, temp);
                }
            }
        }

        foreach (var entry in journal.Entries)
        {
            var temp = Path.Combine(workflowDirectory, ToPlatform(entry.Temp));
            var from = Path.Combine(workflowDirectory, ToPlatform(entry.From));
            if (File.Exists(temp) && !File.Exists(from))
            {
                File.Move(temp, from);
            }
        }
    }

    private void StageToTemps(string workflowDirectory, StepEditPlan plan)
    {
        var entries = plan.Journal.Entries;
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (!plan.OriginalHashes.ContainsKey(entry.From))
            {
                var source = Path.Combine(workflowDirectory, ToPlatform(entry.From));
                if (File.Exists(source))
                {
                    plan.OriginalHashes[entry.From] = HashFile(source);
                }
            }

            Boundary($"before-move-{index}");
            MoveFileWithin(workflowDirectory, Path.Combine(workflowDirectory, ToPlatform(entry.From)), entry.Temp);
            Boundary($"after-move-{index}");
        }
    }

    private void RenameToFinal(string workflowDirectory, StepEditPlan plan)
    {
        var entries = plan.Journal.Entries;
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (string.IsNullOrEmpty(entry.To))
            {
                continue;
            }

            Boundary($"before-rename-{index}");
            MoveFileWithin(workflowDirectory, Path.Combine(workflowDirectory, ToPlatform(entry.Temp)), entry.To);
            Boundary($"after-rename-{index}");
        }
    }

    private void RewriteMetadata(string workflowDirectory, StepEditPlan plan)
    {
        var rewrites = plan.Journal.Rewrites;
        for (var index = 0; index < rewrites.Count; index++)
        {
            var rewrite = rewrites[index];
            Boundary($"before-rewrite-{index}");
            WriteTextAtomic(Path.Combine(workflowDirectory, ToPlatform(rewrite.Path)), rewrite.NewContent);
            Boundary($"after-rewrite-{index}");
        }
    }

    private void ValidateStaged(string workflowDirectory, string workflowName, StepEditPlan plan)
    {
        Boundary("before-validation");
        var journal = plan.Journal;
        var mapping = journal.Entries.ToDictionary(entry => entry.From, entry => entry.To, StringComparer.Ordinal);
        var rewrites = journal.Rewrites.ToDictionary(rewrite => rewrite.Path, StringComparer.Ordinal);

        var removedTemps = journal.Entries
            .Where(entry => string.IsNullOrEmpty(entry.To))
            .Select(entry => entry.Temp)
            .ToHashSet(StringComparer.Ordinal);
        var actual = new HashSet<string>(
            Directory.EnumerateFiles(workflowDirectory, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(workflowDirectory, file).Replace('\\', '/'))
                .Where(path => !removedTemps.Contains(path)),
            StringComparer.Ordinal);
        var expected = new HashSet<string>(
            plan.OriginalPaths.Select(path => mapping.TryGetValue(path, out var mapped) ? mapped : path)
                .Where(path => path.Length > 0),
            StringComparer.Ordinal);
        if (!actual.SetEquals(expected))
        {
            var missing = string.Join(", ", expected.Except(actual).OrderBy(name => name, StringComparer.Ordinal));
            var unexpected = string.Join(", ", actual.Except(expected).OrderBy(name => name, StringComparer.Ordinal));
            throw new InvalidOperationException(
                $"The staged workflow does not match the step map. Missing: [{missing}]. Unexpected: [{unexpected}].");
        }

        foreach (var original in plan.OriginalPaths)
        {
            var mapped = mapping.TryGetValue(original, out var to) ? to : original;
            if (mapped.Length == 0)
            {
                continue;
            }

            var stagedPath = Path.Combine(workflowDirectory, ToPlatform(mapped));
            if (rewrites.TryGetValue(original, out var rewrite))
            {
                if (!string.Equals(File.ReadAllText(stagedPath), rewrite.NewContent, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"The rewritten file \"{original}\" does not carry the expected content.");
                }

                continue;
            }

            if (plan.OriginalHashes.TryGetValue(original, out var hash)
                && !string.Equals(HashFile(stagedPath), hash, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The bytes of \"{mapped}\" changed during the step edit.");
            }
        }

        var manifest = _manifestStore.Load(Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(workflowName)));
        if (manifest is null)
        {
            throw new InvalidOperationException("The rewritten manifest could not be read.");
        }

        if (plan.ExpectedSteps is not null)
        {
            var actualSteps = manifest.Steps.Select(step => (step.StepNumber, step.FileName, step.StepName)).ToList();
            if (!actualSteps.SequenceEqual(plan.ExpectedSteps))
            {
                throw new InvalidOperationException("The rewritten manifest steps do not match the step edit plan.");
            }
        }

        foreach (var (oldValue, newValue) in plan.ChangedReferences)
        {
            if (ResolveReference(oldValue, plan.OriginalPaths) is null)
            {
                continue;
            }

            if (ResolveReference(newValue, actual) is null)
            {
                throw new InvalidOperationException($"The repointed reference \"{newValue}\" does not resolve to a staged file.");
            }
        }

        Boundary("after-validation");
    }

    private void CleanupRemoved(string workflowDirectory, StepEditPlan plan)
    {
        foreach (var entry in plan.Journal.Entries.Where(entry => string.IsNullOrEmpty(entry.To)))
        {
            TryDeleteFile(Path.Combine(workflowDirectory, ToPlatform(entry.Temp)));
        }
    }

    private bool TryBuildRenamePlan(
        string root,
        string workflowDirectory,
        string workflowName,
        Model_WorkflowScreenshotManifest manifest,
        Model_WorkflowScreenshotStepEditRequest request,
        out StepEditPlan? plan,
        out Model_WorkflowScreenshotManagementResult failure)
    {
        plan = null;
        failure = Model_WorkflowScreenshotManagementResult.Ok();
        if (request.StepIndex < 0 || request.StepIndex >= manifest.Steps.Count)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepIndexInvalid",
                $"Step index {request.StepIndex} is outside the workflow's {manifest.Steps.Count} step(s).");
            return false;
        }

        var manifestRelative = Helper_WorkflowScreenshotName.GetManifestFileName(workflowName);
        var manifestPath = Path.Combine(workflowDirectory, manifestRelative);
        string originalText;
        try
        {
            originalText = File.ReadAllText(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            return false;
        }

        JsonObject? rootObject;
        try
        {
            rootObject = JsonNode.Parse(originalText, nodeOptions: null, s_documentOptions) as JsonObject;
        }
        catch (JsonException ex)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            return false;
        }

        if (rootObject?["steps"] is not JsonArray steps
            || steps.Count != manifest.Steps.Count
            || steps[request.StepIndex] is not JsonObject stepNode)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditInvalidMap",
                "The manifest steps array does not match the listed steps.");
            return false;
        }

        var newName = string.IsNullOrWhiteSpace(request.NewStepName) ? null : request.NewStepName.Trim();
        var cloned = steps.Select(node => node?.DeepClone()).ToList();
        if (cloned[request.StepIndex] is not JsonObject targetStep)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("StepEditInvalidMap", "The selected step is not a JSON object.");
            return false;
        }

        if (newName is null)
        {
            targetStep.Remove("stepName");
        }
        else
        {
            targetStep["stepName"] = newName;
        }

        var newArray = new JsonArray(cloned.ToArray());
        rootObject["steps"] = newArray;
        var newText = rootObject.ToJsonString(WorkflowScreenshotJson.Options);
        var rewrites = new List<Model_WorkflowScreenshotStepEditRewrite>();
        if (!string.Equals(newText, originalText, StringComparison.Ordinal))
        {
            rewrites.Add(new Model_WorkflowScreenshotStepEditRewrite
            {
                Path = manifestRelative,
                OriginalContent = originalText,
                NewContent = newText,
            });
        }

        var operationId = Guid.NewGuid().ToString("N");
        var expectedSteps = manifest.Steps
            .Select((step, index) => (step.StepNumber, step.FileName, index == request.StepIndex ? newName : step.StepName))
            .ToList();
        plan = new StepEditPlan
        {
            OriginalPaths = EnumerateInventory(workflowDirectory),
            ExpectedSteps = expectedSteps,
            Journal = new Model_WorkflowScreenshotStepEditJournal
            {
                OperationId = operationId,
                WorkflowName = workflowName,
                Operation = Model_WorkflowScreenshotStepEditRequest.RenameOperation,
                CreatedAtUtc = _timeProvider.GetUtcNow(),
                Entries = [],
                Rewrites = rewrites,
            },
        };
        return true;
    }

    private bool TryBuildStructuralPlan(
        string workflowDirectory,
        string workflowName,
        Model_WorkflowScreenshotManifest manifest,
        string operation,
        Model_WorkflowScreenshotStepEditRequest request,
        out StepEditPlan? plan,
        out Model_WorkflowScreenshotManagementResult failure)
    {
        plan = null;
        failure = Model_WorkflowScreenshotManagementResult.Ok();
        var oldSteps = manifest.Steps;
        if (request.StepIndex < 0 || request.StepIndex >= oldSteps.Count)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepIndexInvalid",
                $"Step index {request.StepIndex} is outside the workflow's {oldSteps.Count} step(s).");
            return false;
        }

        if (string.Equals(operation, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation, StringComparison.Ordinal)
            && request.StepIndex == 0)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepBoundary",
                "The first step cannot move up.");
            return false;
        }

        if (string.Equals(operation, Model_WorkflowScreenshotStepEditRequest.MoveDownOperation, StringComparison.Ordinal)
            && request.StepIndex == oldSteps.Count - 1)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepBoundary",
                "The last step cannot move down.");
            return false;
        }

        if (string.Equals(operation, Model_WorkflowScreenshotStepEditRequest.DeleteOperation, StringComparison.Ordinal)
            && !request.Confirmed)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "ConfirmationRequired",
                "Deleting a step requires confirmation.");
            return false;
        }

        var newOrder = Enumerable.Range(0, oldSteps.Count).ToList();
        switch (operation)
        {
            case Model_WorkflowScreenshotStepEditRequest.MoveUpOperation:
                (newOrder[request.StepIndex - 1], newOrder[request.StepIndex]) =
                    (newOrder[request.StepIndex], newOrder[request.StepIndex - 1]);
                break;
            case Model_WorkflowScreenshotStepEditRequest.MoveDownOperation:
                (newOrder[request.StepIndex + 1], newOrder[request.StepIndex]) =
                    (newOrder[request.StepIndex], newOrder[request.StepIndex + 1]);
                break;
            case Model_WorkflowScreenshotStepEditRequest.DeleteOperation:
                newOrder.RemoveAt(request.StepIndex);
                break;
        }

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var step in oldSteps)
        {
            if (!IsLeafName(step.FileName) || !seenNames.Add(step.FileName))
            {
                failure = Model_WorkflowScreenshotManagementResult.Fail(
                    "StepEditInvalidMap",
                    $"The step file name \"{step.FileName}\" is invalid or repeated.");
                return false;
            }
        }

        var padding = DerivePadding(workflowName, oldSteps);
        var newFileNameByOldIndex = new Dictionary<int, string>();
        for (var position = 0; position < newOrder.Count; position++)
        {
            newFileNameByOldIndex[newOrder[position]] = Helper_WorkflowScreenshotName.GetStepFileName(
                workflowName,
                position + 1,
                padding);
        }

        if (HasLinkedPath(workflowDirectory, out var linkedPath))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditInvalidMap",
                $"The workflow contains a linked path ({linkedPath}).");
            return false;
        }

        var inventory = EnumerateInventory(workflowDirectory);
        var operationId = Guid.NewGuid().ToString("N");
        var entries = new List<Model_WorkflowScreenshotStepEditEntry>();
        var rawDirectory = Path.Combine(workflowDirectory, "raw");
        var annotatedDirectory = Path.Combine(workflowDirectory, "annotated");
        for (var oldIndex = 0; oldIndex < oldSteps.Count; oldIndex++)
        {
            var oldName = oldSteps[oldIndex].FileName;
            var remaining = newFileNameByOldIndex.TryGetValue(oldIndex, out var newName);
            var rawFrom = $"raw/{oldName}";
            var rawPath = Path.Combine(rawDirectory, oldName);
            if (!File.Exists(rawPath))
            {
                failure = Model_WorkflowScreenshotManagementResult.Fail(
                    "StepEditInvalidMap",
                    $"The original raw file \"{rawFrom}\" is missing.");
                return false;
            }

            if (!remaining)
            {
                entries.Add(new Model_WorkflowScreenshotStepEditEntry
                {
                    From = rawFrom,
                    To = string.Empty,
                    Role = Enum_WorkflowScreenshotRenameRole.Raw,
                });
            }
            else if (!string.Equals(newName, oldName, StringComparison.Ordinal))
            {
                entries.Add(new Model_WorkflowScreenshotStepEditEntry
                {
                    From = rawFrom,
                    To = $"raw/{newName}",
                    Role = Enum_WorkflowScreenshotRenameRole.Raw,
                });
            }

            var annotatedFrom = $"annotated/{oldName}";
            if (!File.Exists(Path.Combine(annotatedDirectory, oldName)))
            {
                continue;
            }

            if (!remaining)
            {
                entries.Add(new Model_WorkflowScreenshotStepEditEntry
                {
                    From = annotatedFrom,
                    To = string.Empty,
                    Role = Enum_WorkflowScreenshotRenameRole.Rendered,
                });
            }
            else if (!string.Equals(newName, oldName, StringComparison.Ordinal))
            {
                entries.Add(new Model_WorkflowScreenshotStepEditEntry
                {
                    From = annotatedFrom,
                    To = $"annotated/{newName}",
                    Role = Enum_WorkflowScreenshotRenameRole.Rendered,
                });
            }
        }

        for (var index = 0; index < entries.Count; index++)
        {
            var folder = entries[index].From[..entries[index].From.IndexOf('/')];
            entries[index].Temp = $"{folder}/{TempPrefix}{operationId}-{index}.tmp";
        }

        var entryByFrom = entries.ToDictionary(entry => entry.From, StringComparer.Ordinal);
        var finalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in inventory)
        {
            var final = entryByFrom.TryGetValue(path, out var entry) ? entry.To : path;
            if (final.Length == 0)
            {
                continue;
            }

            if (!finalNames.Add(final))
            {
                failure = Model_WorkflowScreenshotManagementResult.Fail(
                    "StepEditInvalidMap",
                    $"More than one file would be named \"{final}\" after the step edit.");
                return false;
            }
        }

        var manifestRelative = Helper_WorkflowScreenshotName.GetManifestFileName(workflowName);
        var manifestPath = Path.Combine(workflowDirectory, manifestRelative);
        string manifestText;
        try
        {
            manifestText = File.ReadAllText(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            return false;
        }

        JsonObject? rootObject;
        try
        {
            rootObject = JsonNode.Parse(manifestText, nodeOptions: null, s_documentOptions) as JsonObject;
        }
        catch (JsonException ex)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            return false;
        }

        if (rootObject?["steps"] is not JsonArray stepsArray || stepsArray.Count != oldSteps.Count)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "StepEditInvalidMap",
                "The manifest steps array does not match the listed steps.");
            return false;
        }

        var newSteps = new JsonArray();
        var expectedSteps = new List<(int StepNumber, string FileName, string? StepName)>();
        for (var position = 0; position < newOrder.Count; position++)
        {
            var oldIndex = newOrder[position];
            if (stepsArray[oldIndex]?.DeepClone() is not JsonObject clonedStep)
            {
                failure = Model_WorkflowScreenshotManagementResult.Fail(
                    "StepEditInvalidMap",
                    "A manifest step is not a JSON object.");
                return false;
            }

            var newFileName = newFileNameByOldIndex[oldIndex];
            clonedStep["stepNumber"] = position + 1;
            clonedStep["fileName"] = newFileName;
            newSteps.Add(clonedStep);
            expectedSteps.Add((position + 1, newFileName, oldSteps[oldIndex].StepName));
        }

        rootObject["steps"] = newSteps;
        var newManifestText = rootObject.ToJsonString(WorkflowScreenshotJson.Options);
        var rewrites = new List<Model_WorkflowScreenshotStepEditRewrite>
        {
            new()
            {
                Path = manifestRelative,
                OriginalContent = manifestText,
                NewContent = newManifestText,
            },
        };
        var changedReferences = new List<(string OldValue, string NewValue)>();
        var nameMap = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var oldIndex = 0; oldIndex < oldSteps.Count; oldIndex++)
        {
            nameMap[oldSteps[oldIndex].FileName] = newFileNameByOldIndex.TryGetValue(oldIndex, out var mappedName)
                ? mappedName
                : null;
        }

        if (!TryAppendReviewRewrite(
                workflowDirectory,
                workflowName,
                nameMap,
                rewrites,
                changedReferences,
                out var reviewError))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("StepEditInvalidMap", reviewError);
            return false;
        }

        if (!TryAppendAnnotationRewrite(
                workflowDirectory,
                workflowName,
                nameMap,
                rewrites,
                changedReferences,
                out var annotationError))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("StepEditInvalidMap", annotationError);
            return false;
        }

        var entryPaths = entries.Select(entry => entry.From).ToHashSet(StringComparer.Ordinal);
        plan = new StepEditPlan
        {
            OriginalPaths = inventory,
            ExpectedSteps = expectedSteps,
            ChangedReferences = changedReferences,
            Journal = new Model_WorkflowScreenshotStepEditJournal
            {
                OperationId = operationId,
                WorkflowName = workflowName,
                Operation = operation,
                CreatedAtUtc = _timeProvider.GetUtcNow(),
                Entries = entries,
                Rewrites = rewrites,
            },
        };

        foreach (var path in inventory.Where(path => !entryPaths.Contains(path)))
        {
            try
            {
                plan.OriginalHashes[path] = HashFile(Path.Combine(workflowDirectory, ToPlatform(path)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failure = Model_WorkflowScreenshotManagementResult.Fail(
                    "StepEditInvalidMap",
                    $"The workflow file \"{path}\" could not be read ({ex.Message}).");
                return false;
            }
        }

        return true;
    }

    private static bool TryAppendReviewRewrite(
        string workflowDirectory,
        string workflowName,
        IReadOnlyDictionary<string, string?> nameMap,
        List<Model_WorkflowScreenshotStepEditRewrite> rewrites,
        List<(string OldValue, string NewValue)> changedReferences,
        out string error)
    {
        error = string.Empty;
        var relative = Helper_WorkflowScreenshotName.GetReviewSidecarFileName(workflowName);
        var path = Path.Combine(workflowDirectory, relative);
        if (!File.Exists(path))
        {
            return true;
        }

        string originalText;
        try
        {
            originalText = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"The review sidecar could not be read ({ex.Message}).";
            return false;
        }

        JsonObject? rootObject;
        try
        {
            rootObject = JsonNode.Parse(originalText, nodeOptions: null, s_documentOptions) as JsonObject;
        }
        catch (JsonException ex)
        {
            error = $"The review sidecar is not valid JSON ({ex.Message}).";
            return false;
        }

        if (rootObject is null)
        {
            error = "The review sidecar is not a JSON object.";
            return false;
        }

        if (rootObject["frames"] is not JsonArray frames)
        {
            return true;
        }

        var changed = false;
        var newFrames = new JsonArray();
        foreach (var node in frames)
        {
            if (node is not JsonObject frame)
            {
                newFrames.Add(node?.DeepClone());
                continue;
            }

            var frameObject = (JsonObject)frame.DeepClone();
            var sourceText = GetString(frameObject, "source");
            if (sourceText is null)
            {
                newFrames.Add(frameObject);
                continue;
            }

            var sourceLeaf = LeafOf(sourceText);
            if (!nameMap.TryGetValue(sourceLeaf, out var newName))
            {
                newFrames.Add(frameObject);
                continue;
            }

            if (newName is null)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(sourceLeaf, newName, StringComparison.Ordinal))
            {
                var newSource = ReplaceLeaf(sourceText, newName);
                frameObject["source"] = newSource;
                changedReferences.Add((sourceText, newSource));
                changed = true;
            }

            var outputText = GetString(frameObject, "output");
            if (!string.IsNullOrWhiteSpace(outputText)
                && string.Equals(LeafOf(outputText), sourceLeaf, StringComparison.OrdinalIgnoreCase))
            {
                var newOutput = ReplaceLeaf(outputText, newName);
                if (!string.Equals(newOutput, outputText, StringComparison.Ordinal))
                {
                    frameObject["output"] = newOutput;
                    changedReferences.Add((outputText, newOutput));
                    changed = true;
                }
            }

            newFrames.Add(frameObject);
        }

        if (changed)
        {
            rootObject["frames"] = newFrames;
            rewrites.Add(new Model_WorkflowScreenshotStepEditRewrite
            {
                Path = relative,
                OriginalContent = originalText,
                NewContent = rootObject.ToJsonString(WorkflowScreenshotJson.Options),
            });
        }

        return true;
    }

    private static bool TryAppendAnnotationRewrite(
        string workflowDirectory,
        string workflowName,
        IReadOnlyDictionary<string, string?> nameMap,
        List<Model_WorkflowScreenshotStepEditRewrite> rewrites,
        List<(string OldValue, string NewValue)> changedReferences,
        out string error)
    {
        error = string.Empty;
        var relative = Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(workflowName);
        var path = Path.Combine(workflowDirectory, relative);
        if (!File.Exists(path))
        {
            return true;
        }

        string originalText;
        try
        {
            originalText = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"The annotation spec could not be read ({ex.Message}).";
            return false;
        }

        JsonObject? rootObject;
        try
        {
            rootObject = JsonNode.Parse(originalText, nodeOptions: null, s_documentOptions) as JsonObject;
        }
        catch (JsonException ex)
        {
            error = $"The annotation spec is not valid JSON ({ex.Message}).";
            return false;
        }

        if (rootObject is null)
        {
            error = "The annotation spec is not a JSON object.";
            return false;
        }

        if (rootObject["images"] is not JsonArray images)
        {
            return true;
        }

        var changed = false;
        var newImages = new JsonArray();
        foreach (var node in images)
        {
            if (node is not JsonObject image)
            {
                newImages.Add(node?.DeepClone());
                continue;
            }

            var imageObject = (JsonObject)image.DeepClone();
            var sourceText = GetString(imageObject, "source");
            if (sourceText is null)
            {
                newImages.Add(imageObject);
                continue;
            }

            var sourceLeaf = LeafOf(sourceText);
            if (!nameMap.TryGetValue(sourceLeaf, out var newName))
            {
                newImages.Add(imageObject);
                continue;
            }

            if (newName is null)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(sourceLeaf, newName, StringComparison.Ordinal))
            {
                var newSource = ReplaceLeaf(sourceText, newName);
                imageObject["source"] = newSource;
                changedReferences.Add((sourceText, newSource));
                changed = true;
            }

            var outputText = GetString(imageObject, "output");
            if (!string.IsNullOrWhiteSpace(outputText)
                && string.Equals(LeafOf(outputText), sourceLeaf, StringComparison.OrdinalIgnoreCase))
            {
                var newOutput = ReplaceLeaf(outputText, newName);
                if (!string.Equals(newOutput, outputText, StringComparison.Ordinal))
                {
                    imageObject["output"] = newOutput;
                    changedReferences.Add((outputText, newOutput));
                    changed = true;
                }
            }

            newImages.Add(imageObject);
        }

        if (changed)
        {
            rootObject["images"] = newImages;
            rewrites.Add(new Model_WorkflowScreenshotStepEditRewrite
            {
                Path = relative,
                OriginalContent = originalText,
                NewContent = rootObject.ToJsonString(WorkflowScreenshotJson.Options),
            });
        }

        return true;
    }

    private static string? GetString(JsonObject node, string property) =>
        node[property] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static string LeafOf(string value)
    {
        var slash = value.LastIndexOfAny(['/', '\\']);
        return slash < 0 ? value : value[(slash + 1)..];
    }

    private static string ReplaceLeaf(string value, string newLeaf)
    {
        var slash = value.LastIndexOfAny(['/', '\\']);
        return slash < 0 ? newLeaf : value[..(slash + 1)] + newLeaf;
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

    private static string? ResolveReference(string value, IEnumerable<string> inventory)
    {
        var trimmed = value.Trim().Replace('\\', '/');
        if (trimmed.Length == 0)
        {
            return null;
        }

        foreach (var candidate in new[] { trimmed, "raw/" + trimmed, "annotated/" + trimmed })
        {
            if (inventory.Any(item => string.Equals(item, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsLeafName(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && fileName.IndexOfAny(['/', '\\', ':']) < 0;

    private static int DerivePadding(string workflowName, IReadOnlyList<Model_WorkflowScreenshotStep> steps)
    {
        var prefix = workflowName + "-";
        var widths = new List<int>();
        foreach (var step in steps)
        {
            var fileName = step.FileName;
            if (!fileName.StartsWith(prefix, StringComparison.Ordinal)
                || !fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var suffix = fileName[prefix.Length..^4];
            if (suffix.Length == 0 || !suffix.All(char.IsAsciiDigit))
            {
                continue;
            }

            widths.Add(suffix.Length);
        }

        if (widths.Count == 0)
        {
            return DefaultPadding;
        }

        return Math.Clamp(
            widths.GroupBy(width => width).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key,
            1,
            6);
    }

    private bool TryLoadScreenshotManifest(
        string workflowDirectory,
        string workflowName,
        out Model_WorkflowScreenshotManifest? manifest,
        out Model_WorkflowScreenshotManagementResult failure)
    {
        manifest = null;
        failure = Model_WorkflowScreenshotManagementResult.Ok();
        var manifestPath = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(workflowName));
        if (!File.Exists(manifestPath))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "ManifestMissing",
                "This workflow has no manifest, so its steps cannot be read or edited.");
            return false;
        }

        try
        {
            manifest = _manifestStore.Load(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", ex.Message);
            return false;
        }

        if (manifest is null)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("ManifestUnreadable", "The manifest could not be read.");
            return false;
        }

        if (manifest.Steps is null)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "ManifestUnreadable",
                "The manifest steps array is missing.");
            return false;
        }

        if (manifest.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "VideoStepsUnsupported",
                "Edit steps is not available for video workflows, which have no steps.");
            return false;
        }

        return true;
    }

    private static string? NormalizeOperation(string? operation)
    {
        var trimmed = (operation ?? string.Empty).Trim();
        foreach (var known in new[]
                 {
                     Model_WorkflowScreenshotStepEditRequest.RenameOperation,
                     Model_WorkflowScreenshotStepEditRequest.MoveUpOperation,
                     Model_WorkflowScreenshotStepEditRequest.MoveDownOperation,
                     Model_WorkflowScreenshotStepEditRequest.DeleteOperation,
                 })
        {
            if (string.Equals(trimmed, known, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        return null;
    }

    private static List<string> EnumerateInventory(string workflowDirectory)
    {
        return Directory.EnumerateFiles(workflowDirectory, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(workflowDirectory, file).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
    }

    private void Boundary(string name) => BoundaryHook?.Invoke(name);

    private static string HashFile(string path) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));

    private static void MoveFileWithin(string root, string fullSourcePath, string relativeTarget)
    {
        var target = Path.Combine(root, ToPlatform(relativeTarget));
        var directory = Path.GetDirectoryName(target);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.Move(fullSourcePath, target, overwrite: false);
    }

    private static string ToPlatform(string relativePath) =>
        relativePath.Replace('/', Path.DirectorySeparatorChar);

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

    private static void WriteJournal(string journalPath, Model_WorkflowScreenshotStepEditJournal journal, bool overwrite = false)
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

            File.Move(tempPath, journalPath, overwrite: overwrite);
        }
        finally
        {
            TryDeleteFile(tempPath);
        }
    }

    private static void WriteTextAtomic(string filePath, string content)
    {
        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            TryDeleteFile(tempPath);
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
            // Best-effort cleanup of a temporary file.
        }
    }

    private sealed class StepEditPlan
    {
        public List<string> OriginalPaths { get; init; } = [];

        public Dictionary<string, string> OriginalHashes { get; } = new(StringComparer.Ordinal);

        public List<(int StepNumber, string FileName, string? StepName)>? ExpectedSteps { get; init; }

        public List<(string OldValue, string NewValue)> ChangedReferences { get; init; } = [];

        public Model_WorkflowScreenshotStepEditJournal Journal { get; init; } = new();
    }
}
