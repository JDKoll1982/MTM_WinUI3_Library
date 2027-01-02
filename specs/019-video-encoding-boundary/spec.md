# Feature Specification: Windows video encoding boundary

**Source**: F02

## What changes

Recording a tutorial now writes a real, playable MP4 file on Windows instead of leaving the video take empty. The recording keeps a steady thirty frames per second while the operator pauses, resizes the window or works on a slow machine, and the session tells its host when a frame had to be repeated or skipped.

## User Scenarios & Testing

### User Story 1 - A playable H.264 MP4 with no audio, written by the encoder Windows already ships (Priority: P1)

A video take is turned into one MP4 file whose video track is encoded by the H.264 encoder built into Windows. Everything the operating system needs in order to do that — the COM calls, the sink writer, the media buffers — is kept on the Windows side of the library, and no third-party video package enters the build. The platform-neutral part of the library stays free of Windows types, so the same session logic keeps running in plain tests.

**Why this priority**: card check F02.01 — without a real encoder every other video behaviour is theory, and the video take stays an empty folder.

**Independent Test**: start a take through the video session with the real Windows encoder, record a few seconds of a moving window, stop, and confirm the produced file is an MP4 whose only track is H.264 video at 30 frames per second with no audio.

**Acceptance Scenarios**:

1. **Given** a video take that has recorded frames, **When** the take finalizes, **Then** one MP4 file exists at the take's final path and its video track is H.264 at 30 frames per second.
2. **Given** a finalized take, **When** its tracks are inspected, **Then** it contains no audio track.
3. **Given** the built solution, **When** its package references are inspected, **Then** no third-party video or media package has been added.
4. **Given** the platform-neutral Core project, **When** its source is inspected or compiled, **Then** it contains no COM, WinUI or Media Foundation usage; every Windows call sits in the Windows adapter.

### User Story 2 - A bounded pipeline, an even fixed canvas and monotonic sample times (Priority: P1)

Frames are produced on one side and encoded on a worker on the other, joined by a queue with a fixed maximum depth. Every frame buffer has one clear owner at a time, and it is never written while the encoder is still reading it. The video canvas is fixed for the whole take at an even width and height: when the recorded window changes size, the new frame is fitted into that canvas with its proportions intact and padding around it, never stretched or cropped. Each sample is stamped from active recording time, and the stamps only ever move forward.

**Why this priority**: card check F02.02 — a pipeline that hands the same buffer to two owners, or stamps times from wall-clock seconds that include a pause, produces a corrupt or unwatchable tutorial without any error.

**Independent Test**: push frames of two different window sizes through the pipeline with a fake sink, and assert that every buffered frame had exactly one owner, every written sample has the same even canvas size with the source area padded rather than distorted, and every sample timestamp is strictly increasing and matches active time.

**Acceptance Scenarios**:

1. **Given** a producer and an encoder worker, **When** frames arrive faster than the encoder drains them, **Then** the queue never holds more than its fixed maximum depth and the producer waits or drops instead of growing without limit.
2. **Given** a frame handed to the encoder, **When** the producer continues, **Then** that buffer is not written again until the encoder has returned it.
3. **Given** a take whose recorded window is 1281 by 801 pixels, **When** its first frame is encoded, **Then** the canvas is even in both dimensions and the frame is fitted into it.
4. **Given** a take already encoding on one canvas, **When** the recorded window is resized, **Then** the canvas does not change and the new frame is fitted into it with the source proportions preserved and padding filling the remaining area.
5. **Given** a recording that pauses and resumes, **When** the samples are stamped, **Then** no sample is stamped for the paused interval and no timestamp repeats or moves backwards.

### User Story 3 - Honest time, an unblocked interface and nothing left behind (Priority: P1)

A paused recording contributes neither frames nor time to the finished video, and anything the pipeline could not encode exactly is reported instead of hidden: a frame dropped because the queue was full is counted, and a frame repeated to cover a gap is counted. Handing a frame over never blocks the interface the operator is using, so the tutorial keeps responding while it records. Whatever way a take ends — finalized, failed, empty or simply thrown away — the sink and every native buffer it held are released, and the half-written file is never visible at the take's final path.

**Why this priority**: card check F02.03 — a blocked interface freezes the application being recorded, a leaked sink holds a locked file, and a partially written MP4 at the final path looks like a finished tutorial.

**Independent Test**: with a fake sink that counts calls, record with a long pause, saturate the queue, fail the sink on write and on finalize, and dispose the adapter mid-take; assert the encoded duration equals active time, the dropped and duplicated counts are reported, no hand-off blocked the capturing thread, the sink was released exactly once on every path, and no file exists at the final path for a failed or aborted take.

**Acceptance Scenarios**:

1. **Given** a take paused for a long time and then resumed, **When** it finalizes, **Then** the encoded duration equals the session's active recording time and no frame was written for the pause.
2. **Given** a saturated queue, **When** the producer offers another frame, **Then** the frame is dropped, the drop is counted, and the capturing thread returns without waiting on the encoder.
3. **Given** a gap in the captured frames, **When** the pipeline fills it, **Then** the repeated sample is counted as duplicated and reported.
4. **Given** a take that ends by completion, failure, abort, cancellation or disposal, **When** the adapter has finished, **Then** the sink writer and every media buffer and sample are released exactly once.
5. **Given** a take still recording or one that failed, **When** the take's final path is inspected, **Then** no file exists there, and the staged file is removed when the take is discarded.

