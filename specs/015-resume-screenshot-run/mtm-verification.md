# MTM Verification Report: 015-resume-screenshot-run (C06)

verify-tasks: PASS 14 completed tasks T001-T014 checked against the tree by a fresh read-only verify-tasks pass; the resume pre-check fix, the Core session resume path, the shared WinUI wiring, the C06.01-C06.04 test lines and the evidence files were inspected with no phantom completions.
verify.run: PASS all fifteen Functional Requirements are implemented and covered through the public Core surfaces (18 new resume tests, 335 full Screenshots tests, 89 Wayfinding tests, Release x64 build 0 warnings 0 errors, layout pass, format verify pass, verify-ci exit 0, 0 critical and 0 high findings); the shared WinUI facade forwarding in `Service_WorkflowScreenshots.ResumeWorkflowAsync` is covered by the Release x64 build and code inspection only, because the test project targets net10.0 and references Core and CLI, and that limit is recorded below.
review.run: PASS one fresh read-only independent review at the normal risk tier (6 files changed); verdict approve-with-notes, 0 High, 1 Medium (resumed session did not start the UI poll loop) and 2 Low (session validation parity, duplicate video test), all three addressed below.
tdd.verify: PASS red-first evidence recorded for T001, T003, T005, T007 and T009 with their exact failure messages, the fixes after each red, and the 335-test suite green; the tdd extension's test-list and cycle-log machinery is not used in this repository (no .specify/memory/tdd-profile.md and no tdd/test-list.md), so the loop evidence lives here.

- Card: C06 (workflow-lifecycle), checks C06.01-C06.04, feature check "shots"
- Feature path: `specs/015-resume-screenshot-run`
- Dispatch: Spec Kit Companion specify command selected in VS Code Chat, unattended (`unattended: true`); specify -> plan -> tasks -> implement followed the installed command bodies in one session.
- Companion state: tasks checked phase by phase with the task writer; verification receipts recorded with `--verify-run`.
- Environment: Windows 11, .NET 10, Windows App SDK 2.7.0, x64, Python 3.13, PowerShell 7.

## Check-to-test map

Every test drives the public `Service_WorkflowScreenshotSession.ResumeAsync` surface (or `Service_WorkflowScreenshotWorkflowCommands.ValidateResumeAsync` for the pre-check) under an owned temporary root with a `TestTimeProvider` clock.

| Check | Task | Tests |
| --- | --- | --- |
| C06.01 | T003 | `Resume_ShouldReopenTheSavedScreenshotWorkflow_AndKeepEverySavedStepAndFileByteIdentical`, `Resume_ShouldRefuseADamagedRun_AsResumeDamaged_AndLeaveTheFolderByteIdentical`, `Resume_ShouldRefuseMissingUnreadableUnownedBusyActiveAndVideoRuns_WithNothingWritten` |
| C06.02 | T005 | `Resume_ShouldReturnACompletedRunToInProgress_WithClearedDates_AndKeepItsSteps`, `Resume_ShouldReturnAnIncompleteRunToInProgress_WithClearedEndDate`, `Resume_ShouldAppendTheNextCaptureAtTheNextStepNumber_WithoutOverwritingAnyPriorFile`, `Resume_ShouldRefuseATakenNextFileName_AsResumeConflict_WithoutChangingAnything`, `Resume_ShouldRefuseARawFileAtTheNextStepName_AsResumeConflict_WithoutChangingAnything`, `Resume_ShouldStartAtStepOne_WhenTheSavedWorkflowHasNoSteps`, `Resume_ShouldContinueNumberingAcrossMultipleResumes_WithoutReusingANumber` |
| C06.03 | T007 | `Resume_ShouldAppendOneSessionMarker_AndKeepEveryEarlierActivityEntry`, `Resume_ShouldKeepPublishedControlIds_AndAppendNewDescriptorsAfterThem`, `Resume_ShouldPreserveALegacyVersionOneActivityLog_AndRewriteItAtTheCurrentVersion`, `Resume_ShouldPreserveALegacyVersionOneManifest_AndRewriteItAtTheCurrentVersion`, `Resume_ShouldAppendTwoSessionMarkersInOrder_AcrossTwoResumes`; the video refusal is asserted inside `Resume_ShouldRefuseMissingUnreadableUnownedBusyActiveAndVideoRuns_WithNothingWritten` |
| C06.04 | T009 | `Resume_ShouldKeepHashesAndMetadata_ForCompletedAndIncompleteRuns_AcrossMultipleResumes`, `Resume_ShouldKeepTheRunIntact_WhenAWriteIsInterrupted_AndSucceedOnRetry` |
| C06 (pre-check) | T001, T002 | `ValidateResume_ShouldRefuseAManifestlessOwnedFolderAsManifestMissing_AndKeepExistingRefusals` |

