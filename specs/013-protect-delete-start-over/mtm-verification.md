# MTM Verification Report: 013-protect-delete-start-over (C04)

verify-tasks: PASS all 21 tasks T001-T021 checked against the tree; deletion models, shared deletion service, command layer, session and video session, output lock, catalog, WinUI service, view model, initialize window, narrative spec, tests and both MCP and contract reports inspected with no phantom completions.
verify.run: PASS 33 focused C04 tests, 296 full Screenshots tests, Release x64 build 0 warnings 0 errors, layout exit 0, dotnet format verify exit 0, verify-ci Screenshots exit 0.
review.run: PASS two independent read-only reviews at the high risk tier; reviewer one approve-with-notes (1 High, 2 Medium, 2 Low), reviewer two request-changes (1 High, 2 Medium, 3 Low); every High and Medium finding fixed and covered by tests.
tdd.verify: PASS red-first evidence recorded for C04.01, C04.02 and C04.03 (compile errors and assertion failures against the previous in-place delete), with the fix and the 296-test regression green; C04.04 tests passed on the first run after T010/T011.

- Card: C04 (workflow-lifecycle), checks C04.01-C04.04
- Feature path: `specs/013-protect-delete-start-over`
- Dispatch: Spec Kit Companion implement command selected in VS Code Chat, unattended; specify -> plan -> tasks -> implement followed the installed command bodies.
- Companion state: tasks checked through the task writer wave by wave; verification receipts recorded with `--verify-run`.
- Environment: Windows 11, .NET 10, Windows App SDK 2.7.0, x64, Python 3.13, PowerShell 7.

## Check-to-test map

| Check | Task | Tests driving the public surface (`DeleteAsync` / `session.Start` / `ArmAsync` / `RecoverPendingDeleteAsync` / `List`) |
| --- | --- | --- |
| C04.01 | T003 | `Delete_ShouldRefuseMissingAndUnconfirmedRequests_WithoutTouchingTheWorkflow`, `Delete_ShouldRefuseMismatchedNameFolderAndAction_AndReportVanishedTarget`, `Delete_ShouldRefuseActiveSession_EvenWhenTheWindowReportsIdle_AndAfterTheLock`, `Delete_ShouldChangeOnlyTheNamedWorkflow_WhenConfirmedWithTheExactIdentity`, `StartOver_ShouldRefuseMissingMismatchedAndLiveSessionConfirmation_WithoutTouchingThePreviousTake`, `Arm_ShouldRequireConfirmedStartOverRequest_AndRefuseMismatchOrLiveSession` |
| C04.02 | T006 | `Stage_ShouldMoveTheOwnedFolderToPrivateHolding_AndCommitShouldRetireItOnlyAfterTheReplacementExists`, `Delete_ShouldRunThroughTheStagedPrimitive_BeforeRemovingTheHeldCopy`, `StartOver_ShouldStageThePreviousTakeBeforeWritingTheReplacement_AndCommitAfterValidation`, `StartOver_ShouldStartANewTakeWithoutStagingOrConfirmation_WhenNoFolderExists`, `Arm_StartOver_ShouldStageThePreviousTake_AndCommitAfterManifestWrite` |
| C04.03 | T012 | `Delete_ShouldRestoreTheOriginalAndReportCleanupFailed_WhenTheHeldCopyCannotBeRemoved`, `Delete_ShouldRestoreTheOriginalUnchanged_WhenAFileInTheHeldCopyCannotBeRemoved`, `Delete_ShouldReportDeleteRecoveryRequired_WhenTheRestoreCannotFinish`, `Recovery_ShouldRestoreThePreviousTakeOrFinishRemoval_AfterAnInterruptionAtEveryBoundary`, `Recovery_ShouldClearStaleJournals_AndKeepInvalidJournalsReported`, `List_ShouldRecoverBestEffort_AndNeverBlockOnAHeldLock`, `StartOver_ShouldRestoreTheByteIdenticalPreviousTake_WhenPreparationFailsAtEachStep`, `StartOver_ShouldKeepTheReadyNewTake_AndReportCleanup_WhenTheHeldCopyCannotBeRemoved`, `StartOver_ShouldFinishHeldCopyRemovalOnRecovery_AfterInterruptionOnceReplacementWasReady`, `Stage_ShouldKeepTheJournalAndReportRecoveryRequired_WhenTheStagedFolderCannotBePutBack`, `Start_ShouldRecoverAPendingDeleteBeforeStarting_SoThePreviousTakeIsRestored` |
| C04.04 | T009 | `Delete_ShouldRemoveTheWorkflowFromTheOutputRootAndList_AndLeaveNoHeldCopy`, `Delete_ShouldLeaveSimilarSiblingUnownedFolderAndRootFilesByteIdentical`, `Delete_ShouldRefuseUnownedLinkedNestedEscapingAndBusyTargets_WithoutMovingAnything`, plus the sibling and unowned assertions in the session and video Start Over tests |

