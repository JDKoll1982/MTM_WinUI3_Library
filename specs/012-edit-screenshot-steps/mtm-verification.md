# MTM Verification Report: 012-edit-screenshot-steps (C03)

verify-tasks: PASS all 14 tasks checked against the tree (T001-T014); models, step editor engine, command layer, WinUI delegation, tests, narrative spec and report inspected with no phantom completions.
verify.run: PASS 17 new step edit and recovery tests, 15 focused EditSteps tests, 269 full Screenshots tests, Release x64 build 0 warnings 0 errors, layout exit 0, verify-libraries Screenshots exit 0, verify-ci Both exit 0.
review.run: PASS independent read-only DeepSeek review approve-with-notes with three medium/low findings; all findings fixed and a fresh re-review returned approve; requirements worker returned FOUND: 0.
tdd.verify: PASS four red-first reproductions recorded (missing command surface, unavailable move/delete, unrepointed review/annotation, missing linked/collision and swap-cycle rollback) with fixes and 269/269 regression green.

- Card: C03 (workflow-files), checks C03.01-C03.04
- Feature path: `specs/012-edit-screenshot-steps`
- Dispatch: Spec Kit Companion Auto selected in VS Code Chat; specify -> plan -> tasks -> implement followed the installed command bodies because the host cannot dispatch nested Companion commands from inside one turn.
- Companion state: completed; tasks checked through the task writer; verification receipts recorded with `--verify-run`.

## Check-to-test map

| Check | Task | Tests driving the public surface (`ListStepsAsync` / `EditStepsAsync` / `RecoverPendingStepEditAsync`) |
| --- | --- | --- |
| C03.01 | T002 | `EditSteps_List_ShouldReturnNumberFileStepNameTriggerAndTimestampInManifestOrder`, `EditSteps_List_ShouldRefuseVideoWorkflowAndMissingManifest`, `EditSteps_Rename_ShouldChangeStepNameOnly_WithoutTouchingFilesOrReferences` |
| C03.02 | T005 | `EditSteps_MoveUpAndMoveDown_ShouldRenumberRawAndAnnotatedContiguously`, `EditSteps_Delete_ShouldHandleFirstLastMiddleAndOnlyStep`, `EditSteps_ShouldPreservePaddingWidthAndRenumberNonContiguousNumbersFrom001` |
| C03.03 | T007 | `EditSteps_Reorder_ShouldRepointManifestReviewAndAnnotationReferencesAndPreserveCustomOutputs`, `EditSteps_Delete_ShouldRemoveFrameAndAnnotationForDeletedStep_AndPreserveUserText`, `EditSteps_ShouldMapDuplicateHashesByFileName_AndPreservePixelBytes`, `EditSteps_ShouldSucceed_WhenAnnotatedFileIsMissing` |
| C03.04 | T009, T014 | `EditSteps_Move_ShouldRefuseBoundariesUnconfirmedDeleteAndInvalidRequests_WithoutChanges`, `EditSteps_ShouldRefuseMissingOriginalLinkedPathUnreadableMetadataAndCollision_WithoutChanges`, `EditSteps_ShouldRollBack_OnLockedAnnotatedFile_AndSucceedAfterRelease`, `EditSteps_ShouldRollBackToOriginalInventory_WhenFailureIsInjectedAtEveryBoundary`, `Recovery_StepEdit_ShouldRestoreOriginalInventory_AfterInterruptionAtEveryBoundary`, `EditSteps_ShouldHonourSessionCheckAndWriterLock`, `StepEditRecovery_ShouldHandleOrphanJournalMalformedJournalSessionAndNullSteps` |

