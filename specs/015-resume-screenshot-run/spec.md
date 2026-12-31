# Feature Specification: Resume a screenshot run

## What changes

An operator can reopen a saved screenshot workflow and carry on capturing into the same folder instead of starting a new one: the workflow returns to In progress, the next screenshot continues at the next step number, and every earlier step, image and log entry is kept exactly as it was. They meet it from the Resume capture action on an existing screenshot workflow, which refuses a damaged run or a video workflow with a clear message and changes nothing.

## User Scenarios & Testing

### User Story 1 - Reopen a saved screenshot workflow without disturbing what is there (Priority: P1)

An operator picks an existing screenshot workflow and resumes it. The library reopens the workflow's saved metadata from its own folder, checks that the saved steps and their files line up (steps numbered 1 to N with no gaps, every saved step's raw image present, and no stray raw image the manifest does not know about), takes the output folder's writer lock so no other operation writes there at the same time, and opens that workflow for capture again. Every original step, raw image, annotated image, annotation file and review file stays exactly as it was. A run whose saved steps do not line up, or whose metadata cannot be read, is refused untouched until the operator explicitly repairs it.

**Why this priority**: resuming must never damage a finished run, and nothing can be appended until the run is known to be sound.

**Independent Test**: resume a synthetic screenshot workflow with saved steps and sidecars, confirm the session is active on that workflow folder, the saved steps and their names and timestamps are unchanged, and a SHA-256 inventory of every pre-existing file other than the manifest and activity log is identical; then damage the run in each way and confirm each resume is refused with the folder unchanged.

**Acceptance Scenarios**:

1. **Given** a saved screenshot workflow with N steps and their raw images, **When** it is resumed, **Then** the session is active on that workflow folder, the manifest still lists the same N steps with the same numbers, file names, capture times and triggers, and every pre-existing file other than the manifest and activity log keeps its exact hash.
2. **Given** a workflow whose manifest lists step numbers with a gap, **When** it is resumed, **Then** the resume is refused as a damaged run and no file in the workflow folder changes.
3. **Given** a workflow whose manifest names a step whose raw image file is missing, or whose raw folder holds a raw image the manifest does not list, **When** it is resumed, **Then** the resume is refused as a damaged run and no file changes.
4. **Given** a workflow whose manifest is missing, unreadable, not valid JSON, or declares an unsupported schema version, **When** it is resumed, **Then** the resume is refused with the corresponding manifest error and nothing is written.
5. **Given** another operation or another process holds the output folder writer lock, **When** the workflow is resumed, **Then** the resume is refused as busy and nothing is written.
6. **Given** a capture or recording session is already active, **When** a resume is requested, **Then** it is refused as session active and the running session is untouched.
7. **Given** a workflow folder that is not an owned workflow inside the output root (no manifest, or a manifest naming a different workflow), **When** it is resumed, **Then** it is refused as an unowned target and nothing is written.

### User Story 2 - Continue at the next step number with the completion state back to In progress (Priority: P1)

A resumed workflow is marked In progress again: its completion state returns to In progress and its end date and completion date are cleared. The next screenshot taken is numbered after the last saved step, and no earlier file is overwritten. A completed run and an incomplete run behave the same way. If a file already occupies the name the next screenshot would take, the resume is refused instead of writing over it.

**Why this priority**: the workflow list and the review view read the completion state and the dates, and a resumed run must never destroy an earlier capture.

**Independent Test**: resume a completed workflow and an incomplete one, confirm the saved manifest reads completion In progress with an empty end date and an empty completion date, capture one more screenshot and confirm it is step N+1 with a previously unused file name; then place a file at the next step name and confirm resume is refused.

**Acceptance Scenarios**:

1. **Given** a completed screenshot workflow with an end date and a completion date recorded, **When** it is resumed, **Then** the saved manifest records completion `"InProgress"` with `endedAtUtc` and `workflowCompletedAtUtc` empty, while the original steps and every original file stay as they were.
2. **Given** an incomplete screenshot workflow with an end date recorded and no completion date, **When** it is resumed, **Then** the same In progress state is recorded and the steps and files are kept.
3. **Given** a resumed workflow with N saved steps, **When** a screenshot is captured, **Then** the new step is numbered N+1 with a file name no existing file uses and no existing raw or annotated file changes.
4. **Given** a file already sits at the file name the next screenshot would take, **When** the workflow is resumed, **Then** the resume is refused as a conflicting next file name and neither that file nor the manifest changes.
5. **Given** a workflow that was started but has no saved steps yet, **When** it is resumed, **Then** it resumes cleanly and the next capture is step 1.
6. **Given** the same workflow is resumed, closed, and resumed again, **When** the second resume finishes, **Then** new captures continue after the steps of the first resume in order without reusing a number.

### User Story 3 - The activity log keeps its history across resumed sessions (Priority: P1)

Every resume adds a new session marker to the workflow's activity log while keeping every earlier entry, the global sequence numbers continue in order, and control identifiers already published keep pointing at the same controls. A workflow whose activity log was written by the earlier log format (schemaVersion 1) still resumes: its legacy entries are kept in order and rewritten in the current format. A video workflow cannot be resumed.

**Why this priority**: the activity log is the tutorial's interaction evidence, and losing or renumbering old entries would silently corrupt it.

**Independent Test**: resume a workflow whose activity log holds entries from an earlier session and confirm the log now holds a new session marker after the prior entries with continuous sequence numbers and untouched prior entries; repeat with a legacy schemaVersion 1 log; then try to resume a video workflow.

**Acceptance Scenarios**:

1. **Given** a workflow whose activity log holds entries from one earlier session, **When** it is resumed, **Then** the log keeps every earlier entry exactly as it was, a new session-started marker is appended after them, and the sequence numbers continue from the last one without a repeat or a gap.
2. **Given** a workflow whose controls file has published control identifiers, **When** it is resumed and a new interaction references an existing control, **Then** that control keeps its original identifier, every published identifier is preserved, and new descriptors are added after the existing ones.
3. **Given** a legacy activity log with schemaVersion 1, **When** the workflow is resumed, **Then** every legacy entry is preserved in its original order and the rewritten log carries the current schema version with a new session marker appended after the legacy entries.
4. **Given** a legacy manifest with schemaVersion 1, **When** the workflow is resumed, **Then** its steps are kept and the manifest is rewritten in the current schema version.
5. **Given** a video workflow, **When** it is resumed, **Then** the resume is refused as video unsupported and nothing is written.
6. **Given** a workflow is resumed twice in a row, **When** both resumes finish, **Then** the log holds both session markers in the order they happened and every entry from before remains.

### User Story 4 - Every resume case is pinned by a test, and an interrupted resume keeps the run intact (Priority: P1)

The resume behaviour is pinned by focused automated tests: a completed run, an incomplete run, several resumes in a row, version 1 artifacts, an interruption part-way through a resume, and a file already sitting at the next step name. Every test compares the hashes of the pre-existing files and the manifest metadata before and after. An interruption leaves the workflow in its original state, with no temporary file and no lost entry, so the same resume can be retried and succeeds.

**Why this priority**: the card's own acceptance asks for these cases, and a resume that fails half-way must never leave the run unusable.

**Independent Test**: run the resume test set and confirm each named scenario has a test that asserts specific outcomes and compares hashes and metadata; inject a write failure at each write of a resume and confirm the workflow is unchanged and a retry succeeds.

**Acceptance Scenarios**:

1. **Given** a write fails while the resume saves the reopened manifest or the activity log, **When** the resume returns a failure, **Then** the manifest still records the old completion, end date, completion date and steps, the activity log keeps exactly its earlier entries, no temporary file is left, and a repeated resume with the fault removed succeeds.
2. **Given** the complete resume test set, **When** it runs, **Then** it includes a completed run, an incomplete run, multiple resumes of one workflow, a version 1 manifest and a version 1 activity log, an interrupted resume, and a conflicting next file name, and every one of them compares old hashes and manifest metadata.
3. **Given** the existing capture, stop, start over, rename, delete, edit steps, edit details and video tests, **When** the full test suite runs, **Then** every one of them still passes unchanged.

## Edge Cases

