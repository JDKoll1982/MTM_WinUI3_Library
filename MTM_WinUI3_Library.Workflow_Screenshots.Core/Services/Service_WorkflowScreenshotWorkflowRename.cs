using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Raised by the internal boundary hook to simulate the process dying mid-rename: rollback is
/// skipped so the durable journal can be exercised by a later recovery pass.
/// </summary>
internal sealed class WorkflowScreenshotRenameInterruptedException : Exception
{
    public WorkflowScreenshotRenameInterruptedException(string boundary)
        : base($"The rename was interrupted at {boundary}.")
    {
    }
}

/// <summary>
/// Journaled workflow rename engine. The command layer keeps the guards, the session check and the
/// per-output-root writer lock; this engine preflights the complete old-to-new map, writes the
/// operation journal, stages the folder and its files under unique temporary names on the same
/// volume, rewrites structured references only, validates the staged result, commits, rolls back on
/// failure and recovers an interrupted journal.
/// </summary>
public sealed class Service_WorkflowScreenshotWorkflowRename
{
    internal const string JournalFileName = ".mtm-rename.journal.json";
    private const string StagingPrefix = ".mtm-rename-";

    private static readonly JsonDocumentOptions s_documentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly TimeProvider _timeProvider;

    public Service_WorkflowScreenshotWorkflowRename(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    internal Action<string>? BoundaryHook { get; set; }

    public Model_WorkflowScreenshotManagementResult Rename(
        string outputRoot,
        string sourceDirectory,
        string workflowName,
        string newName)
    {
        if (!TryGetRoot(outputRoot, out var root, out var rootError))
        {
            return Model_WorkflowScreenshotManagementResult.Fail("InvalidOutputRoot", rootError);
        }

        var recovery = Recover(root);
        if (!recovery.Success)
        {
            return recovery;
        }

        if (!TryBuildPlan(root, sourceDirectory, workflowName, newName, out var plan, out var planFailure))
        {
            return planFailure;
        }

        var journalPath = Path.Combine(root, JournalFileName);
        try
        {
            Boundary("before-journal");
            WriteJournal(journalPath, plan.Journal);
            Boundary("after-journal");

            Boundary("before-folder-stage");
            Directory.Move(plan.SourceDirectory, plan.StagingDirectory);
            Boundary("after-folder-stage");

            StageMoves(plan);
            RewriteMetadata(plan);
            ValidateStaged(plan);

            Boundary("before-commit");
            Directory.Move(plan.StagingDirectory, plan.DestinationDirectory);
            Boundary("after-commit");

            Boundary("before-cleanup");
            File.Delete(journalPath);
            Boundary("after-cleanup");
            return Model_WorkflowScreenshotManagementResult.Ok(newName);
        }
        catch (WorkflowScreenshotRenameInterruptedException ex)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("RenameFailed", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            var rollback = Recover(root);
            if (rollback.Success)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("RenameFailed", ex.Message);
            }

            return Model_WorkflowScreenshotManagementResult.Fail(
                "RenameRecoveryRequired",
                $"The rename failed ({ex.Message}) and automatic rollback could not finish ({rollback.ErrorMessage}). The journal was kept for recovery.");
        }
    }

