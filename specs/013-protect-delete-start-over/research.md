# Research: Protect Delete and Start Over

## Decision: one shared staged deletion service, synchronous under the caller-held writer lock

**Decision**: A new platform-neutral Core service, `Service_WorkflowScreenshotWorkflowDeletion`, owns the staged delete and the staged replacement. Its methods are synchronous and run under the per-output-root writer lock that the command layer, the session start and the video arm hold for the whole operation. `Recover` finishes or rolls back a pending journal.

**Rationale**: This is the shape the C02 rename engine and the C03 step editor already ship: the command layer takes `Service_WorkflowScreenshotOutputLock`, rechecks the session and calls a synchronous engine. `Service_WorkflowScreenshots.StartSessionAsync` already holds the same lock across the whole `_session.Start` call, and the lock is a non-reentrant `SemaphoreSlim` keyed by output root, so a primitive that acquired the lock itself would deadlock the Start Over path.

**Alternatives considered**: Making the primitive acquire the lock would force the session start to drop the lock around `_session.Start` and open a window for another writer. Putting the logic in `Service_WorkflowScreenshotWorkflowCommands` would duplicate it in the session and video paths.

## Decision: holding folder `.mtm-staging` and journal `.mtm-delete.journal.json` under the output root

**Decision**: The holding root is `<outputRoot>/.mtm-staging` with one uniquely named child per operation (`<operationId>`, a GUID `N`); the durable journal is `<outputRoot>/.mtm-delete.journal.json`, written atomically like the rename and step edit journals. Both names are the ones the spec proposes.

**Rationale**: `Directory.Move` is a rename on the same volume and the Microsoft Learn page for `Directory.Move(String, String)` lists `IOException` when the destination is on a different volume or already exists, so moving the workflow folder to a sibling holding folder is atomic and moves bytes rather than rewriting them (FR-006, FR-011). The journal sits beside the workflow folders so recovery finds it from the output root already known to every management action.

**Alternatives considered**: Staging in `%TEMP%` crosses volumes and falls back to copy-then-delete; the Recycle Bin needs shell interop and breaks Core purity; a sibling backup copy doubles disk use and rewrites bytes.

## Decision: confirmation is a Core request enforced by the primitive, not by the dialog

**Decision**: `Model_WorkflowScreenshotDestructiveRequest` carries the action (`Delete` or `StartOver`), the expected workflow name, the expected full folder path and the confirmed flag. The primitive refuses a missing or unconfirmed request with `ConfirmationRequired` and a name or path that no longer matches the folder resolved under the lock with `ConfirmationMismatch`. Paths compare as full paths, case-insensitively, after trailing separators are trimmed.

**Rationale**: The dialog is only one caller; a stale dialog or a host calling the command layer directly must still be refused, and a Core-enforced check can be tested without a window. Case-insensitive full-path comparison matches Windows directory identity and the spec's case-insensitive rule.

**Alternatives considered**: Checking only in the WinUI dialog leaves the Core surface destructive. Passing only the workflow name loses the folder the operator saw, so a changed output folder setting would silently retarget the delete.

## Decision: delete stages first and restores the previous take when the held copy cannot be removed

**Decision**: `Delete` writes the journal, moves the folder to the holding location, then removes the held copy. If that removal fails the previous take is moved back and the result is `CleanupFailed`; if the restore itself fails the journal stays and the result is `DeleteRecoveryRequired` with the holding path as the leftover location. A failure of the move to staging removes the journal and returns `DeleteFailed`, because nothing changed.

**Rationale**: FR-009 requires the original to be restored when the held copy cannot be removed, with the failure reported honestly. Keeping the journal when the restore fails lets the next management action finish the restore instead of losing the folder.

**Alternatives considered**: Returning success with a warning leaves the operator without the workflow. Deleting in place leaves nothing to restore, which is the current defect.

## Decision: Start Over stages, prepares the replacement, then commits or restores

**Decision**: `Start` calls `Stage`, then creates the folders, manifest, controls file and activity log as it does today, then calls `CommitReplacement`. Any failure during preparation calls `Restore`, which removes the partial replacement and moves the held folder back, and the start returns the preparation failure. A held copy that cannot be removed after a ready replacement leaves the new take visible and returns a successful start result carrying `CleanupNotice` and `LeftoverPath`.

**Rationale**: FR-007 and FR-008 put the replacement ahead of the removal; FR-009 keeps the ready new take when cleanup fails, because rolling back a valid new take would be worse than reporting the leftover.

**Alternatives considered**: Building the replacement in a temporary folder and swapping names moves the file paths stored in the manifest and activity log, so the manifest would record the wrong folder. Deleting first is the current defect.

## Decision: phase-aware journal recovered from the filesystem, idempotent

**Decision**: The journal records the action, workflow name, original folder path, holding path, phase (`Planned`, `Held`, `ReplacementPrepared`) and whether the replacement was prepared. Recovery derives progress from the filesystem: a `Planned` or `Held` journal whose folder is still held moves it back, a `ReplacementPrepared` journal removes the held copy, and a journal whose folders are already settled is deleted without touching anything else. A second pass finds no journal and changes nothing.

