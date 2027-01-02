# Research: Settled-frame automatic capture on UI change

## Decision: the settling loop replaces the body of `RunDebouncedAutoCaptureAsync`

`Service_WorkflowScreenshots.RunDebouncedAutoCaptureAsync` keeps its name, because the spec's exact-values list pins that symbol, and becomes the per-window settling loop. It moves from "wait once, then capture once" to: resolve one target window, begin a policy run for that window, wait the settle delay, capture one frame under the capture gate, observe it through `Service_WorkflowScreenshotSettledFramePolicy`, and repeat on `Continue` until `Settled`, `TimedOut` or `Superseded`. The existing post-capture tail of `CaptureStepCoreAsync` (minimum-change check, `SaveCapture`, `MarkCaptured`, outcome and error bookkeeping) is extracted into one private submit method that both paths call, so the final candidate meets exactly the filter, duplicate suppression and trigger the single-sample paths already use.

**Rationale**: the policy already owns the frame comparisons, the five-frame count, the twenty-attempt limit, the ten second limit and the delay clamp, so the service adds only the wait, the capture and the submit. Keeping one submit path is what makes FR-004 and FR-017 true by construction rather than by two near-identical code paths.

**Alternatives considered**: a second submit path inside the settling loop (duplicates the filter, the tracker update and the outcome bookkeeping, and drifts); a new settling service class in Core (the spec's rules put the integration in the WinUI service that owns the loop, and it would need the capture gate, the session and the tracker passed back in); renaming the method to `RunSettledAutoCaptureAsync` (contradicts the pinned symbol in the spec's exact values).

## Decision: per-window run state replaces the debounce fields

The shared debounce fields (`_autoCaptureCts`, `_pendingAutoCaptureWindows`, `_preferredAutoCaptureWindow`, `_forceNextAutoCapture`) are replaced by one dictionary of per-window run state guarded by the same lock: the window handle, the policy generation, the cancellation token source and whether the activity that started that generation was interactive. Genuine activity for a window calls `Begin` for that window, cancels and replaces only that window's token source, and starts a new loop; every other window keeps its generation, frame count and deadline. `CancelPendingAutoCapture` keeps its name and now cancels every run and calls the policy's `Reset`, and it is called where the session ends or the observer goes quiet.

**Rationale**: the policy keys runs by window handle, so the service has to as well; a shared cancellation token or a shared interactive flag would make one window's activity cancel or lower the threshold of another's run, which FR-006 and the "other-window independence" proof forbid. The interactive exception is per run because the run that an interactive change started is the run whose final candidate that change affects.

