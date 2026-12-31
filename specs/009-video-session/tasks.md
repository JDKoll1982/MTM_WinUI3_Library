# Tasks: Video session state and output in Core

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Core service project, the Screenshots test project with xUnit, FluentAssertions and SkiaSharp, and the local CI script already exist.

## Phase 2: Foundational

- [x] T001 Add the transient video session models with XML docs (data-model.md Enum_WorkflowScreenshotVideoSessionState Idle, Armed, WaitingForHostAction, Recording, Paused, Finalizing; Enum_WorkflowScreenshotHostActionKind HostUiAutomation, ToolbarButton, InternalWindow; Model_WorkflowScreenshotHostAction; Model_WorkflowScreenshotVideoArmResult; Enum_WorkflowScreenshotVideoTransition; Model_WorkflowScreenshotVideoEventResult; Enum_WorkflowScreenshotVideoStopReason; Model_WorkflowScreenshotVideoFinalizeResult; Model_WorkflowScreenshotVideoEncoderRequest; Model_WorkflowScreenshotVideoEncodeResult) and the IService_WorkflowScreenshotVideoEncoder seam with InitializeAsync, AppendFrameAsync, CompleteAsync and AbortAsync · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/IService_WorkflowScreenshotVideoEncoder.cs

**⟶ Wait for Wave 1 to finish, then:**

## Phase 3: US1 (P1) — Six explicit states with an injectable encoder and monotonic clock

- [x] T002 [US1] Add the session lifecycle tests for F01.01 with a fake encoder and a fake monotonic clock: Idle to Armed to WaitingForHostAction to Recording to Paused to Recording to Finalizing to Idle asserted from the public service; the encoder is initialized once at recording start with the video file path; frames are forwarded only while Recording; paused time is excluded from the finalized duration; Stop racing with workflow completion finalizes once · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T003 [US1] Implement Service_WorkflowScreenshotVideoSession: state field under a lock, generation token, active-time accumulation from TimeProvider.GetTimestamp and GetElapsedTime, encoder initialization and frame forwarding, explicit transitions returning Model_WorkflowScreenshotVideoEventResult and a single finalization path (data-model.md States; Service) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs

**Checkpoint**: all six states, pause-aware duration and single finalization are proven by the lifecycle tests (F01.01).

## Phase 4: US2 (P1) — Arming and the capture handshake exclusions

- [x] T004 [US2] Add the arming and handshake tests for F01.02: empty or invalid name rejected with nothing created; an existing folder rejected without Start Over and replaced with Start Over; Capture Now twice enters WaitingForHostAction once and rejects the repeat; a host action in Armed is rejected; ToolbarButton and InternalWindow are rejected; a stale generation is rejected during a fresh WaitingForHostAction; further host actions in Recording and Paused are ignored · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T005 [US2] Implement Arm (TryNormalize, GetPathsForMode Video, Start Over folder replacement, workflow folder and manifest with captureMode video and no video metadata), CaptureNow, and NotifyHostAction eligibility (only HostUiAutomation in WaitingForHostAction with the current generation starts the encoder and Recording) (data-model.md Host action; Service) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs

**Checkpoint**: only a valid named Video take arms, only Capture Now waits, and only the first later eligible host UI Automation action starts recording (F01.02).

## Phase 5: US3 (P1) — One MP4 at the workflow root and the take rules

- [x] T006 [US3] Add the output layout and take tests for F01.03: a finalized take folder holds exactly one {WorkflowName}.mp4 and the workflow manifest and no raw or annotated folder; the manifest records captureMode video, empty steps and video metadata with file name, start and end UTC timestamps, width, height, frame rate 30 and duration in milliseconds; Start new take suggests the next free Name - Take N; Start Over replaces the take; resume of a finalized video stays refused with VideoResumeUnsupported · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T007 [US3] Implement the take output: GetSuggestedTakeName over Helper_WorkflowScreenshotName.TryGetAvailableTakeName and the workspace, workflow-root folder creation without raw or annotated folders, manifest save through Service_WorkflowScreenshotManifestStore at arm and finalization with Model_WorkflowScreenshotVideoMetadata and completion (data-model.md Finalize result mapping, Output layout) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs

**Checkpoint**: the finalized folder and manifest match the video output layout and the take rules (F01.03).

## Phase 6: US4 (P2) — Repeated presses, early stop, simultaneous stop and completion, empty take

- [x] T008 [US4] Add the edge case tests for F01.04: Stop in WaitingForHostAction before the first frame leaves no mp4, no video metadata, completion incomplete, HasVideoFile false, zero duration and the encoder never initialized; Stop with no eligible event ever is the same empty take; encoder CompleteAsync failure and RecordedWindowLost end incomplete with the error; a failing CompleteAsync that still reports a file writes metadata but stays incomplete; repeated Stop after finalization changes nothing; repeated CaptureNow and Pause/Resume pairs never duplicate work · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotVideoSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T009 [US4] Implement the edge cases: stop reasons and empty-take abort without completing, encoder failure and recorded window loss finalize incomplete with the error and write metadata only when the encoder reported a file, repeated Stop returns the idle state without touching files, Pause and Resume pairs accumulate exact active time (data-model.md Finalize result mapping) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs

**Checkpoint**: repeated presses, early stop, simultaneous stop and completion and the empty take behave as specified (F01.04).

## Phase 7: Polish

- [x] T010 Document the video session integration contract for the WinUI shell, encoder and initialize window video state, including the view 16-armed result (armed text, Capture Now, Stop Capture, repeated arming disabled, no phantom duration), in the feature report · specs/009-video-session/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

- [x] T011 Run verify-tasks, verify.run, review.run and tdd.verify locally for this feature and record their PASS lines with observations in the report · specs/009-video-session/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T012 Validate against Success Criteria: focused video session tests, full Screenshots test project, Release x64 build with zero warnings and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record counts and the five MCP dispositions in mtm-verification.md and mtm-mcp.json · specs/009-video-session/mtm-verification.md, specs/009-video-session/mtm-mcp.json

## Dependencies & Execution Order

- Foundational (T001) → US1 (T002 tests then T003 service core) → US2 (T004 handshake tests then T005 arming and eligibility) → US3 (T006 output tests then T007 output implementation) → US4 (T008 edge case tests then T009 edge case handling) → Polish (T010 → T011 → T012).
- Inside each story the test task runs first and fails before its implementation wave; T002, T004, T006 and T008 share the video session test class, so each runs after the previous story's implementation lands.