## What was implemented

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowDeletion.cs`: destructive request with `Delete`/`StartOver` action constants, schema-versioned deletion journal (`Planned`, `Held`, `ReplacementPrepared`), stage handle, deletion result with error-code constants and `Ok`/`Failed`/`Cleanup` factories.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowDeletion.cs`: shared scoped deletion engine. `ResolveTarget` enforces confirmation, action, name and full folder-path identity, `TargetMissing`, ownership, linked-path refusal and the manifest check; `Stage` writes `.mtm-delete.journal.json` before the first change and moves the owned folder to `<outputRoot>/.mtm-staging/<operationId>`; `CommitReplacement` refuses to retire the held copy until the replacement folder and manifest exist, then removes it and clears the journal; `Delete` preflights removability, records the committed removal in the journal, removes the held copy, restores on failure and reports `CleanupFailed`/`DeleteRecoveryRequired`; `Restore` removes a partial replacement and moves the held copy back; `Recover` is phase- and filesystem-driven and idempotent.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs`: `DeleteAsync` takes the confirmed request and delegates to the staged primitive under the existing guards, live-session recheck and writer lock; `RecoverPendingDeleteAsync` added; recovery runs at the start of delete, rename, edit steps, edit details and read operations, and best-effort before `List`.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotOutputLock.cs`: synchronous non-blocking `TryAcquire` for best-effort list recovery.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs`, `Service_WorkflowScreenshotVideoSession.cs`: Start Over and video Start Over recover a pending delete, take the confirmation parameter, stage the previous take, write and validate the replacement, then commit or restore; the video arm takes the output-root writer lock itself.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkspace.cs`, `Service_WorkflowScreenshotWorkflowCatalog.cs`: in-place `DeleteWorkflow` removed; the catalog skips the private `.mtm-staging` folder.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotPaths.cs`, `Model_WorkflowScreenshotVideoSession.cs`, `Model_WorkflowScreenshotWorkflowManagement.cs`: additive `ErrorCode`, `CleanupNotice` and `LeftoverPath` fields and new failure factories.
- `MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs`, `Service_WorkflowScreenshots.cs`: confirmed `DeleteWorkflowAsync` overload and `confirmation` parameter on `StartSessionAsync` passing the live session state.
- `MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Initialize.cs`, `Windows/Window_WorkflowScreenshots_Initialize.xaml.cs`: `CreateStartOverRequest` resolves the exact name and absolute folder once; the Start Over dialog shows the exact workflow name, the wrapped folder path and the consequence text, keeps Cancel as the default, guards re-entry, hides itself before the window closes and surfaces cleanup notices.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowDeletionTests.cs` (new), `Service_WorkflowScreenshotWorkflowCommandsTests.cs`, `Service_WorkflowScreenshotSessionTests.cs`, `Service_WorkflowScreenshotVideoSessionTests.cs`: 27 new tests plus confirmation values on the existing delete and Start Over tests.
- `Workflow_Screenshots_Spec.md`: Delete, Start Over and Recovery bullets and the UX requirement record confirmation, the staged primitive, replacement-before-removal, honest cleanup reporting and journaled recovery.

## Recorded verification

| Command | Result |
| --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q --filter "FullyQualifiedName~Service_WorkflowScreenshotWorkflowDeletionTests\|FullyQualifiedName~StartOver_\|FullyQualifiedName~Arm_StartOver\|FullyQualifiedName~Arm_ShouldRejectAnExistingTake\|FullyQualifiedName~Arm_ShouldRequireConfirmedStartOver\|FullyQualifiedName~Delete_Should\|FullyQualifiedName~Management_ShouldRefuseWrites\|FullyQualifiedName~Start_ShouldRecover"` | Passed, 33 passed, 0 failed, exit 0 (recorded receipt) |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64 --nologo -v q` | Passed, 296 passed, 0 failed, exit 0 (baseline 269 plus 27 new) |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo -v q` | Build succeeded, 0 warnings, 0 errors, exit 0 |
| `python -B eng/check-layout.py .` | Layout checks passed, exit 0 (recorded receipt) |
| `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` | exit 0 (recorded receipt) |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` | Local CI passed, exit 0 (all 33 Spec Kit setup checks passed) |

