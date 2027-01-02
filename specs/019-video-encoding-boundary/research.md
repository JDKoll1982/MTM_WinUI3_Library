# Research: Windows video encoding boundary

## What already exists

- `IService_WorkflowScreenshotVideoEncoder` (Core, `Services/`) declares the whole encoder contract: `InitializeAsync(Model_WorkflowScreenshotVideoEncoderRequest)`, `AppendFrameAsync(byte[] framePng)`, `CompleteAsync()` returning `Model_WorkflowScreenshotVideoEncodeResult`, `AbortAsync()`. Its XML docs already say the implementation owns the Media Foundation details.
- Serena reports exactly two references to that interface: the field and constructor of `Service_WorkflowScreenshotVideoSession` (Core, lines 17 and 39) and the nested `FakeVideoEncoder` in `Service_WorkflowScreenshotVideoSessionTests` (line 710). No production encoder exists.
- `Service_WorkflowScreenshotVideoSession` calls the encoder at line 403 (`InitializeAsync`, from `NotifyHostActionAsync`), line 503 (`AppendFrameAsync`, only while Recording), line 595 (`CompleteAsync`, from `FinalizeLockedAsync`) and `AbortAsync` in `TryAbortEncoderAsync`. A throw from initialize, append or complete ends the take as `EncoderFailed` with no file.
- The request carries only `OutputPath` and `FrameRate` (30, from `Service_WorkflowScreenshotVideoSession.FrameRate`). `Model_WorkflowScreenshotVideoEncodeResult` carries `Succeeded, Width, Height, FrameRate, DurationMs, Error` as a positional record (Core model line 103); `Model_WorkflowScreenshotVideoArmResult` already shows the additive pattern (`init` properties with defaults beside a positional record).
- The session measures active time itself with `TimeProvider.GetTimestamp()` and `GetElapsedTime()`, excludes paused intervals, and writes that figure into the manifest. It never passes a timestamp across the encoder contract.
- Core already references SkiaSharp 3.119.4 and `Helper_WorkflowScreenshotBitmap.Decode(byte[])` returns a premultiplied `Bgra8888` `SKBitmap` — the same byte order Media Foundation's `MFVideoFormat_RGB32` expects. The WinUI library references Core, so SkiaSharp flows through.
- The WinUI library (`MTM_WinUI3_Library.Workflow_Screenshots.csproj`) is `net10.0-windows10.0.22621.0`, `Platforms=x64`, `AllowUnsafeBlocks=true`, references `Microsoft.Windows.SDK.BuildTools` and `Microsoft.WindowsAppSDK` only, and has `[assembly: InternalsVisibleTo("MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests")]`. Existing Win32 interop is local `DllImport` helpers (`Helper_WorkflowScreenshotWin32`), no CsWin32.
- `ServiceCollectionExtensions.AddWorkflowScreenshots` (line 17) registers every library service; no encoder, session or sink is registered today.
- The narrative spec (`Workflow_Screenshots_Spec.md`, "Video Capture Mode") already promises MP4, H.264, 30 fps, no audio, no new third-party dependency, pause excluded and a file at `docs/Tutorial Screenshots/{WorkflowName}/{WorkflowName}.mp4`; nothing in it changes.
- Nothing in the library scans a workflow folder for `*.mp4`: the video path comes only from `Helper_WorkflowScreenshotName.GetVideoFileName`, so a staged neighbour file is invisible to the catalog, manifest store and management commands.

## Windows facts gathered from Microsoft Learn

- The sink writer is the documented way to encode a video file: `MFCreateSinkWriterFromURL` → `IMFMediaType` (output) → `IMFSinkWriter::AddStream` → `IMFMediaType` (uncompressed input) → `IMFSinkWriter::SetInputMediaType` → `IMFSinkWriter::BeginWriting` → `WriteSample` per frame → `Finalize`.
  <https://learn.microsoft.com/windows/win32/medfound/tutorial--using-the-sink-writer-to-encode-video>
