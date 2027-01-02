# Tasks: Settled-frame automatic capture on UI change

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order. Each card check appears on exactly one task line: E02.01 on T008, E02.02 on T010, E02.03 on T012 and E02.04 on T022. The Core settled-frame policy and comparer from the earlier card are reused unchanged, so this feature touches no Core file, no package, no project file, no settings key and no stored format, and it edits neither `Workflow_Screenshots_Spec.md` nor `docs/` because the narrative section already covers settled-frame capture and that file carries uncommitted C08 edits this card must not touch.

Two paths are opened in one phase and extended by later single-task waves in the stated order, because the whole integration lives in one service class and one test class: `MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs` (T004, T005, T006 in Phase 2, then T008, T010, T012, T014, T016) and `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs` (T002, then T007, T009, T011, T013, T015, T017, T021). The feature verification report `specs/018-settled-auto-capture/mtm-verification.md` is created by T020 and extended by T022, T023, T027 and T028. Every other path named below has exactly one owner task: `Properties/AssemblyInfo.cs` in T001, `Services/IService_WorkflowScreenshotService.cs` in T003, `ViewModels/ViewModel_WorkflowScreenshots_Initialize.cs` in T018, `Windows/Window_WorkflowScreenshots_Initialize.xaml` in T019, `specs/018-settled-auto-capture/mtm-mcp.json` in T024, `MTM_DeepSeek/.run/E02.json` in T025 and `MTM_DeepSeek/tasks/E02.md` in T026.

