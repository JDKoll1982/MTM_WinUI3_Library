# Tasks: Edit and renumber screenshot steps

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Core service project, the Screenshots test project, xUnit with FluentAssertions and the local CI script already exist.

## Phase 2: Foundational

- [x] T001 [P] Add the step list row and result models, the schema-versioned step edit journal, entry and rewrite models, and extend the step edit request with a Confirmed flag and operation name constants (data-model.md Model_WorkflowScreenshotStepListRow, Model_WorkflowScreenshotStepListResult, Model_WorkflowScreenshotStepEditJournal, Model_WorkflowScreenshotStepEditEntry, Model_WorkflowScreenshotStepEditRewrite, Model_WorkflowScreenshotStepEditRequest) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotStepEditJournal.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowManagement.cs

**⟶ Wait for Wave 1 to finish, then:**

## Phase 3: US1 (P1) - List the steps and rename one step

- [x] T002 [US1] Add the listing and step-name rename tests for C03.01: listing a three-step workflow returns number, file, step name, trigger and timestamp in manifest order; listing a video workflow is refused as VideoStepsUnsupported; a legacy folder without a manifest is refused as ManifestMissing; renaming one step name changes only that manifest field, clears the name when blank, and leaves every file name, step number, order, review reference and annotation reference untouched · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 2 to finish, then:**

- [x] T003 [US1] Implement step listing and the rename-only manifest rewrite in the step editor engine: manifest-order rows, refusals for missing or unreadable manifests and video workflows, journal write, metadata rewrite and inventory validation with no file moves (data-model.md Model_WorkflowScreenshotStepListRow, Model_WorkflowScreenshotStepEditRewrite) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs

**⟶ Wait for Wave 3 to finish, then:**

- [x] T004 [US1] Add ListStepsAsync and EditStepsAsync on the shared command layer under the existing guards, session check and output-root writer lock; replace the WinUI EditWorkflowStepsAsync stub with delegation and add ListWorkflowStepsAsync to the service interface and implementation · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: steps can be listed and a step name edited alone; the C03.01 tests pass.

## Phase 4: US2 (P1) - Move up, move down and confirmed deletion renumber contiguously

- [x] T005 [US2] Add the renumber tests for C03.02: move up and move down of a middle step produce the swapped order with contiguous 001 names in raw and annotated; delete of the first, last, middle and only step leaves contiguous names and removes the deleted step files; boundary moves, an unconfirmed delete, an invalid index and an unknown operation are refused with nothing changed; a four-digit workflow keeps four-digit names while a three-digit one keeps three digits; a workflow with non-contiguous stored numbers is renumbered from 001 · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T006 [US2] Implement the stable old-index to new-index map, padding derivation from existing step file names, boundary and confirmation validation, unique temporary staging of every raw and annotated move, deleted-step staging, final renames and the commit that cleans deleted-step temporary files (data-model.md Renumber map, Model_WorkflowScreenshotStepEditEntry) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs

**Checkpoint**: reorder and deletion renumber raw and annotated files contiguously; the C03.02 tests pass.

## Phase 5: US3 (P1) - Repoint references and preserve hashes and pixel bytes

- [x] T007 [US3] Add the reference tests for C03.03: manifest order, step numbers and file names follow the new order while step names, triggers, timestamps and window titles travel with each step; review frame source and output names that embed the old step file name are repointed and source hashes are unchanged; annotation source and output paths that embed the old step file name are repointed; a custom review or annotation output and its file are preserved; review frames and annotation entries for a deleted step are removed while other user text is preserved; two identical images keep their own mapping and bytes; a step without an annotated file renumbers cleanly · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 2 to finish, then:**

- [x] T008 [US3] Implement the structured JSON rewrites and staged validation: manifest step order, numbers and names; review frame source and inline output rewrite with deleted-frame removal; annotation source and inline output rewrite with deleted-image removal; custom output preservation; original hash comparison for untouched and moved files, rewritten text check, manifest reload check and changed-reference resolution (data-model.md Metadata rewrite rules, Model_WorkflowScreenshotStepEditRewrite) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs

**Checkpoint**: every saved reference resolves after a renumber and every pixel byte is unchanged; the C03.03 tests pass.

## Phase 6: US4 (P2) - A failed or interrupted step edit leaves the workflow intact

- [x] T009 [US4] Add the safety tests for C03.04: a locked annotated file fails the move or delete with StepEditFailed, restores every file and metadata byte and leaves no journal or temporary file, and the retry after releasing the lock succeeds; a failure injected at every boundary before commit restores the byte-identical original inventory; an interruption at every boundary is recovered by the next recovery pass and a second pass changes nothing; an active session and a held writer lock refuse the edit; a missing original raw file, a linked path, unreadable metadata and a destination collision refuse with StepEditInvalidMap · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T010 [US4] Implement the internal interruption boundary hook, durable journal write before any change, two-pass rollback (restore metadata text, return final files to temporary names, return temporary files to original names, delete journal) with StepEditFailed or StepEditRecoveryRequired, idempotent Recover with orphan temporary cleanup, and call Recover from EditStepsAsync and RenameAsync under the writer lock (data-model.md Transaction states, Model_WorkflowScreenshotStepEditJournal) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

- [x] T014 [US4] Address independent review findings: refuse an existing pending journal inside the engine without deleting it, remove an orphan journal whose workflow folder is gone, reject a manifest with a null steps array as ManifestUnreadable, reject a journal with null entries or rewrites or an unknown phase as StepEditRecoveryRequired, and add regression tests for these paths plus the step recovery session guard · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs, MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**Checkpoint**: a locked or interrupted step edit always leaves the original workflow or reports recovery needed; the C03.04 tests pass.

## Phase 7: Polish

- [x] T011 Document the 05-steps and 14-delete-step construction contracts, the check-to-test map and the real gate outcomes in the feature report and record the five MCP dispositions beside it · specs/012-edit-screenshot-steps/mtm-verification.md, specs/012-edit-screenshot-steps/mtm-mcp.json

**⟶ Wait for Wave 1 to finish, then:**

- [x] T012 Update the Edit steps bullet of the narrative specification to record the confirmed journaled step edit, staged renumbering, repointed manifest, review and annotation references, preserved custom outputs and rollback · Workflow_Screenshots_Spec.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T013 Run verify-tasks, verify.run, review.run and tdd.verify locally for this feature, record their PASS lines with real verification receipts, and validate focused tests, the full Screenshots suite, the Release x64 build and the local verification script · specs/012-edit-screenshot-steps/mtm-verification.md

## Dependencies & Execution Order

- Foundational (T001) then US1 (T002 test, then T003 engine, then T004 command and service wiring) then US2 (T005 test, then T006 map and staging) then US3 (T007 test, then T008 rewrites and validation) then US4 (T009 test, then T010 rollback and recovery) then Polish (T011, T012, T013).
- Inside each story the test task runs first and fails against the current code; tasks that edit the same engine or test file run as single-task waves in the stated order.
