# Implementation Plan: Transactional workflow rename

## Summary

Workflow rename becomes a journaled transaction owned by a new platform-neutral Core service, `Service_WorkflowScreenshotWorkflowRename`. The existing command layer keeps its guards, session check and per-output-root writer lock, then hands the owned source folder to the engine, which builds and validates the complete old-to-new map, writes a durable journal, stages the folder and its files under unique temporary names on the same volume, rewrites only structured reference fields, validates the staged result, commits by moving the staged folder to the final name and removes the journal. Any failure before commit rolls back every move and restores the original metadata bytes; an interrupted operation is recovered from the journal by a later rename or the new `RecoverPendingRenameAsync` entry point. The change is Core-only: the 09-rename dialog is recorded as a contract for the management UI card.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Models/
    Model_WorkflowScreenshotRenameJournal.cs        # new: rename journal and move entry models
  Services/
    Service_WorkflowScreenshotWorkflowRename.cs     # new: map preflight, journal, staged moves, rewrites, validation, rollback, recovery
    Service_WorkflowScreenshotWorkflowCommands.cs   # changed: RenameAsync delegates to the engine; adds RecoverPendingRenameAsync
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotWorkflowCommandsTests.cs  # changed: C02 rename, collision, rollback, recovery and edge-case tests
specs/006-transactional-rename/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: one new Core service plus one model file, with the command layer keeping every existing guard and the writer lock. No WinUI project changes; the 09-rename dialog contract (busy, collision, progress, rollback, recovery) is recorded in the feature report and built by the management UI card.

## Call paths

```calls rename a workflow
  RenameAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:100
+   Service_WorkflowScreenshotWorkflowRename **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+     Rename() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       BuildMap() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       WriteJournal() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       StageMoves() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       RewriteMetadata() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       ValidateStaged() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       Commit() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
    TryResolveOwnedTarget() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:411
```
note: the guards, session check and writer lock stay in the command; the engine owns everything after the owned source folder is resolved.

```calls roll back a failed rename
  RenameAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:100
    Service_WorkflowScreenshotWorkflowRename @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+     Rollback() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+       Recover() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
```
note: an interruption boundary throws a distinct internal exception so the test simulates process death and skips rollback.

```calls recover a leftover journal
  RecoverPendingRenameAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs
    Service_WorkflowScreenshotWorkflowRename @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
+     Recover() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs
```
note: recovery runs under the same output-root lock and at the start of every rename.

## States

```states rename transaction
Planned: Journal written with the map and original metadata text, no path changed yet. (start)
Staged: Workflow folder sits under the unique staging name in the output root. (proposed)
Rewritten: Staged files carry the new names and structured references are updated. (proposed)
Validated: Staged inventory and references match the expected map. (proposed)
Committed: Staged folder moved to the new name and the journal removed. (final)
RolledBack: Original inventory restored and the journal removed. (final)
RollbackFailed: Rollback could not finish and the journal is kept for a later recovery. (proposed)
Planned -> Staged: stage folder
Staged -> Rewritten: rename files and rewrite metadata
Rewritten -> Validated: validate staged result
Validated -> Committed: commit move and cleanup
Planned -> RolledBack: failure before staging
Staged -> RolledBack: failure, rollback
Rewritten -> RolledBack: failure, rollback
Staged -> RollbackFailed: rollback fails
RollbackFailed -> RolledBack: recovery pass
grid:
Planned | Staged | Rewritten | Validated
Committed | RolledBack | RollbackFailed | .
```
note: an interruption after journal cleanup leaves the Committed state and recovery finds nothing to do.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:641-647 hl=647
    private static void WriteAtomic(string filePath, string content)
    {
        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, content);
            File.Move(tempPath, filePath, overwrite: true);
```
pin 647 `File.Move(tempPath, filePath, overwrite: true);`: replaces the metadata in place, so the original text must already be in the journal before a rewrite runs.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the journal, map, staged moves and recovery live in the platform-neutral Core service; the WinUI service keeps delegating through the existing command layer and no WinUI type is introduced. |
| II. Naming and Namespace Discipline | PASS — `Model_WorkflowScreenshotRenameJournal` and `Service_WorkflowScreenshotWorkflowRename` follow the repository prefixes; namespaces stay file-scoped and folder-matched; async entry points end in `Async`; the test class is named after the type it pins. |
| III. WinUI 3 View Purity | PASS — no view or XAML change in this card; the 09-rename dialog contract is recorded for the management UI card. |
| IV. Offline, Local-Only and Privacy Safe | PASS — local file system only; raw and rendered image bytes and video are moved and hash-checked, never rewritten; user text, notes and custom outputs are preserved. |
| V. Test-Backed Behaviour | PASS — focused xUnit + FluentAssertions tests cover the map, preflight refusals, failure injection at every boundary, interruption recovery and the edge cases. |
| VI. Small, Complete, Documented Surfaces | PASS — additive public surface (`RecoverPendingRenameAsync` and two result codes); the journal is schema-versioned; the existing result shape and error codes are kept; plan, research, data model and report are updated. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, no new package, zero new warnings. |

MTM-CONSTITUTION: PASS
