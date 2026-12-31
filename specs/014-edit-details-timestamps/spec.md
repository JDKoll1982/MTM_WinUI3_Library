# Feature Specification: Edit details and completion timestamps

## What changes

Editing a saved workflow's display name, notes or completion status now keeps the workflow's dates accurate: marking a workflow In progress clears its end and completion dates, marking it Completed records both, and marking it Incomplete records its end date and clears its completion date. A locked file or a display name that already belongs to another workflow refuses the whole edit with a clear message and leaves every file and workflow as it was, so the same entries can be saved again once the problem is cleared, and a status edit never changes the captured screenshots, video or review files.

## User Scenarios & Testing

### User Story 1 - Edit a workflow's name, notes and read-only mode (Priority: P1)

An operator opens a workflow's details and changes the display name, writes or clears the notes field, and sees the capture mode as read-only text they cannot change. The display name change runs through the same transactional rename as the standalone rename command, so every file and embedded name follows the new name or nothing moves at all, and the notes are stored on the workflow manifest as metadata.

**Why this priority**: the display name and notes are the operator-editable identity of a workflow, and they must obey the rename safety rules already trusted elsewhere.

**Independent Test**: edit the details of a synthetic screenshot workflow with a new valid display name and new notes, verify the folder and manifest follow the new name, the notes are stored trimmed and the capture mode is unchanged; then edit a video workflow and verify its mode and video metadata are unchanged.

**Acceptance Scenarios**:

1. **Given** a saved screenshot workflow with existing notes, **When** its details are saved with a new valid display name and new notes, **Then** the workflow folder and manifest follow the new name through the transactional rename and the notes are stored on the manifest.
2. **Given** a workflow in Screenshots mode or Video mode, **When** its details are saved, **Then** the capture mode cannot be changed and a video workflow keeps its video metadata and video file.
3. **Given** notes that are blank or only spaces, **When** the details are saved, **Then** the workflow's notes are cleared.
4. **Given** the display name is left empty or unchanged, **When** the details are saved, **Then** the workflow keeps its current name and only the other fields change.

### User Story 2 - Completion status governs the end and completion dates (Priority: P1)

An operator sets the completion status of a workflow: In progress clears the end date and the completion date, Completed records both dates, and Incomplete records the end date and clears the completion date. The dates come from the time source the service is given, so the same rules hold in tests with a fixed clock. A notes-only save, or saving the same status again, keeps every date that was already recorded.

**Why this priority**: the completion dates are what the workflow list and the review view show and trust, so each transition has exactly one correct outcome.

**Independent Test**: with an injected clock, drive every transition in turn and compare the recorded end and completion dates with the expected values; then edit only the notes and compare the dates before and after.

**Acceptance Scenarios**:

1. **Given** a workflow with an end date and a completion date recorded, **When** its status is set to In progress, **Then** both dates are cleared and the status reads In progress.
2. **Given** a workflow with no end date and no completion date, **When** its status is set to Completed, **Then** both the end date and the completion date are recorded from the clock value.
3. **Given** a workflow that already has an earlier end date, **When** its status is set to Completed, **Then** the earlier end date is kept and the completion date is recorded from the clock value.
4. **Given** a workflow with a completion date recorded, **When** its status is set to Incomplete, **Then** the completion date is cleared and the end date is recorded from the clock value unless an end date was already recorded, which is kept.
5. **Given** a workflow with recorded dates, **When** only its notes are edited and no completion status is supplied, **Then** the end date, the completion date and the completion status are exactly as they were.
6. **Given** a workflow already marked Completed with both dates recorded, **When** it is saved as Completed again, **Then** both recorded dates are kept.

### User Story 3 - A hand-set status stays separate from captured and review evidence (Priority: P1)

The completion status an operator sets by hand is workflow metadata and nothing more. Saving it must leave the captured evidence alone: the screenshots, annotated images, video, review choices, annotation instructions, controls list and activity log stay exactly as they were, for both screenshot and video workflows. Clearing the notes field with an empty value behaves the same way.

