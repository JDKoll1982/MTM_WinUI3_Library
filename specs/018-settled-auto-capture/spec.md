# Feature Specification: Settled-frame automatic capture on UI change

## What changes

Automatic captures on a screen change now wait until the screen has stopped moving before saving anything, so a screenshot records the finished dialog instead of a half-drawn menu, a fading animation or a blinking caret, while a screen that never stops moving still ends with its last good frame and a warning in the workflow's activity log. Operators meet this without changing anything they do: the live session window shows that a capture is still settling beside the saved step count, and session start, workflow step, the manual button and the hotkeys behave exactly as they do today.

## User Scenarios & Testing

### User Story 1 - Automatic capture saves the finished screen, not the first frame after a delay (Priority: P1)

An operator works in the host application with automatic capture on. They open a dialog and it fades and reflows for a moment. The library keeps sampling that window at the configured settle delay, compares each new frame with the one before it, and only treats the screen as settled when five consecutive frames match within a tiny tolerance. The settled frame is the one candidate that goes on to be saved; every frame sampled on the way is thrown away and never reaches disk, the workflow manifest, the activity log or the saved step count.

**Why this priority**: this is the behaviour the whole card exists for, and it is what stops half-drawn screens from becoming evidence. Card check E02.01.

**Independent Test**: drive the automatic capture loop with a fake clock and synthetic frames, feed a run that changes for three samples and then holds, and check when the single saved frame appears, that nothing was written before it, and that the samples were spaced by the configured delay.

**Acceptance Scenarios**:

1. **Given** automatic capture is on with a 700 ms settle delay and the window produces identical frames, **When** the first UI activity triggers a run, **Then** the run samples at 700 ms intervals and saves exactly one frame on the fifth sample, at 3500 ms.
2. **Given** a run whose frames keep changing for the first three samples and then match, **When** the run completes, **Then** no file, manifest entry, activity record or saved step exists at any point before the settling sample, and exactly one capture is saved when the fifth matching sample arrives.
3. **Given** a run in progress, **When** the delay before the next sample is waited, **Then** the wait is the configured settle delay clamped to 100–5000 ms, applied before every sample including the first.
4. **Given** a window whose captured frame is empty or unreadable for one sample, **When** that sample is observed, **Then** the run restarts its matching count at one and that sample never becomes the candidate that is saved.
5. **Given** a window that is resized during a run so the new frame has different dimensions, **When** the frame is compared, **Then** it counts as a difference and the run restarts at one.

### User Story 2 - Only the settled candidate meets the existing saved-frame filter and the interactive exception (Priority: P1)

When a run settles, the one surviving frame is passed through the filter that already decides whether a screen changed enough to be worth saving, compared against the last frame saved for that window. Screen changes the operator causes on purpose, by ticking a checkbox, flipping a toggle, changing a selection or opening a popup or menu, keep bypassing that threshold exactly as they do today, and a settled frame that is no different from the last saved frame is still suppressed so the workflow does not collect duplicates.

**Why this priority**: the filter and the interactive exception are existing promises to the operator; moving the settling in front of them must not lose either. Card check E02.02.

**Independent Test**: with a fake clock and synthetic frames, settle a frame that differs from the last saved frame by less than the configured minimum change and confirm nothing is saved; repeat with an interactive change in play and confirm the frame is saved; settle an identical frame twice and confirm the duplicate is suppressed.

**Acceptance Scenarios**:

1. **Given** a minimum change of 1.5 percent and a window whose last saved frame is known, **When** a run settles on a candidate that changed only 0.5 percent of pixels, **Then** the outcome is the existing below-threshold outcome, nothing is saved, and the saved-frame snapshot for that window is unchanged.
2. **Given** the same settings, **When** a run settles on a candidate that changed 3 percent, **Then** one capture is saved and the saved-frame snapshot is updated to that frame.
3. **Given** the activity that started the run was a checkbox, toggle or selection change, or popup activity, **When** the run settles on a candidate that changed only a handful of pixels, **Then** the interactive exception applies to that final candidate and the capture is saved.
4. **Given** a window whose last saved frame is identical to the settled candidate, **When** the run finishes without an interactive change, **Then** the duplicate is suppressed by the existing minimum-change comparison and no second file is written.
5. **Given** a run with five sampled frames, **When** the intermediate frames are examined, **Then** none of them was filtered, marked as captured, or compared against the last saved frame.

### User Story 3 - A screen that never stops moving ends with a warning and its last good frame (Priority: P1)

