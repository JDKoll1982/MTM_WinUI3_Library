# MTM Verification Report: 014-edit-details-timestamps (C05)

verify-tasks: PASS 9 completed tasks T001-T009 checked against the tree by a fresh read-only speckit.verify-tasks run; manifest store cleanup, edit-details command layer, completion rules, evidence-invariant tests and the C05.01-C05.04 test lines inspected with no phantom completions.
verify.run: PASS 21 focused EditDetails tests, 317 full Screenshots tests, 89 Wayfinding tests, Release x64 build 0 warnings 0 errors, layout exit 0, format verify exit 0, verify-ci exit 0; FR-001 through FR-012 pass with the T012 evidence recorded here, 0 critical and 0 high findings.
review.run: PASS one fresh read-only independent review at the normal risk tier (6 files changed); verdict approve-with-notes, 0 High, 0 Medium, 1 Low (duplicate atomic temp-write idiom, accepted and recorded below).
tdd.verify: PASS red-first evidence recorded for T001, T005 and T008 (each failing against the pre-fix code with its exact failure message), the fixes after each red, and the 317-test suite green; the tdd extension's test-list and cycle-log machinery is not used in this repo (no .specify/memory/tdd-profile.md and no tdd/test-list.md), so the loop evidence lives here.

- Card: C05 (workflow-lifecycle), checks C05.01-C05.04, feature check "shots"
- Feature path: `specs/014-edit-details-timestamps`
- Dispatch: Spec Kit Companion implement command selected in VS Code Chat, unattended; specify -> plan -> tasks -> implement followed the installed command bodies.
- Companion state: tasks checked wave by wave with the task writer; verification receipts recorded with `--verify-run`.
- Environment: Windows 11, .NET 10, Windows App SDK 2.7.0, x64, Python 3.13, PowerShell 7.

## Check-to-test map