**Why this priority**: a metadata edit must never be mistaken for, or overwrite, the evidence a reviewer relies on, and both capture modes must follow the same rules.

**Independent Test**: build a screenshot workflow with raw and annotated images and a review sidecar, and a video workflow with video metadata, exercise every status transition on both, and verify every file other than the manifest keeps its exact bytes while only the manifest's notes, status and dates change.

**Acceptance Scenarios**:

1. **Given** a screenshot workflow with raw images, annotated images, a review sidecar and an activity log, **When** its completion status is changed, **Then** every file other than the manifest keeps its exact bytes and the manifest's step list is unchanged.
2. **Given** a video workflow, **When** its status moves from Completed to Incomplete and back to Completed, **Then** the video file and the manifest's video details are unchanged and the dates follow the transition rules.
3. **Given** a workflow whose notes held text, **When** the details are saved with an empty notes field, **Then** the notes are cleared while the status and dates follow the rules above.
4. **Given** the workflow list, **When** the notes and status are saved, **Then** the list shows the saved notes and status and the capture mode and step or video count are unchanged.

### User Story 4 - Locked files and duplicate names refuse cleanly and keep the operator's entries (Priority: P2)

An operator saves details while the manifest file is held open by another program, or types a display name that already belongs to another workflow. The save is refused with a clear error, nothing on disk changes, no temporary file is left behind, and the dialog keeps the values the operator typed so the same save can be tried again once the lock is released or the name is changed.

**Why this priority**: a refused save must not leave half-applied edits, stray files, or force the operator to retype the whole form.

**Independent Test**: lock the manifest in the two ways Windows programs lock files, attempt saves that include notes, completion and a new display name, and verify the error code, an identical before and after workflow inventory with no temporary file; release the lock and repeat the same values and verify everything is applied. Then attempt a save naming an existing workflow.

**Acceptance Scenarios**:

1. **Given** the manifest cannot be read because another program holds it, **When** the details are saved, **Then** the save fails with the unreadable-manifest error, nothing in the workflow folder changes and no temporary file is left.
2. **Given** the manifest can be read but cannot be replaced because another program holds it, **When** the details are saved, **Then** the save fails with the save-failed error, the manifest bytes and the folder contents stay identical, no temporary file is left, and saving the same values after the lock is released succeeds with every value applied.
3. **Given** a draft that combines a new display name with notes and a completion status, **When** the rename part is refused because a file is locked, **Then** the workflow keeps its original name, the notes and status are not applied, and repeating the same draft after the lock is released applies the name, notes and status together.
4. **Given** another workflow already holds the requested display name, exactly or differing only by letter case, **When** the details are saved with that name, **Then** the save fails as a duplicate target, both workflows keep their exact contents and neither notes nor status change.

## Edge Cases

- Notes containing only spaces or line breaks are treated as an empty notes field and clear the notes.
- A display name that differs from the current name only by letter case is allowed, as it is for the standalone rename.
- A display name identical to the current name is treated as no rename and the other fields still save.
- Changing only the letter case or the notes does not disturb any recorded end date or completion date.
- A workflow already marked Completed with both dates recorded keeps them when saved as Completed again.
- A workflow marked Incomplete that already has an end date keeps that end date and only clears the completion date.
- A workflow with no manifest (a legacy folder) is refused with the missing-manifest error and nothing is written.
- A capture or recording session that is active, or another management action holding the output-folder lock, refuses the edit with the existing session-active or busy errors and changes nothing.
- A manifest whose text is not valid JSON is refused as unreadable, with the folder left untouched.
- A save that fails must not leave a temporary manifest file beside the manifest.
- The capture mode shown by the details view is read-only and never written by this edit.

## Requirements › Functional Requirements