Some windows animate forever, such as a spinner or a live timer. The run stops at the first of twenty captured attempts or ten seconds from the activity that started it. The library records a warning in the workflow's activity log, and the last valid frame is put through the same saved-frame filter as a settled one, so a useful screenshot is still captured. The warning does not stop the session.

**Why this priority**: an unbounded wait would silently stop capturing for the rest of the session. Card check E02.03.

**Independent Test**: with never-matching synthetic frames and a fake clock, prove the one warning record, the single filtered candidate save, the session still active afterwards, and that nothing at all is saved when no valid frame was ever captured.

**Acceptance Scenarios**:

1. **Given** a 100 ms delay and frames that never match, **When** the twentieth attempt is captured, **Then** one warning is recorded in the activity log with category App and severity Warning, the last valid frame is submitted to the saved-frame filter once, and the session stays active.
2. **Given** a 700 ms delay and frames that never match, **When** the next sample would fall after ten seconds, **Then** the run ends at the ten-second limit with the same one warning and one filtered candidate.
3. **Given** a frame that was valid earlier in the run and only empty captures afterwards, **When** the run times out, **Then** the earlier valid frame is the candidate submitted to the filter.
4. **Given** a run that captured no valid frame at all, **When** it times out, **Then** nothing is saved, no empty file is written, and the warning is still recorded with the attempt count.
5. **Given** the warning is recorded, **When** the operator opens the workflow's activity log, **Then** the record names the window and the number of frames captured and the log's schema version and record shape are unchanged.

### User Story 4 - Windows settle independently, new activity restarts one window, and nothing saves after Stop (Priority: P1)

Two app windows settle at the same time, for example the host window and a print preview. New genuine UI activity for one window restarts that window's run from the delay with a fresh generation, while the other window keeps its own run, its frame count and its deadline. The polling loop that watches windows for changes does not count its own observations of a settling animation as new activity, so a run is never pushed forward forever by its own sampling. A callback from a superseded run is ignored, a capture gate is free while a delay is waited, and once the session stops nothing is saved by any run still in flight.

**Why this priority**: per-window generations, the poll loop and Stop are where races live; getting them wrong loses frames or writes after the session has ended. Card checks E02.01 and E02.03.

**Independent Test**: with two windows, a fake clock and synthetic frames, hold one window at five matching frames, inject genuine activity and poll observations for the other, deliver a callback with an old generation, wait on a delay while issuing a manual capture, then stop the session mid-run and assert every outcome.

**Acceptance Scenarios**:

1. **Given** settling runs for two windows, **When** both produce matching frames, **Then** each saves its own settled frame and neither changes the other's frame count or deadline.
2. **Given** window A has taken three matching samples and window B one, **When** genuine UI activity arrives for window A, **Then** A's run restarts from the delay with a new generation and B's run keeps its generation, count and deadline.
3. **Given** window A is settling, **When** the polling loop observes that window changing as the animation continues, **Then** those poll observations do not restart the run or extend its deadline.
4. **Given** a run was restarted or already finished, **When** a callback from its older generation reports a frame, **Then** the callback is ignored and changes no state, saves nothing and logs nothing.
5. **Given** a run is waiting its settle delay, **When** the operator triggers a manual capture or a workflow step, **Then** that capture runs to completion without waiting for the run's delay.
6. **Given** a run has captured frames and the operator stops the session, **When** any sample or save from that run arrives afterwards, **Then** nothing is saved, the manifest and activity log gain no record from the run, and no saved outcome is announced.

### User Story 5 - Session start, workflow step and manual captures still take one sample (Priority: P1)

The settling wait belongs to automatic capture on UI change alone. Starting a session, notifying a workflow step and capturing manually still take a single frame after their existing delays, with their existing triggers recorded on the saved step, so a host workflow that calls the step hook keeps one deterministic screenshot per step.

**Why this priority**: these three paths are what host applications and operators rely on for exact, immediate evidence. Card check E02.04.

**Independent Test**: with a fake clock, drive each of the three triggers against a window that would never settle and assert that each saved exactly one frame from a single sample, with its own trigger recorded.

**Acceptance Scenarios**:

1. **Given** an active session, **When** the session-start capture runs, **Then** exactly one frame is sampled and saved with the SessionStart trigger and no settling loop starts.
2. **Given** an active session, **When** a workflow step is notified, **Then** exactly one frame is sampled and saved with the WorkflowStep trigger.
3. **Given** an active session, **When** a manual capture is requested from the button or the hotkey, **Then** exactly one frame is sampled and saved with the Manual trigger.
4. **Given** automatic capture on UI change is switched off, **When** UI activity occurs, **Then** no settling run starts.

