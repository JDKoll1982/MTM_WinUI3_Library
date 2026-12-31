# Feature Specification: Video session state and output in Core

## What changes

Core gains a single video-session state machine — Idle, Armed, WaitingForHostAction, Recording, Paused and Finalizing — that arms only on a valid named Video session, waits for the first later eligible host UI Automation action after Capture Now or its hotkey, records through an injectable encoder with a monotonic clock, and finalizes one `{WorkflowName}.mp4` at the workflow root with no raw or annotated folders and no steps. Every transition is explicit and testable, and a take stopped before its first frame or ended by an encoder or window failure is represented as incomplete without fabricating a valid video file.

## User Scenarios & Testing

### User Story 1 - Six explicit states, an injectable encoder and a monotonic clock (Priority: P1)

A video session moves only through Idle → Armed → WaitingForHostAction → Recording ⇄ Paused → Finalizing → Idle. Recording time is measured by an injected monotonic clock so paused time is excluded, and frames and finalization go through an injected encoder so no test needs Media Foundation.

**Why this priority**: every later video card (encoder, toolbar transport, frame capture) plugs into this state machine; undefined transitions would leak into the shell.

**Independent Test**: drive the session with a fake encoder and a fake clock through every transition, pause and resume, and assert the state after each call and the recorded active duration.

**Acceptance Scenarios**:

1. **Given** an idle session and a valid named Video session, **When** it is armed, **Then** the state is Armed with a new generation and the workflow folder exists without `raw/` or `annotated/`.
2. **Given** an armed session, **When** Capture Now or its hotkey is invoked, **Then** the state is WaitingForHostAction and no encoder has been initialized.
3. **Given** a waiting session, **When** the first eligible host UI Automation action arrives for the current generation, **Then** the encoder is initialized for the output file, the state is Recording and the recording start time is taken from the injected clock.
4. **Given** a recording session, **When** Pause is called and time passes, **Then** the state is Paused, frames are not forwarded, and after Resume the paused time is excluded from the finalized duration.
5. **Given** a recording session, **When** Stop is called, **Then** the state passes through Finalizing and returns to Idle with a finalized result.

### User Story 2 - Arming and the capture handshake exclude everything that is not a later host action (Priority: P1)

Only a valid named Video session arms. Capture Now (button or hotkey) moves Armed to WaitingForHostAction. Recording starts only on the first eligible host UI Automation action that happens after that moment; the initiating toolbar event, library-owned internal windows and callbacks from an earlier generation never start a recording.

**Why this priority**: the recording must begin on the operator's first real host action and never on the click that armed it or on the capture library's own windows.

**Independent Test**: arm, press Capture Now twice, deliver a toolbar event, an internal-window event, an action for an older generation and finally a host UI Automation action, and assert only the last one starts the recorder.

**Acceptance Scenarios**:

1. **Given** an empty or invalid workflow name, **When** arming is attempted, **Then** it is rejected, the state stays Idle and nothing is created on disk.
2. **Given** an existing workflow folder, **When** arming without Start Over, **Then** it is rejected; with Start Over the folder is replaced and the session arms.
3. **Given** an Armed session, **When** Capture Now is invoked twice, **Then** the first enters WaitingForHostAction and the second is rejected without restarting the wait or arming twice.
4. **Given** a WaitingForHostAction session, **When** an action of kind ToolbarButton or InternalWindow arrives, **Then** it is rejected and the session keeps waiting.
5. **Given** a WaitingForHostAction session of generation 2, **When** a host UI Automation action of generation 1 arrives, **Then** it is rejected as stale and the recorder does not start.
6. **Given** an Armed session, **When** a host UI Automation action arrives before Capture Now, **Then** it is rejected because the session is not waiting.
7. **Given** a Recording or Paused session, **When** further host UI Automation actions arrive, **Then** they are ignored and the state is unchanged.

### User Story 3 - One MP4 at the workflow root and the take rules (Priority: P1)

A video session writes one file named for the workflow at the workflow root (`{WorkflowName}.mp4`), with no `raw/` or `annotated/` folders and no steps. The manifest records `captureMode: "video"` with the video metadata and an empty steps list. Start Over replaces an existing take in place; Start new take uses the existing free " - Take N" name suggestion; a finalized video can never be resumed.

**Why this priority**: the output layout is what later catalog, review exclusion and management cards read.

**Independent Test**: finalize a take with several frames, then read the manifest, the folder contents and the workflow catalog; also arm a second take and resume a finalized video.

**Acceptance Scenarios**:

1. **Given** a finalized video session of name `Print Rack Label`, **When** the folder is inspected, **Then** it contains `Print Rack Label.mp4` and the workflow manifest, and no `raw/` or `annotated/` folder exists.
2. **Given** a finalized manifest, **When** it is read, **Then** `captureMode` is `"video"`, `steps` is empty and `video` records file name, start and end UTC timestamps, width, height, frame rate 30 and duration in milliseconds.
3. **Given** an existing video take, **When** Start new take is requested, **Then** the suggested name is the next free `Name - Take N`; when Start Over is requested, **Then** the existing folder is replaced and the take restarts.
4. **Given** a finalized video workflow, **When** resume is validated, **Then** it is refused with `VideoResumeUnsupported` exactly as the existing workflow command guard already does.

### User Story 4 - Repeated presses, early stop, simultaneous stop and completion, and the empty take (Priority: P2)

Pressing buttons repeatedly never duplicates work, stopping before the first frame produces no video file and no fake duration, a manual stop racing with workflow completion finalizes exactly once, and a wait with no eligible host action ends without recording anything.

**Why this priority**: these are the edge cases that decide what the operator sees in the initialize window and what is stored on disk.

**Independent Test**: exercise each edge case against the fake encoder and fake clock and assert the finalize result, the manifest and the folder.

**Acceptance Scenarios**:

1. **Given** a WaitingForHostAction session, **When** Stop is pressed before any frame, **Then** the encoder is never initialized, no `.mp4` exists, the result is incomplete with a clear error and the duration is zero.
2. **Given** a Recording session, **When** Stop and workflow completion arrive concurrently, **Then** exactly one finalization runs and the other call is rejected as already finalizing.
3. **Given** a WaitingForHostAction session, **When** no eligible host action ever arrives and Stop is called, **Then** the take is empty and ends incomplete without fabricating a valid file.
4. **Given** a Recording session with frames so far, **When** the encoder fails or the recorded window is lost, **Then** finalization yields an incomplete result carrying the error, and the frames are kept only if the encoder completes them.
5. **Given** a finalized session, **When** Stop is called again, **Then** nothing changes and the same idle state is reported.

## Edge Cases

- An empty or invalid workflow name is rejected before any folder is created.
- An existing folder without Start Over is rejected; with Start Over it is deleted and recreated.
- Capture Now pressed before arming or after recording started is rejected and changes nothing.
- Host actions arriving in Armed, Paused, Recording or Finalizing are never treated as a start.
- A stale generation from a previous arm cycle is rejected even when the current session is waiting.
- Pause and resume repeated in any order never double-count duration; a pause and resume at the same instant adds zero.
- Frames arriving while paused or after Stop are ignored.
- Stopping before the encoder was initialized or before any frame was written never creates an `.mp4` and never writes video metadata into the manifest.
- An encoder that throws or reports failure leaves the session incomplete with the error reported, never completed.
- A recorded window lost event finalizes like an encoder failure.
- Starting a new take while another session is active is rejected unless Stop or Start Over finalizes the active one first.

## Requirements › Functional Requirements

- **FR-001**: The Core MUST define exactly six video session states — Idle, Armed, WaitingForHostAction, Recording, Paused and Finalizing — with explicit, validated transitions and a terminal path that ends `incomplete`.
- **FR-002**: The session MUST use an injected encoder (`IService_WorkflowScreenshotVideoEncoder`) for initialize, frame append, complete and abort, and an injected `TimeProvider` as its monotonic clock so paused time is excluded from duration.
- **FR-003**: Arming MUST succeed only on a valid named Video session: a valid workflow name, an absent folder or Start Over, and a fresh generation; an existing folder without Start Over MUST be rejected.
- **FR-004**: Capture Now (button or hotkey, same call) MUST move Armed to WaitingForHostAction; repeated Capture Now while waiting MUST be rejected without restarting the wait or arming twice.
- **FR-005**: Recording MUST start only on the first eligible host UI Automation action for the current generation after WaitingForHostAction; ToolbarButton and InternalWindow kinds, stale generations, and any action arriving in Armed, Recording, Paused or Finalizing MUST be rejected without starting.
- **FR-006**: Pause and Resume MUST toggle Recording and Paused; frames MUST be forwarded to the encoder only while Recording; duration MUST be the sum of active Recording intervals from the monotonic clock.
- **FR-007**: Finalization MUST write one MP4 named `{WorkflowName}.mp4` at the workflow root, create no `raw/` or `annotated/` folders, keep `steps` empty, and write manifest `captureMode: "video"` with `video` metadata: file name, start and end UTC timestamps, width, height, frame rate 30 and duration in milliseconds.
- **FR-008**: Start Over MUST replace an existing take; Start new take MUST use the existing free `Name - Take N` name suggestion; resume of a finalized video MUST stay refused with `VideoResumeUnsupported`.
- **FR-009**: Stopping before the first frame or with no eligible host action MUST end incomplete, create no `.mp4` and write no video metadata; encoder failure or recorded window loss MUST finalize as incomplete with the error reported; simultaneous stop and completion MUST finalize exactly once.
- **FR-010**: Tests MUST cover repeated presses, stop before first frame, simultaneous stop and completion, no eligible event, the encoder failure path, and the empty take representation; the integration contract for the Windows toolbar, encoder and initialize window view `16-armed` MUST be documented in the feature report.

