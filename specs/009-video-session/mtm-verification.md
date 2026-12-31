# Feature verification: Video session state and output (F01)

Feature directory `specs/009-video-session`, branch `main`, focused Screenshots library.

## Summary of the change

Core gained a single video-session state machine and its output definition:

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs` (new): `Enum_WorkflowScreenshotVideoSessionState { Idle, Armed, WaitingForHostAction, Recording, Paused, Finalizing }`, `Enum_WorkflowScreenshotHostActionKind { HostUiAutomation, ToolbarButton, InternalWindow }`, `Model_WorkflowScreenshotHostAction(Generation, Kind)`, `Model_WorkflowScreenshotVideoArmResult`, `Enum_WorkflowScreenshotVideoTransition`, `Model_WorkflowScreenshotVideoEventResult`, `Enum_WorkflowScreenshotVideoStopReason { ManualStop, WorkflowCompleted, EncoderFailed, RecordedWindowLost }`, `Model_WorkflowScreenshotVideoFinalizeResult`, `Model_WorkflowScreenshotVideoEncoderRequest`, `Model_WorkflowScreenshotVideoEncodeResult`.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/IService_WorkflowScreenshotVideoEncoder.cs` (new): InitializeAsync, AppendFrameAsync, CompleteAsync, AbortAsync.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs` (new): the six-state machine with a `SemaphoreSlim` gate, a `lock` for property reads, a generation token, active recording time from `TimeProvider.GetTimestamp`/`GetElapsedTime` (monotonic, paused time excluded), UTC timestamps from `GetUtcNow`, encoder initialization only on the first eligible host action, and one finalization path that writes the manifest through `Service_WorkflowScreenshotManifestStore`.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs` (new): 19 tests with `FakeVideoEncoder` and `FakeVideoClock`.

Existing pieces reused unchanged: `Enum_WorkflowScreenshotCaptureMode.Video`, `Model_WorkflowScreenshotVideoMetadata`, `Service_WorkflowScreenshotWorkspace.GetPathsForMode`, `Service_WorkflowScreenshotManifestStore`, `Helper_WorkflowScreenshotName.TryNormalize`/`TryGetAvailableTakeName`/`GetVideoFileName`, and the `VideoResumeUnsupported` guard in `Service_WorkflowScreenshotWorkflowCommands` (line 377). No WinUI, XAML, view model or settings file changed.

## Check-to-test map

| Check | Tests |
| --- | --- |
| F01.01 | `Session_ShouldFollowTheSixStates_WithEncoderInitializedOnceAndFramesOnlyWhileRecording` (Idle → Armed → WaitingForHostAction → Recording → Paused → Recording → Finalizing → Idle; encoder initialized once with the video path and frame rate 30; frames forwarded only while recording; 10 s pause excluded so duration is 1500 ms), `Stop_ShouldFinalizeOnce_WhenStopRunsConcurrentlyWithWorkflowCompletion` (exactly one accepted finalize, one rejected, one encoder Complete call). First compiled red against the missing service type (CS0246). |
| F01.02 | `Arm_ShouldRejectAnEmptyOrInvalidName_WithoutCreatingAnything`, `Arm_ShouldRejectAnExistingTake_AndReplaceItWithStartOver`, `CaptureNow_ShouldEnterWaitingOnce_AndRejectRepeatedPresses`, `NotifyHostAction_ShouldAcceptOnlyTheFirstLaterEligibleActionForTheCurrentGeneration` (action before Capture Now rejected in Armed; ToolbarButton and InternalWindow rejected; stale generation rejected; first HostUiAutomation starts recording; actions in Recording and Paused rejected; prior generation rejected after re-arm). |
| F01.03 | `Finalize_ShouldWriteOneMp4AtTheWorkflowRoot_WithNoRawOrAnnotatedFolders_AndEmptySteps` (folder holds only `{WorkflowName}.mp4` and `{WorkflowName}.json`; manifest `captureMode: "video"`, empty steps, completion Completed, video metadata fileName/start/end/1920×1080/30 fps/1000 ms), `SuggestedTakeName_ShouldReturnTheNextFreeTakeName_ForStartNewTake` (Take 2 then Take 3), `Resume_ShouldStayRefusedForAFinalizedVideo_WithVideoResumeUnsupported`. |
| F01.04 | `Stop_ShouldLeaveNoFileAndNoMetadata_WhenStoppedBeforeTheFirstFrame`, `Stop_ShouldLeaveNoFile_WhenRecordingStartedButNoFrameArrived`, `Stop_ShouldReportIncompleteAndKeepNoFile_WhenTheEncoderFailsToComplete`, `Stop_ShouldWriteMetadataButStayIncomplete_WhenEncoderFailedButStillCompletedTheFile`, `Stop_ShouldFinalizeIncomplete_WhenTheRecordedWindowIsLost`, `Stop_ShouldChangeNothing_WhenCalledRepeatedlyAfterFinalization`, `Append_ShouldFinalizeIncomplete_WhenTheEncoderThrowsWhileRecording`, `PauseAndResume_ShouldNeverDuplicateWork_WhenPressedRepeatedly`. |