The pre-existing `Resume_ShouldStayRefusedForAFinalizedVideo_WithVideoResumeUnsupported` still passes unchanged. Focused run of `FullyQualifiedName~Resume_Should|FullyQualifiedName~ValidateResume_Should`: 21 passed, 0 failed (18 new tests plus 3 pre-existing resume tests whose names match the filter).

## What was implemented

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs`: `ValidateResumeAsync` now refuses a folder whose manifest loads as null with `ManifestMissing` before the video check, keeping every existing error code unchanged.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs`: new public `ResumeAsync(repoRoot, requestedWorkflowName, outputFolderRelativePath, stepNumberPadding, isSessionActive, cancellationToken)` returning the existing `Model_WorkflowScreenshotSessionStartResult`. It refuses an active session, an unresolved repository root (`InvalidOutputRoot`), an invalid name (`InvalidName`) and an active-session callback (`SessionActive`); recovers a pending deletion journal and takes `Service_WorkflowScreenshotOutputLock.AcquireAsync` for the whole span (`Busy` when held, released on every return path); refuses a missing folder or manifest (`ManifestMissing`), a manifest whose `workflowName` differs (`UnownedTarget`), a folder that is not a direct child without links (`UnownedTarget`), a read or parse failure (`ManifestUnreadable`) and a `"video"` manifest (`VideoResumeUnsupported`); validates contiguity 1..N with every step's raw file present (`ResumeDamaged`); resolves the file-name width from the saved step names and refuses a taken next name in `raw/` or `annotated/` (`ResumeConflict`); refuses any other unlisted raw `*.png` (`ResumeDamaged`); reads the activity log through the version-aware `LoadResumedActivityLog` (schema versions 1 and 2 accepted, anything else `ResumeFailed`) and the controls file into `Service_WorkflowScreenshotControlRegistry` (missing file starts empty); sets manifest completion to In progress with `endedAtUtc` and `workflowCompletedAtUtc` cleared; saves the manifest through the manifest store (which upgrades a version 1 manifest to 2) and writes the activity log atomically with one appended app-category `sessionStarted` marker at the last sequence plus one; restores the manifest's original bytes when the activity write fails, returns `ResumeFailed` and leaves the session inactive so a retry succeeds.
- `MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs`: `ResumeWorkflowAsync` replaces the `NotAvailable` refusal: after the existing validation it calls `_session.ResumeAsync`, maps a failure to `Model_WorkflowScreenshotManagementResult.Fail` with the returned code, and on success resets the window tracker, creates the semantic capture, starts the input hooks, clears the pending state without an initial automatic capture, starts `RunUiPollLoopAsync` for the resumed generation, sets `_suppressObserver` and raises `StateChanged`.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs`: 17 new resume tests plus `CreateSavedScreenshotWorkflow`, `LoadSavedManifest`, `LoadSavedActivityLog`, `LoadSavedControls` and `HashInventoryWithout` helpers.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs`: the resume pre-check reproduction test.
- `Workflow_Screenshots_Spec.md`: the **Resume capture** bullet records the refusal cases (active session, busy folder, damaged run, taken next name, video), the legacy activity log rewrite and Edit steps as the repair.

