# Implementation Plan: Protect Delete and Start Over

## Summary

Deleting a workflow and starting one over both go through one shared Core deletion service that checks the confirmed workflow name and folder path, moves the owned folder into a private holding area before anything is removed, and only then retires or restores it. Start Over stages the previous take, builds and validates the new take at the workflow folder, then removes the held copy, and a failure at the move or during preparation puts the previous take back and reports it. The command layer and the screenshot and video session services delegate to that service under the existing per-output-root writer lock, an unfinished operation is journaled so the next management action finishes or rolls it back, and the initialize window's Start Over dialog shows the exact workflow and folder with Cancel as the default and a re-entry guard. The Delete dialog stays a documented contract because the management window that hosts it does not exist yet.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Models/
    Model_WorkflowScreenshotWorkflowDeletion.cs          # new: destructive request, deletion journal, stage handle and deletion result
    Model_WorkflowScreenshotWorkflowManagement.cs        # changed: management result gains CleanupNotice and LeftoverPath
    Model_WorkflowScreenshotPaths.cs                     # changed: session start result gains ErrorCode, CleanupNotice and LeftoverPath
    Model_WorkflowScreenshotVideoSession.cs              # changed: video arm result gains ErrorCode, CleanupNotice and LeftoverPath
  Services/
    Service_WorkflowScreenshotWorkflowDeletion.cs        # new: scoped staged deletion primitive, confirmation and identity checks, journal, stage, commit, restore, recovery
    Service_WorkflowScreenshotWorkflowCommands.cs        # changed: DeleteAsync takes the confirmed request, pending deletion recovery on every management action, RecoverPendingDeleteAsync
    Service_WorkflowScreenshotSession.cs                 # changed: Start Over stages the previous take, prepares the replacement, commits or restores
    Service_WorkflowScreenshotVideoSession.cs            # changed: video Start Over uses the same staged replacement
    Service_WorkflowScreenshotWorkflowCatalog.cs         # changed: skip the private staging folder in the list
    Service_WorkflowScreenshotOutputLock.cs              # changed: synchronous TryAcquire for best-effort list recovery
    Service_WorkflowScreenshotWorkspace.cs               # changed: in-place DeleteWorkflow removed
MTM_WinUI3_Library.Workflow_Screenshots/
  Services/
    IService_WorkflowScreenshotService.cs                # changed: confirmed DeleteWorkflowAsync overload, confirmation parameter on StartSessionAsync
    Service_WorkflowScreenshots.cs                       # changed: passes the confirmed request and the live session state
  ViewModels/
    ViewModel_WorkflowScreenshots_Initialize.cs          # changed: StartOverAsync takes the confirmed request and exposes the resolved target folder path
  Windows/
    Window_WorkflowScreenshots_Initialize.xaml.cs        # changed: Start Over dialog shows exact name and wrapped folder path, blocks re-entry
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotWorkflowDeletionTests.cs   # new: primitive confirmation, staging, failure, cleanup and recovery tests
    Service_WorkflowScreenshotWorkflowCommandsTests.cs   # changed: delete confirmation, staging failure, sibling safety and recovery-on-action tests
    Service_WorkflowScreenshotSessionTests.cs            # changed: Start Over confirmation, staged replacement and restore tests
    Service_WorkflowScreenshotVideoSessionTests.cs       # changed: video Start Over confirmation and staged replacement
Workflow_Screenshots_Spec.md                             # changed: Delete and Start Over bullets record confirmation, staging and recovery
specs/013-protect-delete-start-over/
  spec.md plan.md research.md data-model.md contracts/ tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: one new Core deletion service and model file; the command layer, both session services and the WinUI service delegate to it under the existing output-root writer lock. No management window is built in this card; the `11-delete` dialog is recorded as a contract.

## Call paths

```calls delete a confirmed workflow
  DeleteWorkflowAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:203
    DeleteAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:52
      TryResolveOwnedTarget() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:619
+     RecoverPending **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+     Delete **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+       Stage **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+       Restore **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
```
note: the guards, session recheck and writer lock stay in DeleteAsync; the primitive resolves the target inside the output root, journals, stages and removes.

```calls start a workflow over
  StartSessionAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:386
    Start() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:69
+     Stage **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+     CommitReplacement **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+     Restore **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
~     RollbackStart() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:513
```
note: the replacement folders, manifest, controls file and activity log are created after Stage and before CommitReplacement, so the previous take is restored on any failure.

```calls arm a video take over
  ArmAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs:115
+   Stage **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+   CommitReplacement **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
+   Restore **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs
~   TryDeleteFolder() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs:600
```
note: the video arm follows the same order and refuses a missing confirmation or a stale identity before the folder moves.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:104-112 hl=106
            try
            {
                Directory.Delete(directory, recursive: true);
                return Model_WorkflowScreenshotManagementResult.Ok(normalized);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotManagementResult.Fail("DeleteFailed", ex.Message);
            }
