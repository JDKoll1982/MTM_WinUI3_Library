# Tasks: Edit Details and Completion Timestamps

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order. Each card check C05.01-C05.04 sits on exactly one test task line. The plan changes two Core files, `Service_WorkflowScreenshotWorkflowCommands.cs` and `Service_WorkflowScreenshotManifestStore.cs`, and extends the two test classes that pin them, so every task that edits one of those shared files is a single-task wave in the stated order.

## Phase 1: Setup

None: the Core service project, the Screenshots test project, xUnit with FluentAssertions, the shared temporary-folder fixture and the shared test clock already exist, and this change adds no package, project file or source file.

## Phase 2: Foundational

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotManifestTests.cs

### Tests

**Wave 1 — test first (fails today: `File.Move` over a held manifest leaves `<manifest>.tmp` behind):**

- [x] T001 Add the save-cleanup reproduction under an owned temporary root: write a valid screenshot manifest, hold it open for reading with `FileShare.Read` so it can be loaded but not replaced, call `Service_WorkflowScreenshotManifestStore.Save` and assert it throws, the manifest bytes are unchanged and no `<manifest>.json.tmp` file exists beside it; then release the lock and assert the same save succeeds with every value applied and no temporary file left · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotManifestTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (persistence shared by every details save):**

- [x] T002 Wrap the temporary-file write and the `File.Move` in `Service_WorkflowScreenshotManifestStore.Save` so a failed write or replace deletes `tempPath` when it exists and rethrows the original exception, leaving the manifest bytes unchanged and no temporary file beside the manifest · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs

## Phase 3: US1 (P1) — Edit a workflow's display name, notes and read-only mode

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

### Tests

