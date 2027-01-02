# Tasks: Windows video encoding boundary

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order. Each card check appears on exactly one task line: F02.01 on T006, F02.02 on T012, F02.03 on T014 and F02.04 on T017.

The whole integration lives in one adapter and the whole proof in one test class, so three paths are opened once and extended by single-task waves in the stated order: `MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs` (T007, then T012, T014, T016), `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs` (T005, then T010, T013, T015) and `specs/019-video-encoding-boundary/mtm-verification.md` (T017, then T018, T020, T021, T024). Every other path named below has exactly one owner task: the Core encode result model in T001, the sink seam in T002, the COM declarations in T003, the Media Foundation lifetime and flat calls in T004, the Media Foundation sink in T006, the DI registration in T008, the canvas test class in T009, the canvas helper in T011, the MCP dispositions in T019, the card run record in T022 and the card checkbox tick in T023.

The Core change is additive only: `Model_WorkflowScreenshotVideoEncodeResult` gains two `init` properties with a `0` default. The encoder contract, the session, the manifest, the take naming and the capture path stay untouched, no package, project file or ignore entry changes, and no XAML or view model is edited, so the card has no linked UI guide and no live window observation. Every test runs in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` with a fake sink and a fake clock and never claims a recorded file plays; the real Media Foundation file check is its own mandatory gate at T021. Nothing here commits, pushes or creates a hosted workflow; verification is local through `eng/verify-ci.ps1`.

## Phase 1: Setup

None: `MTM_WinUI3_Library.Workflow_Screenshots`, its Core project, the `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project (xUnit 2.9.3, FluentAssertions 8.10.0, SkiaSharp 3.119.4, `AllowUnsafeBlocks`, x64, with the existing `InternalsVisibleTo` grant), the `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project and the local gate `eng/verify-ci.ps1` all already exist.

## Phase 2: Foundational

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotVideoSink.cs, MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotMediaFoundationInterop.cs, MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotMediaFoundation.cs

**Wave 1: independent (different files)**

- [x] T001 [P] Add `DroppedFrames` and `DuplicatedFrames` as additive `init` properties with a `0` default beside the untouched positional parameters of `Model_WorkflowScreenshotVideoEncodeResult` with XML docs, so the session's construction site and its existing test fake keep compiling unchanged (data-model.md Model_WorkflowScreenshotVideoEncodeResult.DroppedFrames, DuplicatedFrames; FR-009) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotVideoSession.cs

- [x] T002 [P] Add the internal `IService_WorkflowScreenshotVideoSink` seam in `MTM_WinUI3_Library.Workflow_Screenshots.Services` with `Open(string stagedPath, int width, int height, int frameRate)`, `WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)`, `Finalize()` and `IDisposable`, declaring no COM, WinUI or Media Foundation type, reachable only through the library's existing `InternalsVisibleTo` grant (data-model.md Sink seam.Open, WriteSample, Finalize, Dispose; FR-002, FR-013) · MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotVideoSink.cs

- [x] T003 [P] Declare the Media Foundation COM interfaces `IMFSinkWriter`, `IMFAttributes`, `IMFMediaType`, `IMFSample` and `IMFMediaBuffer` as `partial` interfaces with `[GeneratedComInterface]` in their documented vtable order, in the WinUI library only (research.md Decision 12; FR-002) · MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotMediaFoundationInterop.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (needs the COM interface types from T003)**

- [x] T004 Add `Helper_WorkflowScreenshotMediaFoundation`: the process-wide reference-counted `MFStartup` and `MFShutdown` pair with one shutdown per startup and a release when the last taking adapter goes, plus the `[LibraryImport]` entries for `MFCreateSinkWriterFromURL`, `MFCreateMediaType`, `MFCreateAttributes`, `MFCreateMemoryBuffer`, `MFCreateSample`, `MFCopyImage`, `MFStartup`, `MFShutdown`, `CoInitializeEx` and `CoUninitialize` and the Media Foundation constants and attribute or format identifiers the sink needs (research.md Decisions 4, 12; FR-002) · MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotMediaFoundation.cs

## Phase 3: User Story 1 (P1): One playable H.264 MP4, written by the encoder Windows already ships

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoMfSink.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs, MTM_WinUI3_Library.Workflow_Screenshots/Infrastructure/ServiceCollectionExtensions.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Tests

**Wave 1: test first (fails today: no production encoder type exists, so the new class cannot compile against it)**

- [x] T005 [US1] Create the new test class `Service_WorkflowScreenshotVideoEncoderTests` (namespace `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit`) with the windowless harness the rest of this feature drives: a fake `IService_WorkflowScreenshotVideoSink` recording every `Open`, `WriteSample` and `Finalize` with the staged path, canvas size, sample length and timestamps and counting its disposals, a fake `TimeProvider`, and a temporary take folder per test; plus the first reproductions: the encoder resolved from `AddWorkflowScreenshots` implements `IService_WorkflowScreenshotVideoEncoder` and two resolutions return different instances, a take opens the sink on a `{WorkflowName}.{guid}.partial` file in the take's own folder and nothing exists at `OutputPath` yet, and a successful `CompleteAsync` leaves the file at `OutputPath` with no staged file beside it; plus the platform boundary: no type in the Core assembly uses COM or Media Foundation interop and the package references of the Core project, the WinUI library and both test projects list no video or media package (FR-001, FR-002, FR-003) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Implementation

**Wave 1: independent (different files)**

- [x] T006 [P] [US1] F02.01 Add `Service_WorkflowScreenshotVideoMfSink` implementing the internal seam over `IMFSinkWriter`: `Open` creates the writer from the staged URL, adds one video stream with an output type of `MFMediaType_Video` and `MFVideoFormat_H264` at the canvas width and height and 30/1 with a bit rate scaled from the canvas area and no audio stream at all, sets an input type of `MFVideoFormat_RGB32` at the canvas size with `MF_MT_DEFAULT_STRIDE` set to `4 × width` and 30/1, then begins writing; `WriteSample` copies the top-down RGB32 bytes into one media buffer, adds it to one sample with the given time and duration and writes it; `Finalize` finalizes the writer; `Dispose` releases the writer and every buffer and sample it held exactly once (data-model.md Sink seam.Open, WriteSample, Finalize, Dispose, Canvas.Pixel format; FR-001, FR-002, FR-003) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoMfSink.cs

- [x] T007 [P] [US1] Add `Service_WorkflowScreenshotVideoEncoder` implementing `IService_WorkflowScreenshotVideoEncoder`: the take state machine Idle, Ready, Writing, Failed and Disposed with the transitions the data model allows; `InitializeAsync` keeps the request's output path, derives the staged `{WorkflowName}.{guid}.partial` path beside it in the take's own folder, starts the take's own MTA worker thread which calls `CoInitializeEx` for multithreaded apartments and owns every sink call, and leaves nothing at the final path; on the worker the first frame opens the sink through the injected sink factory; `CompleteAsync` finalizes the sink, releases it, moves the staged file onto `OutputPath` with overwrite and reports `Succeeded` with the even canvas width and height, frame rate 30 fixed regardless of the request's frame rate and the active-clock duration; `AbortAsync` is a no-op in Idle and on a take whose sink never opened and otherwise deletes the staged file; `DisposeAsync` ends the worker with `CoUninitialize` and releases the take once (data-model.md Adapter state transitions.Idle, Ready, Writing, Failed, Disposed; Staged file.Name, While recording, On successful finalize; Model_WorkflowScreenshotVideoEncodeResult.Succeeded, Width, Height, FrameRate, DurationMs, Error; Model_WorkflowScreenshotVideoEncoderRequest.OutputPath, FrameRate; research.md Decision 3; FR-001, FR-011, FR-012) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (needs the adapter type from T007)**

- [x] T008 [US1] Register the encoder in `AddWorkflowScreenshots` as transient: `IService_WorkflowScreenshotVideoEncoder` resolved to a new `Service_WorkflowScreenshotVideoEncoder` per resolution taking a factory that yields a per-take `Service_WorkflowScreenshotVideoMfSink` and the `TimeProvider` the extension already registers, so no static locator and no shared writer exist and one instance serves sequential takes (contracts/encoding-boundary.md 7; research.md Decision 13; FR-002, FR-013) · MTM_WinUI3_Library.Workflow_Screenshots/Infrastructure/ServiceCollectionExtensions.cs

**Checkpoint**: the adapter hands out the built-in Media Foundation sink on a private staged file, the final path is written only on a successful finalize, the platform boundary and the package set hold, and T005 passes (F02.01).

## Phase 4: User Story 2 (P1): A bounded pipeline, an even fixed canvas and monotonic sample times

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs (the pipeline and clock wave, in the file T007 created), MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotVideoCanvas.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotVideoCanvasTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Tests

**Wave 1: independent (different files)**

- [x] T009 [P] [US2] Create the new test class `Helper_WorkflowScreenshotVideoCanvasTests` (namespace `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit`): a first frame of 1281 by 801 fixes an even 1282 by 802 canvas and a 1920 by 1080 frame keeps its own size; a source of another aspect lands in the largest aspect-preserving rectangle that fits, centred, with the remaining bands filled by the one neutral dark fill, never stretched and never cropped, and the drawn content keeps its aspect ratio within one pixel of the source (SC-004); a much smaller and a much larger source both fit inside the same fixed canvas; translucent source pixels are compounded over the neutral fill so the composed buffer holds no translucent pixel; the composed buffer is `4 × width × height` bytes in top-down RGB32 order (FR-006) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotVideoCanvasTests.cs

- [x] T010 [US2] Extend the encoder test class with the pipeline and timing tests: with the fake sink held inside `WriteSample` the queue never holds more than four frames and `AppendFrameAsync` returns without waiting on the worker; mutating the caller's array right after `AppendFrameAsync` returns changes nothing in the sample the sink later receives, and the buffer stays the worker's until it is returned to the pool (FR-004, FR-005; SC-003); a resize between two frames leaves every sample on the first frame's even canvas with the new frame fitted and padded, so 100 per cent of samples share one canvas size (SC-004); sample timestamps are strictly increasing and equal to the slot index times `10 000 000 / 30` on the injected clock, a silence between two frames is credited at most two frame periods, and a clock that stalls or moves backwards moves the sample exactly one slot forward (FR-007) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Implementation

**Wave 1: single task (the new helper)**

- [x] T011 [US2] Add `Helper_WorkflowScreenshotVideoCanvas`: the even canvas rounded up from the first frame's width and height, the largest aspect-preserving centred source rectangle, the padding rectangle that fills the rest with the single neutral dark fill, translucent source pixels compounded over that fill, and one compose method that takes the decoded premultiplied `Bgra8888` frame from `Helper_WorkflowScreenshotBitmap.Decode` and writes it into a caller-provided top-down RGB32 buffer of `4 × width × height` bytes (data-model.md Canvas.width, height, Source rectangle, Padding, Pixel format, Translucent source; FR-006) · MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotVideoCanvas.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the pipeline and the clock in the adapter)**

- [x] T012 [US2] F02.02 Give the adapter the bounded pipeline and the active clock: `AppendFrameAsync` rents one pooled `byte[]` from `ArrayPool<byte>.Shared`, copies the caller's PNG into it together with the monotonic arrival timestamp read from the injected `TimeProvider` on the calling thread, and offers the pair through `TryWrite` to a channel bounded at four entries, dropping the copy, counting the drop and returning the buffer to the pool when the queue is full so the call always returns at once; the MTA worker drains the queue, decodes the frame, fixes the take's canvas from the first frame through `Helper_WorkflowScreenshotVideoCanvas` and fits every later frame into that fixed canvas, derives each sample's slot on the adapter's own active clock as `activeMs / framePeriodMs` with a silence credited at most two frame periods and a repeated or backwards slot moved to the previous one plus one, and writes the composed sample through the seam with the slot's timestamp and one frame-period duration (data-model.md Encoded frame buffer.bytes, arrival; Frame queue.Capacity, Full behaviour, Entry, Producer side, Consumer side; Sample timing record.slot, timestamp100Ns, duration100Ns; Canvas.width, height; plan Code pins; FR-004, FR-005, FR-006, FR-007) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs

**Checkpoint**: frames pass through a four-entry queue with one owner each, every sample shares one even padded canvas and carries a strictly increasing active-time stamp, and T009 and T010 pass (F02.02).

## Phase 5: User Story 3 (P1): Honest time, an unblocked interface and nothing left behind

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs (the time, drop and terminal-path wave, in the file T007 created)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Tests

**Wave 1: test first (fails today: the adapter neither excludes a pause nor reports the two counts)**

- [x] T013 [US3] Extend the encoder test class with the time, drop and terminal-path tests: a pause of several minutes followed by a resumed frame writes no sample for the paused interval, adds at most two frame periods and leaves the reported duration equal to the active recording time (FR-008; SC-002); with the sink held slow, every frame offered beyond the four-entry depth is dropped and counted and the hand-off returns well inside 100 milliseconds (FR-009, FR-010; SC-003); a gap between two frames is filled with copies of the previous frame counted in `DuplicatedFrames`, and appended frames equal encoded samples plus `DroppedFrames` (SC-007); completion, a sink failing on open, write and finalize, an empty abort, a cancelled complete and disposal each dispose the sink exactly once (FR-011); while recording and after a failure, an abort or a disposal the final path holds no file and the staged file is gone (FR-012) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Implementation

**Wave 1: single task (the time and terminal paths in the adapter)**

- [x] T014 [US3] F02.03 Make the adapter's time and terminal paths honest: paused intervals contribute no samples and no active time, so the encoded duration matches the session's active time and a gap is filled only up to the two-frame-period credit (data-model.md Sample timing record.duplicates; Model_WorkflowScreenshotVideoEncodeResult.DurationMs); each dropped buffer increments `DroppedFrames` and each skipped slot written with the previous frame increments `DuplicatedFrames`, both reported on the result for a successful and for a failed take (data-model.md Model_WorkflowScreenshotVideoEncodeResult.DroppedFrames, DuplicatedFrames; FR-008, FR-009); every hand-off is `TryWrite` only, with no wait on the worker and no encoder call made on the calling thread (FR-010); the sink, its samples and its buffers are released exactly once on completion, on sink failure, on an aborted empty take, on cancellation and on disposal, and the staged file is deleted while nothing is ever written to the final path before a successful finalize (data-model.md Staged file.While recording, On failure, abort, cancellation or disposal, Visibility; Adapter state transitions.Idle, Failed; FR-011, FR-012) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs

**Checkpoint**: a paused take contributes no time, both counts are reported, the hand-off never blocks, every terminal path releases once, and the final path stays empty until a successful finalize; T013 passes (F02.03).

## Phase 6: User Story 4 (P2): Provable without an encoder present

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs (the failure and disposal surface, in the file T007 created), specs/019-video-encoding-boundary/mtm-verification.md

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Tests

**Wave 1: test first (fails today: a failure on the worker is not stored, and disposal does not wait for an in-flight write)**

- [x] T015 [US4] Extend the encoder test class with the six injectable scenarios: a fake sink that throws on `Open`, on `WriteSample` and on `Finalize` each ends the take with an error, the next `AppendFrameAsync` throwing `InvalidOperationException` carrying that error and `CompleteAsync` returning `Succeeded` false with the same text, and no file at the final path; a long pause, a mid-take resize, a saturated queue and a clock that jumps and one that moves backwards each report their expected outcome without throwing; disposal while the sink sits inside `WriteSample` returns only after the sink was released and the worker stopped; the class references no Media Foundation encoder and passes with none present (FR-013, FR-015; SC-005) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotVideoEncoderTests.cs

### Implementation

**Wave 1: single task (the failure and disposal surface in the adapter)**

- [x] T016 [US4] Give the adapter the injectable failure and disposal surface: a decode error or a sink failure on the worker is stored on the take so the next `AppendFrameAsync` throws `InvalidOperationException` carrying that text and `CompleteAsync` returns `Succeeded` false with it after deleting the staged file and releasing the sink once, and a failure on finalize follows the same path; `AbortAsync` stays a no-op in Idle and on a take whose sink never opened; disposal while a write is in flight waits for the worker to stop and the sink to be released before returning, and a take that recorded no frame leaves no staged file and no file at `OutputPath` (data-model.md Adapter state transitions.Failed, Disposed, Field rules; Sink seam.Dispose; research.md Decision 10; FR-011, FR-013, FR-015) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotVideoEncoder.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the check's own proof, with no encoder present)**

- [x] T017 F02.04 Prove the check on this machine with no Media Foundation encoder involved: run the two new test classes, then the full `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project and the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project, build `MTM_WinUI3_Library.Workflow_Screenshots.slnx` in Release for x64 and confirm zero errors and no new warning, and record each of the six injectable scenarios with its test name, command, counts and exit codes in the feature verification report (FR-014, FR-015; SC-005, SC-006) · specs/019-video-encoding-boundary/mtm-verification.md