- A workflow folder with no manifest is not an owned workflow and is refused, not created.
- A manifest whose JSON cannot be read, or whose schema version is newer than the supported ones, is refused as unreadable or unsupported and the folder is untouched.
- A manifest whose capture mode is video is refused as video unsupported; a video workflow is never appended to.
- Steps numbered with a gap, a step whose raw image is missing, or a raw image the manifest does not list all count as a damaged run: refused, pending the explicit Edit steps repair.
- A raw folder may contain a subfolder (for example the unmatched holding folder): only the raw images sitting directly in the raw folder are checked.
- Annotated images are optional per step: a step with no annotated image is not damaged.
- A workflow with no saved steps is an undamaged incomplete run and resumes; its next capture is step 1.
- The next step name may collide with an existing file in the raw folder (or its annotated counterpart): the resume is refused and nothing is overwritten.
- The first session marker of the first session is untouched; each resume appends exactly one more marker after the last entry.
- A legacy activity log may hold entries with no controls file beside it: the legacy entries are kept, and controls start empty for the resumed session.
- A legacy manifest with schemaVersion 1 is upgraded only when resume writes it back; the saved steps keep their numbers, names and times.
- A resume that fails while holding the writer lock must release it, leave no temporary file, and leave the folder as it was.
- A second resume while a resumed session is still active is refused as session active.
- A workflow whose manifest names the workflow but whose folder name differs from the workflow name in the manifest is not an owned target.

## Requirements › Functional Requirements

- **FR-001**: Resuming MUST reopen an existing saved screenshot workflow from the manifest in its own owned folder and make that workflow the active session, without creating a new folder, a new manifest or a new take.
- **FR-002**: Resume MUST validate the saved run before changing anything: the manifest's steps MUST be numbered 1 to N in order with no gap, every step's raw image MUST exist in the raw folder, and no raw image sitting directly in the raw folder may be unknown to the manifest. When any of these fails, resume MUST refuse with a damaged-run error, write nothing, and leave the explicit Edit steps repair as the way forward.
- **FR-003**: Resume MUST take the output folder's writer lock before reading or writing workflow files and MUST release it when the resume ends, whether it succeeds or is refused. While another operation or another process holds that lock, resume MUST refuse as busy; while a capture or recording session is active, resume MUST refuse as session active.
- **FR-004**: A resume MUST NOT change any pre-existing step entry, raw image, annotated image, annotation file, review file or earlier activity entry. The only files it may rewrite are the workflow manifest and the activity log (plus the controls file, whose existing entries it MUST keep).
- **FR-005**: On resume the manifest completion MUST become In progress and `endedAtUtc` and `workflowCompletedAtUtc` MUST be cleared to empty, for a completed run and an incomplete run alike, keeping the started date and the step list; the activity log's own completion and end time MUST follow the same In progress state.
- **FR-006**: The first capture after a resume MUST take step number N+1 and a file name no existing file uses, and no pre-existing raw or annotated file may be overwritten. When a file already exists at the name the next step would take, resume MUST refuse as a conflicting next file name and change nothing.
- **FR-007**: Resume MUST append one new session-started marker to the activity log after all earlier entries and continue the global sequence numbers from the last prior entry upward, keeping every earlier entry and its sequence number unchanged.
- **FR-008**: Resume MUST keep published control identifiers stable: existing descriptors keep their identifiers, new descriptors continue after them, and the controls file MUST NOT drop or renumber existing entries.
- **FR-009**: Resume MUST read a legacy activity log (schemaVersion 1) and a legacy manifest (schemaVersion 1) through a version-aware read path that preserves every legacy entry, entry order and step, and write them back in the current schema version.
- **FR-010**: A video workflow MUST NOT be resumable; the resume MUST refuse with the existing video-unsupported error code and write nothing.
- **FR-011**: When a write fails part-way through a resume, the workflow MUST be left with its prior manifest content and prior activity entries, no temporary file, and a retry of the same resume MUST succeed.
- **FR-012**: Automated tests MUST cover a completed run, an incomplete run, multiple resumes of one workflow, version 1 manifest and activity artifacts, an interrupted resume and a conflicting next file name, and each MUST compare before-and-after SHA-256 hashes of every pre-existing file and the manifest metadata.
- **FR-013**: The shared service's Resume capture operation MUST perform the resume in place of today's not-available refusal, keeping the existing resume validation error codes (`InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestUnreadable`, `ManifestMissing`, `VideoResumeUnsupported`) and adding distinct codes for a damaged run (`ResumeDamaged`), a conflicting next file name (`ResumeConflict`) and a failed write (`ResumeFailed`).
- **FR-014**: Existing capture, stop, start over, rename, delete, edit steps, edit details, review, annotation and video behaviour and their tests MUST keep passing; the schema versions MUST NOT change and no package may be added.
- **FR-015**: The feature's task list MUST carry exactly one distinct numbered task line for each check C06.01, C06.02, C06.03 and C06.04, keeping each check ID on its own line, and the evidence MUST record a distinct result for the `04-manager` view as the integration contract for the Resume capture action owned by the management UI cards plus all five MCP dispositions.