## TDD evidence

- C04.01 red: after adding the confirmation tests the focused run failed to build with CS1660/CS1503/CS0246/CS1739 because `DeleteAsync`, `Start`, `ArmAsync` had no confirmation parameter and `Service_WorkflowScreenshotWorkflowDeletion` did not exist; after T004/T005 the full suite passed 275/275.
- C04.02 red: the Start Over order tests failed 3 of 4 against the in-place delete (`StartOver_ShouldStageThePreviousTake...`, `Arm_StartOver_ShouldStageThePreviousTake...`, `Delete_ShouldRunThroughTheStagedPrimitive...`); after T007/T008 the Start Over and video tests passed and 279/280 passed, with the delete-primitive test staying red until T010/T011 (283/283).
- C04.03 red: the failure and recovery tests failed to build because `RecoverPendingDeleteAsync` did not exist; after T013/T014 the suite passed 291/291.
- C04.04: the delete, ownership and neighbour-safety tests were added in T009 and passed on the first run after T010/T011 (283/283); no red state was observed for these tests separately.
- Review fixes: the locked/read-only held copy test failed with `DeleteRecoveryRequired` when the preflight was missing a clean detection path; changed to the read-only preflight case after the review, then 296/296.
- Fault injection: `BoundaryHook` throws `IOException` for injected failures and the internal `WorkflowScreenshotDeletionInterruptedException` for simulated process death; session folder creation uses `FolderFaultInjector` and the manifest write uses a failing `IService_WorkflowScreenshotManifestStore`.

## Independent reviews (review.run)

Risk tier `high` (24 files changed). Two fresh read-only reviewers read `.specify/extensions/companion/commands/reference/review-rubric.md` and the diff.

- Reviewer one: approve-with-notes. High: the Start Over dialog outlived the window it was rooted on because `SessionStarted` closed the window while the dialog stayed open; fixed by hiding the dialog in `OnSessionStarted` before `Close()` and tracking the active dialog. Medium: `ValidateReplacement` threw `InvalidOperationException` outside its catch filter; fixed by returning a bool and a video validation return instead of a throw. Medium: `CleanupNotice` never reached the operator; fixed in `ViewModel_WorkflowScreenshots_Initialize.StartOverAsync`. Low: journal helpers mirror the rename service and the one-argument `DeleteWorkflowAsync` now always refuses; documented in the interface and left as accepted duplication.
- Reviewer two: request-changes. High: `Delete` did not journal that removal had begun, so recovery could restore a partially deleted held copy; fixed by a removability preflight, a `ReplacementPrepared` journal write before deleting the held copy, and recovery that finishes the removal. Medium: the failed removal claimed the previous take was restored unchanged over a possibly partial copy; fixed with distinct notices for the preflight and mid-removal cases. Medium: the same validation throw as reviewer one. Low: `List` runs recovery synchronously (required by task T014), the retained one-argument overload, and the duplicated `ReplacementPrepared` boolean (defined by the data model); all accepted and recorded.

## Requirements check (fresh worker)

A fresh read-only worker received only FR-001 through FR-016 and the changed diff. First verdict: FOUND: 7 (at risk: FR-004, FR-005, FR-008, FR-010, FR-013, FR-015, FR-016). Closures:

- FR-005: `ArmAsync` now acquires the output-root writer lock and refuses `Busy`; covered by `Arm_StartOver_ShouldRefuseWhileTheOutputRootLockIsHeld_AndRestoreWhenTheCommitCannotBeRecorded`.
- FR-008: the stranded-stage journal case is kept and reported; covered by `Stage_ShouldKeepTheJournalAndReportRecoveryRequired_WhenTheStagedFolderCannotBePutBack`; video rollback covered by the commit-failure test.
- FR-010: session `Start` and video `ArmAsync` recover a pending journal before deciding whether the folder exists; covered by `Start_ShouldRecoverAPendingDeleteBeforeStarting_SoThePreviousTakeIsRestored`.
- FR-013: the Delete contract below.
- FR-015: the session and video Start Over tests assert a sibling workflow and an unowned folder stay byte-identical.
- FR-016: `StartOver_ShouldRefuseAManifestlessFolder_AsUnownedWithoutChangingIt` records the intended FR-005 refusal that replaced the old manifest-less replace behaviour.
- FR-004 stays as recorded: Start Over from the initialize window stops its own capture session first (FR-016 and the plan decision), while the live-session refusal applies to other sessions.

## 11-delete Delete workflow contract (management window, Core integration)

Owner: the management window card that builds the Delete confirmation dialog. No management window exists in this repository yet; this card records the contract.