- `IMFSinkWriter` vtable order (mfreadwrite.h): `AddStream`, `SetInputMediaType`, `BeginWriting`, `WriteSample`, `SendStreamTick`, `PlaceMarker`, `NotifyEndOfSegment`, `Flush`, `Finalize`, `GetServiceForStream`, `GetStatistics`.
  <https://learn.microsoft.com/windows/win32/api/mfreadwrite/nn-mfreadwrite-imfsinkwriter>
- `IMFSample` inherits `IMFAttributes`; its methods are `AddBuffer`, `RemoveAllBuffers`, `GetBufferCount`, `GetBufferByIndex`, `ConvertToContiguousBuffer`, `CopyToBuffer`, `GetTotalLength`, `SetSampleTime`, `SetSampleDuration`, `GetSampleTime`, `GetSampleDuration`, `SetSampleFlags`, `GetSampleFlags`.
  <https://learn.microsoft.com/windows/win32/api/mfobjects/nn-mfobjects-imfsample>
- `SetInputMediaType` may be given an input format different from the target: "If the formats do not match, the method attempts to load an encoder that can encode from the input format to the target format", and returns `MF_E_TOPO_CODEC_NOT_FOUND` or `MF_E_INVALIDMEDIATYPE` when it cannot.
  <https://learn.microsoft.com/windows/win32/api/mfreadwrite/nf-mfreadwrite-imfsinkwriter-setinputmediatype>
- The Microsoft H.264 encoder MFT itself accepts only `I420`, `IYUV`, `NV12`, `YUY2` and `YV12` input; the sink writer's own color converter is what makes `MFVideoFormat_RGB32` input work, exactly as the Learn tutorial does.
  <https://learn.microsoft.com/windows/win32/medfound/h-264-video-encoder>
- Sample times and durations are 100-nanosecond units; the tutorial sets `VIDEO_FRAME_DURATION = 10 * 1000 * 1000 / fps` and steps `rtStart` by it.
- `MF_MT_DEFAULT_STRIDE`: "Stride is positive for top-down images, and negative for bottom-up images."
  <https://learn.microsoft.com/windows/win32/medfound/mf-mt-default-stride-attribute>
- "An application must call [MFStartup] before using Media Foundation. Before your application quits, call MFShutdown once for every previous call to MFStartup." `MFSTARTUP_FULL` initializes the whole platform; `MFStartup` must not be called from work-queue threads or static constructors.
  <https://learn.microsoft.com/windows/win32/api/mfapi/nf-mfapi-mfstartup>
- Media Foundation recommends `CoInitializeEx` with `COINIT_MULTITHREADED`; work queues are MTA, MF components are never STA objects, and STA objects or proxies must not be handed to MF APIs.
  <https://learn.microsoft.com/windows/win32/medfound/media-foundation-and-com>
- The sink writer accepts an attribute store at creation; `MF_SINK_WRITER_DISABLE_THROTTLING` controls rate limiting, `MF_READWRITE_DISABLE_CONVERTERS` turns the automatic converters off.
  <https://learn.microsoft.com/windows/win32/medfound/sink-writer-attributes>

## Decisions

### Decision 1 — Media Foundation sink writer with the built-in H.264 encoder

Use `MFCreateSinkWriterFromURL` on the staged file with an output type of `MFMediaType_Video` / `MFVideoFormat_H264`, progressive, frame size = the take's canvas, frame rate 30/1, pixel aspect ratio 1:1, and an average bit rate scaled from the canvas area. The sink writer loads the H.264 encoder and the MP4 sink itself and writes the container.