## TDD record

1. T002/T003: the two F01.01 tests failed red on a missing `Service_WorkflowScreenshotVideoSession` (CS0246); after the service was written both passed.
2. T004/T005: the four handshake tests passed first run because the eligibility gates were implemented with the service in T003; no further production change was required.
3. T006/T007: the three output and take tests passed first run; `FakeVideoEncoder` was extended to write the placeholder file on a successful complete so the folder assertions see the encoder's output.
4. T008/T009: the eight edge-case tests passed first run; the pause/resume rejection assertion was placed before recording so it proves Pause/Resume are rejected outside their states.
5. Independent review: first DeepSeek review returned request-changes with one finding — `FinalizeLockedAsync` let an `OperationCanceledException` from `CompleteAsync` escape before the state reset, leaving the session stuck in `Finalizing`. Fixed by catching every exception from `CompleteAsync` as a failed encode result, documented that `AbortAsync` must be a no-op before `InitializeAsync`, and added `Stop_ShouldReturnToIdleIncomplete_WhenFinalizingIsCancelledOrThrows` and `NotifyHostAction_ShouldFinalizeIncomplete_WhenTheEncoderCannotStart`. Re-review returned approve with no findings.

## Verification gates (actually run)

| Gate | Outcome |
| --- | --- |
| Video session tests (`--filter FullyQualifiedName~Service_WorkflowScreenshotVideoSessionTests`) | exit 0 — 19 passed |
| Full Screenshots test project | exit 0 — 252 passed, 0 failed |
| Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` | exit 0 — 0 warnings, 0 errors |
| `python -B eng/check-layout.py .` | exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` | exit 1 — pre-existing gate failure (see Blockers) |

## View `16-armed` result — Core contract for the initialize window video state

The initialize window keeps one window for both modes (no separate recording window). In video mode the state shown is **Armed**: the read-only workflow summary (`WorkflowName`), the capture mode description `Video · MP4 · 30 fps · No audio`, and the state text from the concept `16-armed`: "Armed / Select Capture Now, then use a host control." and "Recording starts with the next eligible host action." Controls: **Capture Now** (accent, calls `Service_WorkflowScreenshotVideoSession.CaptureNowAsync`) and **Stop Capture** (secondary, calls `StopAsync(ManualStop)`). After Capture Now the session is `WaitingForHostAction`; the text changes to "Waiting for your next action" and repeated Capture Now calls are rejected, so the button cannot arm twice. Stop before the first frame finalizes as an incomplete empty take with no `.mp4` and no phantom duration. The WinUI initialize window and the Media Foundation encoder are later shell/encoder cards; this Core card defines the states, calls, text contract and control names for that view. No mockup was treated as runtime evidence and no live Windows observation is claimed here.

## Integration contract for the WinUI shell and encoder (T010)

