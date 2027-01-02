# F02 verification report — Windows video encoding boundary

Feature `specs/019-video-encoding-boundary` · Card F02 (video-writer, check `shots`) · Checks F02.01 on T006, F02.02 on T012, F02.03 on T014, F02.04 on T017 · Environment: Windows 11 x64, .NET 10 SDK, Windows App SDK 2.7.0, Release x64.

This report holds the F02.04 proof (T017), the integration contract (T018), the Success Criteria validation run (T020), the separate actual-file gate (T021) and the four Spec Kit gate receipts (T024). The card has no linked UI guide, so no live window observation is claimed and every claim below is a test, a build or an inspection.

## 1. F02.04 proof — provable without a Media Foundation encoder (T017)

Every scenario below runs against the internal sink seam `IService_WorkflowScreenshotVideoSink` with a fake sink and a fake `TimeProvider`; no test creates `Service_WorkflowScreenshotVideoMfSink` and the class that owns them names no Media Foundation type (`TheTests_ShouldExerciseTheAdapterThroughTheFakeSink_AndNameNoMediaFoundationEncoder`).

Commands from the repository root on the final tree, Release x64:

| Command | Result | Exit |
| --- | --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/...csproj -c Release -p:Platform=x64 --nologo --filter "FullyQualifiedName~Service_WorkflowScreenshotVideoEncoderTests\|FullyQualifiedName~Helper_WorkflowScreenshotVideoCanvasTests"` | Passed 36, Failed 0, Skipped 0, Total 36 | 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/...csproj -c Release -p:Platform=x64 --nologo` | Passed 150, Failed 0, Skipped 0, Total 150 | 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/...csproj -c Release -p:Platform=x64 --nologo` | Passed 335, Failed 0, Skipped 0, Total 335 | 0 |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo -v:q` | Build succeeded, 0 Warning(s), 0 Error(s) | 0 |

| Injectable scenario | Tests in `Service_WorkflowScreenshotVideoEncoderTests` | Outcome |
| --- | --- | --- |
| Sink failing to open | `ASinkThatRefusesToOpen_ShouldEndTheTakeWithItsError_AndReleaseTheSinkOnce`, `TheNextFrameAfterASinkFailure_ShouldThrowTheSinkError_AndCompleteShouldReportIt` | Passed |
| Sink failing on write | `ASinkThatFailsOnWrite_ShouldEndTheTakeWithItsError_AndReleaseTheSinkOnce`, `TheNextFrameAfterAWriteFailure_ShouldThrowTheSinkError_AndCompleteShouldReportIt` | Passed |
| Sink failing on finalize | `ASinkThatFailsOnFinalize_ShouldEndTheTakeWithItsError_AndReleaseTheSinkOnce`, `AFinalizeFailure_ShouldBeReportedByComplete_WithNoFileAtTheFinalPath` | Passed |
| Long pause | `APausedInterval_ShouldAddNoSamplesForThePause_AndAtMostTwoFramePeriods` (a five-minute pause writes nothing after the two-frame-period credit; duration 1067 ms for one second of active time) | Passed |
| Resize | `AResizeBetweenTwoFrames_ShouldKeepEverySampleOnTheFirstFramesEvenCanvas` (65x49 then 120x40 on one 66x50 canvas with padding bands) | Passed |
| Queue saturation | `ASlowSink_ShouldDropAndCountEveryFrameBeyondTheFourEntryDepth_WithoutBlockingTheHandOff`, `TheQueue_ShouldHoldAtMostFourFrames_AndTheHandOffShouldNotWaitOnTheWorker` | Passed |
| Timestamp drift | `SampleTimestamps_ShouldMoveOneSlotForward_WhenTheClockStallsOrMovesBackwards`, `SampleTimestamps_ShouldFollowTheSlotIndex_AndCreditASilenceAtMostTwoFramePeriods`, `TheInjectablePerturbations_ShouldReportTheirOutcomeWithoutThrowing` | Passed |
| Disposal in flight | `DisposingWhileTheSinkIsInsideAWrite_ShouldReturnAfterTheSinkWasReleasedAndTheWorkerStopped`, `Disposal_ShouldReleaseTheSinkExactlyOnce_AndLeaveNothingAtTheFinalPath` | Passed |