### User Story 6 - The live session window shows settling separately from the saved step count (Priority: P1)

While a capture is settling, the live session window says so beside the saved step count instead of looking idle, and it announces only captures that were committed. The step count does not move while frames are being sampled, no intermediate frame is offered as a preview, the manual capture stays immediate, focus is not taken on each update, and stopping the session cancels pending work and returns the window to its idle state.

**Why this priority**: this is the observable behaviour the card's linked view `26-live-screenshots` is verified against.

**Independent Test**: with the session window open on the running test host and synthetic content, start an automatic capture that settles over several samples, watch the summary and step count, press Capture Now during the wait, then stop the session.

**Acceptance Scenarios**:

1. **Given** an active session with four saved steps, **When** a settling run is sampling, **Then** the saved step count still reads four and the window shows that a capture is settling.
2. **Given** a settling run completes and its frame is saved, **When** the window updates, **Then** the count shows five and the settling state clears, announced once for the committed capture.
3. **Given** a settling run is waiting, **When** the operator presses Capture Now, **Then** the manual capture is saved immediately and the settling run is unaffected.
4. **Given** a settling run reaches its timeout, **When** the candidate is filtered out, **Then** the step count does not change and the window announces no capture.
5. **Given** a settling run is pending, **When** the operator stops the session, **Then** the settling state clears and the window returns to its idle state with its action ready.

### User Story 7 - Every behaviour is pinned by deterministic tests with fake time (Priority: P1)

The whole change is proven by tests that never sleep on a real clock: the settle delay, the frame samples and the ten-second limit are driven through injected time and wait seams with synthetic frames, and the acceptance scenarios above become xUnit tests in the matching test project. The existing Core policy tests from the earlier card stay green and the repository's own verification gate passes with no new warnings.

**Why this priority**: timing behaviour that only a wall clock can show would pass once and fail later; the card requires the five specific proofs. Card check E02.04.

**Independent Test**: run the new tests and the full Screenshots test projects, confirm the settling scenarios finish in milliseconds and that no test waits on a real settle delay.

**Acceptance Scenarios**:

1. **Given** the new test suite, **When** it runs, **Then** tests exist for filter suppression, the interactive exception, the timeout warning, the generation race and other-window independence.
2. **Given** the automatic capture loop, **When** a test drives it, **Then** the delay and time come from an injected seam and the window capture and frames are synthetic, so no test sleeps a configured settle delay.
3. **Given** the tests from the earlier settled-frame policy, **When** the full Screenshots test projects run, **Then** they pass unchanged.
4. **Given** the repository solution, **When** it is built in Release for x64, **Then** it reports no new warnings and the Problems panel is clean for the files touched.

## Edge Cases

- A poll observation of a window that is already settling must not restart the run or push its deadline out, however many times it repeats.
- Genuine UI activity for one window must leave every other window's run state untouched.
- A run restarted by new activity starts its five-frame count and ten-second limit afresh from that new activity.
- A sample that would fall after the ten-second limit does not run, so the run times out at the limit.
- A fifth match completed exactly at the ten-second limit settles without a warning.
- With a 100 ms delay, twenty attempts end the run before the ten-second limit.
- A window resized mid-run resets the run to one; an empty or unreadable capture resets the run and is never the candidate.
- A timeout with no valid candidate at all saves nothing.
- A session stopped mid-run must not save, log, or announce anything from that run.
- A manual capture, a workflow step or a session start during another window's settling delay must not wait on that delay.
- A window that closes while settling is pruned so a later window reusing the handle starts fresh.
- Automatic capture switched off while a run is in flight ends it without saving.

## Requirements › Functional Requirements