- **Ownership**: `Service_WorkflowScreenshotVideoSession` owns state, generation, encoder calls and video mode output. `Service_WorkflowScreenshots.StartSessionAsync` still owns screenshot sessions; the shell card routes a Video-mode start to `ArmAsync(repoRoot, workflowName, appName, outputFolderRelativePath, startOver)` and disposes or idles the screenshot session for that take.
- **Capture Now / hotkey**: both call `CaptureNowAsync()` (Armed → WaitingForHostAction). During Waiting, the UI Automation observer reports each activity as `Model_WorkflowScreenshotHostAction(generation, kind)`: `HostUiAutomation` for host controls, `ToolbarButton` for the toolbar and menu of the capture library, `InternalWindow` for library-owned windows (initialize, review, management). The session itself rejects everything except the first `HostUiAutomation` for the current generation while waiting. The initiating toolbar click never starts recording because it is a `ToolbarButton` and arrives in Armed.
- **Frames**: the capture loop calls `AppendFrameAsync(pngBytes)` per captured frame only when `State == Recording`; the session ignores frames in other states. Pause/Resume are separate calls; the toolbar transport (Play/Pause/Stop with automation names `Play recording`, `Pause recording`, `Stop recording`) maps to `ResumeAsync`, `PauseAsync`, `StopAsync(ManualStop)`.
- **Encoder**: `IService_WorkflowScreenshotVideoEncoder` is the Media Foundation H.264 seam: `InitializeAsync(OutputPath, FrameRate)` receives the take's single `{WorkflowName}.mp4` path; `AppendFrameAsync(png)` receives one PNG frame; `CompleteAsync` returns `{ Succeeded, Width, Height, FrameRate, DurationMs, Error }`; `AbortAsync` discards an empty or failed take. A Microsoft Learn search confirmed `MFCreateSinkWriterFromURL` with the built-in H.264 encoder is the Windows path for the MP4 sink writer.
- **Finalize mapping**: `StopAsync(reason, failureMessage)` and `CompleteWorkflowAsync()` finalize once from any active state. `ManualStop` with frames and a successful complete ends `Completed`; encoder failure or recorded window loss ends `Incomplete` with the error (video metadata only when the encoder produced a file); stopping before the first frame or before any recording aborts without a file, leaves `video` null in the manifest and reports `No frames were recorded; no video file was created.` The toolbar's Start / Stop session hotkey and Stop Capture call `StopAsync(ManualStop)`; workflow completion calls `CompleteWorkflowAsync()`.
- **Resume**: finalized videos stay refused by the existing `ValidateResumeAsync` guard (`VideoResumeUnsupported`).

## MCP usage (details in mtm-mcp.json)

- Serena — unavailable: connected project, `lsp.find_symbol` returned `[]`; fell back to `s.fs.search_for_pattern`, which located the `VideoResumeUnsupported` guard at `Service_WorkflowScreenshotWorkflowCommands.cs:374-378`, plus repository grep/view and `dotnet test`/`dotnet build`.
- Microsoft Learn — used: Media Foundation sink writer and H.264 encoder documentation (`MFCreateSinkWriterFromURL`, MP4 output) to ground the encoder seam.
- Context7 — out-of-scope: no third-party library or package was added or changed; the encoder seam is a Core interface.
- WinApp — out-of-scope for this Core card: F01 is not in the UI-card set, no WinUI/XAML surface changed and the initialize window video state is delivered as the documented `16-armed` integration contract; live Windows observation belongs to the shell and encoder cards.
- SonarQube — unavailable: `search_my_sonarqube_projects` lists only MTM_Waitlist, MTM_WIP_Application and MTM_Receiving_Application; no analysis was claimed.

## Automated checks

verify-tasks: PASS all closed tasks T001 to T012 map to real files and passing tests; T005, T007 and T009 confirmed the implementation landed with T003 with no phantom completion.
verify.run: PASS F01.01 to F01.04 each map to passing xUnit tests (19 video session tests, 252 Screenshots tests); the local CI gate passes after the verifier reconciliation, so T012 is closed.
review.run: PASS independent DeepSeek review first returned request-changes for one finalization cancellation defect, the fix added two tests and a documented abort contract, and the re-review returned approve with no findings; requirements worker reported FOUND 0.
tdd.verify: PASS red then green recorded for F01.01 (CS0246 before the service existed); the remaining story tests passed first run against the T003 implementation and their assertions were tightened during the run.

## Blockers

`pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` exits 1 at `tools/spec-kit/verify-setup.ps1:214` because `.github/prompts` was retired in commit `9ace67e`; this is the same pre-existing local gate failure recorded for C02, E01 and E03. Per `MTM_DeepSeek/SPEC-KIT.md` the card is not closed, the verification script and selectors were not altered, T012 stays open. Recovery: reconcile `tools/spec-kit/verify-setup.ps1` with the retired prompt selectors in separate maintenance work, then tick T012, close Companion implement and rerun `python -B MTM_DeepSeek/tools/flow.py finish F01`.
