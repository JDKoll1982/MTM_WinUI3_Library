# Implementation Plan: Video session state and output in Core

## Summary

Add a platform-neutral Core `Service_WorkflowScreenshotVideoSession` that owns the video capture lifecycle: Idle, Armed, WaitingForHostAction, Recording, Paused and Finalizing. It arms only on a valid named Video take (reusing the workspace paths for video mode, the name helper and the manifest store), enters WaitingForHostAction on Capture Now or its hotkey, starts Recording only on the first later eligible host UI Automation action for the current generation, forwards frames through an injected `IService_WorkflowScreenshotVideoEncoder`, measures active recording time with an injected `TimeProvider` monotonic clock, and finalizes one `{WorkflowName}.mp4` at the workflow root with no raw or annotated folders, empty steps and video metadata in the manifest. An empty take, an encoder failure or a lost recorded window end incomplete without fabricating a valid file. The existing WinUI capture service, session, catalog and `VideoResumeUnsupported` guard stay untouched; the report records the integration contract and the `16-armed` view result.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Models/
    Model_WorkflowScreenshotVideoSession.cs            # new: state enum, host action kind, arm/transition/finalize records
  Services/
    IService_WorkflowScreenshotVideoEncoder.cs         # new: encoder seam with initialize, append, complete, abort
    Service_WorkflowScreenshotVideoSession.cs          # new: six-state machine, generation, clock, output and manifest
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotVideoSessionTests.cs     # new: transitions, handshake exclusions, output layout, edge cases
specs/009-video-session/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: one Core service plus its encoder interface and one transient model file, with one matching test class; existing helpers (`GetPathsForMode`, `TryNormalize`, `TryGetAvailableTakeName`, `GetVideoFileName`, `Service_WorkflowScreenshotManifestStore`) are reused rather than duplicated.

## Call paths

```calls define the video session state machine
  StartSessionAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:394
+   Service_WorkflowScreenshotVideoSession **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     Arm() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     CaptureNow() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     NotifyHostAction() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     Pause() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     Resume() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     AppendFrame() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     Stop() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs
+     IService_WorkflowScreenshotVideoEncoder **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/IService_WorkflowScreenshotVideoEncoder.cs
```
note: the WinUI `CaptureNowAsync`, `NotifyWorkflowStepAsync` and `OnUiActivityDetected` hooks call these members in a later shell card; nothing in the WinUI capture service changes here.

```calls write one MP4 at the workflow root
  GetPathsForMode() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkspace.cs:44
    TryNormalize() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotName.cs:38
    TryGetAvailableTakeName() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotName.cs:89
    GetVideoFileName() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotName.cs:153
    Save() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:25
    Validate() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:81
```
note: the new session calls these existing members; `GetPathsForMode` keeps `raw/` and `annotated/` empty for video and the store stays the single manifest gate.

## Code pins

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs hl=1
public enum Enum_WorkflowScreenshotVideoSessionState
{
    Idle, Armed, WaitingForHostAction, Recording, Paused, Finalizing,
}
```
pin 1 `Enum_WorkflowScreenshotVideoSessionState`: the six states are the only states the session exposes; every later video card reads them.

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotVideoSession.cs hl=1
if (_state != Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction
    || generation != _generation
    || kind != Enum_WorkflowScreenshotHostActionKind.HostUiAutomation)
```
pin 1 `_state`: only the current generation while waiting accepts a host UI Automation action; toolbar events, internal windows and stale callbacks never start the recorder.

```csharp MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:483-485 hl=483
    public async Task<bool> CaptureNowAsync(string? stepName = null)
    {
        if (!_session.IsActive)
```
pin 483 `CaptureNowAsync`: the existing button and hotkey entry point; in video mode the later shell card routes it to the video session's `CaptureNow`.

## States

```states video session lifecycle
Idle: No video take is active; arming starts a fresh generation. (start)
Armed: A valid named Video take exists on disk; the encoder is not initialized.
WaitingForHostAction: Capture Now or its hotkey was pressed; the next eligible host UI Automation action starts recording.
Recording: The encoder is initialized and frames are forwarded; active time accrues from the monotonic clock.
Paused: Frames are not forwarded and active time is frozen.
Finalizing: Stop, workflow completion, encoder failure or window loss finalizes once and returns to Idle.
Idle -> Armed: arm a valid named Video take
Armed -> WaitingForHostAction: Capture Now or hotkey
WaitingForHostAction -> Recording: first eligible host UI Automation action
Recording -> Paused: Pause
Paused -> Recording: Resume
Recording -> Finalizing: Stop, workflow completion, encoder failure or window loss
Paused -> Finalizing: Stop
WaitingForHostAction -> Finalizing: Stop before the first frame
Finalizing -> Idle: finalized as completed or incomplete
grid:
Idle | Armed | WaitingForHostAction | Recording
Paused | Finalizing | . | .
```
note: rejected calls in any state change nothing; a finalized session returns to Idle and can never be resumed.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the session, encoder seam and models are platform-neutral Core; no WinUI, Windows App SDK or Media Foundation type is referenced. |
| II. Naming and Namespace Discipline | PASS — `Service_WorkflowScreenshotVideoSession`, `IService_WorkflowScreenshotVideoEncoder`, `Model_WorkflowScreenshotVideoSession`, `Enum_WorkflowScreenshotVideoSessionState`, `Enum_WorkflowScreenshotHostActionKind` follow the prefixes; tests are named after the service. |
| III. WinUI 3 View Purity | PASS — no XAML, code-behind or view model change; the `16-armed` view is documented as the integration contract for the later shell card. |
| IV. Offline, Local-Only and Privacy Safe | PASS — only one MP4 name and the workflow manifest are written under the workflow root; tests use a fake encoder and a temporary folder. |
| V. Test-Backed Behaviour | PASS — transitions, handshake exclusions, output layout, take rules, encoder failure and the empty take are pinned by xUnit tests with a fake encoder and fake clock. |
| VI. Small, Complete, Documented Surfaces | PASS — additive public API with XML docs; existing workspace, manifest store, catalog and resume guard unchanged; research, data model and the feature report are recorded. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, no new package, zero new warnings. |

MTM-CONSTITUTION: PASS