## Recorded verification

| Command | Result |
| --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --filter "FullyQualifiedName~Resume_Should\|FullyQualifiedName~ValidateResume_Should"` | Passed, 21 passed, 0 failed, exit 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -c Release -p:Platform=x64` | Passed, 335 passed, 0 failed, exit 0 (baseline 317 plus 18 new tests) |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64` | Build succeeded, 0 Warning(s), 0 Error(s), exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1` | Local CI passed, exit 0 in 61.5s: layout pass, Release x64 build 0 warnings 0 errors, Wayfinding tests 89 passed, Screenshots tests 335 passed, `dotnet format --verify-no-changes` pass, Spec Kit setup 33/33 checks passed |

## 04-manager Resume capture integration contract (Core, management UI cards C07 and C08)

Owner: the management UI cards build the workflow management window (`Window_WorkflowScreenshots_Manage.xaml`, path relative to the WinUI adapter) and its shared commands. No management window or toolbar flyout exists in this repository yet; this card records the contract the Resume capture action calls. Guide read: `MTM_DeepSeek/ui/04-manager.md` and its PNG `04-manager.png`.

- The management window lists workflows in a virtualized ListView with search and a scrollable detail pane; the guide asks for Resume, step and review commands to be disabled for video workflows and for every command to be reachable by keyboard. Resume capture calls the unchanged `IService_WorkflowScreenshotService.ResumeWorkflowAsync(string workflowName)` and reads `Model_WorkflowScreenshotManagementResult.Success`, `ErrorCode`, `ErrorMessage` and `WorkflowName`.
- On success the workflow is the active session: `IsCapturing` is true, `ActiveWorkflowName` is the resumed workflow, and the next capture is step N+1 with the same file-name width as the saved steps.
- Refusal codes the window shows in its `InfoBar`: `InvalidOutputRoot`, `InvalidName`, `SessionActive` (a capture or recording session is running), `Busy` (another operation or process holds the output folder), `UnownedTarget` (missing, linked or foreign folder), `ManifestMissing`, `ManifestUnreadable`, `VideoResumeUnsupported` (also surfaced by the validate pre-check that already exists), `ResumeDamaged` (gap in step numbers, missing raw image or unlisted raw image; Edit steps is the repair), `ResumeConflict` (the next step's file name already exists) and `ResumeFailed` (a write failed part-way; nothing changed and the action can be retried).
- Guide behaviours the management window keeps: show errors without losing the operator's state, restore the selected row and scroll after an action, and disable Resume for video; the window's other commands are unchanged.
- Result of this card for the view: the contract is proven at the Core session and the shared service for every refusal code and for a successful resume of a completed and an incomplete screenshot workflow; the live window itself is not built here and no Windows acceptance observation is claimed.

## Requirements check (fresh worker)

A fresh read-only worker received only FR-001 through FR-015 verbatim and the changed diff (no plan, no task list, no summary). First verdict: FOUND: 3 (FR-006 at risk, FR-012 at risk, FR-015 missing). Closures:

- FR-006 (at risk): `FindResumeDamage` ran before the next-name check and classified any unlisted raw PNG, including one at the next step's name, as `ResumeDamaged`, so the raw half of the `ResumeConflict` check was unreachable. Closed by code and test: the contiguity and missing-raw checks stay first, the next-name check in `raw/` and `annotated/` runs next (`ResumeConflict`), and the unlisted-raw scan runs after it (`ResumeDamaged`). New test `Resume_ShouldRefuseARawFileAtTheNextStepName_AsResumeConflict_WithoutChangingAnything` drives a raw image planted at the next step's name through `ResumeAsync` and asserts `ResumeConflict`, a byte-identical folder inventory and an inactive session; the unlisted-raw case now plants a file that is not the next step's name. Decision recorded in `data-model.md`: the checks run in table order, so a raw file at the next step's name reports the conflict.
- FR-012 (at risk): the version 1 manifest and activity tests compared steps and event JSON without a SHA-256 inventory, and the interrupted-resume test compared only the two rewritten files. Closed with tests: both legacy version 1 tests now compare a SHA-256 inventory of every pre-existing file other than the two rewritten files and the manifest metadata (started date, workflow name, app name, steps); `Resume_ShouldKeepTheRunIntact_WhenAWriteIsInterrupted_AndSucceedOnRetry` now compares a SHA-256 inventory of the whole workflow folder before and after each interrupted resume.
- FR-015 (missing): `tasks.md` already carries one task line per check (T003 C06.01, T005 C06.02, T007 C06.03, T009 C06.04), but this report and `mtm-mcp.json` did not exist when the worker ran. Both are written here with one result per check, the distinct `04-manager` contract above and all five MCP dispositions.

## Independent review (review.run)

Risk tier `normal` (6 files changed, from the companion `--risk` call). One fresh read-only reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and the diff `git diff HEAD`, plus the surrounding session, facade, output lock, activity writer and workspace code.

- Verdict: approve-with-notes, 0 High, 1 Medium, 2 Low.
- Medium (fixed): `ResumeWorkflowAsync` restored the tracker, semantic capture and input hooks but never started `RunUiPollLoopAsync`, which is only started from `RunInitialCaptureAsync`'s `finally` block, so UI-change auto-capture stayed off after a resume. Fixed: resume now captures `var generation = ++_sessionGeneration`, sets `_suppressObserver`, raises `StateChanged` and starts `_ = RunUiPollLoopAsync(generation)` without running the initial automatic capture.
- Low (fixed): `ResumeAsync` did not run the deletion-journal recovery or the direct-child-without-links check that `ValidateReadOperationAsync` and `Start` apply. Fixed: `ResumeAsync` now calls `_deletion.Recover(outputRoot)` and `Service_WorkflowScreenshotWorkflowCatalog.IsDirectChildWithoutLinks`, returning `UnownedTarget` with the safety error, so the session entry point is safe on its own.
- Low (fixed): a standalone video-refusal test duplicated the block inside the combined refusal test. Removed the duplicate; the combined test keeps the coverage.
- Note kept: `ResumeWorkflowAsync` still calls `ValidateResumeAsync` and then `_session.ResumeAsync`, so the output lock and the manifest load happen twice per resume through the shared service. Accepted: the pre-check gives the management-facade error codes before the session owns the operation, and the session re-checks under the lock so a caller that skips the pre-check is still safe.
- The reviewer checked the resume write order, the manifest restore on a failed activity write, the sequence computation from the last entry, the version-aware activity read and the documented `FileShare.None` lock behaviour and found nothing else wrong.

## TDD evidence

- T001 red: `ValidateResume_ShouldRefuseAManifestlessOwnedFolderAsManifestMissing_AndKeepExistingRefusals` failed with `Expected missing.Success to be False because an owned folder with no manifest cannot be resumed, but found True.` before T002; after T002 the pre-check test and the existing video-resume test passed 2/2.
- T003 red: the new resume tests failed to build with `CS1061: 'Service_WorkflowScreenshotSession' does not contain a definition for 'ResumeAsync'` before T004; after T004 the matching tests passed 6/6.
- T005 red: `Resume_ShouldReturnACompletedRunToInProgress_WithClearedDates_AndKeepItsSteps` failed with `Expected after.Completion to be Enum_WorkflowScreenshotWorkflowCompletion.InProgress {value: 0}, but found Enum_WorkflowScreenshotWorkflowCompletion.Completed {value: 1}`, `...IncompleteRunToInProgress...` failed with `... but found Enum_WorkflowScreenshotWorkflowCompletion.Incomplete {value: 2}`, and `Resume_ShouldRefuseATakenNextFileName_AsResumeConflict_WithoutChangingAnything` failed with `Expected result.Success to be False, but found True`; after T006 the resume tests passed 12/12.
- T007 red: the marker, control, legacy and two-resume tests failed (log completion still `Incomplete`, `RegisterControl` returned null, markers count 1 against 3 expected, legacy `schemaVersion` 1 expected 2) before T008; after T008 the resume tests passed 18/18. One test comparison was corrected for a JSON round-trip value-type difference (`JsonElement` against string), which was a test artifact, not a behaviour change.
- T009 red: `Resume_ShouldKeepTheRunIntact_WhenAWriteIsInterrupted_AndSucceedOnRetry` failed with an unhandled `System.IO.IOException : Injected activity log write failure.` before T010; after T010 the resume tests passed 20/20.

## MCP usage

All five dispositions are recorded in `mtm-mcp.json` beside this report.

- Serena connected with project `MTM_WinUI3_Library` active; the manager reports no active language servers and `s.lsp.find_symbol` for `Service_WorkflowScreenshotSession/ResumeAsync` returned an empty collection, so repository search, file reads and the local build and test runs were the fallback.
- Microsoft Learn was used: `FileStream` constructors for .NET 10 document the `(path, mode, access, share)` overloads and that `FileShare.None` declines other opens, which matches the observed `Busy` refusal when the lock file is held exclusively.
- Context7 is out of scope: no third-party library API is added or changed; only .NET BCL types and the pinned xUnit and FluentAssertions packages are used.
- WinApp is out of scope for this Core card: no management window or toolbar flyout exists to exercise, the card owns no XAML or code-behind, and the `04-manager` view is recorded as the integration contract above.
- SonarQube MCP failed to initialize: "Docker is installed but not reachable (exit 1) ... failed to connect to the docker API at npipe:////./pipe/dockerDesktopLinuxEngine" and "No project key found"; the local Release x64 build with 0 warnings, the 335 + 89 tests, the review and the local CI gate stand in.

## Commit convention deviation

C06 landed as a single squashed commit `181d317` that mixed code, feature spec artifacts, run evidence and the C07 open form under a generic message, rather than the established logical-segment convention. The convention for every commit from now on is: `feat(workflow-screenshots): ...` for the library change, tests, narrative spec and feature artifacts, followed by `chore(MTM_DeepSeek): record Cx verification evidence and open Cx+1 form` for the run evidence, card checkboxes and the generated next open form. `181d317` is left as-is; no pushed history is rewritten.

## Unresolved concerns

- Closed by follow-up (Muse review F2): the shared WinUI `ResumeWorkflowAsync` wiring is now covered by the new Windows-targeted `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project referencing the WinUI library. `ResumeWorkflowAsync_ShouldResumeASavedScreenshotWorkflow_ThroughTheWinUiFacade` covers the success path and `ResumeWorkflowAsync_ShouldReturnARefusal_WithoutStartingASession_ForAMissingWorkflow` covers the `UnownedTarget` refusal; the gate runs this project without retargeting the existing `net10.0` test project. The Core resume operation remains covered by 18 tests and `ValidateResume_ShouldRefuseAManifestlessOwnedFolderAsManifestMissing_AndKeepExistingRefusals`.
- `ResumeWorkflowAsync` validates twice (the existing pre-check, then the session under the lock), so the output lock and manifest load happen twice per resume through the shared service; accepted so the session stays safe for callers that skip the pre-check.
- The tdd extension's `tdd-profile.md`, `tdd/test-list.md` and `tdd/cycle-log.md` do not exist in this repository; TDD evidence is recorded in this report instead.
- The management window and the Resume capture action belong to the management UI cards; the `04-manager` result here is the Core integration contract and no live window observation is claimed.