### User Story 4 - Provable without an encoder present (Priority: P2)

Every behaviour above is exercised on a machine where the sink is a fake, so a failure can be injected on purpose: a sink that fails to open, fails to write or fails to finalize, a long pause, a window resize, a saturated queue, a drifting clock and a disposal in the middle of a write. The solution builds for x64 without new warnings. Proving that a genuinely recorded file plays correctly is a separate mandatory gate, not something these tests claim.

**Why this priority**: card check F02.04 — the failure paths are exactly the ones a real encoder will not reproduce on demand, and an untested disposal path leaks a locked file in production.

**Independent Test**: run the test suite on a machine with no Media Foundation encoder available and observe all six injectable scenarios passing, then build the solution for x64 and confirm no new warnings.

**Acceptance Scenarios**:

1. **Given** a fake sink whose open, write and finalize each fail on demand, **When** the adapter is exercised, **Then** each failure ends the take with an error and no file at the final path.
2. **Given** a fake sink and a fake clock, **When** a long pause, a resize, a saturated queue and a drifting clock are injected in turn, **Then** the adapter reports the expected outcome for each without throwing.
3. **Given** an adapter discarded while a write is in flight, **When** disposal returns, **Then** the sink was released and the worker has stopped.
4. **Given** the repository on a clean tree, **When** the solution is built for x64, **Then** the build succeeds and introduces no new warning.

## Edge Cases

- The recorded window is resized to an odd width or height, or between two frames.
- The recorded window is much smaller or much larger than the canvas.
- A pause lasts minutes; a pause begins and the take is stopped while still paused.
- The queue is full at the exact moment a frame would be stamped.
- The clock behind the timestamps jumps, stalls, or reports a value earlier than the previous sample.
- The sink fails to open, fails on a write, or fails on finalize; a write is in flight when the adapter is disposed.
- The take stops with no frames at all, and a file already exists at the final path.
- Two takes are encoded in one process, and one of them closes while the other is still writing.
- The recorded window disappears while a frame is being written.
- A frame arrives whose source pixels are translucent, or whose pixel format differs from the canvas.

## Requirements

### Functional Requirements

- **FR-001** (F02.01): The recording MUST be written as one MP4 file whose video track is encoded by the H.264 encoder built into Windows through Media Foundation, at 30 frames per second, with no audio track.
- **FR-002** (F02.01): Every COM and Windows-only call needed for encoding MUST live in the Windows adapter that implements the existing encoder contract; the platform-neutral Core MUST NOT reference COM, WinUI, Windows SDK or Media Foundation types.
- **FR-003** (F02.01): No new third-party video or media package MUST be added; encoding MUST use only the built-in Windows encoder and the dependencies already in the solution.
- **FR-004** (F02.02): Frame production and encoding MUST run as a producer and a separate encoder worker joined by a queue with a fixed maximum depth, so a slow encoder never causes unbounded growth.
- **FR-005** (F02.02): Buffer ownership MUST be explicit: a frame buffer MUST NOT be written by the producer while the encoder still reads it, and MUST NOT be read by the encoder after it has been returned.
- **FR-006** (F02.02): The canvas MUST be a fixed width and height for the whole take, both even; a frame of any other size MUST be fitted into the canvas with its aspect ratio preserved and padding around the content, never stretched or cropped.
- **FR-007** (F02.02): Sample timestamps MUST be monotonic and derived from active recording time, so a paused interval does not advance them and no sample repeats or steps backwards.
- **FR-008** (F02.03): Paused intervals MUST contribute no samples and no time; the encoded duration MUST match the session's active recording time.
- **FR-009** (F02.03): The pipeline MUST count samples dropped because the queue was full and samples duplicated to cover a gap, and MUST report both counts when the take completes.
- **FR-010** (F02.03): Frame hand-off MUST NOT block the UI thread: a saturated queue MUST degrade by dropping frames, and no encoder call may be waited on synchronously from the interface thread.
- **FR-011** (F02.03): Every terminal path — successful completion, encoder failure, aborted empty take, cancellation and disposal — MUST release the sink writer and every native buffer and sample exactly once.
- **FR-012** (F02.03): Staged output MUST stay private until it is finalized: no file may exist at the take's final path while recording, and a failed or aborted take MUST leave nothing there.
- **FR-013** (F02.04): The Windows adapter MUST reach its sink through a seam a test can replace, so encoding behaviour and failures are exercised without a real encoder.
- **FR-014** (F02.04): The solution MUST build for x64 and introduce no new warning.
- **FR-015** (F02.04): Automated tests MUST cover a sink failing on open, on write and on finalize; a long pause; a resize; queue saturation; timestamp drift; and disposal, and MUST pass with no real encoder present.

### Key Entities

