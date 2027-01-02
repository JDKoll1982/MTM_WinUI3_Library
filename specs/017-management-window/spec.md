# Feature Specification: Workflow management window

## What changes

People can open a workflow management window from the `Manage workflows…` command in the workflows menu on the title-bar button and see every saved workflow with its name, capture mode, completion status, step or video count, last activity and notes, alongside the folder path and the exact files that belong to the workflow they select. From that one window they can resume a capture, open a review, rename a workflow, edit its steps and details, delete it or open its folder, and edit step names and notes in place, while every management action stays locked out during a capture or recording session, errors are explained without losing edits, and the window is always left out of captures.

## User Scenarios & Testing

### User Story 1 - One window shows every saved workflow and the details of the selected one (Priority: P1)

An operator chooses `Manage workflows…` from the workflows menu on the title-bar button, and the workflow management window opens; choosing the command again while it is open brings the same window to the front instead of opening another. The left side shows a search box and a scrolling list of every workflow saved in the output folder (the folder the library writes workflow folders into, `docs/Tutorial Screenshots` by default), sorted by name. Each row shows the workflow's name, its capture mode (Screenshots or Video), its completion status (In progress, Completed or Incomplete), its step count for a screenshot workflow or its video count for a video workflow, and when it was last active. Selecting a row fills the right-hand detail pane with the workflow's notes, its full folder path and the exact names of its manifest (the file that records the workflow's steps and metadata) and its sidecar files (the activity log, controls file, review file, annotation file and video file), marking any that are not present. Typing in the search box narrows the list by name, and on a narrow window the detail pane moves below the list instead of squeezing it.

**Why this priority**: it is the window itself and the view every other action starts from. Card check C08.02, view `04-manager`.

**Independent Test**: with a synthetic output folder that holds a screenshot workflow with notes and steps, a video workflow and a workflow with a visible diagnostic, open the management window and confirm each row's five summary fields, the detail pane's notes, folder path and file names, the search filter and the narrow stacking.

**Acceptance Scenarios**:

1. **Given** a synthetic output folder holding workflows named `Add container`, `Receive material` and `Print Single Rack Label`, **When** the operator chooses `Manage workflows…`, **Then** one management window opens listing all three sorted by name.
2. **Given** the management window is already open, **When** `Manage workflows…` is chosen again, **Then** the existing window comes to the front and there is still exactly one management window.
3. **Given** a screenshot workflow named `Receive material` with four steps that was last active on a given local date, **When** its row is shown, **Then** the row shows `Receive material`, `Screenshots`, its completion status, `4` steps and that last activity date and time.
4. **Given** a video workflow with one video, **When** its row is shown, **Then** the row shows `Video` and the video count instead of a step count.
5. **Given** a selected row, **When** the detail pane is shown, **Then** it shows the workflow's notes, its full folder path and the exact names of its manifest, activity, controls, review, annotation and video files, and an entry whose file is absent is marked as not present.
6. **Given** the search box holds `rack`, **When** the operator types, **Then** only workflows whose name contains `rack` (in any letter case) remain in the list, and a search that matches nothing shows a no-matching message.
7. **Given** an output folder with no workflows, **When** the window opens, **Then** the window still opens and explains that there are no workflows.
8. **Given** the window is narrowed below its narrow breakpoint, **When** the width crosses it, **Then** the detail pane stacks below the list and the window needs no horizontal scrolling.

### User Story 2 - The selected workflow can be worked on from the window, including inline editing of step names and notes (Priority: P1)

With a workflow selected in the management window, the operator sees its actions below the details and can edit the workflow's notes and the names of its screenshot steps without leaving the window. The notes appear in a multiline box with a save and a cancel control; the step list shows each step's number, file name, step name, trigger and time, and one step's name can be edited in place and saved. The window offers the same actions as the workflows menu for the selected workflow: `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Open folder`, plus `Manage workflows…`, which brings this window to the front and reloads the list. A video workflow has no steps, so its step list and step editing are absent and its screenshot-only actions are disabled; its other actions stay enabled.

**Why this priority**: these are the per-workflow actions and inline edits the card requires, and they exercise the shared management path from inside the window. Card check C08.02, views `04-manager` and `05-steps`.

**Independent Test**: select a screenshot workflow holding two steps, edit one step name and save, edit the notes and save, then confirm the saved values appear in the row, the detail pane and the on-disk manifest; select the video workflow and confirm `Resume capture`, `Open review` and `Edit steps…` are disabled and no step list is shown.

**Acceptance Scenarios**:

1. **Given** a selected screenshot workflow, **When** its step list is shown, **Then** each row shows the step number, file name, step name, trigger and time.
2. **Given** a selected screenshot workflow, **When** the operator changes one step's name and saves, **Then** the change is sent once through the shared management path, the list refreshes and the new name appears in the step list and in the refreshed detail of that workflow.
3. **Given** a selected workflow with notes, **When** the operator edits the notes and saves, **Then** the notes are saved through the shared management path and the row and detail pane show the new notes; cancelling restores the saved notes.
4. **Given** a selected workflow, **When** the command row is shown, **Then** it lists `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`, `Open folder` and `Manage workflows…` in that order.
5. **Given** a selected video workflow, **When** the command row and step area are shown, **Then** `Resume capture`, `Open review` and `Edit steps…` are disabled, no step list or inline step editing is shown, and `Rename…`, `Edit details…`, `Delete…` and `Open folder` are enabled.
6. **Given** a workflow with a visible diagnostic or no readable manifest, **When** it is selected, **Then** its diagnostics are shown and every action except `Open folder` is disabled.
7. **Given** a selected screenshot workflow, **When** `Edit steps…` is chosen, **Then** the step editor shows its steps with number, file name, step name, trigger and time, `Move up` is disabled on the first step and `Move down` on the last, moving a step re-selects it and announces its new position, and deleting a step asks for confirmation before anything changes.
8. **Given** a workflow was renamed or edited successfully, **When** the list refreshes, **Then** the same workflow stays selected (under its new name after a rename) and its row is scrolled into view.

### User Story 3 - Rename, edit details and delete each use a focused dialog that keeps the selection and the draft safe (Priority: P1)

Each of the three actions that change a workflow's identity or remove it opens a dialog owned by the management window, attached to the window's root so it blocks only that window. `Rename…` opens a dialog titled with the current workflow name, a `New workflow name` box pre-filled with the current name and the old text selected, and `Rename` and `Cancel` buttons. `Edit details…` opens a dialog with the display name, a multiline `Notes` box, a `Completion` choice of In progress, Completed or Incomplete, a read-only capture mode line, and `Save` and `Cancel` buttons. `Delete…` opens a confirmation that shows the exact workflow name, the wrapped absolute folder path the operator is looking at and what deleting will do, with `Cancel` as the safe default and an explicitly destructive `Delete workflow` button.

**Why this priority**: these three dialogs are three of the card's required views and are where destructive or identity-changing mistakes happen. Card check C08.02, views `09-rename`, `10-details` and `11-delete`.

**Independent Test**: open each dialog against a synthetic workflow, cancel with `Escape` and with the cancel button (nothing changes), then complete a rename, a completion change from Incomplete to Completed and back to In progress, and a delete of a disposable synthetic workflow; confirm the list, the files on disk and the focus afterwards.

**Acceptance Scenarios**:

1. **Given** a selected workflow, **When** `Rename…` is chosen, **Then** a dialog opens on the management window with the current name in its name box, that old name selected, and `Rename` and `Cancel` buttons.
2. **Given** the rename dialog holds a valid changed name, **When** the operator presses Enter or chooses `Rename`, **Then** the rename runs once through the shared management path, the dialog closes only after the service succeeds, and the list shows and keeps the renamed workflow selected.
3. **Given** the rename dialog holds an invalid name, the current name unchanged, or a name that already exists, **When** the operator submits, **Then** the dialog stays open, the refusal is shown in an InfoBar inside the dialog, and the typed text is kept.
4. **Given** the rename dialog is open, **When** the operator presses Escape or chooses `Cancel`, **Then** the dialog closes and nothing on disk or in the list changes.
5. **Given** the edit details dialog is open, **When** the operator changes the completion from Incomplete to Completed and chooses `Save`, **Then** one commit saves name, notes and completion through the shared management path and the list and detail pane refresh.
6. **Given** the edit details dialog is open on a short window, **When** the content does not fit, **Then** the dialog scrolls inside itself and `Save` and `Cancel` stay reachable.
7. **Given** the edit details dialog is saving, **When** the operation runs, **Then** `Save` is disabled until it finishes and a failed field is marked inline next to that field; when the dialog closes, focus returns to the control that opened it.
8. **Given** the delete confirmation is shown for a workflow, **When** the operator presses Escape or chooses `Cancel`, **Then** nothing is deleted and the selection is unchanged.
9. **Given** the delete confirmation shows the exact name and folder, **When** the operator chooses `Delete workflow`, **Then** the delete is sent once with the exact workflow name and folder path the operator saw, and the list entry is removed only after the service confirms the delete.
10. **Given** a delete fails, **When** the service refuses it, **Then** the workflow stays in the list, stays selected and the refusal is shown in an InfoBar in the window.

### User Story 4 - Commands stop while a session runs, come back the moment it stops, and errors never lose the edit (Priority: P1)

While a capture or recording session is active, every management command in the window, including the inline saves and the dialog primary buttons, is disabled, and the window says that management is paused until the session stops. The moment the session stops, from the title-bar button, its menu, a hotkey or the capture window, every command is enabled again without the operator closing and reopening the management window. If a session starts between a command being available and the command running, the command is refused with the session-active refusal and nothing changes. Any refusal the service returns, whether a locked file, an invalid or unchanged name, an existing target, a workflow that has gone, a video-only restriction or a failed step edit, appears in an InfoBar (the inline message bar that sits above the window's content) with its code and message, and the window or dialog stays open with the operator's typed text and selected workflow intact.

**Why this priority**: the session lock and the no-lost-edit error reporting are the safety behaviour the card makes mandatory. Card check C08.03.

**Independent Test**: with the management window open, start a synthetic capture session, confirm every command is disabled and a dispatch attempt changes nothing, stop the session and confirm every command is enabled at once without reopening; then force a locked file, an invalid name and an existing target and confirm the InfoBar text, the kept draft and the kept selection.

**Acceptance Scenarios**:

1. **Given** the management window is open while no session is active, **When** a capture session starts, **Then** every management command in the window becomes disabled and the window explains that management is paused.
2. **Given** a session stops while the management window is open, **Then** every command that the selected workflow allows is enabled again without reopening the window.
3. **Given** a video recording session is active, **Then** the same lockout applies as for a screenshot session.
4. **Given** a command was enabled when a session started, **When** that command is dispatched, **Then** the shared management path refuses it with the session-active refusal and makes no change on disk or in the list.
5. **Given** a rename or notes save fails because the target file is locked, **When** the refusal returns, **Then** an InfoBar shows the refusal and the typed text and selected workflow are still present.
6. **Given** the operator submits an invalid name or one that already exists, **When** the refusal returns, **Then** the InfoBar shows the refusal and the draft text and selection are preserved.
7. **Given** an error InfoBar is open, **When** the next action succeeds, **Then** the error InfoBar closes and the new state is shown.

### User Story 5 - The window never becomes evidence and one command path serves every surface (Priority: P1)

The management window is one of the library's own windows: it is registered as internal before it is first shown and unregistered the moment it closes, so it never appears in the workflow list and never shows up in a captured screenshot or recording of the host application, exactly like the capture and review windows. Every action the window offers, including its inline saves and its dialog commits, goes through the same shared management path that the title-bar workflows menu already uses, so the session check, the missing-target check, the video restrictions and the error codes are the same no matter which surface started the action.

**Why this priority**: the card makes internal registration mandatory and records that the window reuses the existing command layer. Card check C08.01.

**Independent Test**: with the test host running a synthetic workflow, open the management window from the workflows menu, confirm the window is not one of the listed workflows and is absent from a host capture, close it and confirm it is no longer tracked as internal; then confirm through tests that the window's commands reach the service only through the shared management path.

**Acceptance Scenarios**:

1. **Given** the management window is opened from `Manage workflows…`, **When** it is shown, **Then** it was registered as an internal window before it first appeared.
2. **Given** the management window is open, **When** the host window is captured or recorded, **Then** the management window is not part of the capture and it does not appear in the workflow list.
3. **Given** the management window is closed, **When** it has closed, **Then** it is no longer tracked as an internal window.
4. **Given** an action is started in the management window, **When** it runs, **Then** it calls the same shared management command path the workflows menu uses and never the screenshot service's management operations directly.
5. **Given** a workflow is missing when an action runs, **When** the shared path refuses it, **Then** the missing-target refusal is shown in the InfoBar and the list refreshes to the workflows that exist.

### User Story 6 - Keyboard, theme and layout rules hold, including while the session state changes with the window open (Priority: P1)

The window is usable with the keyboard alone in a logical focus order, every interactive control has a stable automation identifier and a readable name, status changes are announced politely, `Escape` and `Cancel` close dialogs without acting, the destructive delete button is never what Enter picks by default, and focus returns to the control that opened a dialog. All colours come from the application's theme resources, spacing follows the four-pixel scale (16 at the outer edge, 12 between groups, 8 between related controls, 4 inside dense areas), text wraps or ends in an ellipsis inside flexible containers instead of fixed heights, and the layout switches to a narrow arrangement when the window is narrowed. Session state changes that happen while the window is already open are reflected immediately, and the step editor stacks its columns on a narrow width.

**Why this priority**: the card requires these rules and asks for a test of active state changes with the window already open. Card check C08.04.

**Independent Test**: with the management window open on the running test host, traverse every command by keyboard only, cancel each dialog with Escape and confirm focus returns, switch the theme and narrow the window, start and stop a synthetic session while the window stays open, and confirm the enable states change live with no horizontal scrolling.

**Acceptance Scenarios**:

1. **Given** the management window is open, **When** the operator traverses only with the keyboard, **Then** every command and editable field can be reached in a logical order and activated without a pointer.
2. **Given** any interactive control in the window or a dialog, **Then** it has a stable automation identifier and a readable automation name, and status or error messages are announced politely.
3. **Given** a dialog is open, **When** the operator presses Escape or chooses `Cancel`, **Then** the dialog closes without acting and focus returns to the control that opened it.
4. **Given** the delete confirmation is open, **Then** Enter does not delete anything unless the destructive button itself has focus.
5. **Given** the window is shown in light, dark and high-contrast themes and at enlarged text, **Then** all text stays readable and no colour is hard-coded outside the theme resources.
6. **Given** the window is narrow, **When** its width crosses the narrow breakpoint, **Then** the detail pane stacks below the list and the step editor stacks its columns into rows, with no forced horizontal scrolling.
7. **Given** the window is already open, **When** a capture or recording session starts and later stops from another surface, **Then** the command enable states change while the window stays open, without reopening it.
8. **Given** the window is closed while an update is pending, **Then** the closed window receives no update and nothing throws.

### User Story 7 - Every behaviour is pinned by tests written first and proven by live inspection of all five views (Priority: P2)

Each required behaviour starts with a failing focused test in the WinUI facade test project that reproduces the gap before any implementation, the smallest change turns it green, and a regression test stays behind for it. The five linked views (`04-manager`, `09-rename`, `10-details`, `05-steps`, `11-delete`) are each checked against their guide and picture on the live test host using synthetic content only, and one distinct result is recorded for each view and for each of the four card checks.

**Why this priority**: the card is evidence-gated, and the kit requires a failing reproduction first with a distinct task per check. Card checks C08.01 to C08.04, all five views.

**Independent Test**: run the focused WinUI facade tests and the full local suites, then inspect the built test host with the Windows UI Automation tools and record each view's observation and difference.

**Acceptance Scenarios**:

1. **Given** the new behaviours, **When** their tests are run before the change, **Then** they fail for the expected reason, and after the change they pass.
2. **Given** the built test host with synthetic workflows, **When** the management window is opened and each of the five views is exercised, **Then** one distinct live observation is recorded for each view, including differences from its picture.
3. **Given** the card is closed, **Then** its evidence records one distinct result per check C08.01 to C08.04, one distinct result per view, and all five tool dispositions.

## Edge Cases

- An empty output folder, or a folder where every candidate was skipped, shows a plain message and leaves every action disabled.
- A selected workflow is removed or renamed on disk while the window is open: the next action returns the missing-target refusal in the InfoBar and the list refreshes without crashing the selection.
- A workflow that has diagnostics or no readable manifest shows its diagnostics and allows only `Open folder`.
- A video workflow shows its video count, has no step list or step editing, and disables `Resume capture`, `Open review` and `Edit steps…`.
- An inline step name or notes edit that is unchanged or invalid is refused with an InfoBar, and the draft and selection stay as they were; cancelling restores the saved value.
- Saving empty notes is allowed.
- A rename that only changes letter case is allowed and the row shows the new letter case.
- A locked file during rename, details or delete shows the locked-file refusal, keeps the selection and keeps the draft in an open dialog.
- A delete that leaves a cleanup notice or leftover path shows both in the InfoBar, and the list reflects what is actually on disk.
- A session that starts while a dialog is open disables the dialog's primary button and refuses submission; a session that stops re-enables it without closing the dialog.
- A session that starts between a command being enabled and dispatched is refused with the session-active refusal and changes nothing.
- Long workflow names, folder paths and notes wrap inside flexible containers with no clipping and no horizontal scrolling.
- In the step editor, `Move up` is disabled on the first step and `Move down` on the last; deleting the only step still asks for confirmation and reports what the service decides; no image bytes change.
- Closing the management window while an action is running causes no update to the closed window; reopening creates one fresh window with a fresh list.
- Choosing `Manage workflows…` several times while the window is open never creates a second management window.
- A workflow name with non-Latin letters displays and searches normally.
- Light, dark, high-contrast themes and enlarged text keep every label readable and every control reachable.

## Requirements › Functional Requirements

- **FR-001**: Choosing `Manage workflows…` MUST open one library-owned workflow management window, or bring the already open window to the front; a second management window MUST NOT be created while one is open.
- **FR-002**: The shared workflow screenshot service's management entry point MUST open or activate that window instead of reporting management as unavailable, and MUST return its existing refusal unchanged when the window cannot be shown.
- **FR-003**: The management window MUST register itself as an internal library window before it is first shown, MUST unregister when it closes, and MUST be excluded from workflow discovery and from every capture or recording of the host while it is open.
- **FR-004**: Every management action in the window, including inline saves and dialog commits, MUST go through the one shared management command path the title-bar workflows menu uses.
- **FR-005**: The window MUST list every workflow the shared service returns, in the order returned (sorted by name), and each row MUST show the workflow name, capture mode (`Screenshots` or `Video`), completion status (`In progress`, `Completed` or `Incomplete`), the step count for a screenshot workflow or the video count for a video workflow, and the last activity time.
- **FR-006**: The window MUST provide a search box that filters the list case-insensitively by workflow name as the operator types, shows a no-matching message when nothing matches, and restores the full list when cleared.
- **FR-007**: Selecting a workflow MUST show in the detail pane its notes (or a clear empty state), its full folder path and the exact names of its manifest, activity, controls, review, annotation and video files, marking each file that is absent as not present; the folder path MUST be selectable.
- **FR-008**: The window MUST offer inline editing of workflow notes and of each screenshot step's name, each with save and cancel, committing through the shared management path and leaving image and video bytes untouched.
- **FR-009**: The window MUST offer, for the selected workflow and in this order, the actions `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Open folder`, plus `Manage workflows…`, which brings the window to the front and reloads the list from the service.
- **FR-010**: For a video workflow the window MUST disable `Resume capture`, `Open review` and `Edit steps…`, show no step list or step editing, and keep `Rename…`, `Edit details…`, `Delete…` and `Open folder` enabled.
- **FR-011**: For a workflow with diagnostics or without a readable manifest, the window MUST show the diagnostics and disable every action except `Open folder`.
- **FR-012**: `Edit steps…` MUST show a step editor for the selected screenshot workflow listing each step's number, file name, step name, trigger and time and allowing one step operation at a time: rename a step, move it up or down, or delete it after confirmation; `Move up` MUST be disabled on the first step and `Move down` on the last; after a move the moved step MUST be re-selected and its new position announced.
- **FR-013**: After a successful rename, details edit, step edit or delete the window MUST reload the list and detail pane from the service, keep the same workflow selected (under its new name after a rename) with its row scrolled into view, and after a delete select the nearest remaining workflow or none when the list is empty.
- **FR-014**: Every management command in the window MUST be disabled for as long as any capture or recording session is active in either mode, and MUST be re-enabled as soon as the session stops, whether the session starts or stops from the title-bar button, a hotkey or the capture window, and without the window being reopened.
- **FR-015**: A command dispatched after a session has started MUST be refused with the shared session-active refusal and MUST change nothing.
- **FR-016**: A refusal from the service MUST be shown in an InfoBar with its error code and message, inside the window or inside the dialog that caused it, and MUST leave the window or dialog open with the operator's draft text and selected workflow or step intact.
- **FR-017**: A successful action MUST clear an earlier error InfoBar, the InfoBar MUST be dismissible, and showing it MUST NOT take focus away from an edit in progress.
- **FR-018**: `Rename…` MUST open a dialog on the management window with a `New workflow name` box holding the current name selected, and `Rename` and `Cancel` buttons; Escape and `Cancel` MUST close without changing anything; Enter MUST submit only a valid, changed name; an invalid, unchanged or colliding name MUST keep the dialog open with the refusal in the dialog's InfoBar; the list MUST refresh only after the service succeeds; a session that starts while the dialog is open MUST disable submission.
- **FR-019**: `Edit details…` MUST open a dialog on the management window with the display name, a multiline `Notes` box, a `Completion` choice of `In progress`, `Completed` and `Incomplete`, a read-only capture mode line, and `Save` and `Cancel`; the dialog MUST scroll inside itself on short windows; one `Save` MUST commit name, notes and completion through the shared management path; `Save` MUST be disabled while the operation runs; a failed field MUST be marked inline next to that field; focus MUST return to the control that opened the dialog when it closes.
- **FR-020**: `Delete…` MUST open a confirmation on the management window showing the exact workflow name, the wrapped absolute folder path and what deleting does, with `Cancel` as the default button and a destructive `Delete workflow` button; Escape MUST NOT delete; the delete MUST carry the exact workflow name and folder path the operator saw; the list entry MUST be removed only after the service confirms; a failed delete MUST keep the selection and show the refusal in an InfoBar.
- **FR-021**: The window and its dialogs MUST take every colour from the application's theme resources with no literal colours or fixed font sizes, MUST follow the four-pixel spacing scale (16 outer padding, 12 between groups, 8 between related controls, 4 inside dense sections), and MUST let text wrap or end in an ellipsis in flexible containers rather than fixed heights.
- **FR-022**: The window MUST switch to a narrow layout through a visual state driven by an adaptive trigger on a measured content width, stacking the detail pane below the list with no forced horizontal scrolling and keeping the command row reachable; the step editor MUST stack its columns into rows at narrow widths.
- **FR-023**: Every interactive control MUST carry a stable automation identifier using the `Workflow.Manager` or `Workflow.Steps` prefix and a readable automation name; status and error messages MUST be announced politely; every command MUST be reachable with the keyboard alone in a logical focus order; a dialog MUST move focus into it on open and return focus to the control that opened it on close or cancel.
- **FR-024**: While the window is open, a change to the active-session state MUST update its command enable states and its paused-during-session message live, and activating the window again MUST reload the list from the service.
- **FR-025**: UI updates MUST be marshalled to the window's dispatcher, and subscriptions to service state changes MUST be removed when the window closes, so a closed window is never updated.
- **FR-026**: The window and its view model MUST be resolved through the library's single existing registration extension, using existing services only, with no new package or dependency.
- **FR-027**: `Manage workflows…` chosen from the title-bar workflows menu while the management window is open MUST bring that window to the front and reload its list rather than opening another window.

## Key Entities

- **Workflow summary (existing)**: one saved workflow as the shared service's list returns it, carrying the name, folder path, capture mode, completion status, step count, video count, last activity, notes, manifest and sidecar file names and diagnostics. This change displays it and does not reshape it.
- **Step row (existing)**: one numbered screenshot step with its file name, step name, trigger and timestamp, as the existing step listing returns it. Not reshaped.
- **Step edit request (existing)**: one step operation (rename, move up, move down or delete) with its confirmation flag, as the existing step editing contract accepts it. Not reshaped.
- **Management command layer (existing)**: the shared path between the title-bar menu and the management window that rechecks the active-session lock, the workflow's presence and the video restrictions before it dispatches. Reused, not changed.
- **Management window (new)**: the library-owned window holding the search box, workflow list, detail pane, inline editors and command row; one instance per shared service; registered as internal while open.
- **Rename dialog, Edit details dialog, Delete confirmation dialog (new)**: modal content owned by the management window, each keeping its own draft, its inline InfoBar and its commit button state.

## Success Criteria › Measurable Outcomes

- **SC-001**: Choosing `Manage workflows…` with 3 or more synthetic workflows shows all of them, sorted, in 1 of 1 attempts; choosing it again while the window is open leaves the number of management windows at 1.
- **SC-002**: For every listed workflow, 100% of the five summary fields (name, mode, completion, step or video count, last activity) match the service's list data, and the selected workflow's notes, folder path and present file names match the files on disk 100%.
- **SC-003**: An inline save of one step name and of the workflow notes persists to disk and is visible in the refreshed row and detail pane in 1 of 1 attempts.
- **SC-004**: Each of the seven per-workflow actions dispatches through the shared management path exactly once and produces the service's outcome; a video workflow shows `Resume capture`, `Open review` and `Edit steps…` disabled in 100% of inspections.
- **SC-005**: While a capture or a recording session is active, 0 management commands can run from the window; after Stop, every allowed command is enabled again without the window being reopened, on the first state notification.
- **SC-006**: A locked file, an invalid name and an existing target each leave the draft text and the selection intact and show an InfoBar with the refusal's code and message in 1 of 1 attempts.
- **SC-007**: The management window appears in 0 workflow lists and in 0 of 3 host captures taken while it is open, and after it closes 0 internal-window registrations remain.
- **SC-008**: With keyboard only, 100% of commands and editable fields in the window are reachable; 100% of interactive controls have a non-empty automation identifier and name; each dialog closes on Escape and returns focus to its opener in 1 of 1 attempts.
- **SC-009**: At a narrow width, the window shows 0 horizontal scrollbars and every command stays reachable; at 200% text, 0 labels are clipped.
- **SC-010**: The new window and dialogs contain 0 hard-coded colour values and 0 hard-coded font sizes, and all spacing uses the four-pixel scale.
- **SC-011**: All automated suites pass (Factory Wayfinding 89, Workflow Screenshots 335 or more, WinUI facade 36 or more) and `pwsh -NoProfile -File eng/verify-ci.ps1` passes locally with 0 warnings and 0 errors.
- **SC-012**: The card evidence records one distinct result per check `C08.01` to `C08.04`, one distinct result per view `04-manager`, `09-rename`, `10-details`, `05-steps` and `11-delete`, and all five tool dispositions, and the failing reproduction tests are shown to fail before the change and pass after.

## Non-goals

- Changing any workflow operation, its error codes, its file formats or schema versions: rename, delete, edit steps, edit details, resume, review and open folder are already implemented and verified; this change only shows them in a window.
- Changing the title-bar workflows menu built by card C07, the initialize window, the review window, the capture pipeline, video recording, hotkeys or settings.
- Any other card (no C07, E, F, S, W, H or Z work).
- Adding packages or dependencies, or replacing the shared management command path.
- Watching the output folder for changes made outside the window; the list reloads on open, on activation, after each successful action and when `Manage workflows…` is chosen again.
- Reproducing the mockups' fictional palette, navy title bar, footer, shadows and sample text; the host chrome and theme resources are used instead.
- Committing or pushing the work, or creating or triggering GitHub Actions workflows.

## Rules for this change

- No new package; the existing stack only (.NET 10, Windows App SDK 2.7.0, x64).
- Follow the constitution: views bind with `x:Bind` only, state and commands live in the view model and the shared command layer, code-behind holds only window, focus and view plumbing, Core stays platform-neutral, new types register through `AddWorkflowScreenshots`, public surfaces carry XML documentation, names use the repository prefixes and file-scoped namespaces, and layouts use theme resources with automation properties on interactive and live surfaces.
- The management window reuses the existing shared management command path; it never calls the service's management operations directly.
- One distinct T-numbered Spec Kit task per card check `C08.01`, `C08.02`, `C08.03` and `C08.04`, each check ID on its own task line, plus separate tasks for tests, documentation and evidence; tick a card checkbox only after its test or inspection passes.
- Failing reproduction first, then the smallest change that turns it green, then a regression test; focused tests live in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` (xUnit and FluentAssertions, windowless facade tests).
- Only files C08 and this spec require. Do not edit `copilot-muse-bridge/`, the test host's `MarqueeText` or NuGet changes, unrelated libraries or existing generated files; preserve pre-existing work and ask John before deleting anything.
- Synthetic workflows and synthetic data only; never weaken the internal-window exclusion to gather evidence.
- Local CI only through `pwsh -NoProfile -File eng/verify-ci.ps1` (the focused `-Library Screenshots` mode where the card directs); never create or trigger `.github/workflows/*.yml`; do not commit or push.
- On John's machine, live UI checks use short bounded waits or polling of roughly 100 to 250 ms only until the expected state is observed, never fixed multi-second pauses.
- English only for output, comments and documentation.
- Keep `Workflow_Screenshots_Spec.md` and `docs/workflow-screenshots/README.md` in sync where this change makes a statement stale, and keep every stored schema version unchanged.

## Verification plan

1. Write the failing reproductions first in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests`: a test that asks the shared service's management entry point for the management window and expects it to open rather than report management as unavailable, a test on the management view model that expects the list projection, summary fields, detail fields and enable rules for screenshot, video and diagnostic workflows, and a test that expects commands to be refused with the session-active refusal while a session is active and re-enabled on the next state change. All three fail before the change.
2. Add the smallest management window, view model and service wiring that turns them green: register the window as internal before it is first shown and unregister on close, register the view model and window in `AddWorkflowScreenshots`, route every action through the shared management path, and subscribe to service state changes with dispatcher marshalling and unsubscription on close.
3. Add the regression tests for `C08.01` to `C08.04`: summary fields and counts per mode, detail pane contents and absent-file marking, search filtering, inline step-name and notes saves, per-action dispatch through the shared path, video and diagnostic enable rules, selection and scroll restoration, refusal InfoBar state with draft and selection preserved, live enable-state change with the window open, and the managed-window tracking contract.
4. Build the test host, launch it with synthetic workflows under its temporary output root, and inspect the management window with the Windows UI Automation tools: list and summary fields, detail pane, search, inline edits, each dialog, keyboard traversal, escape and focus return, narrow layout, light and dark themes, and a capture taken while the window is open to confirm it is excluded; compare each of the five views with its guide and picture at normal and narrow widths and record the differences.
5. Record one distinct live observation for each view `04-manager`, `09-rename`, `10-details`, `05-steps` and `11-delete`, and one distinct result for each check `C08.01` to `C08.04`, in `MTM_DeepSeek/.run/C08.json`; record all five tool dispositions in `specs/017-management-window/mtm-mcp.json`; write `specs/017-management-window/mtm-verification.md` with the verify, review and TDD results.
6. Run the focused WinUI facade tests, the full Workflow Screenshots suite and the local gate `pwsh -NoProfile -File eng/verify-ci.ps1` (or its focused Screenshots mode) and record the counts and exit values, leaving any failure visible.
7. Ticking each card checkbox only after its test or inspection passes, run `python -B MTM_DeepSeek/tools/flow.py status` and `next` before `finish`.

## Assumptions

- The management window's title is `Workflow Screenshots Management`, following the existing window titles; no guide pins it.
- The narrow breakpoint is chosen from measured minimum content widths, as the construction recipe asks, rather than a fixed screen size.
- The verified step-editing contract (card C03) accepts one step operation per request (rename, move up, move down or delete), so the step editor commits one operation at a time with confirmation for deletion; the guide's draft collection is realised as the draft for the step name being edited plus the per-operation commits, and no Core change is made.
- The destructive delete button in the management window reads `Delete workflow` as the guide states; the toolbar menu's own dialog from card C07 is left unchanged.
- The rename dialog submits on Enter when the draft is a valid, changed name and otherwise keeps Enter without effect; `Cancel` remains the button Escape triggers.
- Reusing the existing shared management path means the existing refusals and their messages are shown as returned, with the code together with the message.
- Diagnostics on a workflow come from the existing list result; the window shows them and disables everything except `Open folder`, matching the toolbar menu's rule.
- The window reloads the list when it is activated again, after every successful action and when `Manage workflows…` is chosen again; it does not watch the folder.
- The existing internal-window helper stays internal; the registration contract is proven through a focused test seam chosen in the plan or, where no seam is available, through live confirmation on the test host.
- Live evidence uses the built test host with synthetic workflows only, and the test host receives no change beyond what the card requires to open the management window through its existing button.
- The card checkboxes in `MTM_DeepSeek/tasks/C08.md` are ticked only after their test or inspection passes, and the local CI runs only through `eng/verify-ci.ps1`.

## Exact values to keep

- Card ID `C08`; card check IDs `C08.01`, `C08.02`, `C08.03`, `C08.04`; card file `MTM_DeepSeek/tasks/C08.md`; evidence file `MTM_DeepSeek/.run/C08.json`; feature directory `specs/017-management-window`; MCP record `specs/017-management-window/mtm-mcp.json`; verification report `specs/017-management-window/mtm-verification.md`
- UI view IDs `04-manager`, `09-rename`, `10-details`, `05-steps`, `11-delete`; guides and pictures `MTM_DeepSeek/ui/04-manager.md`, `MTM_DeepSeek/ui/04-manager.png`, `MTM_DeepSeek/ui/09-rename.md`, `MTM_DeepSeek/ui/09-rename.png`, `MTM_DeepSeek/ui/10-details.md`, `MTM_DeepSeek/ui/10-details.png`, `MTM_DeepSeek/ui/05-steps.md`, `MTM_DeepSeek/ui/05-steps.png`, `MTM_DeepSeek/ui/11-delete.md`, `MTM_DeepSeek/ui/11-delete.png`
- Proposed types and members from the guides: `Window_WorkflowScreenshots_Manage` at `MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Manage.xaml`, `ViewModel_WorkflowScreenshots_Manage`, `SelectedWorkflow`, `DraftNotes`, `SelectedStep`, `IsBusy`
- Existing types and members reused: `Helper_WorkflowScreenshotInternalWindows` (`Register`, `Unregister`, `Contains`); `Service_WorkflowScreenshotManagementCommands` (`ResumeCaptureAsync`, `OpenReviewAsync`, `RenameAsync`, `ListStepsAsync`, `EditStepsAsync`, `EditDetailsAsync`, `DeleteAsync`, `OpenFolderAsync`, `ManageWorkflowsAsync`); `IService_WorkflowScreenshotService` (`OpenManagementWindow`, `ListWorkflows`, `ResumeWorkflowAsync`, `OpenReviewAsync`, `RenameWorkflowAsync`, `EditWorkflowDetailsAsync`, `ListWorkflowStepsAsync`, `EditWorkflowStepsAsync`, `DeleteWorkflowAsync`, `OpenWorkflowFolderAsync`, `StateChanged`, `IsCapturing`, `ActiveWorkflowName`); `Model_WorkflowScreenshotWorkflowSummary`, `Model_WorkflowScreenshotManagementResult`, `Model_WorkflowScreenshotStepEditRequest`, `Model_WorkflowScreenshotStepListResult`, `Model_WorkflowScreenshotStepListRow`; `AddWorkflowScreenshots`
- Existing action labels: `Existing workflows`, `Manage workflows…`, `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`, `Open folder`
- Dialog copy: `Rename`, `Cancel`, `Save`, `Delete workflow`, `New workflow name`, `Display name`, `Notes`, `Completion`, `Step`, `Operation`, `In progress`, `Completed`, `Incomplete`, `Screenshots`, `Video`
- Existing messages: `A capture or recording session is active. Stop it before managing workflows.`; `Resume capture is available for screenshot workflows only.`; `Review is available for screenshot workflows only.`; `Edit steps is not available for video workflows, which have no steps.`; `No workflows found in the output folder.`
- Error codes: `SessionActive`, `TargetMissing`, `Busy`, `InvalidName`, `InvalidOutputRoot`, `ManifestMissing`, `ManifestUnreadable`, `SameName`, `RenameFailed`, `RenameInvalidMap`, `RenameRecoveryRequired`, `UnownedTarget`, `ConfirmationRequired`, `ConfirmationMismatch`, `DeleteFailed`, `CleanupFailed`, `DeleteRecoveryRequired`, `StepEditFailed`, `StepEditInvalidMap`, `StepEditRecoveryRequired`, `SaveFailed`, `OperationFailed`, `ResumeDamaged`, `ResumeConflict`, `ResumeFailed`, `NotAvailable`, `RepoRootMissing`, `VideoResumeUnsupported`, `VideoReviewUnsupported`, `VideoStepsUnsupported`
- Automation identifier prefixes `Workflow.Manager` and `Workflow.Steps`; existing identifiers `WorkflowScreenshotButton`, `Initialize.WorkflowName`, `Initialize.CaptureMode`, `Initialize.CaptureMode.Screenshots`, `Initialize.CaptureMode.Video`; suggested example identifiers from the construction recipe `Workflow.Manager.List`, `Workflow.Manager.Save`
- MCP server keys `serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`
- Verification gate `pwsh -NoProfile -File eng/verify-ci.ps1`; focused mode `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; test projects `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests`, `MTM_WinUI3_Library.Workflow_Screenshots.Tests`; test host `MTM_WinUI3_Library.Workflow_Screenshots.TestHost`; solution `MTM_WinUI3_Library.Workflow_Screenshots.slnx`
- Baseline suite counts Factory Wayfinding 89, Workflow Screenshots 335, WinUI facade 36; target framework `.NET 10`; Windows App SDK `2.7.0`; platform `x64`
- Protected paths and prohibitions: `copilot-muse-bridge/`, test host `MarqueeText` and NuGet changes, unrelated libraries, existing generated files, `.github/workflows/*.yml`
