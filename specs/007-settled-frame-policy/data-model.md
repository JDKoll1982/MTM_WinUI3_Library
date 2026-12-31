# Data model: Settled-frame capture policy

## New types

### Enum_WorkflowScreenshotSettleOutcome

In-memory outcome of one observation; never serialized.

| Value | Meaning |
| --- | --- |
| `Continue` | The run is still active; wait the returned delay and sample again. |
| `Settled` | Five consecutive frames matched; the candidate is the settled frame. |
| `TimedOut` | Twenty attempts or the 10-second limit ended the run; the last valid candidate is returned with a warning. |
| `Superseded` | The callback belongs to a restarted, cancelled or finished run and changed nothing. |

### Model_WorkflowScreenshotSettleDecision

Transient result of `Observe`; never serialized.

| Field | Type | Rule |
| --- | --- | --- |
| `outcome` | `Enum_WorkflowScreenshotSettleOutcome` | Always set. |
| `candidate` | byte array, nullable | The single latest valid frame; null when no valid frame was ever captured or the outcome is `Superseded`. |
| `frameCount` | integer | Attempts counted in this run so far, including the observed one; at most 20. |
| `elapsed` | TimeSpan | Time from the activity start to the stopping frame; for a deadline timeout it is `10000` ms. |
| `nextDelay` | TimeSpan | The clamped settle delay to wait before the next sample when the outcome is `Continue`; zero otherwise. |
| `warning` | boolean | True only for `TimedOut`. |
| `hasCandidate` | computed | True when `candidate` is present and non-empty. |

## Internal settling run state (per window handle)

| Field | Type | Rule |
| --- | --- | --- |
| `generation` | long | Monotonic token returned by `Begin`; an observation with another token is superseded. |
| `startedAt` | DateTimeOffset | Activity start from the injected time provider. |
| `delay` | TimeSpan | Settle delay clamped to 100 to 5000 ms. |
| `frameCount` | integer | Attempts observed in this run, 0 to 20. |
| `streak` | integer | Frames in the current matching run, 0 to 5. |
| `previous` | byte array, nullable | The last valid frame used for the next comparison; cleared by an invalid frame. |
| `candidate` | byte array, nullable | The single latest valid frame; kept across invalid frames and resets. |

Only these fields are held. No collection of frames exists and no state is written anywhere.

## Policy constants

| Constant | Value | Rule |
| --- | --- | --- |
| `TolerancePercent` | `0.05` | A changed percent at or below it is a match (inclusive). |
| `RequiredMatchingFrames` | `5` | First frame counts as one; four matching comparisons make five. |
| `MaxAttempts` | `20` | The attempt limit. |
| `TimeLimit` | `10 seconds` | The deadline from the activity start. |
| `MinimumDelayMs` / `MaximumDelayMs` | `100` / `5000` | Clamp applied by `Begin`. |
| channel delta threshold | `24` | Carried from the existing diff; a pixel changed when any of R, G, B or A differs by more than it. |

## Comparison result

`CompareChangedPercent(previousPng, currentPng)` returns the changed percent (0 to 100) over every pixel of the full frame, or `null` when the frames differ in size or cannot be decoded. The policy treats `null` as a reset to one, not as a match and not as 100 percent.

## Observation rules

1. Read `elapsed = now - startedAt` from the injected time provider.
2. Count `frameCount = frameCount + 1`.
3. If the frame is null or empty: `streak = 0`, `previous = null`; the candidate is unchanged.
   Otherwise: if `previous` is null `streak = 1`; else compute the changed percent and set `streak = streak + 1` when it is at most 0.05, otherwise `streak = 1`; then `previous = frame` and `candidate = frame`.
4. If a valid frame brought `streak` to five: outcome `Settled`, `elapsed` as read, no warning.
5. Else if `frameCount` reached 20: outcome `TimedOut`, `elapsed` as read, warning.
6. Else if `elapsed + delay` is greater than 10 seconds: outcome `TimedOut`, `elapsed = 10000` ms, warning.
7. Else: outcome `Continue`, `nextDelay = delay`.
8. `Settled` and `TimedOut` remove the run, so any later callback for that generation is `Superseded`.

## State transitions

| From | Event | To |
| --- | --- | --- |
| none | `Begin(window, delay)` | Running (new generation) |
| Running | matching frame below five | Running |
| Running | difference, resize or invalid frame | Running (run resets) |
| Running | fifth consecutive match | Settled |
| Running | 20 attempts | TimedOut |
| Running | next sample would pass 10 seconds | TimedOut |
| Running | `Begin` again, `Cancel` or `Forget` | Superseded (old generation) |

## Existing types (unchanged)

`IService_WorkflowScreenshotImageDiff`, `Service_WorkflowScreenshotImageDiff`, `Service_WorkflowScreenshotWindowTracker`, `Model_WorkflowScreenshotSettings`, `Model_WorkflowScreenshotManifest` and all sidecars keep their shape and behaviour.
