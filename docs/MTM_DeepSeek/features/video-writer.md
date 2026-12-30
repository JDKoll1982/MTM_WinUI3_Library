# video-writer

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are C08 D03 E03 F01. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [F02 · Implement Windows encoding boundary](../tasks/F02.md)

- F02.01 Use built-in Media Foundation H.264 MP4, 30 fps and no audio. Keep COM and Windows dependencies in the adapter. Avoid new third-party video packages.
- F02.02 Use a bounded producer and encoder worker with explicit buffer ownership. Use an even fixed canvas and aspect-preserving padding for changes in window size. Maintain monotonic sample timestamps based on active time.
- F02.03 Exclude pauses, report dropped or duplicated samples, avoid blocking UI dispatch and release native resources in all terminal paths. Keep staged output private until finalized.
- F02.04 Build x64 and test fake sink failures, long pause, resize, queue saturation, timestamp drift and disposal. Actual file verification is a separate mandatory gate.

### [F03 · Select recording windows and overlays](../tasks/F03.md)

- F03.01 Begin on the foreground host app window or fall back to the host. Track eligible newly opened host windows as a stack. Unrelated apps and library windows are never sources.
- F03.02 Switch to a new preview while open, return to the preceding live window when closed and handle nested close order and reused handles.
- F03.03 Compose the same owner popups in screen position before fitting the video canvas. Never treat a dropdown as a full replacement window.
- F03.04 Test nested previews, unrelated foreground application, internal management dialog, missing host and temporary target loss. No desktop fallback.

### [F04 · Finalize from every transport path](../tasks/F04.md)

- F04.01 Show Play recording, Pause recording and Stop recording with visible state and keyboard focus. Do not allow Play to bypass the initial host action. Pause halts frame capture and excludes paused time.
- F04.02 Unify toolbar Stop, session hotkey, Stop Capture and explicit workflow completion through one idempotent finalizer. Drain and release once. Restore the camera button and management availability.
- F04.03 Populate filename, UTC start and end, dimensions, frame rate and duration ms from actual recording. On encoder error or permanent target loss finalize what is recoverable, explain failure and set incomplete.
- F04.04 Test each stop cause, pause cycles, repeated stop, sink failure, partial output and initial state restoration. Do not mark a damaged file complete.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

F03 design references · [28-popup](../ui/28-popup.md)

F04 design references · [07-transport](../ui/07-transport.md) · [15-error](../ui/15-error.md) · [27-paused](../ui/27-paused.md) · [16-armed](../ui/16-armed.md)
