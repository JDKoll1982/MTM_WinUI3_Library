# Tasks: Protect Delete and Start Over

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order. Each card check C04.01-C04.04 sits on exactly one test task line. `Service_WorkflowScreenshotWorkflowDeletion.cs` is the one shared engine and `Service_WorkflowScreenshotWorkflowCommands.cs` the one shared command layer, so each task that extends them is a single-task wave in the stated order.

## Phase 1: Setup

None: the Core service project, the Screenshots test project, xUnit with FluentAssertions and the local CI script already exist, and this change adds no package.

## Phase 2: Foundational

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowDeletion.cs (new), MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowManagement.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotPaths.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs

**Wave 1 — independent (different files):**

- [x] T001 [P] Add the destructive request, deletion journal, deletion stage and deletion result models with the `Delete` and `StartOver` action constants, the `Planned`, `Held` and `ReplacementPrepared` phase constants, the error code constants (existing `InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `DeleteFailed` and new `ConfirmationRequired`, `ConfirmationMismatch`, `TargetMissing`, `CleanupFailed`, `DeleteRecoveryRequired`) and the `Ok`, `Failed` and `Cleanup` factories (data-model.md Model_WorkflowScreenshotDestructiveRequest.Action, WorkflowName, ExpectedFolderPath, Confirmed; Model_WorkflowScreenshotDeletionJournal.SchemaVersion, OperationId, Action, WorkflowName, OriginalFolderPath, HoldingPath, Phase, ReplacementPrepared, CreatedAtUtc; Model_WorkflowScreenshotDeletionStage.OutputRoot, WorkflowName, OperationId, OriginalFolderPath, HoldingPath, JournalPath; Model_WorkflowScreenshotDeletionResult.Success, ErrorCode, ErrorMessage, CleanupNotice, LeftoverPath, Stage) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowDeletion.cs

- [x] T002 [P] Extend the management, session start and video arm result models with `ErrorCode`, `CleanupNotice` and `LeftoverPath` defaulting to empty while every existing factory keeps its signature (data-model.md Model_WorkflowScreenshotManagementResult.CleanupNotice, LeftoverPath; Model_WorkflowScreenshotSessionStartResult.ErrorCode, CleanupNotice, LeftoverPath; Model_WorkflowScreenshotVideoArmResult.ErrorCode, CleanupNotice, LeftoverPath) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowManagement.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotPaths.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs

**⟶ Wait for Wave 1 to finish, then:**

## Phase 3: US1 (P1) — Confirm each destructive action with the exact workflow and folder

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs (new), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs (new), MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

### Tests

**Wave 1 — tests first (fail against today's command, session and video APIs):**

- [x] T003 [US1] C04.01 Add the confirmation, identity and live-session refusal tests, driving the public API only: a delete or a start over with no request or an unconfirmed request returns ConfirmationRequired and leaves the workflow folder byte-identical; a request naming another workflow name, or the right name at a folder path that no longer matches after the output folder setting changed, returns ConfirmationMismatch; a request for a folder that disappeared returns TargetMissing; cancelling leaves no `.mtm-delete.journal.json`, no `.mtm-staging` entry and starts no session; a live capture or recording session refuses as SessionActive even when the window reports idle, and a session that becomes active between the pre-lock check and the writer lock is refused with nothing changed; a confirmed request with the exact name and folder changes only that workflow · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (creates the shared engine):**

- [x] T004 [US1] Implement the destructive request validation and identity checks in the new shared Core deletion service: the action must be `Delete` or `StartOver`; the workflow name is normalised through `Helper_WorkflowScreenshotName.TryNormalize`; the expected folder path compares as `Path.GetFullPath` with trailing separators trimmed, case-insensitive, against the folder resolved under the caller's lock; a null or unconfirmed request returns ConfirmationRequired, a name or path mismatch returns ConfirmationMismatch, a vanished folder returns TargetMissing, a path outside the output root, a non-direct child, a linked path or a folder with no owned manifest returns UnownedTarget, and an unresolvable root or name returns InvalidOutputRoot or InvalidName (data-model.md Model_WorkflowScreenshotDestructiveRequest.Action, WorkflowName, ExpectedFolderPath, Confirmed; Model_WorkflowScreenshotDeletionResult.Success, ErrorCode, ErrorMessage) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (threads the confirmed request through both destructive call paths):**

- [x] T005 [US1] Thread the confirmed request through both call paths: `DeleteAsync` takes the confirmed request and keeps the live session check before and after it holds the per-output-root writer lock, refusing missing or stale confirmation inside the lock; the WinUI service exposes the confirmed `DeleteWorkflowAsync` overload and passes the live session state and the resolved folder path; `StartSessionAsync`, the screenshot session `Start` and the video `ArmAsync` accept the confirmation parameter and recheck the live session state under the lock · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs

**Checkpoint**: an unconfirmed, mismatched or active-session delete or start over is refused with nothing changed; the C04.01 tests pass.

## Phase 4: US2 (P1) — Start Over keeps the previous take until the new take is ready

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkspace.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCatalog.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs (extended)

### Tests

**Wave 1 — tests first (fail against the in-place delete of today):**

- [x] T006 [US2] C04.02 Add the shared-primitive and replacement-order tests: delete and start over both run through the one scoped Core deletion primitive; Start Over moves the previous take into the private holding folder `.mtm-staging/<operationId>` before any new folder or manifest exists; the replacement folders, manifest, controls file and activity log are written and validated before the held copy is removed; a Start Over of a name with no folder starts a new take without staging or a confirmation; the video take arms in the same order; the previous take is never deleted in place and no file inside it is rewritten · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (extends the shared engine):**

- [x] T007 [US2] Implement the journal, stage and replacement commit in the shared deletion service: atomic write of the schema-versioned journal to `<outputRoot>/.mtm-delete.journal.json` before the first filesystem change; Stage moves the owned folder to `<outputRoot>/.mtm-staging/<operationId>` with a same-volume `Directory.Move` and records the Held phase; CommitReplacement removes the held copy, removes the holding root when empty and clears the journal, returning success with CleanupNotice and LeftoverPath when the held copy cannot be removed; Restore removes a partial replacement, moves the held copy back to its original folder and clears the journal (data-model.md Model_WorkflowScreenshotDeletionJournal.SchemaVersion, OperationId, Action, WorkflowName, OriginalFolderPath, HoldingPath, Phase, ReplacementPrepared, CreatedAtUtc; Model_WorkflowScreenshotDeletionStage.OutputRoot, WorkflowName, OperationId, OriginalFolderPath, HoldingPath, JournalPath; Model_WorkflowScreenshotDeletionResult.CleanupNotice, LeftoverPath, Stage) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (session, video, workspace and catalog):**

- [x] T008 [US2] Build the Start Over replacement after the stage and before the commit: session `Start` stages the previous take, creates the workflow folders, manifest, controls file and activity log at the workflow folder, validates them, then commits the replacement or restores the previous take on any preparation failure; video `ArmAsync` follows the same order; remove the in-place `Service_WorkflowScreenshotWorkspace.DeleteWorkflow`; the workflow catalog skips the private `.mtm-staging` folder so a held take is never listed as a workflow or a diagnostic (data-model.md Model_WorkflowScreenshotSessionStartResult.ErrorCode, CleanupNotice, LeftoverPath; Model_WorkflowScreenshotVideoArmResult.ErrorCode, CleanupNotice, LeftoverPath) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkspace.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCatalog.cs

**Checkpoint**: Start Over moves the previous take aside, prepares the new take and only then retires the held copy, and the video take follows the same order; the C04.02 tests pass.

## Phase 5: US3 (P1) — Delete uses the same scoped primitive and leaves neighbours alone

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs (extended)

### Tests

**Wave 1 — tests first (fail against the in-place delete of today):**

- [x] T009 [US3] C04.04 Add the delete, ownership and neighbour-safety tests: every test creates its fixtures only under an owned temporary root it removes afterwards and never touches a real workflow folder; delete of a confirmed workflow removes it from the output root and from the workflow list and leaves no held copy; a sibling workflow with a similar name (`Receiving` beside `Receiving - Take 2`), an unowned folder and every other file in the output root keep their exact paths and SHA-256 hashes; an unowned folder, a path escaping the output root, a non-direct child and a folder containing a linked path are refused before anything moves and stay unchanged; a busy output-root writer lock refuses as Busy with nothing changed · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (extends the shared engine):**

- [x] T010 [US3] Implement the staged Delete in the shared deletion service: write the Planned journal, Stage the owned folder, remove the held copy and clear the journal on success; a failed move clears the journal and returns DeleteFailed with nothing moved; a failed removal moves the held copy back to its original folder and returns CleanupFailed with its cleanup notice; a failed restore keeps the journal and returns DeleteRecoveryRequired with the leftover holding path (data-model.md Model_WorkflowScreenshotDeletionJournal.Phase, HoldingPath, OriginalFolderPath; Model_WorkflowScreenshotDeletionResult.CleanupNotice, LeftoverPath, ErrorCode) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (extends the shared command layer):**

- [x] T011 [US3] Delegate `DeleteAsync` to the staged primitive under the existing guards, live-session recheck and output-root writer lock, map the primitive result into `Model_WorkflowScreenshotManagementResult` (error code, message, CleanupNotice, LeftoverPath) and remove the in-place recursive `Directory.Delete` from the command layer (data-model.md Model_WorkflowScreenshotManagementResult.CleanupNotice, LeftoverPath) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: Delete runs through the same staged primitive and leaves every sibling workflow, unowned folder and parent file byte-identical; the C04.04 tests pass.

## Phase 6: US4 (P2) — Interrupted or failed work is recovered and reported honestly

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotOutputLock.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs (extended)

### Tests

**Wave 1 — tests first (fail against today's delete and start over):**

- [x] T012 [US4] C04.03 Add the failure and recovery tests: an injected failure at the move to holding, at replacement folder creation and at the manifest write restores the byte-identical previous take and leaves no journal, no holding copy and no partial replacement, and the retry after the cause is cleared succeeds; a failed removal of the held copy after a delete restores the original workflow and reports CleanupFailed with the leftover location; a failed removal after a ready replacement keeps the new take visible and reports CleanupNotice and LeftoverPath; a held copy that cannot be removed at all is reported honestly with its leftover path in DeleteRecoveryRequired; an operation interrupted at Planned, Held and ReplacementPrepared is recovered by the next management action, restoring the previous take when the replacement was not completed and finishing the removal when it was; a second recovery pass changes nothing; a stale journal for an already-restored or already-removed folder is cleared without touching anything else; an invalid journal (wrong schema version, workflow name, original folder or holding path) returns DeleteRecoveryRequired and is kept; the workflow list recovers best-effort and never blocks on a held lock · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (extends the shared engine):**

- [x] T013 [US4] Implement phase-aware, filesystem-derived recovery in the shared deletion service: a Planned or Held journal whose holding folder still exists moves the held copy back to its original folder and clears the journal; a ReplacementPrepared journal removes the held copy and clears the journal; a journal whose folders are already settled is cleared without touching anything else; a journal whose schema version, workflow name, original folder or holding path is not valid for its output root returns DeleteRecoveryRequired and is kept; a second pass finds no journal and changes nothing (data-model.md Model_WorkflowScreenshotDeletionJournal.SchemaVersion, WorkflowName, OriginalFolderPath, HoldingPath, Phase, ReplacementPrepared) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (extends the shared command layer and the output lock):**

- [x] T014 [US4] Run recovery from every management action: `RecoverPendingDeleteAsync` on the command layer, recovery at the start of `DeleteAsync`, `RenameAsync`, `ListStepsAsync`, `EditStepsAsync` and `EditDetailsAsync` after the output-root writer lock is taken, and best-effort synchronous recovery before `List` when the journal file exists and the lock is free, which adds a synchronous `TryAcquire` to the output lock · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotOutputLock.cs

**Checkpoint**: every injected failure and every interruption leaves either the byte-identical previous take or an honestly reported leftover, and a second recovery changes nothing; the C04.03 tests pass.

## Phase 7: US5 (P2) — The confirmations instruct and protect the operator

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Initialize.cs, MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Initialize.xaml.cs, specs/013-protect-delete-start-over/mtm-verification.md

### Tests

**Wave 1 — single task (inspection against the rendered window; the WinUI project has no unit test project):**

- [x] T015 [US5] Verify the Start Over confirmation the operator sees in the initialize window against guide 12-overwrite and its PNG: the exact workflow name and the wrapped absolute folder path resolved once before the dialog opens, the consequence text naming the folder, its raw and annotated screenshots and its manifest with the restart at step 1, focus on Cancel so Escape cannot delete, the destructive button disabled while the replacement runs, and a failure message in the window with the previous workflow intact; record the observed control names, focus order, widths and differences for view 12-overwrite · specs/013-protect-delete-start-over/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (view model):**

- [x] T016 [US5] Resolve the Start Over target once: `ViewModel_WorkflowScreenshots_Initialize.StartOverAsync` takes the confirmed `Model_WorkflowScreenshotDestructiveRequest`, exposes the resolved target folder path the dialog shows, and keeps the existing `NameErrorMessage` path for a failed start · MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Initialize.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — independent (different files):**

- [x] T017 [P] [US5] Build the initialize window Start Over dialog: a small panel holding the exact workflow name, the wrapped absolute folder path and the consequence text, `Delete and start over` as the primary button with `Cancel` as the default, a re-entry guard that disables the destructive button while the replacement runs, and the failure returned through the view model's existing error message · MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Initialize.xaml.cs

- [x] T018 [P] [US5] Document the Delete workflow dialog contract for the management window card from guide 11-delete: exact workflow name, wrapped absolute destination, consequence text, Cancel as the safe default with Escape on Cancel, an explicit `Delete workflow` button, stale-identity and active-session refusals, the list entry removed only after success, and a failed delete returning to the intact selection with an InfoBar · specs/013-protect-delete-start-over/mtm-verification.md

**Checkpoint**: the Start Over dialog names the exact workflow and wrapped folder path, keeps Cancel as the default and ignores a second press while processing; the Delete dialog contract is recorded for the management UI card.

## Phase 8: Polish

**Files**: Workflow_Screenshots_Spec.md, specs/013-protect-delete-start-over/mtm-verification.md, specs/013-protect-delete-start-over/mtm-mcp.json

**Wave 1 — independent (different files):**

- [x] T019 [P] Update the narrative specification's Delete and Start Over bullets (lines 87-91, 128-130 and 342-359) to record the confirmation with the exact workflow and folder, the shared staged recoverable deletion primitive, the replacement-before-removal order, the honest cleanup reporting and the journaled recovery · Workflow_Screenshots_Spec.md

- [x] T020 [P] Validate against Success Criteria: run the focused C04 tests for confirmation, staging order, failure and recovery, and neighbour safety, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project, the Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` with zero new warnings, `python -B eng/check-layout.py .` and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record the commands, test counts and exit codes · specs/013-protect-delete-start-over/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task:**

- [x] T021 Complete the feature report and MCP evidence: the check-to-test map for the four card checks, distinct recorded results for view 11-delete (documented contract) and view 12-overwrite (inspected Start Over dialog), the verify-tasks, verify.run, review.run and tdd.verify gate lines with real receipts, and one disposition for each of serena, microsoft-learn, context7, winapp and sonarqube · specs/013-protect-delete-start-over/mtm-verification.md, specs/013-protect-delete-start-over/mtm-mcp.json

## Dependencies & Execution Order

- Foundational (T001, T002) then US1 (T003 tests, T004 engine, T005 threading) then US2 (T006 tests, T007 engine, T008 session, video, workspace and catalog) then US3 (T009 tests, T010 engine Delete, T011 command-layer delegation) then US4 (T012 tests, T013 engine recovery, T014 command-layer recovery and lock) then US5 (T015 inspection, T016 view model, T017 window and T018 Delete contract) then Polish (T019 narrative spec in parallel with T020 validation, then T021 report and MCP dispositions).
- Waves per phase: Phase 2 has one wave (T001 and T002 in parallel). US1 has three waves: tests (T003), engine (T004), threading (T005). US2: tests (T006), engine (T007), session and video (T008). US3: tests (T009), engine (T010), command layer (T011). US4: tests (T012), engine (T013), command layer and lock (T014). US5: inspection (T015), view model (T016), window and contract in parallel (T017, T018). Polish: narrative spec and validation in parallel (T019, T020), then the report and MCP dispositions (T021). Every wave waits for the wave before it, and every phase waits for the phase before it.
- Inside each story the test task runs first and fails against the current code. The shared files are the engine `Service_WorkflowScreenshotWorkflowDeletion.cs` (T004, T007, T010, T013), the command layer `Service_WorkflowScreenshotWorkflowCommands.cs` (T005, T011, T014), `Service_WorkflowScreenshotSession.cs` and `Service_WorkflowScreenshotVideoSession.cs` (T005, T008), and the shared test files `Service_WorkflowScreenshotWorkflowDeletionTests.cs` and `Service_WorkflowScreenshotWorkflowCommandsTests.cs`; each of those tasks is a single-task wave in the stated order, so the story phases run strictly one after another. Every other path named above has exactly one owner task.
- Card checks: C04.01 is proven by T003, C04.02 by T006, C04.03 by T012 and C04.04 by T009; each check ID appears on that one task line only.