- **FR-001**: Editing a display name through the workflow details MUST run through the existing transactional rename command and its validation, locking and rollback rules; when that rename is refused, the notes and completion status of the same save MUST NOT be applied.
- **FR-002**: Notes MUST be optional workflow metadata stored on the manifest: trimmed when they contain text, and cleared when missing, empty or whitespace only.
- **FR-003**: The capture mode MUST be read-only through the details edit: no input may change it, and a video workflow MUST keep its capture mode, video file and video metadata.
- **FR-004**: Completion status changes MUST use the service's injected UTC time source and follow these rules: In progress clears both the end date and the completion date; Completed records both the end date and the completion date from the clock when missing and keeps any already recorded value; Incomplete records the end date from the clock when missing and clears the completion date.
- **FR-005**: When no completion status is supplied, the completion status, the end date and the completion date MUST stay exactly as they were; saving the same status again MUST keep already recorded dates.
- **FR-006**: A hand-set completion status MUST remain workflow metadata only: the edit MUST NOT change captured steps, raw or annotated images, the video file or its metadata, the review file, the annotation file, the controls file or the activity log, and MUST NOT create or claim review evidence.
- **FR-007**: When the manifest cannot be read because it is locked, the edit MUST fail with the unreadable-manifest error and change nothing; when the manifest can be read but not written, the edit MUST fail with the save-failed error, leave the manifest bytes identical, leave no temporary file behind, and succeed when the same values are saved after the lock is released.
- **FR-008**: When a save combines a new display name with notes and completion, any refusal of the rename (invalid name, same name rules, duplicate target, locked file, session active, busy output folder, unowned target) MUST leave the workflow, its notes and its status untouched, and the same values MUST apply once the cause is removed.
- **FR-009**: A display name that collides with another workflow, exactly or ignoring letter case, MUST be refused with the duplicate-target error, with both workflows byte-identical and no notes or status change.
- **FR-010**: Automated tests MUST exercise every completion transition and the empty notes field for both screenshot and video workflows, using an injected clock and an owned temporary root, and MUST prove that every file other than the manifest keeps its exact hash.
- **FR-011**: Existing rename, delete, edit steps, session and video completion behaviour and their tests MUST keep passing; the manifest format and schema version MUST NOT change and no new package may be added.
- **FR-012**: The feature's task list MUST carry exactly one distinct numbered task line for each check C05.01, C05.02, C05.03 and C05.04, keeping each check ID on its own line, and the evidence MUST record a distinct result for the `10-details` view as the integration contract for the Edit details dialog owned by the management UI card plus all five MCP dispositions.

## Key Entities

- **Workflow manifest** *(existing)*: the JSON file inside a workflow folder that holds the workflow name, capture mode, notes, completion status, end date, completion date, step list and optional video details. This change edits only its notes, completion status, end date and completion date (and its name and file names indirectly through the rename).
- **Workflow completion status** *(existing)*: one of three values, In progress, Completed or Incomplete, stored on the manifest.
- **Workflow management result** *(existing)*: reports success or failure with an error code and message that the details dialog shows inline.
- **Edit details draft** (existing UI concept, not stored): the display name, notes and completion status the operator typed, plus the read-only capture mode. The dialog keeps the draft while an error is shown so the same values can be saved again.
- **Captured evidence** *(existing)*: raw and annotated images, the video, the review file, annotation file, controls file and activity log. This change never modifies it.

## Success Criteria › Measurable Outcomes

- **SC-001**: With a fixed clock, every completion transition in the tests yields the exact expected dates: In progress leaves both dates empty, Completed records both, and Incomplete records the end date and clears the completion date.
- **SC-002**: A notes-only save leaves the end date, completion date and status identical before and after in tests for both screenshot and video workflows.
- **SC-003**: In every details-edit test for screenshot and video workflows, every file in the workflow folder other than the manifest keeps its exact bytes.
- **SC-004**: In every locked-file test the save returns a failure code with a byte-identical workflow folder and no temporary file left behind, and repeating the same values after the lock is released succeeds.
- **SC-005**: Every duplicate-target attempt in the tests leaves both workflows byte-identical and changes neither notes nor status.
- **SC-006**: The full Workflow Screenshots test suite passes, the Release x64 build reports zero warnings and zero errors, and the local verification command `pwsh -NoProfile -File eng/verify-ci.ps1` passes locally.
- **SC-007**: Each check C05.01 to C05.04 has its own task line and its own evidence result, and the `10-details` view has a distinct documented result.