Every test drives the public `EditDetailsAsync` entry point (or the manifest store's public `Save`) under an owned temporary root with a `TestTimeProvider` clock.

| Check | Task | Tests |
| --- | --- | --- |
| C05.01 | T003 | `EditDetails_ShouldRenameThroughTheTransactionalRename_AndStoreTrimmedNotes`, `EditDetails_ShouldClearNotes_WhenNotesAreBlankOrWhitespace`, `EditDetails_ShouldSaveOtherFieldsWithoutRenaming_WhenDisplayNameIsEmptyOrUnchanged`, `EditDetails_ShouldAllowCaseOnlyDisplayNameChange`, `EditDetails_ShouldRefuseInvalidNewName_WithoutChangingAnything`, `EditDetails_ShouldKeepVideoCaptureModeFileAndMetadata` |
| C05.02 | T005 | `EditDetails_ShouldClearBothDates_WhenCompletionIsInProgress`, `EditDetails_ShouldRecordBothDatesFromTheClock_WhenCompletionIsCompleted`, `EditDetails_ShouldKeepEarlierEndDate_AndRecordOnlyTheMissingCompletionDate_WhenCompleted`, `EditDetails_ShouldRecordTheEndDateAndClearCompletion_WhenIncomplete`, `EditDetails_ShouldKeepRecordedDates_WhenCompletedIsSavedAgain`, `EditDetails_ShouldLeaveStatusAndDatesUntouched_WhenCompletionIsNull` |
| C05.03 | T007 | `EditDetails_ShouldLeaveCapturedEvidenceByteIdentical_AcrossEveryCompletionTransition_ForScreenshotWorkflow`, `EditDetails_ShouldLeaveCapturedEvidenceByteIdentical_AcrossEveryCompletionTransition_ForVideoWorkflow` |
| C05.04 | T008 | `EditDetails_ShouldRefuseExclusivelyLockedManifest_AsManifestUnreadable_EvenWithANewName`, `EditDetails_ShouldRefuseReadableLockedManifest_AsSaveFailed_WithNoTemporaryFile_AndSucceedAfterRelease`, `EditDetails_ShouldReturnRenameFailed_AndApplyNothing_WhenTheRenameIsRefusedByALockedSidecar`, `EditDetails_ShouldRefuseLegacyAndMalformedManifests_BeforeAnyRename_WithNothingWritten`, `EditDetails_ShouldRefuseDuplicateDisplayNames_ExactlyOrByCase_WithoutChangingEitherWorkflow`, plus the requirements-check closure `EditDetails_ShouldRefuseReadableLockedManifestWithANewName_AsRenameFailed_AndSucceedAfterRelease` |
| C05 (store) | T001, T002 | `Save_should_leave_no_temporary_file_when_the_manifest_cannot_be_replaced` |

The pre-existing `EditDetails_ShouldUpdateNotesCompletionAndTimestamps_AndRefuseLegacyWithoutManifest` still passes unchanged. Total filtered `EditDetails` tests: 21.

## What was implemented

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs`: `Save` wraps the temporary write and the `File.Move(..., overwrite: true)` in a `try` that deletes `tempPath` on any failure (ignoring only a delete that is itself IO or access denied) and rethrows the original exception, so a locked manifest leaves no `.json.tmp` beside it.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs`: `EditDetailsAsync` validates the workflow name and the requested new name with `Helper_WorkflowScreenshotName.TryNormalize`, checks the live session before and under one output-root writer lock, recovers the pending delete, rename and step-edit journals, resolves the owned folder and loads the manifest (`TryLoadDetailsManifest` maps IO/access/JSON failures to `ManifestUnreadable` and a missing manifest to `ManifestMissing`) before any rename, treats a display name identical by ordinal as no rename, runs a changed name through `Service_WorkflowScreenshotWorkflowRename.Rename` under that same lock, reloads the manifest the rename rewrote, stores trimmed notes or null, applies the completion date rules from `_timeProvider.GetUtcNow()` (Completed records both dates with `??=`, In progress clears both, Incomplete records the end date with `??=` and clears the completion date, a null status changes nothing) and saves through the manifest store.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotManifestTests.cs`: save-cleanup reproduction test.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs`: 20 new edit-details tests plus `HashInventoryWithoutManifest`, `ManifestFingerprintWithoutEditableFields`, `ReadCompletionToken`, `SeedDetailsManifest` and `CreateVideoDetailsWorkflow` helpers.
- `Workflow_Screenshots_Spec.md`: the **Edit details** bullet records the three completion transitions, kept dates on a repeated save and on a notes-only save, and the locked-manifest `SaveFailed` guarantee with no temporary file.

## Recorded verification

| Command | Result |
| --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q --filter "FullyQualifiedName~EditDetails"` | Passed, 21 passed, 0 failed, exit 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q` | Passed, 317 passed, 0 failed, exit 0 (baseline 296 plus 21 edit-details, one of them pre-existing) |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo -v minimal` | Build succeeded, 0 Warning(s), 0 Error(s), exit 0 |
| `python -B eng/check-layout.py .` | Layout checks passed, exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1` | Local CI passed, exit 0: layout pass, Release x64 build 0 warnings 0 errors, Wayfinding tests 89 passed, Screenshots tests 317 passed, `dotnet format --verify-no-changes` pass, Spec Kit setup 33/33 checks passed |

## 10-details Edit details integration contract (Core, management UI card C08)

Owner: the management window card (C08) that builds the workflow management window and its Edit details dialog. No management window or Edit details dialog exists in this repository yet; this card records the contract they call. Concept compared against `MTM_DeepSeek/ui/10-details.png` and the guide `MTM_DeepSeek/ui/10-details.md`.

- Dialog copy, kept exactly: title `Edit workflow details`; field labels `Display name`, `Notes`, `Completion status`; read-only mode text `Mode Screenshots · Read-only`; buttons `Cancel` and `Save changes`. The concept shows Cancel bottom-left and the accent Save changes button bottom-right with the status shown as a ComboBox (`Incomplete` in the mockup).
- The dialog calls the unchanged `IService_WorkflowScreenshotService.EditWorkflowDetailsAsync(string workflowName, string? newName, string? notes, Enum_WorkflowScreenshotWorkflowCompletion? completion)` and reads `Model_WorkflowScreenshotManagementResult.Success`, `ErrorCode`, `ErrorMessage`, `WorkflowName`.
- Draft rules: an empty or unchanged display name keeps the current name; a case-only change is allowed; a duplicate target returns `TargetExists`; blank or whitespace notes clear the notes; completion offers only the three statuses and the service applies the date rules; the capture mode is read-only text with no input.
- Refusal handling: the dialog keeps the operator's draft, shows the error inline and disables Save while the operation runs. At the service level this is proven by repeating the identical values after the cause is removed, in every locked-file and refused-rename test.
- Refusal mapping on the inline error: `InvalidName` (invalid new name), `SessionActive` (live session), `Busy` (another management action holds the output-root lock), `UnownedTarget` (missing, linked or foreign folder), `ManifestUnreadable` (locked or invalid JSON manifest, before any rename), `ManifestMissing` (legacy folder without manifest, before any rename), `TargetExists` (duplicate name, exact or differing only by case), `RenameInvalidMap`, `RenameFailed` (rename refused by a locked file or failed and rolled back), `RenameRecoveryRequired` (rollback could not finish), `SaveFailed` (manifest readable but not replaceable; folder unchanged, no temporary file left).
- Result of this card for the view: contract proven at the Core service for all three completion transitions, notes editing and clearing, display-name rename through the transactional engine and both lock modes; the live dialog itself is not built here and no Windows acceptance observation is claimed.

## Requirements check (fresh worker)

A fresh read-only worker received only FR-001 through FR-012 verbatim and the changed diff (no plan, no task list). First verdict: FOUND: 2 (FR-007 at risk, FR-012 missing). Closures:

- FR-007 (at risk): a combined new-display-name draft on a manifest that is readable but not replaceable was refused by the rename engine before any write and reported `RenameFailed`, not `SaveFailed`. Closed with the test `EditDetails_ShouldRefuseReadableLockedManifestWithANewName_AsRenameFailed_AndSucceedAfterRelease`, which drives that exact condition through `EditDetailsAsync`: the error code is `RenameFailed`, the folder inventory is byte-identical, no `.tmp` and no journal or staging folder is left, and the same draft succeeds after the lock is released applying name, notes and completion together. Decision recorded: `SaveFailed` covers the metadata save path (FR-007), while a rename refused by a locked file returns the rename engine's own `RenameFailed` unchanged (FR-008 and data-model.md); nothing is written in either case.
- FR-012 (missing): the task lines for C05.01-C05.04 exist in `tasks.md` (T003, T005, T007, T008) but this report and `mtm-mcp.json` did not exist when the worker ran. Both files are written here with one result per check, the distinct `10-details` contract above and all five MCP dispositions.

## TDD evidence

- T001 red: `Save_should_leave_no_temporary_file_when_the_manifest_cannot_be_replaced` failed at `File.Exists(path + ".tmp")` ("Expected File.Exists(path + \".tmp\") to be False, but found True") after `File.Move` over the `FileShare.Read` held manifest threw `UnauthorizedAccessException`; after T002 the manifest tests passed 7/7.
- T003: the six C05.01 tests were written and run before the command-layer change and passed 7/7 with the pre-existing edit-details test; they pin the visible contract (rename, notes, mode) that T004 then restructured under one lock.
- T005 red: `EditDetails_ShouldRecordBothDatesFromTheClock_WhenCompletionIsCompleted` failed with "Expected manifest.EndedAtUtc to represent the same point in time as <2026-12-29 19:00:00 +0h>, but found a <null> DateTimeOffset" against the Completed branch that recorded only the completion date; after T006 the EditDetails tests passed 13/13.
- T007: the two evidence-invariant tests were written and run against the T004/T006 code and passed 15/15; no defect in T004 or T006 was found.
- T008 red: `EditDetails_ShouldRefuseExclusivelyLockedManifest_AsManifestUnreadable_EvenWithANewName` and `EditDetails_ShouldRefuseLegacyAndMalformedManifests_BeforeAnyRename_WithNothingWritten` failed on the error code (the rename preflight ran before the manifest check, reporting `RenameInvalidMap` and renaming a legacy folder); after T009 the EditDetails tests passed 20/20, and 21/21 with the FR-007 closure test.

## Independent review (review.run)

Risk tier `normal` (6 files changed). One fresh read-only reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and the diff `git diff HEAD` over the Core, Tests and narrative spec files.

- Verdict: approve-with-notes, 0 High, 0 Medium, 1 Low.
- Low: `Service_WorkflowScreenshotManifestStore.Save` is another copy of the atomic temp-write idiom already present in `Service_WorkflowScreenshotReview.SaveSidecar`, `Service_WorkflowScreenshotSession`, `Service_WorkflowScreenshotActivityWriter`, `Service_WorkflowScreenshotControlsStore`, `Service_WorkflowScreenshotWorkflowRename` and `Service_WorkflowScreenshotWorkflowStepEditor`. Accepted as-is: task T002 pins the cleanup inside `Save`, and extracting a shared helper would edit five other services outside this card's two-file scope. Recorded as a concern.
- The reviewer checked the reordered flow, the case-only rename reload, the `EndedAtUtc ??= now` branch and the `Save` cleanup exception filter and found nothing wrong.
- Pre-existing, left alone: `ValidateResumeAsync` keeps its own inline manifest load; `Service_WorkflowScreenshotSettingsStore` writes its temp file without cleanup.

## MCP usage

All five dispositions are recorded in `mtm-mcp.json` beside this report.

- Serena connected and the REPL answered; `lsp.find_symbol` for `Service_WorkflowScreenshotWorkflowCommands/EditDetailsAsync` failed with "No language servers available in the manager", so the checked-in empty language_servers list still holds. Repository search, file reads and the local build and test runs were the fallback.
- Microsoft Learn was used: `File.Move(String, String, Boolean)` documents `overwrite: true` replacing the destination and lists `UnauthorizedAccessException` when "The Operating System has failed to acquire an exclusive access to the destination file", which matches the observed save failure on a `FileShare.Read` held manifest and the `IOException or UnauthorizedAccessException` mapping in `Save` and `EditDetailsAsync`.
- Context7 is out of scope: no third-party library API is added or changed; the change uses only .NET BCL types already in the project (File, FileStream, JsonSerializer, TimeProvider).
- WinApp is out of scope for this Core card: no management window or Edit details dialog exists to exercise, the card owns no XAML or code-behind, and the `10-details` view is recorded as the integration contract above.
- SonarQube MCP failed to initialize: "Docker is installed but not reachable (exit 1): failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine" and "No project key found"; the local Release x64 build with 0 warnings, the 317 + 89 tests, the review and the local CI gate stand in.

## Unresolved concerns

- The store's temp-write cleanup duplicates the idiom in five other services (reviewer Low); accepted to keep this card's two-file scope.
- The tdd extension's `tdd-profile.md`, `tdd/test-list.md` and `tdd/cycle-log.md` do not exist in this repository; TDD evidence is recorded in this report instead.
- A combined new-display-name draft on a readable-but-locked manifest returns `RenameFailed` rather than `SaveFailed`, because the rename runs before the metadata save; `SaveFailed` covers the metadata save path. Both leave the folder untouched and both succeed after release.
- The management window and Edit details dialog belong to card C08; the `10-details` result here is the Core integration contract and no live dialog observation is claimed.