**Alternatives considered**: keeping the shared cancellation token and re-beginning every window on any activity (restarts windows whose screens did not change, and fails the independence scenarios); a global interactive flag consumed by the next capture (races with a second window's run).

## Decision: manual capture no longer cancels a settling run

`CaptureNowAsync` stops calling `CancelPendingAutoCapture`, because the spec says a manual capture leaves the settling run unaffected and the run already never holds the gate while a delay is waited. `ExecuteWorkflowStepAsync` keeps its cancel call, which is its behaviour today. `StartSessionAsync`, `StopSessionAsync`, `ApplySettings`, `OpenInitializeWindow` and `Dispose` keep theirs, so stopping the session, switching automatic capture off or opening the modal window drops every run in flight and clears the settling state.

**Rationale**: FR-009 and the manual-capture scenarios ask for a capture that completes without waiting and without disturbing the run; the only reason the old debounce was cancelled by a manual capture was to stop a duplicate delayed save, and the settling run cannot save before it settles, at which point duplicate suppression applies.

**Alternatives considered**: cancelling the run on manual capture (contradicts the "settling run is unaffected" scenario); skipping the gate wait in the settling loop when the gate is busy (loses a sample and restarts the match count).

## Decision: the poll loop refreshes its baseline but never restarts a settling window

The body of one poll tick is extracted into a private `RunUiPollTickAsync` that the loop calls each interval. In a tick the tracker still observes each candidate window so its poll baseline stays current, and the `OnUiActivityDetected(window)` trigger is called only when `IsRunning(window)` is false. The tick also cancels and forgets the run of any window that is no longer a capture candidate, so a closed window's run ends without a timeout warning and a later window reusing the handle starts fresh.

**Rationale**: FR-007 protects a settling window from its own animation, and the poll loop re-captures the same window every 500 ms, so leaving the trigger in place would push the deadline out forever. Skipping the tracker observation instead would leave a stale baseline and fire an extra run the moment the settling run ended. Extracting the tick lets a test drive exactly one poll observation without waiting on the real poll interval.

**Alternatives considered**: not observing settling windows at all (stale baseline, spurious run after settle); cancelling the settling run from the poll loop when it observes a change (the animation is exactly what a settling run expects).

## Decision: injectable seams are internal, through one assembly visibility grant

`Service_WorkflowScreenshots` gains a settable seam used only by tests: the time provider for the settling policy, the wait the settling loop uses instead of `Task.Delay`, and the host window handle that `Attach` would otherwise set, plus internal entry points for one UI activity, one interactive activity, one popup activity and one poll tick. The WinUI library project gets a `Properties/AssemblyInfo.cs` with `InternalsVisibleTo("MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests")`, matching the file the Core project already carries for its own test project. The two guards that test `_hostWindow is null` before auto capture read `_hwnd == IntPtr.Zero` instead, which is the same condition after `Attach`.

**Rationale**: five test entry points have no host-facing meaning, and a public "pretend the user clicked" method or a public host-handle setter would be a worse published contract than one internal grant. The windowless WinUI tests cannot build a real `Window`, so a handle seam is the only way to exercise the loop the service actually runs.

**Alternatives considered**: optional public constructor parameters like the `openFolder` delegate of the earlier toolbar card (that was one seam with host meaning; these are five seams with none); extracting the whole loop into a separate testable class (adds a type that only re-receives the gate, session, tracker and target resolution it needs from the service); driving a real host window in the tests (needs an initialized XAML application and a live window, which the existing project deliberately does not do).

## Decision: the timeout warning is recorded through `RecordAppLogEvent` and then persisted

On `TimedOut` the loop records one activity event through the existing `RecordAppLogEvent` with severity `Warning`, a message naming the window title and the frames captured, and no exception, then calls the session's `SaveActivityLog` so the record exists on disk even when the run had no valid candidate to submit. The session guard and the "nothing after Stop" check run before both calls, so a stopped session writes nothing.

**Rationale**: `RecordAppLogEvent` adds the event but does not save the log; without the save, a run that timed out with no candidate would leave its warning in memory only, which contradicts FR-010 and FR-011. The event shape and the activity log schema version stay as they are.

**Alternatives considered**: relying on the save that a submitted candidate performs (does not cover the zero-candidate case); writing a dedicated settling record (changes the stored record shape, which the spec forbids).

## Decision: the settling state is one additive service member and one ViewModel line

`IService_WorkflowScreenshotService` gains `bool IsSettling { get; }` with XML docs, true from the moment a window's run begins until it settles, times out, is cancelled or the session stops. The service raises its existing state-changed event when a run starts and when it ends, not on each sample. `ViewModel_WorkflowScreenshots_Initialize` gains `SettlingSummary` and `SettlingVisibility` filled from that member in the existing `Refresh`, and the window binds one plain text block to them with no live setting.

**Rationale**: the saved step count, the summary and the path belong to the committed session, and the settling state has to sit beside them without moving them. Raising the event only at the run's boundaries keeps the window from refreshing every sample, so nothing is announced and no focus is taken during sampling.

**Alternatives considered**: reusing `StatusMessage` for settling (already carries hotkey status and the last capture error); exposing per-window progress counts (needs a peek into the policy that the earlier card does not publish, and the spec only asks the window to show that a capture is settling).

## Decision: the single-sample triggers stay exactly as they are

`StartSessionAsync`, `NotifyWorkflowStepAsync` and `CaptureNowAsync` keep their own delays, filters and triggers and never enter the settling loop. Their tests in the WinUI project pay those existing short waits once each (600 ms for the initial capture, 350 ms for a workflow step) and never sleep a settle delay, which is what FR-015 requires.

**Rationale**: FR-013 and the non-goals forbid changing those paths, including their delays, so routing their waits through the new delay seam would be a change to paths this card does not own.

**Alternatives considered**: routing every delay through the injectable seam to make the tests instant (touches behaviour the spec places off limits).

## Decision: activity with no resolvable window reports unavailable and starts no run

When the activity names no window, the target is resolved the way the capture step resolves it today. If nothing resolves, the loop starts no run and the service records the existing unavailable outcome and message, so an operator working in a minimized window still sees the same state they see now.

**Rationale**: the policy keys runs by window handle, so a run cannot begin without one, and the existing unavailable message is the behaviour the old debounce path produced.

**Alternatives considered**: silently doing nothing (hides the reason the screenshot did not arrive); keying a run on `IntPtr.Zero` (collides every unresolved window into one run).
