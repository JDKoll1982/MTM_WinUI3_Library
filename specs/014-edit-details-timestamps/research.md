# Research: Edit Details and Completion Timestamps

## Decision: one writer lock across the whole details edit, with the manifest loaded before the rename

**Decision**: `EditDetailsAsync` validates the workflow name and the requested new name, checks the live session before and under the output-root writer lock, then resolves the owned folder and loads the manifest before it calls the rename engine. A requested display name change runs through `Service_WorkflowScreenshotWorkflowRename.Rename` under that same lock instead of calling `RenameAsync` and taking the lock a second time. After a successful rename the edit resolves the renamed folder, reloads the manifest the rename engine rewrote, applies notes and completion, and saves it, all under the one lock.

**Rationale**: today `EditDetailsAsync` calls `RenameAsync`, which takes the lock, runs the rename, releases the lock, and then the edit takes the lock again. Between the two locks a session or another action can start, and a manifest that cannot be read or is missing is reported by the rename preflight as `UnownedTarget` instead of `ManifestUnreadable` or `ManifestMissing`. Loading the manifest first fixes the error codes FR-007 and the spec edge cases require, and holding one lock keeps a refused rename, a refused session check and a refused busy folder from leaving any part of the edit applied (FR-001, FR-008). A pending rename or step journal is still recovered inside the lock before the rename, matching `RenameAsync`, and the engine keeps its own validation, journal, staging, rollback and `RenameRecoveryRequired` rules unchanged.

**Alternatives considered**: keeping the `RenameAsync` call and only adding a session recheck after it leaves the double-lock window and the wrong error codes. Applying the notes and completion to the manifest before the rename breaks FR-001 because a refused rename would then leave the metadata applied.

## Decision: Completed records both dates, Incomplete records the end date and clears completion, In progress clears both

**Decision**: with `completion` supplied and `now = _timeProvider.GetUtcNow()`, Completed sets `WorkflowCompletedAtUtc ??= now` and `EndedAtUtc ??= now`; In progress sets both fields to null; Incomplete sets `WorkflowCompletedAtUtc = null` and `EndedAtUtc ??= now`. A null completion leaves the status, `EndedAtUtc` and `WorkflowCompletedAtUtc` untouched. Saving the same status again keeps every already recorded date because every assignment is either null-clearing for the state that forbids it or `??=` for the state that records it.

**Rationale**: FR-004 and acceptance scenarios 2.1 to 2.6 name these exact outcomes, including keeping an earlier end date when Completed is set later and keeping a recorded end date when Incomplete is saved. The current Completed branch only sets `WorkflowCompletedAtUtc`, so a Completed workflow from the details edit has no end date; that is the defect the first failing test reproduces.

**Alternatives considered**: copying the screenshot session's `MarkWorkflowCompleted`, which sets only the completion time, contradicts the spec's "Completed records both". Overwriting existing dates would lose the earlier end date the spec says to keep.

## Decision: the manifest store deletes its temporary file when a save fails

**Decision**: `Service_WorkflowScreenshotManifestStore.Save` keeps writing `<manifest>.tmp` and moving it over the manifest, but wraps the write and move in a `try` block that, on any exception, deletes the temporary file when it exists and rethrows the original exception. The command layer's existing catch maps `IOException`, `UnauthorizedAccessException` and `JsonException` to `SaveFailed`.

**Rationale**: FR-007 and acceptance 4.2 require a save of a readable but locked manifest to fail with `SaveFailed`, leave the manifest bytes and folder contents identical, leave no temporary file, and succeed when the same values are retried after the unlock. Today `File.Move` over a held manifest throws and leaves `.tmp` beside the manifest.

**Alternatives considered**: `File.Replace` still needs a temporary file and a destination backup and does not remove the cleanup requirement. A unique temporary name also needs the same cleanup and adds no behaviour the locked case needs.

## Decision: manifest error codes take precedence over the rename

**Decision**: for an edit that also changes the display name, resolve the owned folder, load the manifest and map a read failure (`IOException`, `UnauthorizedAccessException`, `JsonException`) to `ManifestUnreadable` and a missing manifest to `ManifestMissing` before the rename engine runs. A valid manifest then lets the rename run; its own `InvalidName`, `TargetExists`, `RenameInvalidMap`, `RenameFailed` and `RenameRecoveryRequired` results are returned unchanged and the notes and completion are not applied.

**Rationale**: the spec edge cases say a locked or non-JSON manifest is refused as unreadable and a folder without a manifest as missing, even when the same draft carries a new display name. The rename ownership check currently folds an unreadable manifest into `UnownedTarget`, which would break FR-007 for a combined edit. A display name identical to the current name is treated as no rename and only notes and completion are saved, as acceptance scenario 1.4 and the edge cases require.