- **FR-001**: Automatic capture on UI change MUST sample repeatedly instead of once: wait the settle delay, capture the target window, compare the new frame with the previous one through the existing Core settled-frame policy, and stop at the first of five consecutive matching frames, twenty captured attempts, or ten seconds from the activity that started the run.
- **FR-002**: The settle delay MUST be the existing settle delay setting, clamped to 100–5000 ms, waited before every sample including the first.
- **FR-003**: Only the final candidate of a run MUST reach disk, the manifest, the activity log, the saved step count or any announcement; intermediate frames MUST stay in memory and MUST NOT be serialized anywhere.
- **FR-004**: Only the final candidate MUST be submitted to the existing saved-frame comparison against the last saved frame of that window, using the configured minimum change percentage, and to the existing duplicate suppression; intermediate frames MUST NOT be filtered or marked as captured.
- **FR-005**: The interactive exception MUST keep bypassing the saved-frame threshold for checkbox, toggle, selection and popup changes at the existing interactive threshold, and it MUST apply to the final candidate.
- **FR-006**: Each window MUST carry its own settling run, generation and cancellation; genuine UI activity naming a window MUST restart only that window's run from the delay, leaving other windows' generations, frame counts and deadlines unchanged.
- **FR-007**: Poll-loop observations MUST NOT restart or extend a settling run; changes the poll loop sees while that window is settling MUST NOT reset its matching count or its deadline.
- **FR-008**: A callback or sample belonging to a superseded, cancelled or finished run MUST be ignored without changing state, saving or logging.
- **FR-009**: The global capture gate MUST NOT be held while a settle delay is waited; it MAY be held only around an individual capture, comparison or save.
- **FR-010**: On timeout the library MUST record one warning in the active workflow's activity log (category App, severity Warning, message naming the window and the frames captured) and submit the last valid candidate to the same filters; the warning MUST NOT stop the session.
- **FR-011**: A run with no valid candidate at timeout MUST save nothing and MUST NOT write an empty frame, while still recording its warning.
- **FR-012**: After Stop, or when automatic capture is switched off, no run MAY save a frame, write the manifest or activity log, or announce a saved outcome; pending runs MUST be cancelled and the settling state cleared.
- **FR-013**: Session start, workflow step and manual captures MUST keep taking exactly one sample with their existing delays, filters and recorded triggers, and MUST NOT enter the settling loop.
- **FR-014**: The live session window MUST show that a capture is settling separately from the saved step count, MUST NOT announce or preview intermediate frames, MUST NOT take focus on each update, and MUST clear the settling state when a run ends, times out or the session stops.
- **FR-015**: The delay, wait and time used by the settling loop MUST be injectable, and the window capture and frames MUST be injectable, so tests drive the loop deterministically with fake time and never sleep a configured settle delay.
- **FR-016**: Existing behaviour outside this path MUST stay unchanged: settings keys, defaults and ranges, hotkeys, video recording, popup compositing, the poll loop's change threshold, the window tracker's saved-frame logic, the C07/C08 management work, and every stored file format and schema version.
- **FR-017**: The integration SHOULD reuse the existing Core settled-frame policy and comparer delivered by the earlier card rather than introducing a second comparison rule or a second set of limits.

## Key Entities

- **Settling run** *(existing)*: per-window state from the Core policy holding the activity start, the settle delay, the attempt count, the matching count, the previous frame and the single latest valid candidate in memory.
- **Settle decision** *(existing)*: the policy's outcome for one sample (continue, settled, timed out, superseded), the candidate, frame count, elapsed time, next delay and warning flag.
- **Settled-frame comparison** *(existing)*: the full-frame changed percent between two consecutive frames, or no comparison for a resize or an unreadable frame.
- **Window tracker** *(existing)*: per-window last observed and last saved frames; unchanged, and consulted only for the final candidate.
- **Auto capture settings** *(existing)*: automatic capture on/off, the settle delay and the minimum change percent; keys, defaults and ranges unchanged.
- **Activity log warning record** *(existing format)*: one activity event with category App and severity Warning, written through the existing host app-log path.
- **Live session window state** *(existing)*: the summary, path and saved step count of the active session, with the settling state shown separately.
- **Capture gate** *(existing)*: the single-session capture lock, held only around an individual capture or save.

## Success Criteria › Measurable Outcomes

- **SC-001**: With a 700 ms delay and identical frames, a run saves exactly one capture on its fifth sample at 3500 ms, and a run whose first three samples change writes nothing to disk at 2800 ms.
- **SC-002**: A never-matching window ends at the first of twenty attempts or ten seconds, records exactly one warning, saves at most one filtered frame, and leaves the session active.
- **SC-003**: A manual capture issued during a settle delay completes without waiting for that delay, in the time a single capture takes.
- **SC-004**: New activity on one window saves that window's frame while the other window's frame count and deadline stay unchanged, and a superseded callback saves nothing.
- **SC-005**: Session start, workflow step and manual capture each save exactly one frame from one sample, with their own trigger recorded.
- **SC-006**: In the live session window the saved step count stays constant through a settling run, the settling state is visible while it runs, and exactly one announcement follows the committed capture.
- **SC-007**: Every new test is deterministic and finishes in milliseconds on injected time; the full Screenshots test projects pass and the Release x64 build reports no new warnings.

