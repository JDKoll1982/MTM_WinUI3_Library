# Implementation Plan: Settled-Frame Automatic Capture on UI Change

## Summary

Automatic capture on a screen change no longer saves the first frame after the settle delay. It samples the target window once per settle delay and lets the Core policy the previous card delivered (`Service_WorkflowScreenshotSettledFramePolicy` with `Service_WorkflowScreenshotSettledFrameComparer`) decide when the screen has settled: five consecutive matching frames, twenty captures or ten seconds. Only the run's final candidate reaches the saved-frame filter, duplicate suppression, the manifest, the activity log and the saved step count; the frames sampled before it stay in memory and are discarded.

The integration lives in `Service_WorkflowScreenshots`. `RunDebouncedAutoCaptureAsync` keeps its pinned name and becomes the per-window settling loop: every window owns a generation from the policy and its own cancellation token, so genuine activity restarts one window and leaves the others alone, and the poll loop still watches windows but no longer restarts a window that is already settling. The capture gate is held around one capture or one save and released while a settle delay is waited, so a manual capture or a workflow step runs straight through. Session start, workflow step and manual capture keep taking one sample. The live session window shows that a capture is settling beside the unchanged saved step count, and a run that times out records one App/Warning activity event naming the window and the frames captured before its last valid candidate goes through the same filter. The loop reads its clock, its wait and its host window handle from seams the WinUI test project can set, so the tests run on fake time with synthetic frames and never sleep a settle delay.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots/
  Properties/
    AssemblyInfo.cs                                   # new: InternalsVisibleTo for the WinUI test project, matching the Core project's file
  Services/
    IService_WorkflowScreenshotService.cs             # changed: additive IsSettling member with XML docs
    Service_WorkflowScreenshots.cs                    # changed: per-window settling loop in RunDebouncedAutoCaptureAsync, gate only around one capture or one save, poll tick, timeout warning, per-window cancel, settling seams and IsSettling
  ViewModels/
    ViewModel_WorkflowScreenshots_Initialize.cs       # changed: SettlingSummary and SettlingVisibility beside ActiveSummary, raised from Refresh
  Windows/
    Window_WorkflowScreenshots_Initialize.xaml        # changed: settling text block under the active summary, no live region
MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/
  Unit/
    Service_WorkflowScreenshots_SettledAutoCaptureTests.cs # new: delay before every sample, per-window restart and independence, poll tick not extending a deadline, filter suppression, interactive exception, timeout warning, generation race, gate free during a delay, nothing saved after Stop, one sample for the other triggers
specs/018-settled-auto-capture/
  plan.md research.md data-model.md contracts/ tasks.md
```

**Structure Decision**: the Core policy and comparer are reused unchanged, so no Core file changes and no new package. Everything else sits in the WinUI library project that already owns the capture loop, the window tracker, the session and the live session window: the settling loop stays inside `Service_WorkflowScreenshots` because target resolution, the capture gate, the saved-frame filter and the session guard all live there, and the one new public member (`IsSettling`) is additive on the interface the library already implements. The narrative section `Settled-Frame Automatic Capture` in `Workflow_Screenshots_Spec.md` already describes this behaviour from the earlier card, and that file carries uncommitted C08 edits, so this feature edits no narrative spec and no `docs/` page.

## Call paths

```calls automatic capture settles a window before it saves
  OnUiActivityDetected() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1233
~   RunDebouncedAutoCaptureAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1267
      Begin() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs:43
      Observe() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs:63
~     CaptureStepCoreAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1087
        RequiresSave() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWindowTracker.cs:55
        SaveCapture() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:693
```
note: the loop waits the settle delay outside the gate, takes the gate for one capture, lets the policy compare, and only the Settled or TimedOut candidate reaches the filter and the save.

```calls the poll loop finds activity without restarting a settling window
  RunUiPollLoopAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:956
+   RunUiPollTickAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1019
      Observe() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWindowTracker.cs:31
      IsRunning() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs:176
      Forget() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs:164
```
note: one poll tick is extracted so a test can drive it, the tracker observation still refreshes the poll baseline while a window settles, and a window that closed while settling has its run forgotten.

```calls the session stops and every run in flight is dropped
  StopSessionAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:558
~   CancelPendingAutoCapture() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1337
+     CancelAllSettlingRuns() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1345
      Reset() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs:167
      Stop() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:884
```
note: manual capture stops calling this, so a manual capture no longer cancels a settling run and the run is unaffected as the spec asks.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1019-1021 hl=1019
                        if (_windowTracker.Observe(window, observed, UiPollChangeThresholdPercent))
                        {
                            OnUiActivityDetected(window);
```
pin 1019 `_windowTracker.Observe`: the observation still refreshes the poll baseline for the window, and the trigger that follows is skipped while `IsRunning(window)` is true so the window's own settling animation never restarts its run.

## States