## Key Entities

- **Workflow manifest** *(existing)*: the JSON file in a workflow folder holding the workflow name, capture mode, completion state, end date, completion date, started date and step list. Resume brings its completion back to In progress, clears the end date and the completion date, and keeps its steps.
- **Workflow step** *(existing)*: one saved screenshot entry with its number, file name, capture time, trigger and optional name and window title. Resume keeps every saved step and adds new ones after them.
- **Activity log** *(existing)*: the chronological interaction file beside the manifest, with a schema version, its own completion state and end time, and ordered events with a global sequence. Resume appends a new session marker and continues the sequence.
- **Controls file** *(existing)*: the companion file of deduplicated control descriptors referenced by short identifiers from the activity log. Resume keeps every identifier stable.
- **Resume result** (extended existing concept): the outcome of the Resume capture action, which is either an active session on the reopened workflow or a refusal with a specific error code that the management UI shows.
- **Capture session** *(existing)*: the live run that holds the active workflow, manifest, paths, activity log and control registry; resume opens a new session on an existing workflow instead of creating one.
- **Legacy workflow artifact** *(existing)*: a manifest or activity log written with schemaVersion 1 that still loads and resumes, and is rewritten in the current schema version.

## Success Criteria › Measurable Outcomes

- **SC-001**: In every resume test, every pre-existing file other than the workflow manifest and the activity log has the identical SHA-256 hash before and after, and the manifest's saved steps, names, capture times and triggers are identical.
- **SC-002**: After resuming a completed run and an incomplete run, the manifest reads completion `"InProgress"` with `endedAtUtc` and `workflowCompletedAtUtc` empty in 100 % of those tests.
- **SC-003**: In every resume test the first capture after resume is step N+1 with a file name that did not exist before, and no pre-existing file changes.
- **SC-004**: After each resume the activity log holds exactly the earlier entries in their original order followed by one new session marker, with sequence numbers continuing without a gap or repeat.
- **SC-005**: A legacy schemaVersion 1 activity log resumes with every legacy entry preserved in order and the rewritten file at the current schema version.
- **SC-006**: A damaged run, a conflicting next file name, a video workflow, a busy output folder and an active session each refuse with their specific error code and a byte-identical workflow folder.
- **SC-007**: An interrupted resume leaves the workflow's manifest and activity log with their prior content, leaves no temporary file, and a retry succeeds.
- **SC-008**: The full Workflow Screenshots test suite passes, the Release x64 build reports zero warnings and zero errors, and `pwsh -NoProfile -File eng/verify-ci.ps1` passes locally.
- **SC-009**: Each check C06.01 to C06.04 has its own task line and its own evidence result, and the `04-manager` view has a distinct documented result.

## Non-goals

- Building or changing the management window, the toolbar flyout or any other XAML; the management UI cards wire the Resume capture action and this card records the Core integration contract only.
- Resuming a video workflow, or changing how a video session pauses and resumes recording.
- Repairing a damaged run automatically; repair stays the explicit Edit steps action.
- Changing the manifest, activity log or controls schema versions, or keeping a version 1 artifact at version 1 after a resume.
- Changing Start, Start Over, Delete, Rename, Edit steps, Edit details, review or annotation behaviour.
- New dependencies, hosted CI, or any commit or push.

## Rules for this change