```
pin 106 `Directory.Delete(directory, recursive: true);`: the visible folder is never deleted in place; this becomes the staged primitive call after the confirmation and identity checks.

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:103-111 hl=105
            try
            {
                _workspace.DeleteWorkflow(repoRoot, workflowName, outputFolderRelativePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    $"Could not delete the existing workflow folder: {ex.Message}");
            }
```
pin 105 `_workspace.DeleteWorkflow`: the previous take is deleted before the replacement exists; it becomes Stage, then preparation, then CommitReplacement or Restore.

```csharp MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Initialize.xaml.cs:97-105 hl=101,104
        var confirm = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "Start over?",
            Content = $"This permanently deletes the existing \"{name}\" workflow folder (raw and annotated screenshots) and starts again at step 1.",
            PrimaryButtonText = "Delete and start over",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
```
pin 101 `Content`: the body names only the workflow; it gains the exact name, the wrapped absolute folder path and the consequence text.
pin 104 `DefaultButton`: Cancel is already the default button and stays so, which keeps Escape on Cancel.

## States

```states one destructive operation
Asking: Confirmation dialog open, nothing changed yet. (start) shows startover
Planned: Journal written in the output root, nothing moved yet.
Held: Previous take parked in the private holding folder.
Replaced: New take written at the workflow folder, previous take still held.
Unchanged: Cancelled, refused or stage failed, every file untouched. (final)
Removed: Held copy removed and journal cleared. (final)
Restored: Previous take back at its workflow folder, journal cleared. (final)
Leftover: New take visible, held copy could not be removed, cleanup reported. (final)
Asking -> Planned: operator confirms (proposed)
Asking -> Unchanged: cancel, dismiss or refusal (proposed)
Planned -> Held: folder moved to holding (proposed)
Planned -> Unchanged: stage move failed, journal cleared (proposed)
Held -> Replaced: replacement prepared (proposed)
Held -> Removed: delete removes the held copy (proposed)
Held -> Restored: preparation or removal failed, previous take returned (proposed)
Replaced -> Removed: held copy removed (proposed)
Replaced -> Leftover: held copy could not be removed (proposed)
grid:
Asking | Planned | Held | Replaced
Unchanged | . | Removed | .
. | . | Leftover | Restored
```
note: recovery after an interruption continues from the journal phase at the next management action.

## Screens

```screen startover Start over?
title: Start over? (changed)
row:
  text: Exact workflow name (changed) (1)
  text: Absolute folder path, wrapped (changed) (2)
  text: Consequence text (changed) (3)
row:
  button: Delete and start over (changed) (4)
  button: Cancel, the default (changed) (5)
```
1: **Exact name.** The dialog shows the workflow name resolved before it opened, not the text box value at click time.
2: **Full path.** The absolute folder path wraps across lines so a narrow window still shows the whole destination.
3: **Consequence.** The body says the folder, its raw and annotated screenshots and its manifest are replaced and the capture restarts at step 1.
4: **Processing.** The destructive button disables itself while the replacement runs, so a second press is ignored.
5: **Safe default.** Cancel keeps default focus and Escape returns Cancel; a failure message appears in the window after the dialog closes.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the confirmation request, journal, staged deletion primitive, restore and recovery live in the platform-neutral Core service; the WinUI service and the initialize window only pass the confirmed request and show the message, and no WinUI type enters Core. |
| II. Naming and Namespace Discipline | PASS — `Model_WorkflowScreenshotDestructiveRequest`, `Model_WorkflowScreenshotDeletionJournal`, `Model_WorkflowScreenshotDeletionStage`, `Service_WorkflowScreenshotWorkflowDeletion` and `WorkflowScreenshotDeletionInterruptedException` follow the repository prefixes; namespaces are file-scoped and match the folder; new async entry points end in `Async`; the new test class is named after the service it pins. |
| III. WinUI 3 View Purity | PASS — the initialize window keeps the existing code-behind `ContentDialog` pattern for view text, default button and the re-entry guard; the decision, the identity check and the replacement all stay in Core and the service, and the failure message binds through the existing view-model `NameErrorMessage`. |
| IV. Offline, Local-Only and Privacy Safe | PASS — local file system only; owned data is moved to a private holding folder under the output root and never rewritten; raw, annotated and video bytes are untouched; tests use synthetic fixtures under an owned temporary root. |
| V. Test-Backed Behaviour | PASS — focused xUnit + FluentAssertions tests cover confirmation, stale identity, active-session and busy refusals, staged replacement order, injected move and preparation failures, cleanup failure reporting, recovery at every phase and sibling and unowned folder safety. |
| VI. Small, Complete, Documented Surfaces | PASS — the surface is additive: new models and one Core service, optional result fields, a confirmation parameter on session start and a confirmed `DeleteWorkflowAsync` overload; the journal carries a schema version; the narrative Delete and Start Over bullets, data model and contracts document the change. |
| VII. Build and Platform Constraints | PASS — .NET 10, Windows App SDK 2.7.0, x64, no new package, no new warning. |

MTM-CONSTITUTION: PASS
