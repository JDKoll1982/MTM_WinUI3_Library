# Feature Specification: Settled-frame capture policy in Core

## What changes

Automatic UI-change capture gets a deterministic rule for when a screen has stopped moving: consecutive frames are compared over the whole frame, and a run settles only after five matching frames within 10 seconds and 20 attempts. This gives the next capture-integration card a small, testable Core contract so a blinking caret no longer saves an unstable frame and a never-settling screen still yields its last valid frame with a warning.

## User Scenarios & Testing

### User Story 1 - A stable screen is recognised by a tiny, fixed tolerance (Priority: P1)

An operator opens a dialog and stops interacting. Automatic capture keeps sampling the window; a blinking text caret changes a handful of pixels, so consecutive frames are compared over the whole frame and a change of at most 0.05 percent still counts as a match.

**Why this priority**: the tolerance is the heart of "settled": too strict and a caret prevents saving forever, too loose and live-looking screens save mid-animation.

**Independent Test**: build deterministic synthetic frames of known size, compare consecutive frames through the policy's comparator, and assert the boundary values pass and fail exactly.

**Acceptance Scenarios**:

1. **Given** two identical frames, **When** the comparator measures the change, **Then** the changed percent is 0.
2. **Given** two frames where exactly 0.05 percent of all pixels changed, **When** the comparator measures the change, **Then** the changed percent is at or below 0.05 and the policy treats the frame as matching.
3. **Given** two frames where slightly more than 0.05 percent of pixels changed (for example 51 changed pixels out of 100000), **When** the policy compares them, **Then** the frame is a difference and the run restarts at one.
4. **Given** an operator setting for the saved-frame minimum change of 1.5 percent, **When** the policy settles on a frame that changed only 0.02 percent, **Then** the settling decision is unchanged because the stability tolerance is separate from the saved-frame threshold.

### User Story 2 - Five consecutive frames settle the run (Priority: P1)

The first captured frame starts a run of one. Each following frame that matches the previous one adds one to the run, and the fifth consecutive frame settles the run. A changed frame or a resized window restarts the run at one.

**Why this priority**: the count defines when a capture may be saved; the spec pins first frame plus four matching comparisons and a reset on difference or resize.

**Independent Test**: feed sequences of identical frames with one injected difference and one injected resize, and assert the number of frames consumed before settling.

**Acceptance Scenarios**:

1. **Given** five identical frames, **When** they are observed in order, **Then** the run is not settled after four frames and settles on the fifth.
2. **Given** a sequence where the third frame differs, **When** the run continues with matching frames, **Then** the run resets to one at the changed frame and settles on the seventh frame.
3. **Given** a frame whose dimensions differ from the previous frame, **When** it is observed, **Then** the run resets to one rather than matching.
4. **Given** a run in progress, **When** it is inspected, **Then** only the needed state is kept: attempt count, run length, start time, the previous frame and the single latest valid candidate; no intermediate frame is serialized or written anywhere.

### User Story 3 - Runs stop on the first limit and keep a valid candidate (Priority: P1)

A run stops at the earliest of five matching frames, 20 captured attempts, or 10 seconds from the activity start. On timeout the last valid frame is returned with a warning; when no valid frame was ever captured the result says so explicitly.

**Why this priority**: the limits bound the wait an operator sees and define what is saved when a screen never settles.

**Independent Test**: drive runs at 100, 700 and 5000 ms delays through fake time with never-matching and capped sequences, and assert the stop frame, elapsed time, warning flag and candidate.

**Acceptance Scenarios**:

1. **Given** a 100 ms delay and frames that never match, **When** 20 attempts are captured, **Then** the run times out at 20 frames and 2000 ms with a warning.
2. **Given** a 700 ms delay and frames that never match, **When** the next attempt would fall after the 10-second limit, **Then** the run times out at 14 frames and reports 10000 ms with a warning.
3. **Given** a 5000 ms delay, **When** the second frame does not complete five matches and the next attempt would pass the limit, **Then** the run times out at 2 frames and 10000 ms with a warning.
4. **Given** a 2000 ms delay and matching frames, **When** the fifth match completes exactly at the 10-second limit, **Then** the run settles at 5 frames and 10000 ms without a warning.
5. **Given** frames captured earlier in the run but only invalid or empty captures later, **When** the run times out, **Then** the last valid frame is the candidate.
6. **Given** no valid frame was captured at all, **When** the run times out, **Then** the result reports that there is no candidate and nothing is saved.

### User Story 4 - Independent windows, cancellation and late callbacks behave predictably (Priority: P2)

Two app windows settle independently. New activity for one window restarts only that window's run; an older run's late result is ignored without touching the new run; simultaneous limits on different windows are evaluated separately.

**Why this priority**: the policy is shared state keyed by window, and the capture loop integrates it in the next card.

**Independent Test**: begin runs for two windows, interleave observations and clock advances, restart one, deliver callbacks carrying an old generation, and assert each outcome.

**Acceptance Scenarios**:

1. **Given** runs for two windows with different delays, **When** one window settles, **Then** the other window's run state is untouched.
2. **Given** a running window, **When** the run is restarted for that window, **Then** the previous run's next callback is reported as superseded and changes nothing.
3. **Given** a window has already settled or timed out, **When** a late callback arrives for that run, **Then** it is reported as superseded.
4. **Given** two windows both reaching a limit at the same instant, **When** both are observed, **Then** each reports its own timeout independently.

## Edge Cases

