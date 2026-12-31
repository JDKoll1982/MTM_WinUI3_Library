# Research: Video session state and output in Core

## What already exists

- `Enum_WorkflowScreenshotCaptureMode` (Screenshots, Video) and `Model_WorkflowScreenshotManifest.CaptureMode` / `Video` (`Model_WorkflowScreenshotVideoMetadata`: FileName, StartedAtUtc, EndedAtUtc, Width, Height, FrameRate = 30, DurationMs).
- `Service_WorkflowScreenshotWorkspace.GetPathsForMode(repoRoot, workflowName, captureMode)` returns the workflow directory and `VideoFilePath = {workflowDirectory}/{WorkflowName}.mp4` with `RawDirectory` and `AnnotatedDirectory` emptied for Video.
- `Helper_WorkflowScreenshotName`: `TryNormalize` validates names, `TryGetAvailableTakeName` suggests the next free `Name - Take N`, `GetVideoFileName` returns `{workflowName}.mp4`.
- `Service_WorkflowScreenshotManifestStore.Save/Load/Validate`: a video manifest may not contain steps, a screenshots manifest may not contain video metadata, and video metadata requires a file name, positive size and frame rate, non-negative duration and an end not earlier than its start. A video manifest without video metadata is valid and the catalog reports it as a diagnostic.
- `Service_WorkflowScreenshotWorkflowCommands` refuses resume of a video manifest with code `VideoResumeUnsupported`; `Service_WorkflowScreenshots` refuses video steps and video review.
- `Service_WorkflowScreenshotSettings.LastCaptureMode` is already persisted and pre-selected by the initialize view model, and `ViewModel_WorkflowScreenshots_Initialize` already exposes `SelectedCaptureMode` and `ModeDescription`.
- `TestTimeProvider` in the test support overrides only `GetUtcNow`; the existing settled-frame policy measures elapsed time with `GetUtcNow` differences.

## What F01 adds

- The state machine: Idle, Armed, WaitingForHostAction, Recording, Paused, Finalizing, with explicit transitions and a terminal incomplete path.
- An injectable encoder seam (`IService_WorkflowScreenshotVideoEncoder`) so the Media Foundation H.264 encoder card can be plugged in without touching the state machine: initialize for an output path, append a PNG frame, complete (returning the encoded metadata or an error), abort.
- A monotonic clock: durations use `TimeProvider.GetTimestamp()` and `GetElapsedTime()` so they are monotonic and exclude paused time; `GetUtcNow()` is used only for manifest UTC timestamps. Tests inject a fake clock overriding `GetUtcNow`, `GetTimestamp` and `TimestampFrequency`.
- A generation token owned by the session; every host action carries the generation it was raised for.
- Explicit eligibility: `Enum_WorkflowScreenshotHostActionKind` is `HostUiAutomation` (eligible for start), `ToolbarButton` and `InternalWindow` (never eligible). The session itself rejects these sources, so the exclusion is testable in Core even though the WinUI observer will also filter.

## Decisions taken

- **Arm = session start for video.** `Arm` normalises the name, resolves video-mode paths, rejects an existing folder unless `startOver` is set (then the folder is replaced), creates only the workflow folder, and writes the manifest with `captureMode: "video"` and no video metadata. This matches the screenshot session's start semantics and keeps Start Over and Start new take identical to screenshots except for layout.
- **Empty take is not a file.** Stopping before the encoder was initialized or before the first frame was appended aborts instead of completing: no `.mp4` is created, the manifest keeps `video` null with `completion: incomplete`, and the finalize result carries an explicit error. `Model_WorkflowScreenshotVideoMetadata` is written only when the encoder reports success with a file.
- **Encoder failure or lost window.** Finalization still calls `CompleteAsync` to salvage frames so far. If the encoder completes, the metadata is written and the completion is `incomplete` with the error; if the encoder fails, no metadata is written and the completion is `incomplete` with the error.
- **Simultaneous stop and completion.** A lock guards the state; the first caller enters Finalizing and finalizes once; the second sees Finalizing and is rejected.
- **Paused time excluded.** Recording accumulates active time at Pause and Stop using the monotonic clock; Resume opens a new active interval; frames during Pause are ignored.
- **Media Foundation seam grounded in Windows documentation.** Microsoft Learn describes `MFCreateSinkWriterFromURL` and the H.264 encoder as the built-in path for writing an MP4 sink; the encoder interface carries only the output path and frames so that implementation is isolated in the encoder card.
