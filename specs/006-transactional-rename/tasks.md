# Tasks: Transactional workflow rename

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Core service project, the Screenshots test project, xUnit with FluentAssertions and the local CI script already exist.

## Phase 2: Foundational

- [x] T001 [P] Add the rename journal, move entry and rewrite models with schema version 1 and a shared embedded-name helper contract (data-model.md Model_WorkflowScreenshotRenameJournal.schemaVersion, operationId, oldName, newName, stagingName, createdAtUtc, entries, rewrites; Model_WorkflowScreenshotRenameEntry.from, to, temp, role; Model_WorkflowScreenshotRenameRewrite.from, to, role, originalContent, newContent) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotRenameJournal.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T002 [US1] Add the rename inventory tests for C02.02: a synthetic workflow with manifest, activity, controls, review, annotation, video, raw and rendered images renames to the expected old-to-new map; manifest workflow name, activity file name, step file names and video file name, activity workflow name, review workflow name and frame source/output, annotation workflow and image source/output follow the new name; notes, step names, window titles, custom outputs and unrelated user text stay exactly as written; image and video bytes are unchanged · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 2 to finish, then:**

- [x] T003 [US1] Implement the journal write/read/delete (atomic write with flush to `.mtm-rename.journal.json` in the output root), the folder move to the unique staging name and the per-file moves through unique temporary names (data-model.md Model_WorkflowScreenshotRenameJournal.stagingName, operationId, Model_WorkflowScreenshotRenameEntry.from, to, temp) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**⟶ Wait for Wave 3 to finish, then:**

- [x] T004 [US1] Implement the JSON-node structured rewrites for manifest, activity log, review sidecar and annotation spec, recording original and new text per rewrite (data-model.md Model_WorkflowScreenshotRenameRewrite.originalContent, newContent, role) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**⟶ Wait for Wave 4 to finish, then:**

- [x] T005 [US1] Implement staged validation (inventory set, no temporary names, byte hashes for non-rewritten files, rewritten text, changed references resolve) and the commit move plus journal and staging cleanup (data-model.md Model_WorkflowScreenshotRenameEntry.role) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**⟶ Wait for Wave 5 to finish, then:**

- [x] T006 [US1] Delegate RenameAsync to the rename engine inside the existing guards and output-root lock, and remove the old non-transactional RenameWorkflowFiles, RenameEmbeddedName and WriteAtomic path · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: the complete rename runs as one journaled transaction; the C02.02 tests pass.

## Phase 3: US2 (P1) — Invalid or colliding renames are refused before anything moves

- [x] T007 [US2] Add the preflight tests for C02.01: TryNormalize refuses empty, reserved, illegal-character, trailing-dot and escaping names before any change; identical names refuse as SameName; existing target and case-insensitive collision refuse as TargetExists; a case-only name change succeeds; a destination without a manifest, a linked path and unreadable metadata refuse with nothing moved; the map covers folder, manifest, activity, controls, review, annotation, raw, rendered and MP4 names · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T008 [US2] Implement preflight in the engine: destination containment, case-insensitive direct-child collision scan with the case-only allowance, reparse-point scan of the source tree, duplicate destination detection and unreadable metadata refusal returning RenameInvalidMap (data-model.md Model_WorkflowScreenshotRenameEntry.role) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**⟶ Wait for Wave 2 to finish, then:**

- [x] T009 [US2] Implement the separator-aware embedded-name rule (old workflow name followed by `-` or `.` only), the manifest video file name update and the full map build from the actual top-level, raw and rendered files · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**Checkpoint**: invalid, colliding, linked and unowned destinations never move a file; the C02.01 tests pass.

## Phase 4: US3 (P2) — A failed rename leaves the original workflow intact

- [x] T010 [US3] Add the rollback tests for C02.03: an injected failure at every boundary (before and after journal, folder staging, each file move, each rewrite, validation and commit) restores the byte-identical original inventory with no staging path left; a locked review sidecar fails the rename and rolls back; a rollback that cannot finish keeps the journal and returns RenameRecoveryRequired · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T011 [US3] Implement the internal boundary hook with a distinct interruption exception, rollback of file moves, rewrites and folder staging, and journal retention with RenameRecoveryRequired when rollback fails (data-model.md Model_WorkflowScreenshotRenameRewrite.originalContent, Model_WorkflowScreenshotRenameEntry.temp) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**Checkpoint**: every injected failure leaves the workflow exactly as it was; the C02.03 tests pass.

## Phase 5: US4 (P2) — An interrupted rename recovers safely

- [x] T012 [US4] Add the recovery tests: an interruption at every boundary restores the original inventory on the next recovery pass; a second recovery pass reports nothing to recover and changes no file; an interruption after journal cleanup leaves the committed rename; recovery honours the session check, the writer lock and Busy · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T013 [US4] Implement journal recovery in the engine (derive progress from the file system, undo moves through temporary names, restore original metadata text, move staging back, remove the journal) and add RecoverPendingRenameAsync on the command layer with automatic recovery at the start of RenameAsync under the same lock · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: a stranded journal is recovered idempotently; the recovery tests pass.

## Phase 6: US5 (P3) — Rename details survive the edge cases

- [x] T014 [US5] Add the edge-case tests for C02.04: a case-insensitive destination collision refuses; a locked sidecar fails and rolls back; missing optional sidecars rename cleanly; a video workflow renames its MP4 and manifest video metadata; duplicate raw image hashes map by file name; text mentioning the old name in notes, review instructions, visible states, captions and labels is never substituted; a file that merely shares the old prefix is left alone · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T015 [US5] Harden the engine for the edge cases: map duplicate-hash frames by file name, skip missing optional files, preserve custom outputs that do not embed the workflow name and leave prefix-only names untouched · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs

**Checkpoint**: the edge cases pass; the C02.04 tests pass.

## Phase 7: Polish

- [x] T016 Document the 09-rename dialog contract for busy, collision, progress, rollback and recovery in the feature report; defer window construction to the management UI card · specs/006-transactional-rename/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

- [x] T017 Update the workflow rename description in the narrative specification to record journaled rollback, recovery and case-only rename support · Workflow_Screenshots_Spec.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T018 Run verify-tasks, verify.run, review.run and tdd.verify locally for this feature and record their PASS lines with observations in the report · specs/006-transactional-rename/mtm-verification.md

**⟶ Wait for Wave 3 to finish, then:**

- [x] T019 Validate against Success Criteria: focused rename tests, full Screenshots test project, Release x64 build with zero warnings and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record counts and the five MCP dispositions in mtm-verification.md and mtm-mcp.json · specs/006-transactional-rename/mtm-verification.md

## Dependencies & Execution Order

- Foundational (T001) → US1 (T002 test, then T003 → T004 → T005 engine waves, then T006 command delegation) → US2 (T007 test, then T008 → T009) → US3 (T010 test, then T011) → US4 (T012 test, then T013) → US5 (T014 test, then T015) → Polish (T016 → T017 → T018 → T019).
- Inside each story the test task runs first and fails against the current code; the implementation waves are single-task waves because they edit the same engine file in order. T007, T012 and T014 also touch the shared test file, so they run after the previous story's implementation waves.