## What was implemented

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotStepEditJournal.cs`: step list row and result, schema-versioned step edit journal (phase, entries, rewrites), move/removal entry and metadata rewrite models.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowManagement.cs`: `Model_WorkflowScreenshotStepEditRequest` gains `Confirmed` (default false) and `RenameOperation`, `MoveUpOperation`, `MoveDownOperation`, `DeleteOperation` constants.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs`: manifest-order step listing; rename-only manifest rewrite; stable old-index to new-index map; padding derived from existing step file names; boundary, confirmation, index, operation, video, linked-path, missing-original, collision, unreadable-metadata and duplicate-name preflight; durable output-root journal with phase; per-folder temporary staging before final names; structured manifest, review sidecar and annotation rewrites with custom-output preservation and deleted-entry removal; staged inventory, hash, text, manifest and reference validation; commit by journal removal; phase-aware two-pass rollback; idempotent recovery, orphan-journal cleanup and orphan temporary sweep.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs`: `ListStepsAsync`, `EditStepsAsync`, `RecoverPendingStepEditAsync`, `StepEditBoundaryHook`, pending step journal recovery inside `RenameAsync` under the existing guards, session check and output-root writer lock.
- `MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs` and `Service_WorkflowScreenshots.cs`: `ListWorkflowStepsAsync` exposed; `EditWorkflowStepsAsync` delegates to the command layer instead of the NotAvailable stub.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs`: 17 new tests plus `SeedStepEditSidecars` and `CreateVideoWorkflow` helpers.
- `Workflow_Screenshots_Spec.md`: Edit steps bullet records the confirmed journaled step edit, staged renumbering, repointed references, custom-output preservation, rollback and recovery.

## Recorded verification

| Command | Result |
| --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q --filter "FullyQualifiedName~EditSteps_\|FullyQualifiedName~Recovery_StepEdit\|FullyQualifiedName~StepEditRecovery_"` | Passed, 17 passed, 0 failed, exit 0 (recorded receipt) |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q --filter FullyQualifiedName~EditSteps_` | Passed, 15 passed, 0 failed, exit 0 (recorded receipt) |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q` | Passed, 269 passed, 0 failed, exit 0 (baseline 252 plus 17 new) |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo -v q` | Build succeeded, 0 warnings, 0 errors |
| `python -B eng/check-layout.py .` | Layout checks passed, exit 0 (recorded receipt) |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Screenshots` | exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Both` | Local CI passed, exit 0, 47.6 s (recorded receipt) |

## TDD evidence

- C03.01 red: after adding the listing and rename tests the focused run failed to build with CS1061 because `ListStepsAsync` and `EditStepsAsync` did not exist; after T003/T004 the 3 tests passed.
- C03.02 red: the move and delete tests failed 3 of 6 against the rename-only engine (`NotAvailable`), then passed after the map, padding, staging and manifest rewrite implementation.
- C03.03 red: the reference tests failed 3 of 10 because review and annotation metadata stayed unrepointed; they passed after T008 added the structured rewrites and changed-reference validation.
- C03.04 red: the safety tests failed 3 of 16 on missing linked-path and collision refusals and on swap-cycle rollback; they passed after T010 added the phase-aware journal and preflight checks.
- Regression: full Screenshots suite 269/269, Release x64 build 0 warnings.
- Fault injection: `StepEditBoundaryHook` throws an internal `WorkflowScreenshotStepEditInterruptedException` to simulate process death, and the lock test holds an annotated file open without sharing.

## Independent review (review.run)

Fresh read-only DeepSeek reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and the C03 files. First verdict: approve-with-notes.

- Finding 1 (Medium): `ExecutePlan` did not refuse a pre-existing journal and rollback could delete a journal it did not own. Fixed with a pre-write existence check returning `StepEditRecoveryRequired` and a `journalOwned` guard on rollback deletion.
- Finding 2 (Medium): `Recover` kept a journal forever when its workflow folder was gone, blocking later edits. Fixed by deleting the orphan journal and returning success.
- Finding 3 (Low): a manifest with `"steps": null` caused a NullReferenceException. Fixed by rejecting null steps as `ManifestUnreadable` in `TryLoadScreenshotManifest`; malformed journal `entries`/`rewrites` and unknown phases now return `StepEditRecoveryRequired`.
- Extra hardening after the re-review risk note: journal `workflowName` must equal its normalized form and journal entry/rewrite elements must be non-null.
- Re-review verdict: approve. Remaining risks are tampering-only (a hand-edited journal with null list elements) and not reachable from app-written atomic journals.
- Covered review gap: added `StepEditRecovery_ShouldHandleOrphanJournalMalformedJournalSessionAndNullSteps` for the orphan journal, malformed journal, recovery session guard and null-steps manifest paths.

## Requirements check (fresh worker)

A fresh read-only DeepSeek worker received only FR-001 through FR-010 and the changed file paths. Verdict: all ten requirements `met`; `FOUND: 0`.

## 05-steps step editor contract (Core card)

Owner: proposed `Window_WorkflowScreenshots_Manage` step editor state, built by the management UI card.

- List rows come from `ListWorkflowStepsAsync(workflowName)` and bind number, file name, step name, trigger and timestamp in manifest order. Error codes `VideoStepsUnsupported`, `ManifestMissing`, `ManifestUnreadable`, `UnownedTarget`, `SessionActive`, `Busy` render in the view InfoBar and leave the list unchanged.
- Draft collection is isolated from the saved list and keeps identity by original file name plus source hash (the service maps by original manifest index and old file name; the UI must not key drafts by hash alone because repeated identical images share a hash).
- Step name TextBox saves through `EditWorkflowStepsAsync` with `Operation = Rename`; only `stepName` changes, blank clears the stored name. File names, step numbers, order, review and annotation references do not change.
- Move up / Move down send `MoveUp` / `MoveDown` with the 0-based row index. Disable up on the first row and down on the last row, and disable both on a single-step workflow; a `StepBoundary` result also leaves the list unchanged. Re-select the moved row and announce its new position.
- Delete opens the 14-delete-step confirmation; only after confirmation send `Operation = Delete` with `Confirmed = true`. An unconfirmed request returns `ConfirmationRequired` and changes nothing.
- Result mapping: `Success` refreshes the list from the service and keeps the moved/nearest row selected; `Busy`/`SessionActive` keep the draft and show an inline InfoBar with retry; `StepIndexInvalid`, `StepOperationUnknown`, `StepEditInvalidMap` keep the dialog open and explain the refusal; `StepEditFailed` means every file and metadata byte was rolled back and retrying is safe; `StepEditRecoveryRequired` means rollback could not finish and the operator should retry or call `RecoverPendingStepEditAsync`.
- The UI never decodes and re-saves pixels; all images are moved through the service transaction.

## 14-delete-step confirmation contract (Core card)

Owner: step editor confirmation `ContentDialog`, built by the management UI card.

- Title names the original step number (`Delete step 03?`), body shows the original step name, states that later steps will be renumbered and that remaining image files keep their original pixels.
- Default focus is Cancel; Enter on Cancel closes with no service call and retains unsaved edits. The destructive button is not the default button.
- The Delete step button sends `Operation = Delete`, the selected 0-based index and `Confirmed = true` through `EditWorkflowStepsAsync`. On `Success`, close the dialog, refresh the list and focus the nearest remaining row.
- If an original raw file is missing or the map is invalid, the service returns `StepEditInvalidMap` before any change; the dialog stays open and prevents a destructive commit. `StepEditFailed` shows that the change was rolled back and can be retried; `StepEditRecoveryRequired` directs the operator to recover or retry.

## MCP usage

Dispositions for serena, microsoft-learn, context7, winapp and sonarqube are recorded in `mtm-mcp.json` beside this report.

- Serena was unavailable for C# symbols (no language servers in the manager; `find_symbol` returned an empty list and `find_referencing_symbols` raised `No language servers available in the manager`); repository search, targeted reads and the local build/test runs were the fallback.
- Microsoft Learn documented `JsonNode.DeepClone` on .NET 10 (all child nodes recursively cloned), which the manifest, review and annotation array rebuilds rely on.
- Context7 resolved `/xunit/xunit` and returned generic async `[Fact]` and `Assert.ThrowsAsync` patterns checked against pinned xUnit 2.9.3 and FluentAssertions 8.10.0.
- WinApp is out of scope for this Core-only card; no step editor window exists, so the two guides are contracts.
- SonarQube lists only MTM_Waitlist, MTM_WIP_Application and MTM_Receiving_Application, so no local project findings were available; local build, tests and review stand in.

## Unresolved concerns

- AC11 remains PARTIAL (unrelated to this card and not advanced).
- The host cannot dispatch nested Companion commands mid-session, so each command body was followed faithfully with the real `write-context.py` / `check_plan.py` / `workflow-state.py` writers.
- `check_plan.py --strict` exits 0 with three no-line warnings for the new methods added to the existing command-layer file.