**Rationale**: Mirrors the rename and step edit recovery already shipped and makes a stop at any boundary recoverable. A journal phase alone would be stale after a crash between a move and the journal update, so the file system is the tiebreaker.

**Alternatives considered**: Trusting only the journal phase can delete a restored take or restore a ready one. Leaving the journal for manual cleanup breaks the rule that the next management action recovers.

## Decision: recovery on list is best-effort under a zero-wait lock

**Decision**: Every async management action runs `Recover` after taking the writer lock. The synchronous `List` runs it before listing only when `.mtm-delete.journal.json` exists and the writer lock can be taken immediately; otherwise the list shows what is on disk now. `Service_WorkflowScreenshotOutputLock` gains a synchronous `TryAcquire`.

**Rationale**: The spec asks for recovery on list as well as the other actions, but list is synchronous and read-only and must not block the UI on a lock another process holds. A busy lock means another management action is running and will recover itself.

**Alternatives considered**: Making list async breaks the host-facing interface. Recovering without the lock races another writer.

## Decision: the catalog skips the private staging folder

**Decision**: `Service_WorkflowScreenshotWorkflowCatalog.List` skips `.mtm-staging` silently.

**Rationale**: `.mtm-staging` passes `Helper_WorkflowScreenshotName.TryNormalize`, so without the skip a held take would be listed as a workflow folder or reported as a skip diagnostic. It is library-private data, not a workflow.

**Alternatives considered**: Naming it something `TryNormalize` rejects makes the catalog add a diagnostic on every list.

## Decision: live session state checked through a delegate before and after the lock

**Decision**: `DeleteAsync` keeps passing the host's live `isSessionActive` delegate and keeps its before-lock and after-lock checks. The session `Start` and video `ArmAsync` keep their live `IsActive` and `State` checks and gain an optional `isSessionActive` delegate rechecked under the lock.

**Rationale**: FR-004 asks for a live check even when the UI shows the action as available. Start Over from the initialize window stops its own capture session first, which the existing Start Over behaviour and tests rely on (FR-016), so the delegate reports the remaining sessions rather than the session being replaced.

**Alternatives considered**: Refusing whenever the capturing session is active breaks the existing Start Over-while-capturing behaviour. Trusting the window state is the defect the check exists to remove.

## Decision: the initialize window keeps its code-behind ContentDialog

**Decision**: Reuse the existing `ContentDialog` in `Window_WorkflowScreenshots_Initialize.xaml.cs`. Its content becomes a small `StackPanel` holding the exact name, the wrapped absolute folder path and the consequence text; `DefaultButton` stays `ContentDialogButton.Close`; a private flag and `IsPrimaryButtonEnabled` block re-entry while the replacement runs; the identity is resolved once before the dialog opens and passed to `StartOverAsync` as the confirmed request.

**Rationale**: Microsoft Learn documents that the `ContentDialog` Close button is the safe, non-destructive action, that it responds to the Escape key and the system back button and returns `ContentDialogResult.None`, and that `DefaultButton` sets the button that takes Enter. Resolving the identity once is what makes the stale check meaningful.

**Alternatives considered**: A XAML `ContentDialog` with `x:Bind` would move three strings into the view model for no test gain. Reading the name after the dialog closes defeats the identity check.

## Decision: additive result fields instead of a new result type per call path

**Decision**: `Model_WorkflowScreenshotManagementResult`, `Model_WorkflowScreenshotSessionStartResult` and `Model_WorkflowScreenshotVideoArmResult` gain `CleanupNotice` and `LeftoverPath`; the two session results gain `ErrorCode`. Existing factories keep their signatures and new fields default to empty.

**Rationale**: FR-009 needs an honest cleanup notice and the leftover location without breaking existing callers or the existing error codes. The management result already carries an error code, so the primitive maps into it unchanged.

**Alternatives considered**: Encoding the leftover path in the message makes it untestable and awkward for the UI. A new result type per call path triples the surface.

## Decision: remove `Service_WorkflowScreenshotWorkspace.DeleteWorkflow`

**Decision**: Delete the in-place recursive delete from the workspace service; the screenshot session and the video session are its only callers and both move to the primitive.

**Rationale**: FR-006 forbids deleting the visible folder in place, so a public method that does exactly that would leave a bypass.

**Alternatives considered**: Marking it obsolete keeps the bypass reachable.

## Decision: error code taxonomy

**Decision**: Keep `InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `DeleteFailed` and add `ConfirmationRequired`, `ConfirmationMismatch`, `TargetMissing`, `DeleteRecoveryRequired`, `CleanupFailed`, exactly as the spec names them.

**Rationale**: The new codes separate a missing confirmation, a stale identity, a vanished target, a failed cleanup with a coherent visible state and a recovery that still needs to run, so the UI can show the right message and the tests can pin the refusal.

**Alternatives considered**: Returning `DeleteFailed` for every failure hides whether a retry is safe and where leftover data sits.
