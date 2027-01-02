# Data model: Windows video encoding boundary

The encoder adapter turns the records the video session already exchanges into one encoded MP4 take. This document
records the unchanged request, the additively reshaped encode result, and the new in-memory records the adapter owns
while a take is open: frame buffers, the bounded queue, the canvas, the sink seam and the staged file.

## Existing encoder records

### `Model_WorkflowScreenshotVideoEncoderRequest` (unchanged)

| Field | Type | Notes |
| --- | --- | --- |
| `OutputPath` | `string` | Final MP4 path, `docs/Tutorial Screenshots/{WorkflowName}/{WorkflowName}.mp4`. |
| `FrameRate` | `double` | Always `30`; the adapter fixes the video stream to 30/1 regardless of the value passed. |

### `Model_WorkflowScreenshotVideoEncodeResult` (additive)

The positional record keeps every existing parameter and gains two `init` properties with defaults, so existing
construction sites and the session's existing fake stay valid (FR-009, Decision 14).

| Member | Type | Default | Meaning |
| --- | --- | --- | --- |
| `Succeeded` | `bool` | positional | `true` only when the staged file was finalized and moved to `OutputPath`. |
| `Width`, `Height` | `int` | positional | The take's canvas size in pixels; both even (FR-006). |
| `FrameRate` | `double` | positional | `30`. |
| `DurationMs` | `long` | positional | Encoded duration from the adapter's own active clock, excluding pauses (FR-008). |
| `Error` | `string?` | positional | Error text when `Succeeded` is `false`; otherwise `null`. |
| `DroppedFrames` | `int` | `0` | Frames offered while the queue was full and returned to the pool (FR-009). |
| `DuplicatedFrames` | `int` | `0` | Extra samples written to cover skipped slots (FR-009). |

Validation rules:

- When `Succeeded` is `true`, `OutputPath` exists and `Error` is `null`.
- When `Succeeded` is `false`, no file exists at `OutputPath` and `Error` is non-empty (FR-012).
- `DroppedFrames` and `DuplicatedFrames` are non-negative and are reported on both success and failure.
- For any take, `frames appended == samples encoded + DroppedFrames`, and duplicated samples are counted separately
  (SC-007).

## New records in the Windows adapter

### Encoded frame buffer

One captured frame handed across the queue, owned by exactly one side at a time (FR-005, Decision 6).

| Field | Type | Notes |
| --- | --- | --- |
| `bytes` | pooled `byte[]` | Copy of the caller's PNG, rented from `ArrayPool<byte>.Shared`; length is the source frame's byte count. |
| `arrival` | `long` | Monotonic `TimeProvider` timestamp read on the calling thread when the frame is accepted, so the sample's time reflects capture, not worker backlog. |

Ownership rules:

- `AppendFrameAsync` rents and copies on the calling thread; the caller's array is never read after the call returns.
- The queue entry owns the copy until the worker has decoded it; the worker then returns the buffer to the pool.
- A full queue drops the copy, counts it and returns it on the calling thread; the worker never sees it.
- A returned buffer is never read again by the encoder worker.

### Frame queue

The bounded producer/encoder hand-off (FR-004, Decision 5).

| Property | Value | Rule |
| --- | --- | --- |
| Capacity | `4` frames | Fixed maximum depth; never grows. |
| Full behaviour | drop, never wait | `TryWrite` only; a saturated queue degrades by dropping (FR-010). |
| Entry | one encoded frame buffer | One owner per entry at any moment (FR-005). |
| Producer side | capture thread | Returns without waiting on the encoder. |
| Consumer side | single dedicated MTA worker thread | The only thread that opens, writes, finalizes or releases the sink. |

Validation rules:

- Queue depth never exceeds `4` while the encoder is held artificially slow (SC-003).
- No frame hand-off blocks the capturing thread for more than 100 ms (SC-003).
- Two takes in one process own separate queues and separate sinks (edge case).

### Canvas

The fixed pixel frame every written sample is composed into (FR-006, Decision 7).

| Property | Rule |
| --- | --- |
| `width`, `height` | Fixed for the whole take; both rounded up from the first frame to the nearest even number (for example 1281 × 801 becomes 1282 × 802). |
| Source rectangle | Largest aspect-preserving rectangle that fits inside the canvas, centred; never stretched or cropped. |
| Padding | A single neutral dark fill around the source rectangle. |
| Pixel format | Premultiplied `Bgra8888` from `Helper_WorkflowScreenshotBitmap.Decode`, matching `MFVideoFormat_RGB32` with top-down stride `4 × width` (Decision 2). |
| Translucent source | Alpha is compounded over the neutral fill before the sample is written. |

Validation rules:

- The canvas is set once by the first frame of a take and never changes on a resize (FR-006, SC-004).
- Every written sample has the same even canvas size (100 per cent of samples, SC-004).
- Source content keeps its aspect ratio within one pixel after a resize (SC-004).
- A resize to an odd width or height, or between two frames, only changes the fitted rectangle and padding.

### Sample timing record

Carried by each written sample rather than by the encoder request (Decision 8).

| Field | Type | Rule |
| --- | --- | --- |
| `slot` | `long` | Index on the adapter's active clock: first frame is `0`; the silence since the previous frame is credited at most two frame periods; a repeat or backward value moves to `previous + 1`. |
| `timestamp100Ns` | `long` | `slot × frame period` in 100-nanosecond units (frame period is `10 000 000 / 30`). |
| `duration100Ns` | `long` | One frame period. |
| `duplicates` | `int` | Skipped slots between the previous frame and this one; filled with copies of the previous frame and added to `DuplicatedFrames`. |