## Non-goals

- Changing the settled-frame policy, its comparator, its constants or its Core tests delivered by the earlier card.
- Changing session start, workflow step or manual capture behaviour, their delays, their filters or their recorded triggers.
- Changing video recording, global hotkeys, settings keys, defaults or ranges, popup compositing, the poll loop's change threshold or the window tracker's saved-frame logic.
- Adding a setting to tune the settling limits; five frames, ten attempts beyond the first, twenty captures and ten seconds stay fixed.
- Persisting intermediate frames, adding a screenshot preview to the live session window, or writing settling state into the manifest, the activity log or any other stored file.
- Changing any stored schema version or the shape of activity and manifest records.
- Touching, reverting, staging, committing or including the uncommitted management-window work that is already in the working tree.

## Rules for this change

- The policy and comparator stay in the platform-neutral Core project; the integration lives in the WinUI library service that owns the automatic capture loop.
- No new package; tests use xUnit and FluentAssertions already referenced by the test projects and synthetic frames built in the test.
- Tests are deterministic: injected time and wait seams, no real sleeps on a configured settle delay.
- Each local check ID (`E02.01`–`E02.04`) carries exactly one task line in `tasks.md`, in the form `- [ ] T001 E02.01 <description>`, with separate tasks for extra work.
- Keep the C07/C08 management-window work in the working tree untouched; place only this card's changes in this feature.
- No commit, push or hosted CI; verification stays local through the repository's verification script.

## Verification plan

1. New deterministic xUnit tests in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` drive the automatic capture loop with a fake clock, injected capture and synthetic frames: delay before every sample, per-window restart and independence, poll observations not extending a deadline, filter suppression, the interactive exception, the timeout warning, the generation race, the gate free during a delay, nothing saved after Stop, and one sample for session start, workflow step and manual capture.
2. The existing Core policy and comparator tests stay green unchanged.
3. `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx` and the Screenshots test projects, plus the WinUI test project, pass with no new warnings.
4. A live observation of view `26-live-screenshots` on the TestHost with synthetic content records the settling state, the unchanged step count, an immediate manual capture, focus and announcement behaviour in the card's evidence form.
5. The card closes through the repository's bind, evidence and local verification gate (`eng/verify-ci.ps1 -Library Screenshots`) with `mtm-mcp.json` beside `tasks.md`.

## Assumptions

- Genuine UI activity means user input from the hooks and pointer or key handlers, observer interactive activity, and popup activity; the poll loop's periodic comparison is not genuine activity once a window is settling.
- A run restarted by new activity starts its matching count and its ten-second limit afresh from that activity.
- Samples are taken at whole multiples of the configured settle delay from the activity that started or restarted the run, matching the Core policy's timing.
- Activity that names no window applies to the window the capture would target and does not cancel another window's run.
- Poll observations still start a run for a window that has none, exactly as they do today; only a window already settling is protected from its own poll observations.
- The timeout warning uses the existing host app-log event path with severity Warning, so the activity record shape and schema version do not change.
- Frames sampled earlier in a run are discarded except the last valid candidate; the candidate is held in memory only.
- The live session window keeps its existing summary, path and saved step count text, with the settling state shown beside them.

## Exact values to keep

- Check IDs `E02.01`, `E02.02`, `E02.03`, `E02.04`
- Triggers `UiChange`, `SessionStart`, `WorkflowStep`, `Manual`
- Settings `AutoCaptureOnUiChange`, `AutoCaptureSettleDelayMs` (default `700`, range `100`–`5000` ms), `AutoCaptureMinimumChangePercent` (default `1.5`)
- Interactive threshold `0.0001` percent
- Settling limits: tolerance `0.05` percent, `5` consecutive matching frames, `20` captures, `10` seconds
- Existing symbols `Service_WorkflowScreenshots.RunDebouncedAutoCaptureAsync`, `Service_WorkflowScreenshotSettledFramePolicy`, `Service_WorkflowScreenshotSettledFrameComparer`
- Warning record: category `App`, severity `Warning`, activity log `schemaVersion` `2`
- View id `26-live-screenshots`
- Gate line `MTM-CONSTITUTION: PASS`