Supporting proofs in the same class: `TheRegistration_ShouldResolveTheVideoEncoder_AndReturnADifferentInstancePerResolution` (transient registration), `AStartedTake_ShouldOpenTheSinkOnAStagedPartialFileInTheTakeFolder_AndLeaveTheOutputPathEmpty`, `CompletingATake_ShouldMoveTheStagedFileOntoTheOutputPath_AndLeaveNoStagedFileBesideIt`, `AnEmptyAbort_ShouldLeaveNothingBehind_AndNeverCreateASink`, `ACancelledComplete_ShouldThrow_AndReleaseTheSinkExactlyOnce_WithoutAFile`, `ACancelledCompleteAfterTheWorkerStopped_ShouldStillThrow_AndPublishNoFile`, `TwoTakesInOneProcess_ShouldEachOwnTheirSink_AndBothComplete`, `AnAbortWhileRecording_ShouldRemoveTheStagedFile_AndNeverTouchTheFinalPath`, `AFailedTake_ShouldStillReportItsDroppedAndDuplicatedSamples`, `TheProducerCopy_ShouldBeTheOnlyBytesTheSinkReceives_WhenTheCallerReusesItsArray`, `TheCoreAssembly_ShouldUseNoComOrMediaFoundationInterop_AndNoProjectShouldReferenceAMediaPackage`.

The canvas class `Helper_WorkflowScreenshotVideoCanvasTests` adds six tests pinning the even canvas, the centred aspect-preserving fit, the single neutral padding fill, the translucent source compounding and the top-down RGB32 buffer.

Nothing here claims a recorded file plays: proving that is the separate mandatory gate recorded in section 4.

## 2. Integration contract (T018)

**Adapter and its five states.** `Service_WorkflowScreenshotVideoEncoder` (WinUI library, `Services/`, internal, registered as `IService_WorkflowScreenshotVideoEncoder`) runs one take on a private state field with the five documented states: `Idle` (nothing native), `Ready` (worker started, no sink, no canvas), `Writing` (first frame fixed the canvas and opened the sink), `Failed` (a decode or sink failure waits to be reported) and `Disposed` (final; no take can open). `InitializeAsync` moves `Idle` to `Ready`, the first frame moves `Ready` to `Writing`, a worker failure moves `Ready` or `Writing` to `Failed`, `CompleteAsync` and `AbortAsync` return to `Idle`, and `DisposeAsync` moves any state to `Disposed` once. One instance serves sequential takes and holds nothing across them.

**Internal seam and the one `InternalsVisibleTo` grant.** `IService_WorkflowScreenshotVideoSink` (`Services/`, internal) declares `Open(string stagedPath, int width, int height, int frameRate)`, `WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)`, `Finalize()` and `IDisposable`; it names no COM, WinUI or Media Foundation type. The tests replace it through the library's existing `[assembly: InternalsVisibleTo("MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests")]` in `Properties/AssemblyInfo.cs`; no new public surface was added. `Service_WorkflowScreenshotVideoMfSink` is the Windows implementation: `MFCreateSinkWriterFromURL` on the staged file, an output type of `MFMediaType_Video`/`MFVideoFormat_H264` at the even canvas, 30/1, progressive and 1:1, a bit rate scaled from the canvas area (`width × height × 30 / 8`, floor 1 Mbit/s), one stream and no audio, an input type of `MFVideoFormat_RGB32` with `MF_MT_DEFAULT_STRIDE = 4 × width`, then `BeginWriting`, one `IMFMediaBuffer` copy and one `IMFSample` per sample, and `Finalize`.