- **Video take** *(existing)*: the recording session and its manifest entry; this change does not reshape it.
- **Encoder request and encode result** *(existing)*: the two records the session already hands across the encoder contract; this change may extend the result with the dropped and duplicated sample counts.
- **Encoded frame buffer** *(new)*: one captured frame together with the active-time stamp it will carry, owned either by the producer or by the encoder worker, never by both.
- **Frame queue** *(new)*: the bounded hand-off between producer and encoder with a fixed maximum depth and one owner per entry.
- **Canvas** *(new)*: the fixed even pixel size every sample is composed into, with padding for a source of a different shape.
- **Sink seam** *(new)*: the replaceable boundary around the operating system's video sink, through which a test can fail open, write or finalize.

## Success Criteria

### Measurable Outcomes

- **SC-001**: A finalized take opens as an MP4 file whose only track is H.264 video at 30 frames per second with no audio, checked in a separate mandatory file-verification gate.
- **SC-002**: A take recorded with 60 seconds of active time split across two pauses produces a file whose duration is 60 seconds within half a second.
- **SC-003**: With the encoder held artificially slow, the queue never holds more than its fixed depth and no frame hand-off blocks the capturing thread for more than 100 milliseconds.
- **SC-004**: After a mid-take resize, 100 per cent of the encoded samples share the same even canvas size, and the source content keeps its aspect ratio within one pixel.
- **SC-005**: All six injectable scenarios — sink failure, long pause, resize, queue saturation, timestamp drift and disposal — pass on a machine with no encoder available.
- **SC-006**: The x64 solution build and the Workflow Screenshots test projects finish with zero failures and zero new warnings.
- **SC-007**: For any take, frames appended equals samples encoded plus samples dropped, and duplicated samples are reported as their own count.

## Non-goals

- Capturing frames from screen windows, compositing popups and tracking a moving window; that path already exists.
- The toolbar transport controls and the pause, resume and stop commands; those belong to their own cards.
- Proving that a genuinely recorded file plays correctly: that is a separate mandatory verification gate and no test in this change claims it.
- Audio capture, any codec other than the built-in H.264 encoder, any container other than MP4, transcoding, trimming, merging or GIF export.
- Video review, video annotation or frame extraction from a finished video.
- Changing the manifest, the take naming rules or the session state machine.

## Rules for this change

- No new third-party video or media package; only the encoder Windows already provides.
- The platform-neutral Core stays free of COM, WinUI, Windows SDK and Media Foundation types; the Windows adapter owns them, and nothing Windows-specific leaks through the encoder contract.
- The existing encoder contract keeps its name and members; anything added to it is additive.
- Type and namespace prefixes follow the repository constitution, new public members carry XML docs, and new tests are named after the type they pin.
- Verification stays local: `pwsh -NoProfile -File eng/verify-ci.ps1` and the local test projects, with no hosted pipeline.

## Verification plan

1. Build the solution for x64 through the local gate `pwsh -NoProfile -File eng/verify-ci.ps1` and confirm it exits zero with no new warning.
2. Run the Workflow Screenshots Core tests to confirm the video session from the previous card still passes unchanged.
3. Run the new fake-sink tests covering sink failure on open, write and finalize, a long pause, a resize, queue saturation, timestamp drift and disposal.
4. Inspect the package references and the Core sources to confirm no third-party video package and no Windows type on the platform-neutral side.
5. Separately and outside these tests, record a take with the real encoder and open the produced file to confirm H.264, 30 frames per second, no audio and a duration matching active time.
6. Complete the MCP evidence file beside the task list with the serena, microsoft-learn, context7, winapp and sonarqube dispositions, then record the outcome in the card's evidence form.

## Assumptions

- The canvas takes its size from the first frame of the take, rounded up to an even width and height, and stays fixed for the rest of the take.
- Padding uses a single neutral dark tone so letterbox bands are visibly distinct from recorded content.
- The frame rate is fixed at 30 frames per second, as the narrative specification states, and is not configurable per take.
- The queue holds a small fixed number of frames; the exact depth is chosen in the plan, and its being fixed is what the requirement pins.
- Media Foundation is initialized once per process and released when the last adapter using it is released; the built-in H.264 encoder is present on the oldest supported Windows version.
- The Windows adapter is resolved through the library's single dependency-injection registration extension, never through a static locator.
- Dropped and duplicated counts are carried on the encode result; how the session surfaces them to the operator is left to a later card.
- The staged file is written under a private temporary name in the take's own folder and moved into place only after a successful finalize.
- Encoding runs on a worker off the interface thread; frames arrive from the existing capture path, which is not modified except to hand a frame over.

## Exact values to keep

- Check identifiers: `F02.01`, `F02.02`, `F02.03`, `F02.04`.
- Video format: `MP4` container, `H.264` video, `30` frames per second, no audio track.
- Take output path: `docs/Tutorial Screenshots/{WorkflowName}/{WorkflowName}.mp4`.
- Existing encoder contract: `IService_WorkflowScreenshotVideoEncoder` with `InitializeAsync`, `AppendFrameAsync`, `CompleteAsync`, `AbortAsync`.
- Build platform: `x64`.
- Local gate command: `pwsh -NoProfile -File eng/verify-ci.ps1`.
