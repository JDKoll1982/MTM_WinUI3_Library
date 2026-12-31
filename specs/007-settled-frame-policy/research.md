# Research: Settled-frame capture policy in Core

## Decision: a new full-frame comparator instead of the existing sampled image diff

**Rationale**: the existing `Service_WorkflowScreenshotImageDiff` samples one pixel in sixteen (`SampleStride = 4`) and returns `100` for empty input, a size mismatch or undecodable bytes. The settled-frame rule needs every pixel of the full frame (`changed pixels divided by all pixels`) and needs to tell "not comparable" (resize or invalid frame) apart from "everything changed". A new `Service_WorkflowScreenshotSettledFrameComparer` scans every pixel with the same per-channel predicate the existing diff uses (a pixel changed when any of R, G, B or A differs by strictly more than 24), divides changed pixels by all pixels and returns `null` when the frames cannot be compared. The existing diff and the saved-frame threshold stay untouched.

**Alternatives considered**: reusing `ComputeChangedPercent` (sampled, wrong metric; a resize would look like a 100 percent difference instead of resetting the run); widening the existing interface (breaks implementers); computing on raw bytes (PNG is compressed; the existing helper already decodes with SkiaSharp).

## Decision: one policy object holding per-window runs with generation tokens

**Rationale**: the capture loop is per window, and the next card needs to start, restart and cancel a run per window while callbacks from a cancelled run may still arrive. `Begin(window, delayMs)` clamps the delay to 100 to 5000 ms, records the activity start from the injected `TimeProvider.GetUtcNow()` and returns a monotonically increasing generation token. `Observe(window, generation, frame)` answers `Superseded` for an unknown window, a restarted generation or a finished run without touching state. `Restart` is `Begin`, `Cancel` and `Forget` drop the run. A lock guards the run dictionary because timer callbacks and UI activity can arrive on different threads.

**Alternatives considered**: a per-window session object handed to the caller (a caller could keep using an object after a restart); static state (untestable in parallel and no per-instance injection); storing runs in the existing window tracker (mixes the saved-frame filter with the stability policy and breaks FR-002/FR-010).

## Decision: counts and limits follow the reference timing model

**Rationale**: `MTM_DeepSeek/tools/check-vectors.py` and `fixtures/settling.json` define the accepted boundary behaviour and the spec's interpretation note agrees with it: samples occur at whole multiples of the settle delay from the activity start; the first valid frame starts a run of one; each comparison at or below 0.05 percent increments the run; a difference, a resize, an invalid frame or the start of the run sets it to one; a run settles when it reaches five; otherwise it stops when 20 attempts have been captured or when the next sample would fall after 10 seconds. A fifth match completed exactly at the limit settles without a warning. A deadline timeout reports 10000 ms; an attempt-limit timeout reports the clock time of that frame (for 100 ms that is 2000 ms at 20 attempts).

**Alternatives considered**: counting only matching comparisons (off by one against the reference); treating the first frame as an attempt without counting it in the run (the reference seeds the run with it); timing the deadline from the first sample instead of the activity (shifts every boundary vector).

## Decision: injected `TimeProvider` and the existing fake time test double

**Rationale**: Microsoft Learn documents `System.TimeProvider` as the .NET time abstraction and `FakeTimeProvider` in `Microsoft.Extensions.TimeProvider.Testing` for tests. This repository already has an internal `TestTimeProvider : TimeProvider` that overrides `GetUtcNow()` and advances manually, and the test project already references no extra package. The policy therefore depends on `TimeProvider` only and reads `GetUtcNow()`. Adding the Microsoft testing package would breach the no-new-package rule for no gain.

**Alternatives considered**: `Stopwatch` or `Environment.TickCount64` (not fake-able without a seam); a custom clock interface (extra public surface for the same behaviour).

## Decision: invalid frames are explicit attempts

**Rationale**: the spec requires zero valid candidates to be handled explicitly. An empty, null or undecodable frame is an invalid attempt: it counts toward the 20 attempts, resets the run (clears the previous frame so the next valid frame starts at one) and never replaces the last valid candidate. A timeout with no valid candidate returns a decision whose candidate is null and whose warning is set, so the caller saves nothing.

**Alternatives considered**: ignoring invalid frames (a failing capture would never reach the limit); letting an invalid frame become the candidate (unwritable file).

## Decision: transient decision model without serialization

**Rationale**: "Never serialize candidates" makes the decision and outcome types transient: they live in `Models` with the repository prefix but carry no JSON attributes and appear in no manifest or sidecar. The decision holds a reference to the single latest candidate frame plus counters and timing, never a collection of frames.

**Alternatives considered**: adding the candidate to the manifest (persists transient frames and changes a stored format); returning a tuple (no XML docs, no named outcome).

## Decision: delay clamped inside the policy

**Rationale**: settings already normalise the settle delay to 100 to 5000 ms, but the policy is a public Core surface and must behave for any input; it clamps the delay to the pinned range before computing the cadence.

**Alternatives considered**: throwing on out-of-range input (the settings layer already clamps; refusing is unhelpful inside a capture callback).