```states one window's settling run
Idle: Nothing is settling for this window. (start)
Settling: The run samples once per settle delay and the candidate is the latest valid frame. shows livesession (proposed)
Settled: Five consecutive frames matched, the candidate goes to the saved-frame filter. (final) (proposed)
TimedOut: Twenty captures or ten seconds ended the run, one warning is recorded and the last valid candidate goes to the filter. (final) (proposed)
Cancelled: Stop, a closed window or automatic capture switched off dropped the run and nothing was saved. (proposed)
Idle -> Settling: genuine UI activity resolves the window (proposed)
Settling -> Settling: new genuine UI activity restarts the run with a new generation (proposed)
Settling -> Settled: fifth matching frame (proposed)
Settling -> TimedOut: twentieth capture or ten seconds (proposed)
Settling -> Cancelled: Stop, window closed or automatic capture off (proposed)
Cancelled -> Settling: later UI activity starts a fresh run (proposed)
grid:
Idle | Settling | Settled | TimedOut
.    | Cancelled | .       | .
.    | .        | .       | .
```
note: a poll observation of a window in Settling moves nothing, because only genuine activity restarts a run; the window's title and frame counts stay in the warning record, never in a stored file.

## Screens

```screen livesession Live screenshot session
title: Workflow screenshots
text: Capture in progress heading (changed)
row:
  text: Active summary with the saved step count (changed) (1)
  text: Settling text shown while a run samples (new) (2)
text: Active path under the summary (changed)
row:
  button: Capture Now (3)
  text: Capture Now hint
text: Status message announced on committed captures (4)
```
1: **Active summary.** Still reads the workflow name and the saved step count, and the count does not move while frames are being sampled.
2: **Settling text.** A plain text block with no live setting, so sampling updates announce nothing; the text is static and is shown only while the service reports `IsSettling`.
3: **Capture Now.** Stays immediate while a run waits its settle delay, and the settling run is left alone.
4: **Status message.** Remains the polite live region, so exactly one announcement follows a committed capture and none follows a filtered or failed run.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS - the settled-frame policy and comparer stay in the Core project untouched; the integration is in the WinUI library service that owns the capture loop; no Core type gains a WinUI type; no host change because the only new public member is additive on an interface the library implements. |
| II. Naming and Namespace Discipline | PASS - the new members follow the existing shapes (`IsSettling`, `SettlingSummary`, `SettlingVisibility`), the pinned symbols `RunDebouncedAutoCaptureAsync`, `Service_WorkflowScreenshotSettledFramePolicy` and `Service_WorkflowScreenshotSettledFrameComparer` keep their names, the settling loop method that awaits a delay keeps its `Async` suffix, the new test class is named `Service_WorkflowScreenshots_SettledAutoCaptureTests` after the type it pins, and namespaces stay file-scoped and folder-matched. |
| III. WinUI 3 View Purity | PASS - the settling state is an observable ViewModel property raised from the existing `Refresh`, the window binds it with one-way `x:Bind`, no business logic moves into code-behind, the new text block carries no live setting so it announces nothing, and no focus is taken on update. |
| IV. Offline, Local-Only and Privacy Safe | PASS - intermediate frames stay in memory only and are never serialized, written, logged or previewed; the warning record is an ordinary App/Warning activity event in the local workflow folder with its schema version unchanged; tests use synthetic frames under a temporary root. |
| V. Test-Backed Behaviour | PASS - new xUnit with FluentAssertions in the WinUI test project pin filter suppression, the interactive exception, the timeout warning, the generation race, other-window independence, the gate being free during a delay, nothing saved after Stop and one sample for session start, workflow step and manual capture, all on injected time with no settle sleep; the Core policy tests from the earlier card stay green unchanged. |
| VI. Small, Complete, Documented Surfaces | PASS - one additive interface member with XML docs, no stored format or schema version change, no new package, and no narrative spec or `docs/` edit because `Workflow_Screenshots_Spec.md` already documents settled-frame capture and carries uncommitted C08 edits this feature must not touch. |
| VII. Build and Platform Constraints | PASS - .NET 10, Windows App SDK 2.7.0, x64 only, no new package, no new warning; verification stays local through the Screenshots build and test projects and `eng/verify-ci.ps1 -Library Screenshots`. |

MTM-CONSTITUTION: PASS

## Reconciliation after live verification and review (2027-01-02)

- **Settling text and announcement (Screen items 2 and 4).** Item 4 described `StatusMessage` as the polite live region that announces committed captures. Live observation on the TestHost showed `StatusMessage` stays the constant hotkey status during a capture, so it never announces a commit. The `ActiveSummary` TextBlock is now the polite live region (`AutomationProperties.LiveSetting="Polite"`): its text changes exactly once per committed capture and never while frames are sampled. The settling TextBlock still carries no live setting. tasks.md T019's clause that `StatusMessage` stays the only polite live region is superseded by this change; the task's own deliverable (the plain settling TextBlock) is unchanged.
- **Session-window activity rule.** Live observation showed automatic capture was fully suppressed while the session window was open, so the settling state could never appear in the window being observed. `Service_WorkflowScreenshots` now keeps observing during an active session and honours only activity that names a window while the session window is open (the poll tick's window, a host popup owner, host pointer or key input on the host window's content), ignoring process-wide UI Automation events and unnamed input. This is an addition to the planned change list, recorded as defect 1 in mtm-verification.md.
- **Review follow-up.** After the independent review the interactive marker became an explicit `interactive` argument on `OnUiActivityDetected` instead of a shared pending flag; the settled-candidate submit re-checks `AutoCaptureOnUiChange` before saving; a run whose `EndRun` lost the race no longer logs a timeout warning; capture-gate disposal is guarded; and the policy reset moved into the critical section that clears the run dictionary. No contract or stored format changed.
- The `contracts/` folder listed in the original Project Structure was never created because no task needed it; the integration contract lives in mtm-verification.md section 3.
