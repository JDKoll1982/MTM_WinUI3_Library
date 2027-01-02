# Data model: Settled-frame automatic capture on UI change

No stored file format, schema version, manifest field, settings key or Core type changes. Every type this feature touches is in memory; the one record it writes is an activity event in the shape the activity log already has, with `schemaVersion` `2`.

## Entity overview

| Entity | New or reshaped | Owner | Lifecycle |
| --- | --- | --- | --- |
| `Service_WorkflowScreenshotSettledFramePolicy` | existing, unchanged | Core | One instance owned by the service; one run per window handle, begun and observed by the settling loop. |
| `Service_WorkflowScreenshotSettledFrameComparer` | existing, unchanged | Core | Used by the policy for every consecutive-frame comparison. |
| `Model_WorkflowScreenshotSettleDecision` | existing, read-only | Core | Returned per observation; the candidate frame lives in memory only. |
| `Enum_WorkflowScreenshotSettleOutcome` | existing, read-only | Core | `Continue`, `Settled`, `TimedOut`, `Superseded`. |
| Settling run state | new | WinUI library service | One entry per window while its run is active; holds the generation, the cancellation source and the interactive flag. |
| `Service_WorkflowScreenshotWindowTracker` | existing, unchanged | Core | Observed by the poll tick and consulted for the final candidate only. |
| `Service_WorkflowScreenshotSession` | existing, unchanged | Core | Receives the one submitted candidate and the one warning event. |
| Warning activity record | existing format | Core activity log | One App/Warning event per timed-out run, written through `RecordAppLogEvent` and saved. |
| Live session window settling state | new | WinUI library view model | `IsSettling` on the service, `SettlingSummary` and `SettlingVisibility` on the view model. |
| Capture gate | existing, unchanged | WinUI library service | Taken around one capture or one save, never held while a settle delay is waited. |

## Settling run (existing, in-memory)

Held by the Core policy, keyed by window handle, and never serialized:

| Field | Type | Rule |
| --- | --- | --- |
| window | `IntPtr` | The handle the run belongs to; a reused handle starts a fresh run because the closed window's run is forgotten. |
| generation | `long` | Returned by `Begin`; every `Observe` carries it and an older generation is answered with `Superseded`. |
| started at | `DateTimeOffset` | Read from the injected time provider; the ten second limit counts from the activity that began or restarted the run. |
| delay | `TimeSpan` | The settle delay setting clamped to 100 to 5000 ms, applied before every sample including the first. |
| frame count | `int` | Counts every captured attempt, valid or not; twenty attempts end the run. |
| matching count | `int` | One for the first valid frame, plus one per frame within the 0.05 percent tolerance, back to one on a difference, a resize or an unreadable frame. |
| previous frame | `byte[]?` | The frame the next comparison uses; discarded with the run. |
| candidate | `byte[]?` | The single latest valid frame; the only frame that can reach the filter, and null when no valid frame was captured. |

Rules taken from the requirements: five consecutive matching frames settle the run (FR-001), the tolerance is 0.05 percent with the first frame counting as one, twenty captures or ten seconds end it, and an empty or unreadable frame resets the matching count and is never the candidate. Frames are compared over the whole frame, so a resized window counts as a difference.

## Settle decision (existing, in-memory)

| Field | Type | Use by the loop |
| --- | --- | --- |
| `Outcome` | `Enum_WorkflowScreenshotSettleOutcome` | `Continue` waits `NextDelay` and samples again; `Settled` and `TimedOut` submit the candidate; `Superseded` ends the loop without saving or logging. |
| `Candidate` | `byte[]?` | Submitted to the filter when `HasCandidate` is true; nothing is submitted when it is false. |
| `FrameCount` | `int` | Written into the timeout warning and the run's progress. |
| `Elapsed` | `TimeSpan` | Read-only; the loop does not use it to schedule. |
| `NextDelay` | `TimeSpan` | The delay before the next sample on `Continue`. |
| `Warning` | `bool` | True on `TimedOut`; drives the one App/Warning record. |

## Settling run state (new, in-memory, WinUI library service)

One entry per window, guarded by the existing auto-capture lock, removed when the run ends:

| Field | Type | Rule |
| --- | --- | --- |
| window | `IntPtr` | The dictionary key; the same handle the policy run carries. |
| generation | `long` | The token `Begin` returned for this run; a restart replaces the entry and its token. |
| cancellation | `CancellationTokenSource` | Cancelled and disposed on a restart, on Stop, when automatic capture is switched off, when the modal window opens and when the window closes. |
| interactive | `bool` | True when the activity that started this generation was a checkbox, toggle, selection or popup change; the final candidate of this run is then filtered at the 0.0001 percent interactive threshold. |

The service also exposes `IsSettling` (FR-014), true while this dictionary is not empty and raised through `StateChanged` only when a run starts and when it ends.

## Warning activity record (existing format)

Written through `Service_WorkflowScreenshots.RecordAppLogEvent`, sanitized by the existing sanitizer, then persisted with `SaveActivityLog`:

| Field | Value |
| --- | --- |
| category | `App` |
| type | `log` |
| severity | `Warning` |
| message | Names the window and the frames captured, for example `The window stopped settling and 20 captures were compared. The last valid frame was passed to the capture filter.` |
| properties | Not added to; the message carries the window and the count, so the record shape is unchanged. |
| schemaVersion | `2`, unchanged |

One record per timed-out run. A run that settles writes none. A run with no valid candidate writes the warning and submits nothing (FR-011).

## Live session window settling state (new, in-memory)

| Member | Type | Rule |
| --- | --- | --- |
| `IService_WorkflowScreenshotService.IsSettling` | `bool` | Additive member with XML docs; false when idle and false once every run has ended. |
| `ViewModel_WorkflowScreenshots_Initialize.SettlingSummary` | `string` | Constant text shown while settling; carries no frame count and no preview, so it never announces a sampled frame. |
| `ViewModel_WorkflowScreenshots_Initialize.SettlingVisibility` | `Visibility` | Visible only while `IsSettling`; the saved step count, the summary and the path keep their committed values. |

## State transitions

```text
Idle --genuine UI activity resolves the window--> Settling
Settling --genuine UI activity for that window only--> Settling (new generation, fresh count and deadline)
Settling --fifth matching frame--> Settled (candidate to the filter, no warning)
Settling --twentieth capture or ten seconds--> TimedOut (one warning, last valid candidate to the filter)
Settling --Stop, window closed or automatic capture off--> Cancelled (nothing saved, nothing logged)
```

A poll observation of a window in `Settling` moves nothing. The single-sample triggers (session start, workflow step, manual capture) never enter this lifecycle; they keep their own one-step path and their recorded triggers `SessionStart`, `WorkflowStep` and `Manual`.