    /// <summary>
    /// Rolls a pending rename journal back to the original workflow inventory. Derives progress
    /// from the file system, so a second pass after a completed recovery changes nothing.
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
            return Model_WorkflowScreenshotManagementResult.Ok();
        }

        Model_WorkflowScreenshotRenameJournal? journal;
        try
        {
            journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotRenameJournal>(
                File.ReadAllText(journalPath),
                WorkflowScreenshotJson.Options);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "RenameRecoveryRequired",
                $"The rename journal could not be read ({ex.Message}). It was kept as {JournalFileName}.");
        }

        if (journal is null
            || journal.SchemaVersion != Model_WorkflowScreenshotRenameJournal.CurrentSchemaVersion
            || string.IsNullOrWhiteSpace(journal.OldName)
            || string.IsNullOrWhiteSpace(journal.NewName)
            || string.IsNullOrWhiteSpace(journal.StagingName))
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "RenameRecoveryRequired",
                $"The rename journal is not a supported record. It was kept as {JournalFileName}.");
        }

        try
        {
            var staging = FindDirectoryExact(root, journal.StagingName);
            var source = FindDirectoryExact(root, journal.OldName);
            var destination = FindDirectoryExact(root, journal.NewName);

            if (staging is null)
            {
                if (destination is not null && source is null)
                {
                    // The commit move finished before the journal was removed.
                    staging = Path.Combine(root, journal.StagingName);
                    Directory.Move(destination, staging);
                }
                else if (source is not null && destination is null)
                {
                    // Nothing was staged yet: the journal is the only trace.
                    File.Delete(journalPath);
                    return Model_WorkflowScreenshotManagementResult.Ok(journal.OldName);
                }
                else
                {
                    return Model_WorkflowScreenshotManagementResult.Fail(
                        "RenameRecoveryRequired",
                        $"Recovery of workflow \"{journal.OldName}\" could not decide where the workflow folder is. The journal was kept.");
                }
            }

            foreach (var entry in journal.Entries)
            {
                UndoEntry(staging, entry);
            }

            foreach (var rewrite in journal.Rewrites)
            {
                WriteTextAtomic(Path.Combine(staging, ToPlatform(rewrite.From)), rewrite.OriginalContent);
            }

            Directory.Move(staging, Path.Combine(root, journal.OldName));
            File.Delete(journalPath);
            return Model_WorkflowScreenshotManagementResult.Ok(journal.OldName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "RenameRecoveryRequired",
                $"Recovery of workflow \"{journal.OldName}\" could not finish ({ex.Message}). The journal was kept; run recovery again.");
        }
    }

    internal static bool TryRenameEmbeddedFileName(string fileName, string oldName, string newName, out string renamed)
    {
        renamed = fileName;
        if (string.Equals(fileName, oldName, StringComparison.Ordinal))
        {
            renamed = newName;
            return true;
        }

        if (fileName.Length > oldName.Length
            && fileName.StartsWith(oldName, StringComparison.Ordinal)
            && (fileName[oldName.Length] == '-' || fileName[oldName.Length] == '.'))
        {
            renamed = newName + fileName[oldName.Length..];
            return true;
        }

        return false;
    }

    private void Boundary(string name) => BoundaryHook?.Invoke(name);

    private void StageMoves(RenamePlan plan)
    {
        var entries = plan.Journal.Entries;
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            Boundary($"before-move-{index}");
            MoveFileWithin(plan.StagingDirectory, RequireFileExact(plan.StagingDirectory, entry.From), entry.Temp);
            Boundary($"after-move-{index}");
            Boundary($"before-rename-{index}");
            MoveFileWithin(plan.StagingDirectory, RequireFileExact(plan.StagingDirectory, entry.Temp), entry.To);
            Boundary($"after-rename-{index}");
        }
    }

    private void RewriteMetadata(RenamePlan plan)
    {
        var rewrites = plan.Journal.Rewrites;
        for (var index = 0; index < rewrites.Count; index++)
        {
            var rewrite = rewrites[index];
            Boundary($"before-rewrite-{index}");
            WriteTextAtomic(Path.Combine(plan.StagingDirectory, ToPlatform(rewrite.To)), rewrite.NewContent);
            Boundary($"after-rewrite-{index}");
        }
    }

    private void ValidateStaged(RenamePlan plan)
    {
        Boundary("before-validation");

        var journal = plan.Journal;
        var mapping = journal.Entries.ToDictionary(entry => entry.From, entry => entry.To, StringComparer.Ordinal);
        var rewrites = journal.Rewrites.ToDictionary(rewrite => rewrite.From, StringComparer.Ordinal);

        var actual = new HashSet<string>(
            Directory.EnumerateFiles(plan.StagingDirectory, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(plan.StagingDirectory, file).Replace('\\', '/')),
            StringComparer.Ordinal);
        var expected = new HashSet<string>(
            plan.OriginalHashes.Keys.Select(relative => mapping.TryGetValue(relative, out var mapped) ? mapped : relative),
            StringComparer.Ordinal);

        if (!actual.SetEquals(expected))
        {
            var missing = string.Join(", ", expected.Except(actual).OrderBy(name => name, StringComparer.Ordinal));
            var unexpected = string.Join(", ", actual.Except(expected).OrderBy(name => name, StringComparer.Ordinal));
            throw new InvalidOperationException(
                $"The staged workflow does not match the rename map. Missing: [{missing}]. Unexpected: [{unexpected}].");
        }

        foreach (var original in plan.OriginalHashes)
        {
            var mapped = mapping.TryGetValue(original.Key, out var to) ? to : original.Key;
            var stagedPath = Path.Combine(plan.StagingDirectory, ToPlatform(mapped));
            if (rewrites.TryGetValue(original.Key, out var rewrite))
            {
                var text = File.ReadAllText(stagedPath);
                if (!string.Equals(text, rewrite.NewContent, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"The rewritten file \"{mapped}\" does not carry the expected content.");
                }

                continue;
            }

            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(stagedPath)));
            if (!string.Equals(hash, original.Value, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The bytes of \"{mapped}\" changed during the rename.");
            }
        }

        var stagedInventory = new HashSet<string>(actual, StringComparer.OrdinalIgnoreCase);
        foreach (var (oldValue, newValue) in plan.ChangedReferences)
        {
            if (ResolveReference(oldValue, plan.OriginalHashes.Keys) is null)
            {
                continue;
            }

            if (ResolveReference(newValue, stagedInventory) is null)
            {
                throw new InvalidOperationException($"The renamed reference \"{newValue}\" does not resolve to a staged file.");
            }
        }

        Boundary("after-validation");
    }

    private bool TryBuildPlan(
        string root,
        string sourceDirectory,
        string oldName,
        string newName,
        out RenamePlan plan,
        out Model_WorkflowScreenshotManagementResult failure)
    {
        plan = new RenamePlan();
        failure = Model_WorkflowScreenshotManagementResult.Ok();

        if (!Helper_WorkflowScreenshotName.TryNormalize(oldName, out var normalizedOld, out var oldError))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("InvalidName", oldError);
            return false;
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(newName, out var normalizedNew, out var newError))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("InvalidName", newError);
            return false;
        }

        if (!string.Equals(normalizedOld, oldName, StringComparison.Ordinal)
            || !string.Equals(normalizedNew, newName, StringComparison.Ordinal))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "InvalidName",
                "Both workflow names must already be normalized.");
            return false;
        }

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("SameName", "Choose a different workflow name.");
            return false;
        }

        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullSource = Path.GetFullPath(sourceDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var sourceError = string.Empty;
        if (!Directory.Exists(fullSource)
            || !Service_WorkflowScreenshotWorkflowCatalog.IsDirectChildWithoutLinks(fullRoot, fullSource, out sourceError))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "UnownedTarget",
                $"Refused \"{oldName}\": {(string.IsNullOrEmpty(sourceError) ? "the workflow folder was not found." : sourceError)}");
            return false;
        }

        string destinationDirectory;
        try
        {
            destinationDirectory = Path.GetFullPath(Path.Combine(fullRoot, newName))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("RenameInvalidMap", ex.Message);
            return false;
        }

        if (!string.Equals(Path.GetDirectoryName(destinationDirectory), fullRoot, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFileName(destinationDirectory), newName, StringComparison.Ordinal))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "RenameInvalidMap",
                "The new workflow name escapes the output folder.");
            return false;
        }

        var caseOnly = string.Equals(fullSource, destinationDirectory, StringComparison.OrdinalIgnoreCase);
        if (!caseOnly && IsDestinationTaken(fullRoot, fullSource, newName))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "TargetExists",
                $"A workflow named \"{newName}\" already exists.");
            return false;
        }

        if (HasLinkedPath(fullSource, out var linkedPath))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "RenameInvalidMap",
                $"Refused \"{oldName}\": the workflow contains a linked path ({linkedPath}).");
            return false;
        }

        var originalHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var file in Directory.EnumerateFiles(fullSource, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(fullSource, file).Replace('\\', '/');
                originalHashes[relative] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail(
                "RenameInvalidMap",
                $"The workflow files could not be read ({ex.Message}).");
            return false;
        }

        var planned = new List<(string From, string To, Enum_WorkflowScreenshotRenameRole Role)>();
        var topLevelRoles = new (Enum_WorkflowScreenshotRenameRole Role, string OldFile, string NewFile)[]
        {
            (Enum_WorkflowScreenshotRenameRole.Manifest, Helper_WorkflowScreenshotName.GetManifestFileName(oldName), Helper_WorkflowScreenshotName.GetManifestFileName(newName)),
            (Enum_WorkflowScreenshotRenameRole.Activity, Helper_WorkflowScreenshotName.GetActivityLogFileName(oldName), Helper_WorkflowScreenshotName.GetActivityLogFileName(newName)),
            (Enum_WorkflowScreenshotRenameRole.Controls, Helper_WorkflowScreenshotName.GetControlsFileName(oldName), Helper_WorkflowScreenshotName.GetControlsFileName(newName)),
            (Enum_WorkflowScreenshotRenameRole.Review, Helper_WorkflowScreenshotName.GetReviewSidecarFileName(oldName), Helper_WorkflowScreenshotName.GetReviewSidecarFileName(newName)),
            (Enum_WorkflowScreenshotRenameRole.Annotation, Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(oldName), Helper_WorkflowScreenshotName.GetAnnotationSpecFileName(newName)),
            (Enum_WorkflowScreenshotRenameRole.Video, Helper_WorkflowScreenshotName.GetVideoFileName(oldName), Helper_WorkflowScreenshotName.GetVideoFileName(newName)),
        };

        foreach (var file in Directory.EnumerateFiles(fullSource, "*", SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(file);
            foreach (var role in topLevelRoles)
            {
                if (string.Equals(fileName, role.OldFile, StringComparison.OrdinalIgnoreCase))
                {
                    planned.Add((fileName, role.NewFile, role.Role));
                    break;
                }
            }
        }

        foreach (var (folder, role) in new[]
                 {
                     ("raw", Enum_WorkflowScreenshotRenameRole.Raw),
                     ("annotated", Enum_WorkflowScreenshotRenameRole.Rendered),
                 })
        {
            var directory = Path.Combine(fullSource, folder);
            if (!Directory.Exists(directory))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
            {
                var fileName = Path.GetFileName(file);
                if (TryRenameEmbeddedFileName(fileName, oldName, newName, out var renamed))
                {
                    planned.Add(($"{folder}/{fileName}", $"{folder}/{renamed}", role));
                }
            }
        }

        planned.Sort((left, right) => string.CompareOrdinal(left.From, right.From));
        var mapping = planned.ToDictionary(item => item.From, item => item.To, StringComparer.Ordinal);
        var finalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var relative in originalHashes.Keys)
        {
            var finalName = mapping.TryGetValue(relative, out var mapped) ? mapped : relative;
            if (!finalNames.Add(finalName))
            {
                failure = Model_WorkflowScreenshotManagementResult.Fail(
                    "RenameInvalidMap",
                    $"More than one file would be named \"{finalName}\" after the rename.");
                return false;
            }
        }

        var operationId = Guid.NewGuid().ToString("N");
        var entries = new List<Model_WorkflowScreenshotRenameEntry>();
        for (var index = 0; index < planned.Count; index++)
        {
            var (from, to, role) = planned[index];
            var slash = to.LastIndexOf('/');
            var temp = slash < 0
                ? $".{operationId}.{index}.tmp"
                : $"{to[..slash]}/.{operationId}.{index}.tmp";
            entries.Add(new Model_WorkflowScreenshotRenameEntry { From = from, To = to, Temp = temp, Role = role });
        }

        var tryGetTextFailure = new List<Model_WorkflowScreenshotManagementResult>();
        var rewrites = new List<Model_WorkflowScreenshotRenameRewrite>();
        var changedReferences = new List<(string OldValue, string NewValue)>();
        foreach (var entry in entries)
        {
            if (entry.Role is not (Enum_WorkflowScreenshotRenameRole.Manifest
                or Enum_WorkflowScreenshotRenameRole.Activity
                or Enum_WorkflowScreenshotRenameRole.Review
                or Enum_WorkflowScreenshotRenameRole.Annotation))
            {
                continue;
            }

            var originalPath = Path.Combine(fullSource, ToPlatform(entry.From));
            string originalText;
            try
            {
                originalText = File.ReadAllText(originalPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                tryGetTextFailure.Add(Model_WorkflowScreenshotManagementResult.Fail(
                    "RenameInvalidMap",
                    $"The {entry.Role.ToString().ToLowerInvariant()} file \"{entry.From}\" could not be read ({ex.Message})."));
                break;
            }

            JsonObject? rootObject;
            try
            {
                rootObject = JsonNode.Parse(originalText, nodeOptions: null, s_documentOptions) as JsonObject;
            }
            catch (JsonException ex)
            {
                tryGetTextFailure.Add(Model_WorkflowScreenshotManagementResult.Fail(
                    "RenameInvalidMap",
                    $"The {entry.Role.ToString().ToLowerInvariant()} file \"{entry.From}\" is not valid JSON ({ex.Message})."));
                break;
            }

            if (rootObject is null)
            {
                tryGetTextFailure.Add(Model_WorkflowScreenshotManagementResult.Fail(
                    "RenameInvalidMap",
                    $"The {entry.Role.ToString().ToLowerInvariant()} file \"{entry.From}\" is not a JSON object."));
                break;
            }

            var references = new List<(string OldValue, string NewValue)>();
            if (ApplyRewrite(rootObject, entry.Role, oldName, newName, references))
            {
                rewrites.Add(new Model_WorkflowScreenshotRenameRewrite
                {
                    From = entry.From,
                    To = entry.To,
                    Role = entry.Role,
                    OriginalContent = originalText,
                    NewContent = rootObject.ToJsonString(WorkflowScreenshotJson.Options),
                });
                changedReferences.AddRange(references);
            }
        }

        if (tryGetTextFailure.Count > 0)
        {
            failure = tryGetTextFailure[0];
            return false;
        }

        plan = new RenamePlan
        {
            OldName = oldName,
            NewName = newName,
            SourceDirectory = fullSource,
            DestinationDirectory = destinationDirectory,
            StagingDirectory = Path.Combine(fullRoot, StagingPrefix + operationId),
            OriginalHashes = originalHashes,
            ChangedReferences = changedReferences,
            Journal = new Model_WorkflowScreenshotRenameJournal
            {
                OperationId = operationId,
                OldName = oldName,
                NewName = newName,
                StagingName = StagingPrefix + operationId,
                CreatedAtUtc = _timeProvider.GetUtcNow(),
                Entries = entries,
                Rewrites = rewrites,
            },
        };
        return true;
    }

    private static bool ApplyRewrite(
        JsonObject node,
        Enum_WorkflowScreenshotRenameRole role,
        string oldName,
        string newName,
        List<(string OldValue, string NewValue)> changedReferences)
    {
        switch (role)
        {
            case Enum_WorkflowScreenshotRenameRole.Manifest:
                node["workflowName"] = newName;
                if (node["activityFileName"] is JsonValue activityFile
                    && activityFile.TryGetValue<string>(out var activityName)
                    && string.Equals(
                        activityName,
                        Helper_WorkflowScreenshotName.GetActivityLogFileName(oldName),
                        StringComparison.OrdinalIgnoreCase))
                {
                    node["activityFileName"] = Helper_WorkflowScreenshotName.GetActivityLogFileName(newName);
                }

                if (node["steps"] is JsonArray steps)
                {
                    foreach (var step in steps.OfType<JsonObject>())
                    {
                        RewriteProperty(step, "fileName", oldName, newName, changedReferences);
                    }
                }

                if (node["video"] is JsonObject video)
                {
                    RewriteProperty(video, "fileName", oldName, newName, changedReferences);
                }

                return true;

            case Enum_WorkflowScreenshotRenameRole.Activity:
                node["workflowName"] = newName;
                return true;

            case Enum_WorkflowScreenshotRenameRole.Review:
            {
                var changed = false;
                if (node["workflowName"] is not null)
                {
                    node["workflowName"] = newName;
                    changed = true;
                }

                if (node["frames"] is JsonArray frames)
                {
                    foreach (var frame in frames.OfType<JsonObject>())
                    {
                        changed |= RewriteProperty(frame, "source", oldName, newName, changedReferences);
                        changed |= RewriteProperty(frame, "output", oldName, newName, changedReferences);
                    }
                }

                return changed;
            }

            case Enum_WorkflowScreenshotRenameRole.Annotation:
            {
                var changed = false;
                if (node["workflow"] is JsonValue workflowValue
                    && workflowValue.TryGetValue<string>(out var workflow)
                    && string.Equals(workflow, oldName, StringComparison.Ordinal))
                {
                    node["workflow"] = newName;
                    changed = true;
                }

                if (node["images"] is JsonArray images)
                {
                    foreach (var image in images.OfType<JsonObject>())
                    {
                        changed |= RewriteProperty(image, "source", oldName, newName, changedReferences);
                        changed |= RewriteProperty(image, "output", oldName, newName, changedReferences);
                    }
                }

                return changed;
            }

            default:
                return false;
        }
    }

    private static bool RewriteProperty(
        JsonObject node,
        string propertyName,
        string oldName,
        string newName,
        List<(string OldValue, string NewValue)> changedReferences)
    {
        if (node[propertyName] is not JsonValue value
            || !value.TryGetValue<string>(out var text)
            || string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (!TryRenameEmbeddedPath(text, oldName, newName, out var renamed)
            || string.Equals(renamed, text, StringComparison.Ordinal))
        {
            return false;
        }

        node[propertyName] = renamed;
        changedReferences.Add((text, renamed));
        return true;
    }

    private static bool TryRenameEmbeddedPath(string value, string oldName, string newName, out string renamed)
    {
        renamed = value;
        var fileName = Path.GetFileName(value);
        if (!TryRenameEmbeddedFileName(fileName, oldName, newName, out var renamedFile))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(value);
        renamed = string.IsNullOrEmpty(directory) ? renamedFile : Path.Combine(directory, renamedFile);
        return true;
    }

    private static void UndoEntry(string stagingDirectory, Model_WorkflowScreenshotRenameEntry entry)
    {
        var temp = FindFileExact(stagingDirectory, entry.Temp);
        var from = FindFileExact(stagingDirectory, entry.From);
        var to = FindFileExact(stagingDirectory, entry.To);

        if (temp is not null)
        {
            if (from is not null)
            {
                throw new IOException($"Both the original and the temporary file exist for \"{entry.From}\".");
            }

            MoveFileWithin(stagingDirectory, temp, entry.From);
            return;
        }

        if (from is null && to is not null)
        {
            MoveFileWithin(stagingDirectory, to, entry.Temp);
            MoveFileWithin(stagingDirectory, Path.Combine(stagingDirectory, ToPlatform(entry.Temp)), entry.From);
            return;
        }

        if (from is null)
        {
            throw new IOException($"The staged file \"{entry.From}\" could not be found.");
        }
    }

    private static string RequireFileExact(string root, string relativePath) =>
        FindFileExact(root, relativePath) ?? throw new IOException($"The workflow file \"{relativePath}\" is missing.");

    private static string? FindFileExact(string root, string relativePath)
    {
        var normalized = relativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var directory = Path.GetDirectoryName(normalized);
        var fileName = Path.GetFileName(normalized);
        var directoryPath = string.IsNullOrEmpty(directory) ? root : Path.Combine(root, directory);
        if (!Directory.Exists(directoryPath))
        {
            return null;
        }

        foreach (var file in Directory.EnumerateFiles(directoryPath))
        {
            if (string.Equals(Path.GetFileName(file), fileName, StringComparison.Ordinal))
            {
                return file;
            }
        }

        return null;
    }

    private static string? FindDirectoryExact(string root, string name)
    {
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            if (string.Equals(Path.GetFileName(directory), name, StringComparison.Ordinal))
            {
                return directory;
            }
        }

        return null;
    }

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

    private static bool IsDestinationTaken(string root, string sourceDirectory, string newName)
    {
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(root))
            {
                if (string.Equals(Path.GetFileName(directory), newName, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(
                        Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                        sourceDirectory,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            foreach (var file in Directory.EnumerateFiles(root))
            {
                if (string.Equals(Path.GetFileName(file), newName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }

        return Directory.Exists(Path.Combine(root, newName)) || File.Exists(Path.Combine(root, newName));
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

    private static void WriteJournal(string journalPath, Model_WorkflowScreenshotRenameJournal journal)
    {
        var json = JsonSerializer.Serialize(journal, WorkflowScreenshotJson.Options);
        var tempPath = journalPath + "." + journal.OperationId + ".tmp";
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, journalPath, overwrite: false);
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

    private static string ToPlatform(string relativePath) =>
        relativePath.Replace('/', Path.DirectorySeparatorChar);

    private sealed class RenamePlan
    {
        public string OldName { get; init; } = string.Empty;

        public string NewName { get; init; } = string.Empty;

        public string SourceDirectory { get; init; } = string.Empty;

        public string DestinationDirectory { get; init; } = string.Empty;

        public string StagingDirectory { get; init; } = string.Empty;

        public Model_WorkflowScreenshotRenameJournal Journal { get; init; } = new();

        public Dictionary<string, string> OriginalHashes { get; init; } = new(StringComparer.Ordinal);

        public List<(string OldValue, string NewValue)> ChangedReferences { get; init; } = [];
    }
}
