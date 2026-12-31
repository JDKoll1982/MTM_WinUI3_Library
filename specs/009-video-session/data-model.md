# Data model: Video session state and output in Core

## States — `Enum_WorkflowScreenshotVideoSessionState`

| State | Meaning | Allowed calls |
| --- | --- | --- |
| `Idle` | No take is active. | `Arm` |
| `Armed` | Valid named Video take exists; encoder not initialized. | `CaptureNow`, `Stop` |
| `WaitingForHostAction` | Capture Now or hotkey pressed; waiting for the first eligible action. | `CaptureNow` (rejected), `NotifyHostAction`, `Stop` |
| `Recording` | Encoder initialized; frames forwarded; active time accruing. | `AppendFrame`, `Pause`, `Stop`, `NotifyHostAction` (ignored) |
| `Paused` | Frames not forwarded; active time frozen. | `Resume`, `Stop` |
| `Finalizing` | Finalizing once; returns to `Idle`. | none (second concurrent call rejected) |

## Host action — `Enum_WorkflowScreenshotHostActionKind`

| Kind | Eligible to start recording |
| --- | --- |
| `HostUiAutomation` | yes, only in `WaitingForHostAction` with the current generation |
| `ToolbarButton` | never |
| `InternalWindow` | never |

`Model_WorkflowScreenshotHostAction(long Generation, Enum_WorkflowScreenshotHostActionKind Kind)` carries the token.

## Result records — `Model_WorkflowScreenshotVideoSession.cs`

- `Model_WorkflowScreenshotVideoArmResult(bool Success, string? Error, string? WorkflowName, Model_WorkflowScreenshotWorkflowPaths? Paths, long Generation)`.
- `Enum_WorkflowScreenshotVideoTransition { None, Armed, WaitingForHostAction, RecordingStarted, Paused, Resumed, Finalized, Rejected }`.
- `Model_WorkflowScreenshotVideoEventResult(Enum_WorkflowScreenshotVideoTransition Transition, Enum_WorkflowScreenshotVideoSessionState State, string? Error)`.
- `Enum_WorkflowScreenshotVideoStopReason { ManualStop, WorkflowCompleted, EncoderFailed, RecordedWindowLost }`.
- `Model_WorkflowScreenshotVideoFinalizeResult(bool Success, Enum_WorkflowScreenshotWorkflowCompletion Completion, bool HasVideoFile, string? WorkflowName, string? VideoFileName, string? OutputPath, long DurationMs, int FrameCount, string? Error)`.
- `Model_WorkflowScreenshotVideoEncoderRequest(string OutputPath, double FrameRate)`.
- `Model_WorkflowScreenshotVideoEncodeResult(bool Succeeded, int Width, int Height, double FrameRate, long DurationMs, string? Error)`.

## Encoder seam — `IService_WorkflowScreenshotVideoEncoder`

| Member | Contract |
| --- | --- |
| `InitializeAsync(Model_WorkflowScreenshotVideoEncoderRequest request, CancellationToken)` | Opens the encoder for the single output file; called once when recording starts. |
| `AppendFrameAsync(byte[] framePng, CancellationToken)` | Appends one PNG frame; called only while Recording. |
| `CompleteAsync(CancellationToken)` | Finalizes the file and returns width, height, frame rate, duration and an error when it failed. |
| `AbortAsync()` | Discards an empty or failed take without producing a file. |

## Service — `Service_WorkflowScreenshotVideoSession`

- Constructor `(IService_WorkflowScreenshotVideoEncoder encoder, TimeProvider? timeProvider = null)`; clock defaults to `TimeProvider.System`.
- Constants: `FrameRate = 30`, `FileExtension = ".mp4"`.
- `Arm(repoRoot, workflowName, appName, outputFolderRelativePath, startOver)` → new generation, folder + manifest (`captureMode: "video"`, no steps, no video metadata), state `Armed`.
- `GetSuggestedTakeName(repoRoot, workflowName, outputFolderRelativePath)` → `Helper_WorkflowScreenshotName.TryGetAvailableTakeName` over the workspace.
- `CaptureNow()` → `Armed` → `WaitingForHostAction`; rejected otherwise.
- `NotifyHostAction(Model_WorkflowScreenshotHostAction action)` → starts `Recording` only for `HostUiAutomation` in `WaitingForHostAction` with the current generation; initializes the encoder with the video file path.
- `Pause()` / `Resume()` → freezes and restarts active time.
- `AppendFrame(byte[] framePng)` → forwards to the encoder only while `Recording`; counts frames and sets the "has frames" flag.
- `Stop(reason)` / `CompleteWorkflow()` → finalizes once.
- `State`, `Generation`, `IsActive`, `ActiveDurationMs`.

## Finalize result mapping

| Situation | HasVideoFile | Completion | Error | Manifest video metadata |
| --- | --- | --- | --- | --- |
| Frames recorded, encoder completes | true | Completed | null | written |
| Stop before first frame or before encoder initialize | false | Incomplete | "No frames were recorded; no video file was created." | not written; `completion: incomplete` |
| Encoder failure, encoder still completes | true | Incomplete | encoder error | written |
| Encoder failure, encoder fails | false | Incomplete | encoder error | not written |
| Recorded window lost | as encoder completes | Incomplete | error text | written only when a file exists |

## Output layout

- Workflow root contains `{WorkflowName}.mp4` and the manifest `{WorkflowName}.json`; no `raw/` or `annotated/` directory is created for video. Activity and controls logging for video are a later card.
- Manifest: `captureMode = "video"`, `steps = []`, `video = { fileName, startedAtUtc, endedAtUtc, width, height, frameRate = 30, durationMs = active recording time }`, `completion`, `endedAtUtc`.