**Checkpoint**: a sink failure on open, write or finalize, a long pause, a resize, queue saturation, timestamp drift and disposal are all proven against a fake sink with no encoder present, the x64 build adds no warning, and the separate real-file gate is named as such and not claimed here (F02.04).

## Phase 7: Polish

**Files**: specs/019-video-encoding-boundary/mtm-verification.md, specs/019-video-encoding-boundary/mtm-mcp.json, MTM_DeepSeek/.run/F02.json, MTM_DeepSeek/tasks/F02.md

**Wave 1: independent (different files)**

- [x] T018 [P] Document the integration contract in the feature verification report: the adapter and its five states, the internal seam and the one `InternalsVisibleTo` grant it relies on, the four-entry `TryWrite` queue and the pooled-buffer ownership it gives, the fixed even canvas with its neutral padding, the active-clock slot rule and its deliberate ceiling (a silence is credited at most two frame periods, so a capture stall longer than about 66 milliseconds compresses out of the timeline, and a later card wanting millisecond-exact pause exclusion adds a pause signal to the encoder contract), the staged `.partial` name and the single move at finalize, the transient DI registration, the two additive Core properties, and why `Workflow_Screenshots_Spec.md` and `docs/` stay untouched (the narrative section already promises MP4, H.264, 30 fps, no audio and the same output path) · specs/019-video-encoding-boundary/mtm-verification.md