## Non-goals

- Building the workflow management window or the Edit details dialog; the management UI card builds them and this card records their integration contract.
- Resume capture, delete, start over or edit steps behaviour.
- Changing the manifest schema version, the rename engine's rules, or how the review view decides a full-workflow claim.
- Rewriting, re-encoding or annotating screenshots, video bytes or review files.
- New dependencies, hosted CI, or any commit or push.

## Rules for this change

- No new package; keep xUnit with FluentAssertions, the shared temporary-folder fixture and the shared test clock.
- Core stays platform-neutral: no WinUI or windowing types.
- Keep existing public method signatures and error codes; this change tightens behaviour without breaking callers.
- Tests write only under an owned temporary root and remove it afterwards.
- One distinct Spec Kit task per check C05.01, C05.02, C05.03 and C05.04, each check ID on its own task line.
- Local verification only through `eng/verify-ci.ps1`; no commit, push or hosted workflow.

## Verification plan

1. Write failing reproduction tests first for the Completed transition recording both dates and for a locked manifest save leaving no temporary file; then apply the smallest fix in the management command service and the manifest store.
2. Add the regression tests for all four checks: the rename-through-details and read-only mode cases, every transition with the injected clock and notes-only preservation, screenshot and video evidence untouched with the empty notes field, and locked files with retry plus duplicate-target refusal.
3. Run the focused edit-details tests, then the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` suite.
4. Build `MTM_WinUI3_Library.Workflow_Screenshots.slnx` in Release x64 and confirm zero warnings and zero errors.
5. Run `pwsh -NoProfile -File eng/verify-ci.ps1` locally through card closeout and confirm the local CI passes with both test suites green.
6. Record separate evidence results for C05.01 to C05.04 and for the `10-details` view, and all five MCP tool dispositions in `mtm-mcp.json` beside the feature tasks, and the verification report lines in `mtm-verification.md`.

## Assumptions

- "Completed records both" means the end date and the completion date are each recorded from the injected clock when missing, and an already recorded value is preserved, matching how a capture session keeps the completion time separate from the end time.
- "Keep manual completion distinct from visual release evidence" means a hand-set status writes only the manifest's notes, completion, end date and completion date and never touches captured, annotated, video, review, annotation, controls or activity files, and does not change how the review view evaluates completion.
- The display name edit delegates to the existing transactional rename, so its existing error codes and rules apply unchanged.
- The capture mode is read-only because the details edit has no input for it; the dialog shows it as static text.
- No management window or Edit details dialog exists yet, so the `10-details` view is recorded as the Core integration contract for the management UI card.
- A manifest locked exclusively cannot be read, so the edit fails as unreadable; a manifest locked for reading but not writing loads and fails at save, and the manifest store must leave no temporary file behind on that failure.
- The dialog keeps the operator's draft and re-enables Save after any refusal; at service level this is proven by repeating the identical values after the cause is removed.

## Exact values to keep

- Check IDs `C05.01`, `C05.02`, `C05.03`, `C05.04`
- UI guide `10-details`
- Manifest fields `workflowName`, `captureMode`, `notes`, `completion`, `endedAtUtc`, `workflowCompletedAtUtc`
- Completion status values `InProgress`, `Completed`, `Incomplete` (stored as `"InProgress"`, `"Completed"`, `"Incomplete"`)
- Capture modes `"screenshots"`, `"video"`
- Error codes `InvalidOutputRoot`, `InvalidName`, `SameName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestUnreadable`, `ManifestMissing`, `SaveFailed`, `TargetExists`, `RenameInvalidMap`, `RenameFailed`, `RenameRecoveryRequired`
- Concept dialog copy `Edit workflow details`, `Display name`, `Notes`, `Completion status`, `Mode Screenshots · Read-only`, `Cancel`, `Save changes`
- Gate line `MTM-CONSTITUTION: PASS`