**Alternatives considered**: letting the rename engine run first returns the wrong error code for locked and legacy folders. Reordering the manifest write before the rename would apply metadata when the rename is later refused.

## Decision: duplicate target and case-only rename rules stay with the existing rename engine

**Decision**: no rule in `Service_WorkflowScreenshotWorkflowRename` changes. Its `IsDestinationTaken` check refuses an exact or case-insensitive collision with `TargetExists` before any file moves, and its case-only branch allows a rename that differs only by letter case. Tests pin both through the edit details entry point and compare the hash inventory of both workflows for the duplicate case.

**Rationale**: FR-009, FR-011 and the non-goals keep the rename rules unchanged, and the engine already carries the journal, staging and rollback behaviour.

**Alternatives considered**: none that stays inside this card's scope.

## Decision: notes are trimmed metadata and blank notes clear the field

**Decision**: keep `manifest.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();`. A null, empty or whitespace-only value clears the notes; surrounding whitespace is removed from stored text.

**Rationale**: FR-002 and the edge case that spaces or line breaks count as an empty notes field. The manifest JSON omits null notes under the shared serializer's `WhenWritingNull` setting, which is the existing schema behaviour.

**Alternatives considered**: storing an empty string instead of clearing creates a second empty representation in the manifest.

## Decision: a hand-set status edits only manifest metadata and the capture mode stays read-only

**Decision**: the completion and notes assignments touch only `Notes`, `Completion`, `WorkflowCompletedAtUtc` and `EndedAtUtc` on the loaded manifest, then call `_manifestStore.Save`. The edit has no capture-mode parameter, so `CaptureMode`, `Video`, `Steps` and every other file stay as they were. Tests hash every file in the workflow folder other than the manifest and compare the manifest's step list and video metadata before and after for both screenshot and video workflows.

**Rationale**: FR-003, FR-006 and acceptance scenarios 3.1 to 3.4. `Service_WorkflowScreenshotManifestStore.Validate` still checks the video metadata on save, so an untouched valid video manifest round-trips.

**Alternatives considered**: reusing session completion methods would also overwrite session fields such as `EndedAtUtc` on the activity log and is not a metadata-only edit.

## Decision: tests extend the existing service test classes and reuse the owned temporary root helpers

**Decision**: add the C05 tests to `Service_WorkflowScreenshotWorkflowCommandsTests` and one save-cleanup test to `Service_WorkflowScreenshotManifestTests`, using the existing `TempDirectory`, `TestTimeProvider`, `CreateScreenshotWorkflow` and `HashInventory` helpers and a small video workflow factory in the same test class. A locked manifest is held with `FileShare.None` for the unreadable case and `FileShare.Read` for the readable but unreplaceable case, matching the lock patterns already used in the suite. A refused rename uses a locked sidecar file so the rollback path is exercised with the same draft.

**Rationale**: the constitution asks for focused xUnit tests with FluentAssertions named after the pinned service, deterministic clocks and an owned temporary root; the existing suite already has those helpers and lock patterns. The test class is the one that pins `Service_WorkflowScreenshotWorkflowCommands`.

**Alternatives considered**: a new test class would duplicate the workflow factories and inventory helper for no gain.

## Decision: `10-details` is recorded as a Core integration contract and no separate contracts document is written

**Decision**: the management window and Edit details dialog are owned by the management UI card, so this card keeps the `IService_WorkflowScreenshotService.EditWorkflowDetailsAsync` signature unchanged and records the `10-details` contract in `data-model.md` and the verification evidence using the exact dialog copy from the spec. The design-document dispatch decided the spec names no new or changed public interface, so no `contracts/` file is written.

**Rationale**: FR-012 asks for a distinct result for the `10-details` view as the integration contract for the Edit details dialog; the spec's exact values fix the title, field labels, read-only mode text and buttons. Keeping the existing signature also satisfies the "keep existing public method signatures" rule.

**Alternatives considered**: adding a new UI-facing result type or dialog code would exceed the card's non-goals.

## Decision: the narrative spec records the tightened behaviour

**Decision**: extend the **Edit details** bullet in `Workflow_Screenshots_Spec.md` to name the three completion transitions, the kept dates on repeated saves and the guarantee that a locked manifest fails without leaving a temporary file.

**Rationale**: the constitution keeps the module narrative in sync with code, and the C05 card points at that section of the narrative spec.

**Alternatives considered**: leaving the bullet as "timestamps maintained" hides the exact rules the tests now pin.