- [x] T019 [P] Record all five MCP dispositions for this feature in `servers` (`serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`) with status, tool, target, reason, fallback and result, following `MTM_DeepSeek/MCP.md`, keeping every failed or missing check visible · specs/019-video-encoding-boundary/mtm-mcp.json

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the suites and the gate, recorded after they ran)**

- [x] T020 Validate against Success Criteria: run the focused new WinUI test classes, the full `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project with the video session tests unchanged, the Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` reporting zero warnings and zero errors, `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes` and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record the commands, test counts, exit codes and the measurements for SC-002 to SC-007 in the feature verification report · specs/019-video-encoding-boundary/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3: single task (the real Media Foundation file gate, kept apart from the tests)**

- [x] T021 Actual file verification gate, performed outside the automated tests: on this Windows x64 machine drive one take through the built adapter and the real Media Foundation H.264 encoder from a temporary harness outside the test projects, inspect the produced MP4 through its own boxes (an `ftyp` MP4 brand, exactly one video `trak` with an `avc1` sample entry, no `soun` handler and no audio track, 30 frames per second from the track timing, and a duration within half a second of the take's active time), then delete the harness and the take folder and record the observed file size and the exact inspection output in the report, with no test claiming this result (SC-001; FR-001) · specs/019-video-encoding-boundary/mtm-verification.md

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4: independent (different files)**

- [x] T022 [P] Write the card run record: one distinct result per check in `results` for all four local check IDs, the repository-relative `evidence_files` including both new test classes and the feature report, and the exact `verification` commands with their counts and exit codes · MTM_DeepSeek/.run/F02.json

- [x] T023 [P] Tick the four card checkboxes in `MTM_DeepSeek/tasks/F02.md` now that each check's test or inspection has passed, keeping the local check IDs and wording unchanged · MTM_DeepSeek/tasks/F02.md

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5: single task (the four gate lines, from actual runs)**

- [x] T024 Run the installed `speckit.verify-tasks`, `speckit.verify.run`, `speckit.review.run` and `speckit.tdd.verify` checks for this feature and record the four gate lines (`verify-tasks: PASS ...`, `verify.run: PASS ...`, `review.run: PASS ...`, `tdd.verify: PASS ...`) with their real receipts, leaving any failed check visible · specs/019-video-encoding-boundary/mtm-verification.md

**Checkpoint**: the integration contract is documented, the five MCP dispositions and the card run record exist, the local gate, the suite counts and the separate real-file gate are recorded with real exit codes, the card boxes are ticked, and the four gate lines come from actual runs.

## Dependencies & Execution Order

- Phase 2 (T001, T002 and T003 in parallel, then T004) then User Story 1 (T005 reproduction test, then T006 and T007 in parallel, then T008) then User Story 2 (T009 and T010 in parallel, then T011, then T012) then User Story 3 (T013, then T014) then User Story 4 (T015, then T016, then T017) then Polish (T018 and T019 in parallel, then T020, then T021, then T022 and T023 in parallel, then T024). Every phase waits for the phase before it.
- Waves per phase: Phase 2 has a parallel wave of three new files and a second wave for the Media Foundation flat calls that need the COM types. Story 1 has the reproduction test, a parallel wave of the sink and the adapter, then the DI registration that needs the adapter. Story 2 has two test files in parallel, then the canvas helper, then the adapter's pipeline and clock. Story 3 has its tests, then the adapter's time and terminal paths. Story 4 has its tests, then the adapter's failure and disposal surface, then the proof task that writes the report. Polish has the contract note and the MCP dispositions in parallel, then the validation run, then the real-file gate, then the run record and the card tick in parallel, then the four gate lines.
- Shared paths run as single-task waves in the stated order: `Services/Service_WorkflowScreenshotVideoEncoder.cs` is created in T007 and extended in T012, T014 and T016; `Service_WorkflowScreenshotVideoEncoderTests.cs` is created in T005 and extended in T010, T013 and T015; `specs/019-video-encoding-boundary/mtm-verification.md` is created in T017 and extended in T018, T020, T021 and T024. Every other path named above has exactly one owner task, and no task edits the Core session, the encoder contract, the manifest, the take naming, the capture path, any XAML, any view model, any package reference or any project file.
- Card checks: F02.01 on T006 (proven by T005 and T008, and really filed by the separate gate at T021), F02.02 on T012 (proven by T009 and T010), F02.03 on T014 (proven by T013), F02.04 on T017 (proven by T015 and by the build and suite runs in T017 and T020). Each check ID appears on that one task line only.
- The deliberate ceiling recorded in the plan stays: the adapter sees frames, not pause commands, so a silence is credited at most two frame periods; T014 implements that ceiling and T018 documents it instead of widening it.