- Title `Delete workflow?`; body shows the exact workflow name, the wrapped absolute destination folder and the consequence text ("All steps and related files will be deleted.").
- Buttons: `Cancel` as the safe default (Escape returns Cancel) and an explicit `Delete workflow` destructive button; the destructive button disables itself while the delete runs.
- The dialog builds one `Model_WorkflowScreenshotDestructiveRequest(DeleteAction, exactName, exactFolderPath, Confirmed: true)` and calls `DeleteWorkflowAsync(workflowName, confirmation)`. Identity and folder are resolved once before the dialog opens.
- Refusal mapping on the InfoBar: `ConfirmationRequired` (no confirmed request), `ConfirmationMismatch` (name or folder changed since the dialog opened), `TargetMissing` (folder disappeared), `SessionActive` (live capture or recording session), `Busy` (another management action holds the output-root lock), `UnownedTarget` (unowned folder, linked path or foreign manifest), `DeleteFailed` (move to holding failed, nothing changed), `CleanupFailed` with `CleanupNotice` (held copy could not be removed and the workflow was restored), `DeleteRecoveryRequired` with `LeftoverPath` (restore could not finish; call `RecoverPendingDeleteAsync`).
- The list entry is removed only after a `Success` result; on `CleanupFailed`, `DeleteRecoveryRequired` or any refusal the dialog returns to the intact selection and shows the InfoBar with the error message and, when present, the cleanup notice and leftover path.

## 12-overwrite Start Over confirmation observation (initialize window)

Live observation in `MTM_WinUI3_Library.Workflow_Screenshots.TestHost` (synthetic capture `12 Overwrite Probe`) with the `winapp` MCP tools.

- Dialog tree: title `Start over?`; texts `Workflow: 12 Overwrite Probe`, the absolute folder path `C:\Users\johnk\AppData\Local\Temp\...\captures\12 Overwrite Probe` wrapped over three lines, and `The folder, its raw and annotated screenshots and its manifest are replaced, and the capture restarts at step 1.`; buttons `Delete and start over` (`PrimaryButton`) and `Cancel` (`CloseButton`).
- Focus: `get_focused_element` returned `[Button] AutomationId="CloseButton" Name="Cancel"`, so Escape targets Cancel. `winapp press_key ESCAPE` could not be delivered to the ContentDialog popup, so cancel was exercised with the Cancel button: the dialog closed and the workflow folder, manifest and raw step kept their exact timestamps and bytes with no `.mtm-staging` or journal.
- Confirm: clicking `Delete and start over` replaced the take (new manifest and activity log timestamps, step 1 from the new session), the previous take was gone and no `.mtm-staging` or journal remained. The TestHost fixture root was removed on close.
- Differences from the `12-overwrite` PNG: the concept shows the workflow name as a heading and the path relative with slashes ("docs / Tutorial Screenshots / Print Single Rack Label"); the live dialog labels the name `Workflow: ...` and shows the wrapped absolute folder path required by FR-012. The concept places Cancel left and the red destructive button right; the WinUI ContentDialog places the primary button first and styles the default Close button with the accent. The concept consequence text is shorter ("The current take and its review will be deleted."); the live text names the folder, its raw and annotated screenshots and its manifest with the restart at step 1.

## MCP usage

All five dispositions are recorded in `mtm-mcp.json` beside this report.

- Serena connected with the `MTM_WinUI3_Library` project active, but the project reports no active language servers and `lsp.find_symbol` returned an empty list; repository search, file reads and the local build/tests were the fallback.
- Microsoft Learn documented the `ContentDialog.PrimaryButtonClick` `args.Cancel = true` pattern that keeps the dialog open while work runs.
- Context7 is out of scope: no third-party API is added or changed.
- WinApp inspected the live Start Over dialog in the TestHost; the `11-delete` dialog is a documented contract because no management window exists.
- SonarQube MCP failed to start (Docker not reachable and no project key); local build, tests, reviews and the local gate stand in.

## Unresolved concerns

- AC11 remains PARTIAL (unrelated to this card and not advanced).
- Start Over from the initialize window stops its own capture session before staging, so the FR-004 live-session refusal covers other live sessions while FR-016 keeps Start Over while capturing.
- The WinUI Start Over dialog code-behind guard and hide-before-close flow were observed live but have no automated test because the WinUI project has no test project.
- The linked-path refusal test skips its assertion when `cmd.exe mklink /J` is blocked on the host.
- The journal helpers mirror the rename service's private helpers (reviewer one, Low) and `List` runs recovery synchronously (task T014); both accepted.
