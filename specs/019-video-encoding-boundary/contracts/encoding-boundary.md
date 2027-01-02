# Contract: Windows video encoding boundary

What other code builds against for the tutorial video encoder. Identifiers are copied exactly as they appear in the feature specification, plan and existing source.

## 1. Existing encoder contract (Core, unchanged name and members)

`IService_WorkflowScreenshotVideoEncoder` (`MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/IService_WorkflowScreenshotVideoEncoder.cs`, namespace `MTM_WinUI3_Library.Workflow_Screenshots.Core.Services`).

| Member | Signature |
| --- | --- |
| `InitializeAsync` | `ValueTask InitializeAsync(Model_WorkflowScreenshotVideoEncoderRequest request, CancellationToken cancellationToken = default)` |
| `AppendFrameAsync` | `ValueTask AppendFrameAsync(byte[] framePng, CancellationToken cancellationToken = default)` |
| `CompleteAsync` | `ValueTask<Model_WorkflowScreenshotVideoEncodeResult> CompleteAsync(CancellationToken cancellationToken = default)` |
| `AbortAsync` | `ValueTask AbortAsync()` |

Contract rules the implementation must honour:

- `InitializeAsync` opens the take's one output file; no file may exist at the final path yet.
- `AppendFrameAsync` receives one PNG frame, is called only while the session is `Recording`, and must return without waiting on the encoder (a saturated queue drops the frame and counts it).
- `CompleteAsync` finalizes the file, releases the sink, moves the staged file onto the final path only on success, and reports the encode result.
- `AbortAsync` discards an empty or failed take with no file produced, and is a no-op when `InitializeAsync` was never called for the take.

## 2. Records carried across the contract (Core)

`Model_WorkflowScreenshotVideoEncoderRequest` (existing, unchanged):

- `string OutputPath`
- `double FrameRate`

`Model_WorkflowScreenshotVideoEncodeResult` (existing positional record — additive only):

- `bool Succeeded`
- `int Width`
- `int Height`
- `double FrameRate`
- `long DurationMs`
- `string? Error`
- **new** `int DroppedFrames { get; init; }` — `init` property, default `0`
- **new** `int DuplicatedFrames { get; init; }` — `init` property, default `0`

The positional constructor and its parameter order stay exactly as listed; the two new members are additive `init` properties so existing construction sites and test fakes keep compiling.

## 3. Output file contract

- Container: `MP4`
- Video track: `H.264`, encoded by the H.264 encoder built into Windows through Media Foundation
- Frame rate: `30` frames per second (fixed, not configurable per take)
- Audio: no audio track
- Take output path: `docs/Tutorial Screenshots/{WorkflowName}/{WorkflowName}.mp4`
- Staging: the sink writes a private staged file beside the final path inside the take's own folder; the final path stays empty while recording and after any failed or aborted take, and the staged file is moved onto the final path only after a successful finalize, then removed when the take is discarded.

## 3a. Frame hand-off

- `AppendFrameAsync` copies the caller's PNG bytes into a pooled buffer on the calling thread and offers it to a bounded queue of four entries; the caller's array is never read again after it returns.
- The queue entry is a private record carrying the rented buffer and the monotonic arrival timestamp read on the calling thread, so a sample's time reflects when the frame was captured, not when the worker reached it.
- A full queue drops the frame, increments `DroppedFrames`, returns the buffer to the pool and returns at once.

## 4. Canvas and frame geometry

- The canvas is fixed for the whole take at an even width and a fixed even height, taken from the first frame and rounded up to even.
- Every later frame is fitted into that canvas with its aspect ratio preserved, centred, over a single neutral dark padding fill — never stretched or cropped.
- Input pixels are the premultiplied `Bgra8888` bytes `Helper_WorkflowScreenshotBitmap.Decode(byte[])` returns, fed to the sink as `MFVideoFormat_RGB32` at the canvas size with a top-down stride of `4 × width`.

## 5. Timestamps

- Sample timestamps are `100`-nanosecond units derived from the adapter's own active recording clock (slot index × frame period), not wall-clock seconds.
- Timestamps are strictly monotonic: no sample repeats or steps backwards even if the clock stalls or moves backwards.
- Paused intervals contribute no samples and no time; the encoded duration equals active recording time.
- Dropped frames are counted in `DroppedFrames`; frames repeated to cover a gap are counted in `DuplicatedFrames`.

## 6. Replaceable sink seam (internal to the WinUI library)

`IService_WorkflowScreenshotVideoSink` — internal interface, visible to `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` through the existing `InternalsVisibleTo`. Tests replace it with a fake to fail open, write or finalize.

| Member | Signature |
| --- | --- |
| `Open` | `Open(string stagedPath, int width, int height, int frameRate)` |
| `WriteSample` | `WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)` |
| `Finalize` | `Finalize()` |
| disposal | `IDisposable` — releases the sink writer and every native buffer and sample exactly once |

Production implementation: `Service_WorkflowScreenshotVideoMfSink` (implements the seam with `IMFSinkWriter`).
Adapter: `Service_WorkflowScreenshotVideoEncoder` (implements `IService_WorkflowScreenshotVideoEncoder`; owns the bounded queue, worker thread, clock and staging).
Helpers: `Helper_WorkflowScreenshotMediaFoundation`, `Helper_WorkflowScreenshotMediaFoundationInterop`, `Helper_WorkflowScreenshotVideoCanvas`.

## 7. Dependency-injection surface

`ServiceCollectionExtensions.AddWorkflowScreenshots` registers `IService_WorkflowScreenshotVideoEncoder` as transient, resolving a new `Service_WorkflowScreenshotVideoEncoder` per resolution with a per-take `Service_WorkflowScreenshotVideoMfSink`. The adapter is resolved only through this registration — never through a static locator — and supports sequential takes on one instance.

## 8. Failure behaviour

- A sink failure on open, write or finalize ends the take with an error: the next `AppendFrameAsync` throws `InvalidOperationException` carrying that error, and `CompleteAsync` returns `Succeeded = false` with the same text.
- No file exists at the take's final path for a failed, aborted, cancelled or disposed take.
- Every terminal path (completion, encoder failure, aborted empty take, cancellation, disposal) releases the sink writer and every native buffer and sample exactly once.

## 9. Platform boundary

- Platform-neutral Core (`MTM_WinUI3_Library.Workflow_Screenshots.Core`) MUST contain no COM, WinUI, Windows SDK or Media Foundation types.
- All Media Foundation P/Invokes and COM interface declarations live in the WinUI adapter (`MTM_WinUI3_Library.Workflow_Screenshots`).
- No third-party video or media package is added to the solution.

## 10. Verification anchors

- Check identifiers: `F02.01`, `F02.02`, `F02.03`, `F02.04`
- Build platform: `x64`
- Local gate command: `pwsh -NoProfile -File eng/verify-ci.ps1`