All tests run in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` without a live WinUI window, on injected time with synthetic frames; the live check of view `26-live-screenshots` runs against the built TestHost with the WinApp tools. Nothing here commits, pushes, adds a package or creates a hosted workflow, and the uncommitted management-window work in the working tree stays untouched.

## Phase 1: Setup

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Properties/AssemblyInfo.cs

**Wave 1 — single task (the one prerequisite every other task needs):**

- [x] T001 Add `MTM_WinUI3_Library.Workflow_Screenshots/Properties/AssemblyInfo.cs`, the library project's first `Properties` file, with `using System.Runtime.CompilerServices;` and `[assembly: InternalsVisibleTo("MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests")]`, matching the file the Core project already carries for its own test project, so the new test class can reach the internal settling seams and the internal activity and poll entry points · MTM_WinUI3_Library.Workflow_Screenshots/Properties/AssemblyInfo.cs

## Phase 2: Foundational

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

**Wave 1 — test first (fails today: the internal seams and the policy instance do not exist, so the new class cannot compile, and the loop saves the first frame after one delay):**

- [x] T002 [US1] Create the new test class `Service_WorkflowScreenshots_SettledAutoCaptureTests` (namespace `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit`) with the windowless harness the rest of this feature drives: the real `Service_WorkflowScreenshots` built over a fake `IService_WorkflowScreenshotSettingsStore` and a stub `ICapture_WorkflowScreenshotWindow` returning synthetic frames per window, a fake `TimeProvider`, a recording wait seam in place of `Task.Delay` in the settling loop, the host-handle seam, and a temporary output root; plus the first reproduction: with `AutoCaptureOnUiChange` on, `AutoCaptureSettleDelayMs` 700 and identical frames, one UI activity writes no file, manifest entry, activity record or saved step before the fifth sample and saves exactly one capture on the fifth sample at 3500 ms (FR-001, FR-015) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — independent (different files):**

- [x] T003 [P] Add `bool IsSettling { get; }` to `IService_WorkflowScreenshotService` with XML docs, true while any window's settling run is active and false when idle and once every run has ended, leaving every existing member unchanged (data-model.md IService_WorkflowScreenshotService.IsSettling, Live session window settling state.IsSettling) · MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs

- [x] T004 [P] Add the internal settling seams and the per-window settling run state to `Service_WorkflowScreenshots`: one `Service_WorkflowScreenshotSettledFramePolicy` from the earlier card built over an internal `TimeProvider` seam, an internal wait seam the settling loop awaits instead of `Task.Delay`, an internal host window handle seam that `Attach` otherwise sets, and internal entry points for one UI activity, one interactive activity, one popup activity and one poll tick; replace `_autoCaptureCts`, `_pendingAutoCaptureWindows`, `_preferredAutoCaptureWindow` and `_forceNextAutoCapture` with one dictionary guarded by the existing auto-capture lock, keyed by window handle, holding the run's policy generation, its `CancellationTokenSource` and whether the activity that started that generation was interactive; the two auto-capture guards that test `_hostWindow is null` read `_hwnd == IntPtr.Zero` instead (data-model.md Settling run state.window, generation, cancellation, interactive; Settling run.generation) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (same file, needs T004's per-window run state):**

- [x] T005 [US2] Extract the post-capture tail of `CaptureStepCoreAsync` into one private submit path taking the trigger, step name, minimum change override, generation and token: the `RequiresSave` minimum-change comparison, `_session.SaveCapture`, `_windowTracker.MarkCaptured`, `_lastSavedCapture`, `_lastStepOutcome`, `LastError` and `RaiseStateChanged` stay in that one method and are called by the single-sample triggers and by the settling loop, so the filter, duplicate suppression, trigger and outcome bookkeeping are identical for both (research.md: the settling loop replaces the body of RunDebouncedAutoCaptureAsync; FR-004, FR-017) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — single task (same file, needs T004's run dictionary):**

- [x] T006 Implement `IsSettling` on `Service_WorkflowScreenshots` over the run dictionary, false when the dictionary is empty, and raise `StateChanged` only when a run starts and when it ends and never on a sample; keep `CancelPendingAutoCapture`'s name and make it cancel and dispose every run's token source, clear the dictionary and call the policy's `Reset`, which is what `StopSessionAsync`, `ApplySettings`, `OpenInitializeWindow`, `Dispose` and `ExecuteWorkflowStepAsync` already call (data-model.md Settling run state.cancellation; Live session window settling state.IsSettling; FR-012, FR-014) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: the seams, the per-window run state, the shared submit path and the additive `IsSettling` member exist and the solution builds; the new test class compiles and its first reproduction fails only on the missing settling loop.

## Phase 3: User Story 1 (P1) — Automatic capture saves the finished screen, not the first frame after a delay

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs (the settling loop, in the file Phase 2 opened)

**Tests**: the new test class created in T002

### Tests

**Wave 1 — test first (fails today: the loop waits once and saves the first frame):**

- [x] T007 [US1] Extend the new test class with the sampling tests for the settling loop: with a 700 ms delay and identical frames the samples are spaced 700 ms apart and exactly one frame is saved on the fifth sample; a run whose first three samples change writes nothing to disk, the manifest, the activity log or the saved step count at 2800 ms and saves once when the fifth matching sample arrives; the wait before every sample including the first is the configured settle delay clamped to 100 to 5000 ms (a 50 ms setting waits 100 ms, a 9000 ms setting waits 5000 ms); an empty or unreadable capture resets the run's matching count to one and is never the candidate, and a frame with different dimensions counts as a difference; one poll tick, and a repeat of it, observing that same window still changing refreshes the tracker baseline and neither restarts the run, nor resets its matching count, nor pushes the ten-second deadline measured from the activity that started it (FR-001, FR-002, FR-003, FR-007; SC-001) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the settling loop, in the file Phase 2 opened):**

- [x] T008 E02.01 Turn `RunDebouncedAutoCaptureAsync` into the per-window settling loop: resolve one target window and start no run, recording the existing unavailable outcome and message, when nothing resolves; `Begin` a policy run for that window at the clamped settle delay, await the policy's `NextDelay` through the internal wait seam before every sample including the first and outside the capture gate, take the gate only around one `CapturePngAsync`, `Observe` the frame with that run's generation, and stop on `Settled`, `TimedOut` or `Superseded`; each window keeps its own generation and its own `CancellationTokenSource`, so genuine UI activity naming a window restarts only that window's run from the delay and leaves every other window's generation, frame count and deadline alone; extract one poll tick into `RunUiPollTickAsync` so the tracker still observes a settling window while the activity trigger is called only when the policy reports `IsRunning(window)` false (data-model.md Settling run.generation, delay, frame count, matching count, previous frame, candidate; Settle decision.Outcome, Candidate, HasCandidate, FrameCount, NextDelay, Warning; Settling run state.interactive; FR-001, FR-002, FR-003, FR-006, FR-007, FR-009) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: with one window, one UI activity saves exactly one frame on the fifth matching sample and nothing before it, every sample follows the clamped settle delay, and the window's own animation can no longer restart its run or extend its deadline; T007 passes (E02.01).

## Phase 4: User Story 2 (P1) — Only the settled candidate meets the existing saved-frame filter and the interactive exception

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs (the final candidate's filter wiring, single-task wave)

**Tests**: the new test class created in T002

### Tests

**Wave 1 — test first (fails today: the run's interactive flag never reaches the filter):**

- [x] T009 [US2] Extend the new test class with the filter tests for the final candidate: with `AutoCaptureMinimumChangePercent` at 1.5 and a known last saved frame, a settled candidate that changed 0.5 percent of pixels ends in the existing below-threshold outcome with nothing saved and the saved-frame snapshot for that window unchanged; a 3 percent candidate saves one capture and updates the snapshot to that frame; a run started by a checkbox, toggle, selection or popup activity saves a candidate that changed only a handful of pixels because the existing 0.0001 percent interactive threshold applies to the final candidate; an identical settled candidate with no interactive change is suppressed and writes no second file; and after a five-sample run none of the intermediate frames was filtered, marked as captured or compared against the last saved frame (FR-004, FR-005, FR-003; SC-001) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the filter on the final candidate, in the file Phase 3 extended):**

- [x] T010 E02.02 Thread the interactive flag of the run through the submit path so the final candidate alone is compared by `_windowTracker.RequiresSave` at the configured `AutoCaptureMinimumChangePercent`, or at the existing 0.0001 percent interactive threshold when the activity that started that generation came from `OnInteractiveActivityDetected`, `OnPopupActivityDetected` or `MarkInteractiveCapture`, and `MarkCaptured` updates the snapshot only for a saved candidate; no intermediate frame reaches the tracker, so duplicate suppression stays the existing saved-frame comparison (data-model.md Settling run state.interactive; Window tracker unchanged; FR-004, FR-005) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: a settled candidate is filtered exactly as a single sample is today, the interactive exception reaches the final candidate, a duplicate is still suppressed, and the intermediate frames never touch the tracker; T009 passes (E02.02).

## Phase 5: User Story 3 (P1) — A screen that never stops moving ends with a warning and its last good frame

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs (the timeout path, single-task wave)

**Tests**: the new test class created in T002

### Tests

**Wave 1 — test first (fails today: a timed-out run records no warning and submits no candidate):**

- [x] T011 [US3] Extend the new test class with the timeout tests: with a 100 ms delay and frames that never match, the twentieth attempt ends the run with exactly one activity record at category `App` and severity `Warning` naming the window and the frames captured, the last valid frame submitted to the saved-frame filter once, and the session still active afterwards; with a 700 ms delay the same run ends at the ten-second limit with the same single warning and one filtered candidate; a run with a valid frame earlier and only empty captures afterwards submits that earlier frame; a run that captured no valid frame at all saves nothing and writes no empty file while still recording its warning with the attempt count; and the persisted activity log holds the record in the existing shape with `schemaVersion` 2 (FR-010, FR-011; SC-002) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the timeout warning, in the file Phase 4 extended):**

- [x] T012 E02.03 On `TimedOut` record one `RecordAppLogEvent` warning at severity `Warning` naming the window title and the frames captured, then persist it with the session's `SaveActivityLog` so a run with no candidate still leaves the record on disk, and submit the last valid candidate through the same submit path, submitting nothing when `HasCandidate` is false; the session guard and the stopped check run before the warning and before the submit, so a stopped session writes no record and announces no capture, and no intermediate frame is published anywhere (data-model.md Warning activity record.category, type, severity, message, properties, schemaVersion; Settle decision.Warning, HasCandidate; FR-010, FR-011, FR-012) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: a never-settling window ends at the first of twenty attempts or ten seconds with one persisted App/Warning record and at most one filtered save, the session stays active, and a run with no valid candidate saves nothing; T011 passes (E02.03).

## Phase 6: User Story 4 (P1) — Windows settle independently, new activity restarts one window, and nothing saves after Stop

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs (the generation and cancellation guards, single-task wave)

**Tests**: the new test class created in T002

### Tests

**Wave 1 — test first (fails today: per-window runs and their generations do not exist):**

- [x] T013 [US4] Extend the new test class with the independence, generation, gate and Stop tests: two windows settling at once each save their own settled frame and neither changes the other's frame count or deadline; with window A at three matching samples and window B at one, genuine UI activity for A restarts A from the delay with a new generation while B keeps its generation, count and deadline; a callback carrying a generation older than the run's is ignored and changes no state, saves nothing and logs nothing; a window that closed while settling has its run forgotten so a later window reusing the handle starts fresh; while a run waits its settle delay a manual capture and a workflow step each complete in the time a single capture takes; after Stop, a sample or save from a run in flight writes nothing to the manifest or the activity log, announces no saved outcome, and `IsSettling` returns to false; switching automatic capture off ends a run in flight without saving (FR-006, FR-008, FR-009, FR-012; SC-003, SC-004) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the races and Stop, in the file Phase 5 extended):**

- [x] T014 [US4] Guard every sample and the submit with the run's generation and cancellation token so a superseded, cancelled or finished run's callback is ignored without changing state, saving or logging; in the poll tick cancel and forget the run of any window that is no longer a capture candidate, so a closed window ends without a timeout warning and a later window reusing the handle starts fresh; and confirm `StopSessionAsync` leaves no run in flight and `IsSettling` false (data-model.md Settling run state.generation, cancellation; Settle decision.Outcome; FR-006, FR-008, FR-012) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: two windows settle independently, a restart touches one window only, a late callback is inert, a closed window's run is forgotten, the capture gate is free during a delay and nothing survives Stop; T013 passes.

## Phase 7: User Story 5 (P1) — Session start, workflow step and manual captures still take one sample

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs (the three single-sample triggers, single-task wave)

**Tests**: the new test class created in T002

### Tests

**Wave 1 — test first (fails today: `CaptureNowAsync` cancels the settling run it should leave alone):**

- [x] T015 [US5] Extend the new test class with the single-sample trigger tests against a window whose frames would never settle: the session-start capture samples exactly one frame and saves it with the `SessionStart` trigger and starts no settling run; a workflow step notification samples one frame and saves it with the `WorkflowStep` trigger; a manual capture samples one frame and saves it with the `Manual` trigger while a run waiting its settle delay is left alone and unaffected; and with `AutoCaptureOnUiChange` off, UI activity starts no settling run (FR-013, FR-012; SC-005) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the three triggers, in the file Phase 6 extended):**

- [x] T016 [US5] Keep the three single-sample triggers off the settling loop: remove the `CancelPendingAutoCapture()` call from `CaptureNowAsync` so a manual capture completes in the time a single capture takes and leaves a settling run untouched, keep `ExecuteWorkflowStepAsync`'s cancel call exactly as it is today, keep `RunInitialCaptureAsync`'s own 600 ms wait and the workflow step's own 350 ms wait, and start no settling run for any of the three; their existing delays, filters and recorded triggers stay unchanged (research.md: manual capture no longer cancels a settling run; FR-013, FR-016) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**Checkpoint**: the three host-facing triggers still save one frame from one sample with their own trigger, a manual capture no longer disturbs a settling run, and no settling run starts for any of them; T015 passes.

## Phase 8: User Story 6 (P1) — The live session window shows settling separately from the saved step count

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Initialize.cs, MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Initialize.xaml

**Tests**: the new test class created in T002 (settling-state assertions)

### Tests

**Wave 1 — test first (fails today: neither the settling members nor their visibility exist):**

- [x] T017 [US6] Extend the new test class with the live-session settling-state tests: while a run samples, `IsSettling` is true, `StateChanged` was raised once at the run's start and not once per sample, `ViewModel_WorkflowScreenshots_Initialize.Refresh()` sets `SettlingVisibility` to Visible and leaves `ActiveSummary` reading its four saved steps and `ActivePath` unchanged; when the run settles and its frame is saved the count reads five, `SettlingVisibility` is Collapsed and `IsSettling` is false; when the run times out and its candidate is filtered out the count stays four and no capture is announced; when the session stops `SettlingVisibility` is Collapsed and `IsSettling` is false (FR-014; SC-006) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the view model):**

- [x] T018 [US6] Add `SettlingSummary` (one constant settling text carrying no frame count and no preview) and `SettlingVisibility` (Visible only while `_service.IsSettling`) to `ViewModel_WorkflowScreenshots_Initialize`, filled in the existing `Refresh` beside `ActiveSummary`, with an `OnSettlingSummaryChanged` partial raising `SettlingVisibility` the way `OnStatusMessageChanged` already raises `StatusVisibility`; `ActiveSummary`, `ActivePath` and the saved step count keep their committed values (data-model.md Live session window settling state.SettlingSummary, SettlingVisibility; FR-014) · MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Initialize.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task (the view, needs T018's members):**

- [x] T019 [US6] Add one plain `TextBlock` bound one-way to `SettlingSummary` and `SettlingVisibility` directly under the active summary beside the saved step count, with no `AutomationProperties.LiveSetting` so sampling updates announce nothing, taking no focus and offering no preview; `StatusMessage` stays the only polite live region and `Capture Now` stays immediate (plan Screen: Settling text; data-model.md Live session window settling state.SettlingVisibility; FR-014) · MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Initialize.xaml

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (the live observation of view `26-live-screenshots`):**

- [x] T020 [US6] Build the TestHost, run it against synthetic content in a temporary output root and observe view `26-live-screenshots` with the WinApp tools against `MTM_DeepSeek/ui/26-live-screenshots.png` and its guide: a settling run shows the settling text while the saved step count stays at four, `Capture Now` pressed during the wait saves immediately and the run carries on, exactly one announcement follows the committed capture, no announcement follows a filtered or timed-out run, focus is not taken on updates, and stopping the session clears the settling text and returns the window to idle; record the observed result, the differences from the picture and the actual outcomes in the feature verification report · specs/018-settled-auto-capture/mtm-verification.md

**Checkpoint**: the live session window shows settling beside an unchanged saved step count, announces only committed captures, takes no focus and clears on Stop; T017 passes and the `26-live-screenshots` result is recorded.

## Phase 9: User Story 7 (P1) — Every behaviour is pinned by deterministic tests with fake time

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs (the seam proofs), specs/018-settled-auto-capture/mtm-verification.md

### Tests

**Wave 1 — test first (fails today: there are no seams to record the waits through):**

- [x] T021 [US7] Extend the new test class with the seam and reuse proofs: every wait the settling loop asks for is recorded through the injected wait seam and the recorded sequence is exactly the clamped settle delays (700 ms per sample, 100 ms at the low clamp, 5000 ms at the high clamp); the ten-second limit and the twenty-attempt limit move only with the fake clock; the class's wall-clock duration stays in the hundreds of milliseconds with no sleep on a configured settle delay; the service holds one `Service_WorkflowScreenshotSettledFramePolicy` and the untouched `Service_WorkflowScreenshotSettledFrameComparer` from the earlier card, so the integration adds no second comparison rule and no second set of limits (FR-015, FR-017; SC-007) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_SettledAutoCaptureTests.cs

### Implementation

**Wave 1 — single task (the check's own proof record):**

- [x] T022 E02.04 Prove SessionStart, WorkflowStep and Manual each save exactly one frame from one sample with their own trigger, and record the five required proofs (filter suppression, the interactive exception, the timeout warning, the generation race and other-window independence) by running the new class and the Core policy and comparer tests from the earlier card unchanged, entering each outcome with its test name, command, counts and exit codes in the feature verification report · specs/018-settled-auto-capture/mtm-verification.md

**Checkpoint**: every behaviour in the spec is pinned by a deterministic test on injected time, the earlier card's Core tests still pass unchanged, and the check's three single-sample triggers and five proofs are recorded (E02.04).

## Phase 10: Polish

**Files**: specs/018-settled-auto-capture/mtm-verification.md, specs/018-settled-auto-capture/mtm-mcp.json, MTM_DeepSeek/.run/E02.json, MTM_DeepSeek/tasks/E02.md

**Wave 1 — independent (different files):**

- [x] T023 [P] Document the integration contract in the feature verification report: the internal seams and the one `InternalsVisibleTo` grant, the per-window run state and every place it is cancelled and disposed, the one submit path both the settling loop and the single-sample triggers call, the timeout warning path through `RecordAppLogEvent` then `SaveActivityLog`, `IsSettling`'s boundary-only `StateChanged`, the reused Core policy and comparer, and why `Workflow_Screenshots_Spec.md` and `docs/` stay untouched (the narrative section already covers settled-frame capture and that file carries uncommitted C08 edits) · specs/018-settled-auto-capture/mtm-verification.md

- [x] T024 [P] Record all five MCP dispositions for this feature in `servers` (`serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`) with status, tool, target, reason, fallback and result, following `MTM_DeepSeek/MCP.md`, keeping failed or missing checks visible · specs/018-settled-auto-capture/mtm-mcp.json

- [x] T025 [P] Write the card run record: one distinct result per check in `results` for all four local check IDs, the `26-live-screenshots` view result, the repository-relative `evidence_files` including the new test class and the feature report, and the exact `verification` commands with their counts and exit codes · MTM_DeepSeek/.run/E02.json

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — independent (different files):**

- [x] T026 [P] Tick the four card checkboxes in `MTM_DeepSeek/tasks/E02.md` now that each check's test or inspection has passed, keeping the local check IDs and wording unchanged · MTM_DeepSeek/tasks/E02.md

- [x] T027 [P] Validate against Success Criteria: run the focused new WinUI tests, the full `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project, the Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` reporting zero warnings and zero errors, `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes` and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record the commands, test counts, exit codes and the suite floors in the feature verification report · specs/018-settled-auto-capture/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (the four gate lines, recorded after the validation actually ran):**

- [x] T028 Run the installed `speckit.verify-tasks`, `speckit.verify.run`, `speckit.review.run` and `speckit.tdd.verify` checks for this feature and record the four gate lines (`verify-tasks: PASS ...`, `verify.run: PASS ...`, `review.run: PASS ...`, `tdd.verify: PASS ...`) with their real receipts, leaving any failed check visible · specs/018-settled-auto-capture/mtm-verification.md

**Checkpoint**: the integration contract is documented, the card's run record and MCP dispositions exist, the local gate and the suite counts are recorded with real exit codes, and the four gate lines come from actual runs.

## Dependencies & Execution Order

- Phase 1 (T001) then Phase 2 (T002 reproduction test, then the interface member and the seams with the run state in parallel T003 and T004, then the shared submit path T005, then `IsSettling` and the cancel-all T006) then User Story 1 (T007 then T008) then User Story 2 (T009 then T010) then User Story 3 (T011 then T012) then User Story 4 (T013 then T014) then User Story 5 (T015 then T016) then User Story 6 (T017 then T018 then T019 then T020) then User Story 7 (T021 then T022) then Polish (T023, T024 and T025 in parallel, then T026 and T027 in parallel, then T028). Every phase waits for the phase before it.
- Waves per phase: Phase 2: the reproduction test (T002), then the interface member and the service seams in parallel (T003, T004), then the submit path (T005), then `IsSettling` and the cancel-all (T006). Story 1: the sampling tests (T007), then the loop (T008). Story 2: the filter tests (T009), then the final-candidate filter (T010). Story 3: the timeout tests (T011), then the warning and candidate submit (T012). Story 4: the independence, generation, gate and Stop tests (T013), then the guards and the closed-window forget (T014). Story 5: the single-sample trigger tests (T015), then the three triggers (T016). Story 6: the settling-state tests (T017), then the view model (T018), then the view (T019), then the live observation (T020). Story 7: the seam and reuse proofs (T021), then the check's proof record (T022). Polish: the contract document, the MCP dispositions and the card run record in parallel (T023, T024, T025), then the checkbox tick and the validation run in parallel (T026, T027), then the four gate lines (T028).
- Shared paths run as single-task waves in the stated order: `Services/Service_WorkflowScreenshots.cs` is created in T004 and extended in T005, T006, T008, T010, T012, T014 and T016; `Service_WorkflowScreenshots_SettledAutoCaptureTests.cs` is created in T002 and extended in T007, T009, T011, T013, T015, T017 and T021; `specs/018-settled-auto-capture/mtm-verification.md` is created in T020 and extended in T022, T023, T027 and T028. Every other path named above has exactly one owner task: `Properties/AssemblyInfo.cs` in T001, `IService_WorkflowScreenshotService.cs` in T003, `ViewModel_WorkflowScreenshots_Initialize.cs` in T018, `Window_WorkflowScreenshots_Initialize.xaml` in T019, `mtm-mcp.json` in T024, `MTM_DeepSeek/.run/E02.json` in T025 and `MTM_DeepSeek/tasks/E02.md` in T026.
- Card checks: E02.01 on T008 (proven by T007 and by the per-window tests in T013), E02.02 on T010 (proven by T009), E02.03 on T012 (proven by T011 and by the gate and Stop tests in T013), E02.04 on T022 (proven by T015, T009, T011 and T013). Each check ID appears on that one task line only.
- The Core settled-frame policy and comparer, the window tracker, the session record shape, the settings keys and ranges, the hotkey and video paths, the poll change threshold and the uncommitted management-window work are read-only for every task here; a task that finds otherwise stops and reports instead of changing them.