**Wave 1 — tests first (written before the implementation wave and run against today's command before it changes):**

- [x] T003 [US1] C05.01 Add the display-name, notes and read-only-mode tests through `EditDetailsAsync` only: a new valid display name with new notes moves the workflow folder and its manifest through the existing transactional rename and stores the trimmed notes on the renamed manifest; notes holding only spaces or line breaks clear the notes field; a display name left empty or identical to the current name performs no rename while the other fields still save; a display name differing only by letter case is allowed; an invalid new name returns `InvalidName` with nothing changed; and a video workflow keeps capture mode `"video"`, its video file and its manifest video metadata after the save, with no part of the edit able to change the capture mode · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (command layer):**

- [x] T004 [US1] Consolidate the details edit into one output-root writer lock in `EditDetailsAsync`: validate the workflow name and the requested new name through `Helper_WorkflowScreenshotName.TryNormalize` and return `InvalidName` for an invalid new name; check the live session before and under the lock; take the writer lock once and return `Busy` when another management action holds it; recover the pending deletion, rename and step-edit journals inside the lock; resolve the owned folder; treat a display name identical to the current name (ordinal) as no rename instead of `SameName`; run a changed name through the existing rename engine `Service_WorkflowScreenshotWorkflowRename.Rename(outputRoot, sourceDirectory, normalized, normalizedNew)` under that same lock instead of calling `RenameAsync`; resolve the renamed folder and reload the manifest the rename engine rewrote; apply `manifest.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()`; save through the manifest store and keep the existing result shape (data-model.md Model_WorkflowScreenshotManifest.Notes, WorkflowName, CaptureMode, Video, Steps; Model_WorkflowScreenshotManagementResult.Success, ErrorCode, ErrorMessage, WorkflowName) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: the display name, notes and read-only capture mode work through the details edit for screenshot and video workflows, the rename still runs through the transactional engine, and the C05.01 tests pass.

## Phase 4: US2 (P1) — Completion status governs the end and completion dates

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs (extended)

### Tests

**Wave 1 — test first (fails today: the Completed branch records only the completion date):**

- [x] T005 [US2] C05.02 Add the completion-transition tests with a fixed `TestTimeProvider`: In progress clears a recorded end date and completion date; Completed records both dates from the clock when missing; Completed keeps an earlier end date and records only the missing completion date; Incomplete records the end date from the clock when missing, keeps an existing end date and clears the completion date; Completed saved again keeps both recorded dates; a null completion status leaves the status, the end date and the completion date exactly as they were; and each saved status stores the exact strings `"InProgress"`, `"Completed"` and `"Incomplete"` · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (command layer):**

- [x] T006 [US2] Apply the completion rules in `EditDetailsAsync` from `_timeProvider.GetUtcNow()` when a completion status is supplied: write `manifest.Completion`; Completed sets `WorkflowCompletedAtUtc ??= now` and `EndedAtUtc ??= now`; In progress sets both to null; Incomplete sets `WorkflowCompletedAtUtc = null` and `EndedAtUtc ??= now`; and a null completion leaves the status and both dates untouched (data-model.md Model_WorkflowScreenshotManifest.Completion, EndedAtUtc, WorkflowCompletedAtUtc) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: every completion transition yields the exact dates from the injected clock and a notes-only save leaves the status and both dates untouched; the C05.02 tests pass.

## Phase 5: US3 (P1) — A hand-set status stays separate from captured and review evidence

**Files**: none in Core: this story pins the metadata-only write landed in T004 and T006

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs (extended)

### Tests

**Wave 1 — tests first (written and run against the Phase 4 code; any failure is a defect in T004 or T006):**

- [x] T007 [US3] C05.03 Add the evidence-invariant tests for screenshot and video workflows: build a screenshot workflow with raw images, annotated images, a review sidecar, an annotation file, a controls file and an activity log, and a video workflow with a video file and manifest video details (a small video workflow factory in the same test class); drive every completion transition and an empty notes field through `EditDetailsAsync` on both; assert only the manifest's `notes`, `completion`, `endedAtUtc` and `workflowCompletedAtUtc` change, a SHA-256 inventory of every other file in the workflow folder stays byte-identical (add a manifest-excluding inventory helper beside `HashInventory`), the manifest's step list and video metadata are unchanged, and the workflow list reports the saved notes and status with the same capture mode and step or video count · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

None: T004 and T006 write only the manifest's `Notes`, `Completion`, `EndedAtUtc` and `WorkflowCompletedAtUtc`, so no new code path is added here.

**Checkpoint**: a hand-set status and an empty notes field leave every captured, video and review file byte-identical for both capture modes; the C05.03 tests pass.

## Phase 6: US4 (P2) — Locked files and duplicate names refuse cleanly and keep the operator's entries

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs (extended)

### Tests

**Wave 1 — test first (fails today: a combined edit with a locked manifest reports the rename preflight's `UnownedTarget` instead of `ManifestUnreadable`):**

- [x] T008 [US4] C05.04 Add the locked-file, refused-rename and duplicate-target tests: a manifest held open exclusively with `FileShare.None` refuses the details edit as `ManifestUnreadable` with a byte-identical folder inventory and no temporary file, even when the same draft carries a new display name; a manifest readable but not replaceable with `FileShare.Read` refuses as `SaveFailed`, leaves the manifest bytes and every other file identical, leaves no `.tmp` file, and the same values succeed once the lock is released; a combined draft of a new display name, notes and a completion status whose rename is refused by a locked sidecar file returns `RenameFailed`, keeps the original name, applies neither notes nor status, and the same draft succeeds after the lock is released; a legacy folder with no manifest refuses as `ManifestMissing` and a manifest whose text is not valid JSON refuses as `ManifestUnreadable`, both with nothing written; and a display name already used by another workflow, exactly or differing only by letter case, returns `TargetExists` with both workflows byte-identical and neither notes nor status changed · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (command layer):**

- [x] T009 [US4] Resolve the owned folder and load the manifest before the rename engine runs in `EditDetailsAsync`: map a read failure (`IOException`, `UnauthorizedAccessException`, `JsonException`) to `ManifestUnreadable` and a null manifest to `ManifestMissing` before the display-name change reaches the rename engine; return a refused rename's own `InvalidName`, `TargetExists`, `RenameInvalidMap`, `RenameFailed` or `RenameRecoveryRequired` unchanged with the notes and completion unapplied, so the same draft applies once the cause is removed (data-model.md Model_WorkflowScreenshotManifest.Notes, Completion; Model_WorkflowScreenshotManagementResult.ErrorCode) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: locked, malformed and legacy manifests, a refused rename and a duplicate target refuse cleanly with no file changed and no temporary file, and repeating the same draft after the cause is removed applies name, notes and status together; the C05.04 tests pass.

## Phase 7: Polish

**Files**: Workflow_Screenshots_Spec.md, specs/014-edit-details-timestamps/mtm-verification.md, specs/014-edit-details-timestamps/mtm-mcp.json

**Wave 1 — independent (different files):**

- [x] T010 [P] Update the narrative specification's **Edit details** bullet (lines 165-168) to record the exact completion rules (In progress clears both dates, Completed records both, Incomplete records the end date and clears completion), the kept dates on a notes-only save and on saving the same status again, and the guarantee that a locked manifest fails without leaving a temporary file · Workflow_Screenshots_Spec.md

- [x] T011 [P] Validate against Success Criteria: run the focused C05 edit-details tests, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project, the Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` reporting zero warnings and zero errors, `python -B eng/check-layout.py .` and `pwsh -NoProfile -File eng/verify-ci.ps1`; record the commands, test counts and exit codes · specs/014-edit-details-timestamps/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task:**

- [x] T012 Complete the feature report and MCP evidence: the check-to-test map for the four card checks, distinct recorded results for the `10-details` integration contract (dialog copy `Edit workflow details`, `Display name`, `Notes`, `Completion status`, `Mode Screenshots · Read-only`, `Cancel`, `Save changes`, calling the unchanged `IService_WorkflowScreenshotService.EditWorkflowDetailsAsync(string workflowName, string? newName, string? notes, Enum_WorkflowScreenshotWorkflowCompletion? completion)`) (data-model.md Edit details draft.Display name, Notes, Completion status, Capture mode), the gate lines with real receipts, and one disposition for each of serena, microsoft-learn, context7, winapp and sonarqube · specs/014-edit-details-timestamps/mtm-verification.md, specs/014-edit-details-timestamps/mtm-mcp.json

## Dependencies & Execution Order

- Foundational (T001, T002) then US1 (T003 tests, T004 single-lock edit) then US2 (T005 tests, T006 completion rules) then US3 (T007 evidence tests) then US4 (T008 tests, T009 manifest preflight before rename) then Polish (T010 narrative spec in parallel with T011 validation, then T012 report and MCP dispositions). Every phase waits for the phase before it.
- Waves per phase: Phase 2 has two waves: the save-cleanup reproduction (T001), then the store fix (T002). US1: tests (T003), then the command layer (T004). US2: tests (T005), then the command layer (T006). US3: one wave, tests only (T007). US4: tests (T008), then the command layer (T009). Polish: narrative spec and validation in parallel (T010, T011), then the report and MCP dispositions (T012).
- Inside each story the test task runs first. The two shared files are the command layer `Service_WorkflowScreenshotWorkflowCommands.cs` (T004, T006, T009) and the test class `Service_WorkflowScreenshotWorkflowCommandsTests.cs` (T003, T005, T007, T008); each of those tasks is a single-task wave in the stated order, so the phases run strictly one after another. Every other path named above has exactly one owner task: `Service_WorkflowScreenshotManifestStore.cs` and `Service_WorkflowScreenshotManifestTests.cs` in Phase 2, `Workflow_Screenshots_Spec.md` in T010, and the feature evidence files in T011 and T012.
- Card checks: C05.01 is proven by T003, C05.02 by T005, C05.03 by T007 and C05.04 by T008; each check ID appears on that one task line only.