## Key Entities

- **Video session state** (new): Idle, Armed, WaitingForHostAction, Recording, Paused, Finalizing.
- **Host action kind** (new): HostUiAutomation (eligible), ToolbarButton and InternalWindow (never eligible).
- **Video encoder seam** (new): `IService_WorkflowScreenshotVideoEncoder` with initialize, append frame, complete and abort, plus request and result records.
- **Video session service** (new): Core `Service_WorkflowScreenshotVideoSession` owning state, generation, clock, encoder calls, manifest and folder output.
- **Existing pieces reused**: `Enum_WorkflowScreenshotCaptureMode.Video`, `Model_WorkflowScreenshotVideoMetadata`, `Service_WorkflowScreenshotWorkspace.GetPathsForMode`, `Service_WorkflowScreenshotManifestStore`, `Helper_WorkflowScreenshotName.TryNormalize` and `TryGetAvailableTakeName`, `Enum_WorkflowScreenshotWorkflowCompletion.Incomplete`, and the `VideoResumeUnsupported` guard.

## Success Criteria › Measurable Outcomes

- **SC-001**: Every transition in the six-state machine is exercised by a test through the public service, and no rejected call changes the state.
- **SC-002**: A paused interval never appears in the finalized `durationMs`; recorded duration equals the active recording time from the fake clock.
- **SC-003**: After finalizing a take the workflow folder contains exactly one `.mp4`, the manifest records video metadata with empty steps, and no `raw/` or `annotated/` folder exists.
- **SC-004**: Stop before the first frame leaves no `.mp4`, no video metadata and an incomplete result with an error; simultaneous stop and completion finalizes once; stale and ineligible host actions never initialize the encoder.
- **SC-005**: The full Screenshots test suite passes and the Release x64 build reports zero warnings.

## Non-goals

- Implementing the Media Foundation H.264 encoder or frame grabbing; the encoder is abstracted behind the injected interface (later cards).
- Changing the toolbar transport UI, the initialize window XAML or the review window; those are later shell cards.
- Changing the existing video guards, catalog, manifest validation or settings.
- Automatic capture, popups, or window-switching during recording.

## Rules for this change

- Core stays platform-neutral: no WinUI, Windows App SDK or Media Foundation types.
- Additive public surface only; existing services, tests and stored formats keep their behaviour.
- The manifest is written through the existing `Service_WorkflowScreenshotManifestStore` so its validation stays the single gate.
- No new third-party package; tests use xUnit, FluentAssertions and the existing test support helpers.
- CI stays local through the repository verification script; no commit or push.

## Verification plan

1. Run the new video session tests covering all four checks with a fake encoder and fake clock.
2. Inspect a finalized take's folder and manifest.
3. Run the full Screenshots test project and the Release x64 build.
4. Run the local verification script through the card closeout.
5. Record the `16-armed` view result in the evidence form and the report.

## Assumptions

- The frame rate is 30 frames per second for every take; duration comes from the monotonic clock, not the frame count.
- The workflow folder is created when the session arms; the manifest is first written then with `captureMode: "video"` and no video metadata, and rewritten with the video metadata at finalization.
- An empty take keeps the manifest with `completion: incomplete`, `video` null and no `.mp4` file.
- The generation token is owned by the session service and every host action callback carries the token it was raised for.
- Hotkey and Capture Now both call the same `CaptureNow()` entry point.

## Exact values to keep

- States `Idle`, `Armed`, `WaitingForHostAction`, `Recording`, `Paused`, `Finalizing`
- Host action kinds `HostUiAutomation`, `ToolbarButton`, `InternalWindow`
- Output `{WorkflowName}.mp4`, `captureMode: "video"`, frame rate `30`, no `raw/` and no `annotated/` folders, empty `steps`
- Guard code `VideoResumeUnsupported`
- Check IDs `F01.01`, `F01.02`, `F01.03`, `F01.04`
- View ID `16-armed`
- Gate line `MTM-CONSTITUTION: PASS`