**Media Foundation lifetime and COM release.** `Helper_WorkflowScreenshotMediaFoundation` owns the process-wide reference-counted `MFStartup`/`MFShutdown` pair (one shutdown per startup; the last take's worker calls it) and the `[LibraryImport]` entries (`MFCreateSinkWriterFromURL`, `MFCreateMediaType`, `MFCreateMemoryBuffer`, `MFCreateSample`, `MFStartup`, `MFShutdown`, `CoInitializeEx`, `CoUninitialize`). Every COM wrapper is created through one `StrategyBasedComWrappers` as `CreateObjectFlags.UniqueInstance` and released deterministically with `ComObject.FinalRelease`, which is what frees the staged file as soon as a take ends instead of leaving it to the garbage collector. The take's worker thread calls `CoInitializeEx(COINIT_MULTITHREADED)` before any sink call and `CoUninitialize` on the way out.

**Queue and buffer ownership.** `AppendFrameAsync` reads the arrival timestamp from the injected `TimeProvider` on the calling thread, rents one `byte[]` from `ArrayPool<byte>.Shared`, copies the caller's PNG into it and offers the pair to a `Channel` bounded at **four** entries with `FullMode = Wait` through `TryWrite` only. A full queue drops the copy, increments `DroppedFrames`, returns the buffer to the pool and returns at once; the calling thread never calls the sink. The worker owns the copy until the frame is decoded, returns it to the pool in a `finally`, and drains any leftover buffers back to the pool when a take is stopped. The caller's array is never read after `AppendFrameAsync` returns (`TheProducerCopy_ShouldBeTheOnlyBytesTheSinkReceives_WhenTheCallerReusesItsArray`).

**Canvas.** `Helper_WorkflowScreenshotVideoCanvas` takes the first frame's size rounded up to even (`GetCanvasSize(1281, 801)` is `1282 × 802`), fits every frame into the largest aspect-preserving centred rectangle (`GetFitRectangle`) and composes premultiplied `Bgra8888` over the single neutral fill `#FF141414` into a top-down RGB32 buffer of `4 × width × height` bytes through `SKSurface.Create` on the caller's buffer, so no native bitmap is allocated per frame. A resize changes only the fitted rectangle and the padding bands.

**Active clock and its ceiling.** Sample times are slot indexes on the adapter's own clock: the first frame is slot 0, each later frame adds `GetElapsedTime(previousArrival, arrival)` clamped to at most **two frame periods** (`2 × 10 000 000 / 30` in 100-nanosecond ticks), the slot is `activeTicks / framePeriod`, a slot that would repeat or step back is moved to `previousSlot + 1`, and the skipped slots between two frames are filled with copies of the previous composed frame and counted in `DuplicatedFrames`. A sample stamps `slot × (10 000 000 / 30)` with one frame period of duration, and the result reports `(lastSlot + 1) × frame period` in milliseconds. **Deliberate ceiling**: the adapter sees frames, not pause commands, so a silence is credited at most two frame periods — a pause therefore adds at most about 66 ms (one duplicate sample), and a capture stall longer than about 66 ms compresses out of the timeline rather than stretching the file. A later card that needs millisecond-exact pause exclusion adds an additive pause/resume signal to `IService_WorkflowScreenshotVideoEncoder` and calls it from the session, which this card leaves untouched.

**Staged file.** The take writes `{WorkflowName}.{guid:N}.partial` beside the final path in the take's own folder (`WorkflowName` is the output file name without extension). `CompleteAsync` finalizes the sink, releases it once, and only then does one `File.Move(staged, outputPath, overwrite: true)`. Every other terminal path — failure, abort, cancelled complete, disposal — deletes the staged file and never touches the final path.

**Registration.** `AddWorkflowScreenshots` registers `IService_WorkflowScreenshotVideoEncoder` as **transient** with a factory that passes `() => new Service_WorkflowScreenshotVideoMfSink()` and the `TimeProvider` the extension already registers; no static locator and no shared writer exist (`TheRegistration_ShouldResolveTheVideoEncoder_AndReturnADifferentInstancePerResolution`).

**Additive Core change.** `Model_WorkflowScreenshotVideoEncodeResult` keeps its positional parameters and gains `int DroppedFrames { get; init; }` and `int DuplicatedFrames { get; init; }`, both defaulting to `0`. Nothing else in Core changed: the session, the encoder contract, the manifest and the take naming are untouched, and the Core assembly references only `System.*` and `SkiaSharp` (`TheCoreAssembly_ShouldUseNoComOrMediaFoundationInterop_AndNoProjectShouldReferenceAMediaPackage`).

**Why `Workflow_Screenshots_Spec.md` and `docs/` stay untouched.** The narrative "Video Capture Mode" section already promises one MP4, H.264, 30 fps, no audio, no third-party dependency, pause exclusion and the `docs/Tutorial Screenshots/{WorkflowName}/{WorkflowName}.mp4` output path; this card implements exactly that contract and changes none of it. No XAML, view model, package reference or project file was edited, and no ignore file needed a new line.

**Recorded deviations from plan and task wording.**
- `IMFSample`'s vtable order in `research.md` was wrong: the Windows SDK header (`mfobjects.h`, `win32metadata` copy) declares `GetSampleFlags, SetSampleFlags, GetSampleTime, SetSampleTime, GetSampleDuration, SetSampleDuration, GetBufferCount, GetBufferByIndex, ConvertToContiguousBuffer, AddBuffer, RemoveBufferByIndex, RemoveAllBuffers, GetTotalLength, CopyToBuffer`. `Helper_WorkflowScreenshotMediaFoundationInterop.cs` follows the header; the first probe against the wrong order wrote flags into a buffer pointer and faulted.
- `MFCopyImage` is not declared: the top-down RGB32 frame is copied straight into the locked media buffer with `Span.CopyTo`, so it would have been an unused P/Invoke. `MFCreateAttributes` **is** declared and used, to carry `MF_TRANSCODE_CONTAINERTYPE` into the sink writer (see below).
- The staged name uses the `"N"` GUID format (`{WorkflowName}.{32 hex}.partial`).
- `Service_WorkflowScreenshotVideoMfSink` and the test fake implement `Finalize()` explicitly, because a public `void Finalize()` member raises compiler warning CS0465; the seam declaration carries a scoped `#pragma warning disable CS0465` naming the contract.
- The sink tells Media Foundation the container explicitly (`MF_TRANSCODE_CONTAINERTYPE = MFTranscodeContainerType_MPEG4` through `MFCreateAttributes`), because `MFCreateSinkWriterFromURL` otherwise picks the container from the file name extension and the staged name ends in `.partial`; the real-file gate in section 4 found this.

## 3. Success Criteria validation run (T020)

All commands ran from the repository root on the final tree, Release x64, `.NET 10`, recorded through `write-context.py --verify-run` so the exit code is the receipt:

| Command | Result | Exit |
| --- | --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/...csproj -c Release -p:Platform=x64 --nologo --filter "FullyQualifiedName~Service_WorkflowScreenshotVideoEncoderTests\|FullyQualifiedName~Helper_WorkflowScreenshotVideoCanvasTests"` | Passed 36, Failed 0, Skipped 0, Total 36 | 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/...csproj -c Release -p:Platform=x64 --nologo --no-build` | Passed 150, Failed 0, Skipped 0, Total 150 | 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/...csproj -c Release -p:Platform=x64 --nologo` | Passed 335, Failed 0, Skipped 0, Total 335, the 19 video-session tests unchanged | 0 |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo -v:q` | Build succeeded, 0 Warning(s), 0 Error(s) | 0 |
| `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` | No changes required (the workspace-load note is informational) | 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` | `Local CI passed in 55.5s`, 33 of 33 Spec Kit checks | 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1` (both libraries, the card gate) | Exit 0: `Local CI passed in 76.6s`; layout 0.1s; library verification 55.4s with 0 warnings and 0 errors, Wayfinding 89 passed, Screenshots 335 passed, WinUI facade 149 passed; formatting 19.1s; Spec Kit setup 3.1s with 33 of 33 checks | 0 |

### Measurements for SC-002 to SC-007

| Criterion | Measured |
| --- | --- |
| SC-002 — 60 s of active time across two pauses within half a second | `SixtySecondsOfActiveTimeAcrossTwoPauses_ShouldProduceSixtySecondsWithinHalfASecond` records 1800 frames (60 s of active time) split by two three-minute pauses and measures `DurationMs` 60133 ms, 2 duplicate samples, 0 dropped — 133 ms over the active time, inside the half-second tolerance. `APausedInterval_ShouldAddNoSamplesForThePause_AndAtMostTwoFramePeriods` pins the unit case: 30 frames (1000 ms active) plus a five-minute pause reports `DurationMs = 1067`, 32 samples, 1 duplicate, 0 dropped, the pause adding exactly two frame periods. |
| SC-003 — queue depth fixed, hand-off under 100 ms | `TheQueue_ShouldHoldAtMostFourFrames_AndTheHandOffShouldNotWaitOnTheWorker` offers 12 frames while the sink is held inside `WriteSample`: 1 in flight, 4 queued, 7 dropped, and the 11 hand-offs finish inside the 100 ms assertion. `ASlowSink_ShouldDropAndCountEveryFrameBeyondTheFourEntryDepth_WithoutBlockingTheHandOff` offers 10 frames: 5 encoded (1 + 4) and 5 dropped with the slowest single hand-off under 100 ms. |
| SC-004 — one canvas after a resize, aspect within one pixel | `AResizeBetweenTwoFrames_ShouldKeepEverySampleOnTheFirstFramesEvenCanvas`: 65×49 then 120×40 → canvas 66×50, both samples `4 × 66 × 50` bytes, padding bands present. `Compose_ShouldFillThePaddingWithTheNeutralTone_AndKeepTheSourceAspectWithinOnePixel`: `|width − height × sourceAspect| = 1.0` px, padding equals `#FF141414`. |
| SC-005 — six injectable scenarios pass without an encoder | 36 of 36 focused tests green, no test creates `Service_WorkflowScreenshotVideoMfSink` (section 1). |
| SC-006 — x64 build and both suites with zero failures and zero new warnings | Build: 0 warnings, 0 errors; WinUI facade 150/150; Core Screenshots 335/335; `dotnet format --verify-no-changes` exit 0; `eng/verify-ci.ps1 -Library Screenshots` exit 0 in 55.5s and the full `eng/verify-ci.ps1` exit 0 in 76.6s, both with 0 warnings in the build stage. |
| SC-007 — appended frames equal encoded samples plus dropped, duplicates reported separately | `12 − 7 = 5 − 0` and `10 − 5 = 5 − 0` on success, `6 − 1 = 6 − 1` on the failed take (`AFailedTake_ShouldStillReportItsDroppedAndDuplicatedSamples`), and `2 = 3 − 1` on the duplicated-gap take (`AGapBetweenTwoFrames_ShouldBeFilledWithCopiesOfThePreviousFrame_AndCountedAsDuplicated`). |

## 4. Actual file verification gate — the real Media Foundation encoder (T021)

Performed outside the test projects, with no test claiming the result. **Method**: a temporary console harness in `%TEMP%\F02Gate` (Release x64, deleted afterwards) referenced the Core and WinUI library projects, resolved the built adapter and sink by reflection (both are internal) and drove one take through the public `IService_WorkflowScreenshotVideoEncoder` contract with `TimeProvider.System`: 90 PNG frames of 320×240 with a moving bar, appended one frame period apart in real time, then `CompleteAsync`, written to `%TEMP%\F02Gate\out\VideoGateTake\VideoGateTake.mp4`.

**Defect found by this gate and fixed.** The first run failed: `AppendFrameAsync` threw the stored worker error `The specified object or value does not exist. (0xC00D36D5)`. A focused probe showed `MFCreateSinkWriterFromURL` succeeding on `take.mp4` and failing with the same HRESULT on `take.<guid>.partial`: the sink writer selects the container from the URL's file name extension, and the contract's staged name ends in `.partial`. Microsoft Learn documents the fix (`MFCreateSinkWriterFromURL`: with a URL and an attribute store carrying `MF_TRANSCODE_CONTAINERTYPE`, the attribute decides the container). `Helper_WorkflowScreenshotMediaFoundation` now creates that attribute store (adding the `MFCreateAttributes` entry the plan already listed) and `Service_WorkflowScreenshotVideoMfSink.Open` holds it beside the writer until disposal. This is the deviation recorded in section 2; the staged name stays `{WorkflowName}.{guid:N}.partial`.

**Final run output of the harness** (exit code 0):

```text
Succeeded=True Width=320 Height=240 FrameRate=30 DurationMs=3000 Dropped=0 Duplicated=0 Error=<none>
ActiveElapsedMs=3009 Frames=90
OutputExists=True OutputPath=C:\Users\johnk\AppData\Local\Temp\F02Gate\out\VideoGateTake\VideoGateTake.mp4
OutputLength=14681
PartialFiles=0
FolderFiles=VideoGateTake.mp4
```

**Inspection of the produced file** (its own boxes, parsed by a throwaway Python box walker):

```text
file bytes: 14681
top-level boxes: ['ftyp', 'uuid', 'mdat', 'moov']
ftyp major: mp42 minor: 0 compatible: ['mp41', 'isom']
moov children: ['mvhd', 'trak', 'udta']
mvhd timescale=30000 duration=90000 seconds=3.000
trak count: 1
trak 0: handler=vide mdhd_timescale=30000 mdhd_duration=90000 seconds=3.000
  stsd entries=1 formats=['avc1'] size=320x240
  stts entries=[(90, 1000)] samples=90 deltas=[1000] fps=[30.0]
raw token soun: absent
raw token mp4a: absent
raw token avc1: present
raw token avcC: present
raw token vide: present
raw token ftyp: present
raw token moov: present
raw token mdat: present
handlers: ['vide']
audio track present: False
```

Against the gate's requirements: an `ftyp` MP4 brand (`mp42`, compatible `mp41`/`isom`); exactly one `trak` with an `avc1` sample entry (`avcC` present); no `soun` handler and no `mp4a` token, so no audio track; 30.0 frames per second from the track timing (90 samples × delta 1000 at timescale 30000); 3.000 s of file duration against 3009 ms of measured active recording time (9 ms apart, inside the half-second tolerance). Observed file size: 14681 bytes.

**Cleanup**: the harness folder `%TEMP%\F02Gate` and its take folder were removed afterwards; no test process, harness or take folder was left running.

## 5. Spec Kit gate receipts (T024)

Recorded from four fresh read-only passes over the final tree.

verify-tasks: PASS 23 ticked tasks (T001-T023; T024 was still open at the time of the pass) inspected task-to-code by a fresh read-only pass over the untracked new files: the model's two init properties, the internal sink seam, the five COM interfaces in header vtable order, the refcounted MFStartup helper and its flat calls, the sink, the adapter's five states, the transient DI registration, the canvas helper, both test classes and every card record are present with the behaviour their task names; zero phantom completions; one record-level note (the section 2 bullet still said MFCreateAttributes was not declared) was corrected in this report.

verify.run: PASS the worker re-ran the checks itself on the tree: dotnet build slnx Release x64 0 warnings 0 errors, focused classes 32 passed (36 after the follow-up tests in section 6), WinUI facade 146 passed (150 after), Core Screenshots 335 passed, dotnet format --verify-no-changes exit 0, and judged FR-001 to FR-015 met (FR-008 met within the recorded two-frame-period ceiling; FR-001 resting on the section 4 gate, whose harness was deleted); gaps it named were SC-002 resting on arithmetic, two edge cases untested, the misleading pause test name and no production consumer yet; the edge-case test was added and the test renamed in the follow-up below.

review.run: PASS one fresh read-only review at the normal risk tier (read the review rubric first): disposition approve-with-notes, 0 High, 2 Important and 7 Low; verified correct the vtable tables, GUIDs and constants, release-exactly-once paths, apartment and lifetime discipline, staging and clock logic, and confirmed no duplication; a second read-only delta review of the final tree returned approve-with-notes with both Important fixes confirmed and one Medium (a CompleteAsync racing a DisposeAsync could write Idle over Disposed) and one Low (the guard test scanned only the outer class); all were fixed, see section 6.

tdd.verify: PASS on the recorded red evidence and a static test-strength audit, with the installed command's own limit kept visible: `speckit.tdd.verify` itself reports BLOCKED at its Phase 0 profile check because this repository does not use the tdd extension artifacts (no `.specify/memory/tdd-profile.md`, no `specs/019-video-encoding-boundary/tdd/test-list.md` or `cycle-log.md`, the same convention as cards 014-018), and git cannot prove ordering because this card is uncommitted; the audit confirmed the focused suite (no private-state assertions, exact expected values) and its findings were answered by strengthening four assertions and adding the SC-002 test (section 6).

## 6. Follow-ups from the review, tdd audit and requirements check

| Finding | Severity | Disposition | Evidence |
| --- | --- | --- | --- |
| The fresh requirements check (given the Functional Requirements and the diff only) judged FR-008 `at risk` as written: a pause contributes one duplicate sample and up to two frame periods of time, which is not literally "no samples and no time" | at risk (requirements check) | **Closed with the test the requirement names**: a 60-second take split by two pauses measures `DurationMs` 60133 ms against 60000 ms of active time, inside the half-second tolerance of SC-002; the residual is the recorded plan ceiling and a later card wanting literal exclusion adds a pause signal to the encoder contract | `SixtySecondsOfActiveTimeAcrossTwoPauses_ShouldProduceSixtySecondsWithinHalfASecond` |
| A `CompleteAsync` racing a `DisposeAsync` wrote `Idle` over the final `Disposed` state, so a disposed encoder could open a new take | Medium (final review) | **Resolved**: every state write goes through the guarded `SetStateLocked`, which never overwrites `Disposed`, and a race test pins it | `ADisposedEncoder_ShouldRefuseANewTake_EvenWhenDisposalRacedAComplete` |
| The "no Media Foundation encoder" guard only inspected the outer class's fields and method signatures | Low (final review) | **Resolved**: the nested types' fields and method signatures are scanned too | `TheTests_ShouldExerciseTheAdapterThroughTheFakeSink_AndNameNoMediaFoundationEncoder` |
| A cancelled `CompleteAsync` could still publish the MP4 when the worker finished between completing the channel and the token being observed | Important (review) | **Resolved**: the token is checked before and again after the wait, and a cancelled complete always stops the take and throws `OperationCanceledException` without publishing | `ACancelledComplete_ShouldThrow_AndReleaseTheSinkExactlyOnce_WithoutAFile` (gated write) and `ACancelledCompleteAfterTheWorkerStopped_ShouldStillThrow_AndPublishNoFile` (worker already stopped) |
| The pooled frame buffer was decoded at its rented length, so the PNG codec saw pooled tail bytes behind the payload | Important (review) | **Resolved**: `QueuedFrame` carries the payload length and the worker decodes `Buffer[..Length]` (an exact slice only when the rented array is longer) | `Service_WorkflowScreenshotVideoEncoder.ProcessFrame` |
| A frame offered while the take is being stopped had its queue nulled and was dropped uncounted | Low (review) | **Resolved**: a null queue now counts the frame in `DroppedFrames` | `AppendFrameAsync` |
| A canvas test could pass if `Compose` drew nothing (an empty content bounds satisfied the inequalities) | High (tdd) | **Resolved**: the bounds are asserted equal to the full canvas rect, so a skipped draw fails | `Compose_ShouldFitAMuchSmallerAndAMuchLargerSource_IntoTheSameFixedCanvas` |
| The translucency test only asserted an opaque alpha, which a cleared fill also satisfies | Medium (tdd) | **Resolved**: every composed pixel must also sit strictly between the fill and the source white | `Compose_ShouldCompoundTranslucentSourcePixelsOverTheNeutralFill` |
| The expected content rectangle was computed by calling the helper under test | Medium (tdd) | **Resolved**: the expected `SKRectI(0, 133, 400, 266)` is written out | `Compose_ShouldFillThePaddingWithTheNeutralTone_AndKeepTheSourceAspectWithinOnePixel` |
| A height assertion accepted 319 to 321 instead of pinning the value | Low (tdd) | **Resolved**: pinned to 320 | `GetFitRectangle_ShouldUseTheLargestCentredAspectPreservingRectangle` |
| The "no Media Foundation encoder" test grepped its own source file | Low (review), Medium (tdd) | **Resolved**: replaced by a reflection pass over the test class's fields, methods and nested types | `TheTests_ShouldExerciseTheAdapterThroughTheFakeSink_AndNameNoMediaFoundationEncoder` |
| Two takes in one process and a take stopped while paused had no test | Low (verify.run) | **Partly resolved**: a two-take test was added; a stop while paused is not a state the adapter knows (it sees frames only), recorded as the same ceiling as FR-008 | `TwoTakesInOneProcess_ShouldEachOwnTheirSink_AndBothComplete` |
| A cancelled complete waits for a sink blocked in a write with no timeout; the transient + `IAsyncDisposable` registration is retained by the root provider until disposal; the attribute store is held for the whole take | Low (review) | **Accepted**: waiting is how the sink is released exactly once; transient registration is the contract's, and one small object per resolution is bounded; the store outlives every writer call on purpose (commented) | recorded |
| `data-model.md` calls `AbortAsync` on a take whose sink never opened "a no-op"; the adapter stops its worker and returns to `Idle` | Low (verify.run) | **Accepted**: that is what `plan.md`'s state table and `contracts/encoding-boundary.md` ask for; no sink is created and no file is left | `AnEmptyAbort_ShouldLeaveNothingBehind_AndNeverCreateASink` |
| No production consumer resolves the encoder yet | Low (verify.run) | **Accepted**: the plan registers it in `AddWorkflowScreenshots` and the session wiring belongs to a later card; the spec's non-goals keep the session untouched | plan, contract section 7 |

### Reproducible red evidence (tdd.verify input)

The tests were written before the code they pin, wave by wave:

- **T005, encoder tests before the adapter existed.** `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/...csproj -c Release -p:Platform=x64` exited **1** with **8 × CS0246** `The type or namespace name 'Service_WorkflowScreenshotVideoEncoder' could not be found`.
- **T009/T010, canvas tests before the helper existed.** The same build exited **1** with **CS0103** `The name 'Helper_WorkflowScreenshotVideoCanvas' does not exist in the current context`; after the helper landed the four pipeline assertions of T010 still failed against the pre-T012 adapter (queue of 12 written instead of 5, the caller's mutated array decoded, no padding band after the resize, 3 samples instead of 4 for the five-minute pause) — the run reported `Failed: 4, Passed: 5`.
- **T015, failure surface before T016.** `TheNextFrameAfterASinkFailure_ShouldThrowTheSinkError_AndCompleteShouldReportIt` and `TheNextFrameAfterAWriteFailure_ShouldThrowTheSinkError_AndCompleteShouldReportIt` failed with `Expected the exception message to match "*the sink refused to open*", but "No video take is open on this video encoder." does not`.

Limits kept visible: the installed `speckit.tdd.verify` command reports BLOCKED at its Phase 0 profile check (tdd extension artifacts absent, same convention as cards 014-018); the card is uncommitted so git cannot corroborate ordering; the red runs above were captured in the session log, not in a committed cycle log.