- No new package; keep xUnit with FluentAssertions, the shared temporary-folder fixture and the shared test clock.
- Core stays platform-neutral: no WinUI or windowing types.
- Keep existing public method signatures and error codes; the resume operation is added and behaviour is tightened without breaking callers.
- Tests write only under an owned temporary root and remove it afterwards; no real workflow folder is touched.
- One distinct Spec Kit task per check C06.01, C06.02, C06.03 and C06.04, each check ID on its own task line.
- Local verification only through `eng/verify-ci.ps1`; no commit, push or hosted workflow.
- Every rewrite of a stored file goes through the existing atomic temporary-file write and the existing manifest store, so a failed write leaves the previous file intact.

## Verification plan

1. Write failing reproduction tests first: one that resumes a saved screenshot workflow and currently finds no resume operation on the session (or the shared service refusing as not available), and one that resumes a completed workflow and shows its completion stays Completed instead of returning to In progress with cleared dates.
2. Add the smallest resume path that turns both reproductions green: reopen the saved manifest, validate contiguous steps and raw files, take the output folder writer lock, set In progress and clear the dates, load the activity log through a version-aware read, append the session marker, and continue control identifiers.
3. Add the regression tests for the four checks: a completed and an incomplete run resumed with hashes and metadata compared, multiple resumes in a row, version 1 manifest and activity log, an interrupted resume through the existing write fault hook, a conflicting next file name, damaged runs, a busy folder, an active session and a video workflow.
4. Run the focused resume tests, then the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` suite.
5. Build `MTM_WinUI3_Library.Workflow_Screenshots.slnx` in Release x64 and confirm zero warnings and zero errors.
6. Run `pwsh -NoProfile -File eng/verify-ci.ps1` locally through card closeout and confirm the local CI passes with both test suites green.
7. Record separate evidence results for C06.01 to C06.04 and the `04-manager` view, all five MCP dispositions in `mtm-mcp.json` beside the feature tasks, and the verification report lines in `mtm-verification.md`.

## Assumptions

- "Contiguous existing files" means the manifest's steps are numbered 1 to N in order with no gap, every step's raw image file exists directly in the raw folder, and no raw PNG sits directly in the raw folder that the manifest does not list. Annotated images are optional per step and subfolders such as the unmatched holding folder are not examined.
- A workflow with zero saved steps is an undamaged incomplete run and resumes; there is nothing to conflict with, so the first new step is step 1.
- "Clear the end and completion dates" means the manifest's `endedAtUtc` and `workflowCompletedAtUtc` are written as empty values, matching the existing In progress rule already used by Edit details; the activity log's own completion and end time follow the same In progress state.
- "A new session marker" is the same app-category `sessionStarted` event the first session writes, appended at the next global sequence number after the last existing entry; the log's started date stays the workflow's first start.
- A resumed session keeps the numbering width of the existing saved step file names, so the next step name matches the earlier ones.
- The next step name is checked against the raw folder and the annotated folder before anything is written.
- Resume is delivered as an operation on the platform-neutral capture session that the shared WinUI service calls from its Resume capture method; the existing resume validation codes stay the same and the new refusals use `ResumeDamaged`, `ResumeConflict` and `ResumeFailed`.
- No management window or toolbar flyout exists in this repository yet, so the `04-manager` view is recorded as the Core integration contract for the management UI cards.
- The `raw/unmatched` holding folder is not part of the contiguity check, and Edit steps remains the only explicit repair for a damaged run.

## Exact values to keep

- Check IDs `C06.01`, `C06.02`, `C06.03`, `C06.04`
- UI guide `04-manager`
- Manifest fields `schemaVersion`, `workflowName`, `captureMode`, `completion`, `endedAtUtc`, `workflowCompletedAtUtc`, `startedAtUtc`, `steps`
- Completion status values `"InProgress"`, `"Completed"`, `"Incomplete"`
- Capture modes `"screenshots"`, `"video"`
- Activity log fields `schemaVersion`, `events`, `sequence`, `action`, `completion`, `endedAtUtc`
- Activity log session marker action `sessionStarted` and stop action `sessionStopped`
- Current schema versions 1 (legacy) and 2 (current) for the manifest and the activity log
- Error codes `InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestUnreadable`, `ManifestMissing`, `VideoResumeUnsupported`, `SaveFailed`, `ResumeDamaged`, `ResumeConflict`, `ResumeFailed`
- Gate line `MTM-CONSTITUTION: PASS`