Validation rules:

- Timestamps are strictly increasing for every sample written (FR-007).
- A stalled, jumping or backwards clock moves the sample exactly one slot forward (FR-007).
- A paused interval contributes no samples and no time; encoded duration equals active recording time within half a second
  (FR-008, SC-002).
- A gap is filled with duplicated samples and reported as `DuplicatedFrames` (FR-009).

### Sink seam — `IService_WorkflowScreenshotVideoSink` (internal)

The replaceable boundary around the operating system's video sink (FR-013, Decision 9).

| Member | Contract |
| --- | --- |
| `Open(string stagedPath, int width, int height, int frameRate)` | Creates the sink writer on the staged path at the canvas size and 30/1; throws when the sink refuses to open. |
| `WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)` | Writes one top-down RGB32 sample; throws when the sink refuses the write. |
| `Finalize()` | Flushes and closes the container on the staged path; throws when the sink fails to finalize. |
| `Dispose()` | Releases the sink writer and every native buffer and sample it held exactly once. |

Validation rules:

- The seam is internal and reached only through `InternalsVisibleTo` for the WinUI test project.
- `Service_WorkflowScreenshotVideoMfSink` is the Windows implementation; a fake counts calls and fails open, write or
  finalize on demand.
- A test can inject failure on open, write and finalize without a Media Foundation encoder present (FR-015).
- The seam declares no COM, WinUI or Media Foundation type on the platform-neutral side (FR-002).

### Staged file

The private output the sink writes before the finalize rename (FR-012, Decision 11).

| Property | Rule |
| --- | --- |
| Name | `{WorkflowName}.{guid}.partial`, in the take's own workflow folder beside the final path. |
| While recording | The final `OutputPath` does not exist. |
| On successful finalize | The sink is finalized and released, then the staged file is moved onto `OutputPath` with overwrite. |
| On failure, abort, cancellation or disposal | The staged file is deleted and nothing is left at `OutputPath`. |
| Visibility | No library scan resolves `*.partial`, so the staged file stays private to the take. |

## Adapter state transitions

The adapter instance is transient per session but handles sequential takes on one instance (Decision 13).

| State | Meaning | Native allocation |
| --- | --- | --- |
| `Idle` | No take is open. | None. |
| `Ready` | `InitializeAsync` started the MTA worker; the sink is not open and no canvas is fixed. | Worker thread only. |
| `Writing` | The first frame fixed the canvas and the sink is open on the staged file; the queue is draining. | Sink writer, samples, buffers. |
| `Failed` | A sink call or a decode failed; the error waits to be reported by `CompleteAsync`. | Released on the next call. |
| `Disposed` | The adapter was disposed; no further take can open. | None. |

Allowed transitions:

| From | To | Trigger |
| --- | --- | --- |
| `Idle` | `Ready` | `InitializeAsync(Model_WorkflowScreenshotVideoEncoderRequest)`. |
| `Ready` | `Writing` | First frame decoded; canvas fixed and sink opened on the staged path. |
| `Ready` | `Failed` | First frame cannot be decoded, or the sink refuses to open. |
| `Writing` | `Failed` | Sink throws on write or on finalize. |
| `Writing` | `Idle` | `CompleteAsync` finalizes the staged file and moves it to `OutputPath`. |
| `Ready` | `Idle` | `CompleteAsync` with no frames, or `AbortAsync`. |
| `Failed` | `Idle` | `CompleteAsync` reports the error and releases everything, or `AbortAsync`. |
| Any state | `Disposed` | `DisposeAsync`, once. |

Field rules across states:

- `Failed` stores the error text; the next `AppendFrameAsync` throws `InvalidOperationException` carrying it, and
  `CompleteAsync` returns `Succeeded = false` with the same text (Decision 10).
- `AbortAsync` in `Idle` and `AbortAsync` on a take whose sink never opened are no-ops (FR-011).
- Every terminal path — completion, encoder failure, aborted empty take, cancellation and disposal — releases the sink,
  every media buffer and every sample exactly once (FR-011).
- Disposal during an in-flight write returns only after the sink was released and the worker stopped (FR-015).
- A take that never recorded a frame leaves no staged file and no file at `OutputPath`.

## Relationships

- One video take (existing, untouched) produces one `Model_WorkflowScreenshotVideoEncoderRequest` and receives one
  `Model_WorkflowScreenshotVideoEncodeResult`.
- One adapter take owns one worker thread, one sink instance, one queue, one staged file and at most one canvas.
- The queue holds at most four encoded frame buffers; each buffer moves producer → queue → worker → pool exactly once.
- The sink seam is the only path from the adapter to Windows; the canvas and timing record are the only inputs the sink
  receives per sample.
- `DroppedFrames` counts buffers dropped at the queue; `DuplicatedFrames` counts samples the worker wrote for skipped
  slots; appended frames equal encoded samples plus dropped frames (SC-007).

## See Also

- [spec.md](spec.md) — requirements FR-001 to FR-015 and scenarios.
- [plan.md](plan.md) — adapter, sink seam, helpers, test projects and state diagram.
- [research.md](research.md) — Decisions 1 to 14 behind these records.