**Rationale**: it is the documented Microsoft path for exactly this output, needs no third-party package (FR-001, FR-003), and the encoder ships with every supported Windows version (Windows 7 and later per the sink writer pages; this library's floor is Windows 10 1809).

**Alternatives considered**: `Windows.Media.Transcoding.MediaTranscoder` with `MediaStreamSource` — a WinRT layer over the same encoder, but frame pacing, per-sample timestamps and drop accounting sit behind a pull callback that would fight the bounded queue and the injectable seam; a third-party encoder such as FFmpeg — forbidden by FR-003.

### Decision 2 — `MFVideoFormat_RGB32` input at the canvas size, top-down stride

The input type is `MFVideoFormat_RGB32` at canvas size and 30/1, with `MF_MT_DEFAULT_STRIDE` set explicitly to `4 × width`. `Helper_WorkflowScreenshotBitmap.Decode` already returns `Bgra8888` pixels, which is the same memory order as `RGB32`, so one SkiaSharp draw produces the exact bytes a sample needs.

**Rationale**: the H.264 encoder MFT accepts only YUV subtypes, so RGB32 input relies on the sink writer's documented automatic converter; that keeps a managed YUV conversion out of the adapter. Setting the stride removes the row-order guess.

**Alternatives considered**: converting BGRA to NV12 in the adapter — more code and a second colour-space bug surface, kept only as the fallback if `SetInputMediaType` ever returns `MF_E_INVALIDMEDIATYPE` for RGB32; WIC for decoding — more interop for no gain over the SkiaSharp decode the library already uses.

### Decision 3 — one dedicated MTA worker thread per take owns every COM call

`InitializeAsync` starts a dedicated background thread, calls `CoInitializeEx(NULL, COINIT_MULTITHREADED)`, and opens nothing further; the sink is created, written to, finalized and released on that thread only. The capture thread never touches the sink writer, the media buffers or the samples. The thread ends with `CoUninitialize`.

**Rationale**: Media Foundation components are MTA and must not be handed STA objects or proxies; creating and using the sink writer on a single MTA thread avoids apartment marshalling and keeps every encoder call off the interface thread (FR-010).

**Alternatives considered**: encoding on the caller's thread — blocks the UI, fails FR-010; a thread-pool `Task.Run` per frame — the calling thread would differ per call and the apartment would be out of the adapter's hands; a work-queue callback — MF documents STA hazards there.

### Decision 4 — process-wide Media Foundation lifetime, per-take sink

A static helper holds a reference count: the first encoder acquisition calls `MFStartup(MF_VERSION, MFSTARTUP_FULL)`, the last release calls `MFShutdown()`. Each take creates its own sink instance through a factory and disposes it once when the take ends.

**Rationale**: Media Foundation requires one `MFShutdown` per `MFStartup`, and the spec assumes startup once per process and release when the last adapter goes. A sink per take keeps "released exactly once" local to the take and lets two takes live in one process.

**Alternatives considered**: `MFStartup` per take (matches the refcount rule but contradicts the spec assumption and pays platform start-up per recording); a static sink shared by all takes (two concurrent takes would share one writer).

### Decision 5 — bounded queue four deep, offered without waiting

`Channel.CreateBounded<QueuedFrame>(new BoundedChannelOptions(4) { FullMode = BoundedChannelFullMode.Wait })`, where `QueuedFrame` is a private record of the rented buffer and the arrival timestamp, written with `TryWrite` only. A full queue drops the frame, increments the dropped count, and returns immediately.

**Rationale**: FR-004 pins a fixed maximum depth; four frames absorb about 130 ms of encoder stall at 30 fps — roughly one long GC or encoder hiccup — while keeping at most four compressed frames in memory. `TryWrite` is what makes FR-010 and the queue-saturation scenario true without a timeout.

**Alternatives considered**: an unbounded channel — violates FR-004; `BlockingCollection` with a timeout — blocks the capture thread; a depth of one — drops on every hiccup and doubles the loss; blocking on a full queue — violates FR-010.

### Decision 6 — ownership passes with the copy, never with the caller's array

`AppendFrameAsync` rents a pooled `byte[]`, copies the PNG into it, reads the arrival timestamp from the injected `TimeProvider.GetTimestamp()` on the calling thread so a frame is stamped when it was captured rather than when the worker reached it, and offers the pair. The queue entry owns that copy until the worker has decoded it, when the worker returns it to the pool. The caller's array is never read after `AppendFrameAsync` returns, and the worker never touches a buffer that has been returned.

**Rationale**: FR-005 needs one owner at a time and the capture path is free to reuse its own array; `ArrayPool` avoids a fresh allocation per frame at 30 fps.

**Alternatives considered**: taking ownership of the caller's array — silently wrong if the caller reuses it; `new byte[]` per frame — 30 allocations per second of PNG-sized blocks.

### Decision 7 — the canvas is fixed by the first frame and never changes

`Helper_WorkflowScreenshotVideoCanvas` rounds the first frame's width and height up to the nearest even number, and that pair stays the take's canvas. Every frame is drawn into it at the largest aspect-preserving rectangle that fits, centred, over a single neutral dark fill; a frame is never stretched or cropped, and a resized window simply leaves different padding.

**Rationale**: FR-006 and SC-004 want one even canvas for 100 per cent of samples with the content's aspect within one pixel.

**Alternatives considered**: changing the input media type when the window resizes — the H.264 encoder only accepts dynamic format changes it supports, and FR-006 forbids a changing canvas; stretching to the canvas — forbidden.

### Decision 8 — sample times are slot indexes on the adapter's active clock

The adapter keeps its own monotonic active clock from an injected `TimeProvider` (`GetTimestamp`/`GetElapsedTime`, the mechanism the session already uses). The first frame is slot 0. For each later frame the silence since the previous one is credited at most two frame periods (about 67 milliseconds at 30 fps), added to the active clock, and converted to a slot index; a slot index that would repeat or step back is moved to the previous plus one. Slots skipped between two frames are filled with copies of the previous frame and counted as duplicated. The reported duration is the slot count times the frame period.

**Rationale**: the encoder contract carries no timestamps and this card does not touch the session, so the adapter derives active time from what it can see — frames. Crediting a long silence at most two frame periods means a pause adds at most about 33 ms of duplicates instead of stretching the file, which keeps SC-002 (60 s of active time across two pauses within half a second) even with two pauses; a gap caused by dropped frames is filled with duplicates so the timeline stays continuous; a stalled or backwards clock still yields strictly increasing stamps.

**Alternatives considered**: counting one sample per appended frame and ignoring the clock — a slow machine's video then plays faster than it was recorded; crediting the whole gap — a five-minute pause becomes five minutes of frozen frames and breaks FR-008; adding an additive pause/resume signal to the encoder contract and calling it from the session — the most exact option, but it changes F01 Core code that this card's scope keeps untouched.

**Ceiling to watch**: a capture stall longer than two frame periods compresses that stall out of the timeline rather than duplicating it, so a take recorded while the capture path is slower than 15 fps will finish shorter than its active time. The recorded counts still tell the truth. If a later card needs millisecond-exact pause exclusion, the additive pause/resume signal named above is the change.

### Decision 9 — the seam is one internal sink interface

`IService_WorkflowScreenshotVideoSink` is internal to the WinUI library and declares `Open(string stagedPath, int width, int height, int frameRate)`, `WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)` and `Finalize()`, plus disposal. `Service_WorkflowScreenshotVideoMfSink` implements it with `IMFSinkWriter`; tests pass a fake that throws on open, on write or on finalize and records the timestamps and sizes it was given.

**Rationale**: FR-013 and F02.04 need failure injection without a real encoder; the library already grants `InternalsVisibleTo` to the WinUI test project, so the seam stays off the public surface.

**Alternatives considered**: a public seam — adds host-facing contract surface nothing outside the library needs; injecting `IMFSinkWriter` itself — the test would have to fake COM, which is the thing the seam avoids.

### Decision 10 — failures surface through the existing contract channels

A failure on the worker (a decode error, or the sink refusing to open) is stored on the take. The next `AppendFrameAsync` throws an `InvalidOperationException` carrying that error, and `CompleteAsync` returns `Succeeded = false` with the same text; the staged file is deleted and nothing is left at the final path. A write failure during recording follows the same path. `AbortAsync` on a take that never opened is a no-op.

**Rationale**: `AppendFrameAsync` returns no result, so a throw is the only channel, and the session already turns a throw from append or complete into `EncoderFailed` and an incomplete take (session lines 503–511 and 595–607).

**Alternatives considered**: reporting through the encode result only — a write failure mid-take would then stay hidden until stop and the capture would keep pushing frames into a broken sink.

### Decision 11 — staged name, then one rename at finalize

The sink writes `{WorkflowName}.{guid}.partial` beside the final path, in the take's own folder. `CompleteAsync` calls `Finalize()`, releases the sink, then `File.Move(staged, outputPath, overwrite: true)`. Failure or abort deletes the staged file.

**Rationale**: FR-012 wants the final path empty while recording and after a failed or aborted take; a same-directory move is a rename on one volume; nothing in the library scans for `*.mp4` or `*.partial`, so the staged file stays private.

**Alternatives considered**: writing directly to the final path and deleting on failure — a crash leaves a truncated MP4 that looks like a finished tutorial; `%TEMP%` staging — a cross-volume copy at finalize and a privacy leak outside the host's repo root (constitution IV).

### Decision 12 — interop is `[GeneratedComInterface]` and `[LibraryImport]` in the adapter

COM interfaces (`IMFSinkWriter`, `IMFAttributes`, `IMFMediaType`, `IMFSample`, `IMFMediaBuffer`) are declared as `partial` interfaces with `[GeneratedComInterface]` in documented vtable order, and the flat functions (`MFCreateSinkWriterFromURL`, `MFCreateMediaType`, `MFCreateAttributes`, `MFCreateMemoryBuffer`, `MFCreateSample`, `MFCopyImage`, `MFStartup`, `MFShutdown`, `CoInitializeEx`, `CoUninitialize`) are `[LibraryImport]` entries in `Helper_WorkflowScreenshotMediaFoundation`.

**Rationale**: both are built into .NET 10 and `AllowUnsafeBlocks` is already set, so no package is added and no COM RCW attribute plumbing is needed.

**Alternatives considered**: CsWin32 — a new package (FR-003's spirit, and the codebase has none); hand-written function-pointer vtables — more unsafe code for the same result.

### Decision 13 — the encoder is transient, the sink is per take

`AddWorkflowScreenshots` registers `IService_WorkflowScreenshotVideoEncoder` as transient through a factory that passes `() => new Service_WorkflowScreenshotVideoMfSink()`. The adapter supports sequential takes on one instance by returning to `Idle`, and holds no state across takes.

**Rationale**: the session injects one encoder and reuses it for every take it runs, so one instance must handle sequential takes; transient keeps two sessions in one process from sharing a writer, which the edge case names.

**Alternatives considered**: singleton — two hosts in one process would contend; scoped — the library has no scope concept and the host resolves from the root provider.

### Decision 14 — dropped and duplicated counts are additive `init` properties

`Model_WorkflowScreenshotVideoEncodeResult` gains `DroppedFrames` and `DuplicatedFrames` as `init` properties with `int` defaults, beside the untouched positional parameters.

**Rationale**: FR-009 needs both counts reported on completion; an additive property keeps the existing positional constructor, the session's construction at line 596 and the existing test fake compiling, and it follows the pattern `Model_WorkflowScreenshotVideoArmResult` already uses for `ErrorCode`, `CleanupNotice` and `LeftoverPath`.

**Alternatives considered**: extending the positional parameter list — a breaking change to every construction site for no gain.

## Open points carried into the task list

- The real-encoder check (SC-001) is a separate mandatory gate: no test here may claim a recorded file plays or that the sink writer accepted `RGB32` input on this machine. If `SetInputMediaType` refuses RGB32, Decision 2's fallback is a BGRA to NV12 conversion in the adapter.
- Bit rate is chosen from the canvas area in the plan (see `contracts/encoding-boundary.md`); nothing in the spec pins a figure, so it is not a contract value.