- Frames with different dimensions (a resize) cannot be compared pixel-for-pixel and reset the run to one.
- Frames that are empty or not an image are invalid: they never become a candidate and reset the run.
- A fifth match completed exactly at the 10-second limit wins over the timeout.
- A sample scheduled strictly after the limit does not run; the run times out at the limit value of 10000 ms.
- The 20-attempt limit can end a run before the time limit when the delay is short (for example 100 ms and 2000 ms).
- Very long delays (5000 ms) allow only two samples inside the limit.
- Delays outside the configured range (100 to 5000 ms) are clamped.
- Only the latest valid frame is held in memory; no candidate is serialized into any stored file.

## Requirements › Functional Requirements

- **FR-001**: Consecutive frames MUST be compared over every pixel of the full frame by dividing changed pixels by all pixels; a changed percent at or below 0.05 (inclusive) matches, anything above 0.05 is a difference.
- **FR-002**: The stability comparison MUST be separate from the existing saved-frame threshold and the existing sampled image diff; the tolerance MUST be a fixed 0.05 percent, independent of operator settings.
- **FR-003**: A run MUST count the first valid frame as one and settle when five consecutive frames match (the first plus four matching comparisons); a difference, a resize or an invalid frame MUST reset the run to one.
- **FR-004**: A run MUST stop at the first of five matching frames (settled), 20 captured attempts, or 10 seconds measured from the activity start; a fifth match completed exactly at the limit settles, and a sample that would fall after the limit does not run so the run times out at the limit value.
- **FR-005**: On timeout the policy MUST yield the last valid captured candidate with a warning; with zero valid candidates it MUST report that explicitly so no frame is saved.
- **FR-006**: The policy MUST keep only the state it needs and MUST never serialize a candidate frame or write one to disk as part of the policy.
- **FR-007**: The policy MUST keep independent runs per window, restart or cancel a run per window, and report a callback from a superseded or finished run as superseded without changing state.
- **FR-008**: Timing MUST come from an injected time provider so tests use fake time at the actual settle delay (100, 700 and 5000 ms covered), and delays MUST be clamped to the configured range 100 to 5000 ms.
- **FR-009**: Every boundary vector of `tools/check-vectors.py` (fixture rows `five`, `equality`, `break`, `count`, `deadline`, `long-delay`, `tie`) MUST be reproduced as xUnit tests against the policy.
- **FR-010**: The change MUST be additive and Core-only: existing capture behaviour, the existing image diff, the window tracker and all manifest and sidecar formats stay unchanged.

## Key Entities

- **Settling run** (new): per-window state holding the activity start time, the settle delay, the attempt count, the run length, the previous frame and the single latest valid candidate frame in memory.
- **Settle decision** (new): the outcome (continue, settled, timed out, superseded), the candidate frame when one exists, the frame count, the elapsed time, the delay before the next sample, and the timeout warning flag.
- **Settled-frame comparison** (new): the full-frame changed percent between two consecutive frames, or no comparison when the frames have different dimensions or cannot be decoded.
- **Image diff and window tracker** (existing): unchanged; the saved-frame threshold stays the existing separate filter.

## Success Criteria › Measurable Outcomes

- **SC-001**: Five identical frames at a 700 ms delay settle on frame 5 at 3500 ms.
- **SC-002**: A 0.05 percent frame change is a match and a slightly larger change is a difference.
- **SC-003**: The 100 ms never-matching run stops at 20 frames and 2000 ms with a warning; the 700 ms never-matching run stops at 14 frames and 10000 ms with a warning; the 5000 ms run stops at 2 frames and 10000 ms with a warning; the 2000 ms tie settles at 5 frames and 10000 ms without a warning.
- **SC-004**: All seven reference vectors pass in xUnit, together with tests for independent windows, cancellation, late callbacks, simultaneous limits and zero valid candidates.
- **SC-005**: The full Screenshots test suite passes and the Release x64 build reports zero warnings.

## Non-goals

- Wiring the policy into the automatic UI-change capture loop or changing capture behaviour; that is the next integration card.
- Changing the existing image diff, the window tracker, the saved-frame minimum-change filter or any settings value.
- Popup compositing, semantic logging or any UI or window change.
- Persisting candidates or writing timeout warnings into the interaction log in this card.

## Rules for this change

- Core stays platform-neutral: no WinUI, Windows App SDK or windowing types beyond window handle values used as keys.
- Additive public surface only; existing services and tests keep their behaviour.
- No new third-party package; tests use xUnit with FluentAssertions and the pinned SkiaSharp already referenced by the test project.
- Use the injected time provider and synthetic frames; no sleeps or real clocks in tests.
- CI stays local through the repository verification script; no commit or push.

## Verification plan

1. Run the new settled-frame policy tests and the comparator tests with fake time and synthetic frames.
2. Run `python -B MTM_DeepSeek/tools/check-vectors.py` and the ported xUnit boundary vectors.
3. Run the full Screenshots test project and the Release x64 build.
4. Run the local verification script through the card closeout.

## Assumptions

- A "changed pixel" keeps the existing per-channel threshold of 24 used by the repository's image diff, but over every pixel with no sampling.
- The activity start is the moment a run begins; samples occur at whole multiples of the settle delay after it.
- The elapsed time reported for a settled or attempt-limited run is the time of its stopping frame; for a deadline timeout it is the 10000 ms limit.
- An empty or undecodable frame is an invalid attempt: it counts toward the 20 attempts, resets the run, and does not replace the last valid candidate.
- Delays are clamped to the existing 100 to 5000 ms range before use.

## Exact values to keep

- Tolerance `0.05` percent, inclusive
- Consecutive matching frames `five` (first frame plus four matching comparisons)
- Limits `10 seconds` and `20 captures`
- Delays `100`, `700`, `5000` and `2000` ms
- Vector ids `five`, `equality`, `break`, `count`, `deadline`, `long-delay`, `tie`
- Check IDs `E01.01`, `E01.02`, `E01.03`, `E01.04`
- Gate line `MTM-CONSTITUTION: PASS`
