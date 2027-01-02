# Workflow Screenshots Spec

A list of specified changes to the `MTM_WinUI3_Library.Workflow_Screenshots` library: workflow
management from the host toolbar button, an optional video capture mode, removal of the repo
auto-detection ("auto mode") feature, settled-frame automatic capture, a popup transparency fix,
and a semantic interaction log for annotation agents.

## Purpose

The Workflow Screenshots library records tutorial screenshots of a WinUI 3 host application while
an operator walks through a workflow. This spec changes six areas of that library. The purpose of
each change is:

- **Toolbar workflow management:** right-clicking the host toolbar button can list and edit
  existing workflows without leaving the host application.
- **Video mode:** a capture session can record a video of the workflow instead of a sequence of
  screenshots.
- **Auto-mode removal:** the repo-local workflow auto-detection is removed so the operator always
  names the workflow explicitly; automatic capture on UI change stays.
- **Settled-frame capture:** automatic captures wait until the UI has stopped changing instead of
  saving a frame mid-render.
- **Popup transparency:** open ComboBox dropdowns and flyouts in saved screenshots match their
  on-screen translucent appearance instead of showing a black border.
- **Interaction log:** both screenshot and video sessions record a semantic, agent-friendly log of
  clicks, navigation keys, and committed textbox values.

## Baseline

This spec builds on the current library, which stays as described in [README.md](./README.md)
except where a change below says otherwise.

- `MTM_WinUI3_Library.Workflow_Screenshots` — WinUI 3 controls and windows:
  `WorkflowScreenshotTitleBarButton` (click opens the initialize window, shows a red recording dot
  or a green auto-detect dot), `Window_WorkflowScreenshots_Initialize`,
  `Window_WorkflowScreenshots_Review`, `ViewModel_WorkflowScreenshots_Settings`,
  `Service_WorkflowScreenshots`, `Service_WorkflowScreenshotWindowCapture`,
  `Service_WorkflowScreenshotUiObserver`, `Service_WorkflowScreenshotInputHooks`.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core` — platform-neutral models and services: workspace
  paths, session/manifest, settings store, trigger config store and detector, popup composer,
  image diff, trigger signal history, review and annotation services.
- `MTM_WinUI3_Library.Workflow_Screenshots.Cli` — annotation `scaffold-spec`, `validate`, `render`.
- Output layout per workflow folder under `docs/Tutorial Screenshots/{WorkflowName}/`:
  `{WorkflowName}.json` manifest, `{WorkflowName}.activity.json` activity log,
  `{WorkflowName}.annotations.json`, `{WorkflowName}.review.json`, `raw/`, `annotated/`.
- Capture method: `PrintWindow` with `PW_RENDERFULLCONTENT` on each app window, with open popup
  windows enumerated and composited into the capture of the window they belong to.

## Confirmed Requirements

### Toolbar Button Right-Click and Workflow Management

#### Context menu

- Left-click on `WorkflowScreenshotTitleBarButton` keeps its current behavior: it opens the
  initialize window.
- Right-click (mouse) or the context-menu key / Shift+F10 on the focused button opens a
  `MenuFlyout` on the toolbar button.
- The context menu is available when no capture or recording session is active, in both Screenshot
  and Video mode.
- The menu contains:
    - An **Existing workflows** submenu listing every workflow folder found in the resolved output
      folder (`docs/Tutorial Screenshots` by default), sorted by name. Each workflow entry opens
      its own submenu with the actions **Resume capture**, **Open review**, **Rename…**,
      **Edit steps…**, **Edit details…**, **Delete…**, and **Open folder**.
    - A **Manage workflows…** command that calls the shared service's management entry point,
      which opens (or activates the already-open) library-owned `Window_WorkflowScreenshots_Manage`.
      The window registers with `Helper_WorkflowScreenshotInternalWindows` before it is first shown
      and unregisters on close, lists every workflow with its detail pane and the eight commands,
      routes every action, inline save and dialog commit through
      `Service_WorkflowScreenshotManagementCommands`, and locks out every command during a capture or
      recording session. The entry point still returns the existing `NotAvailable` refusal when the
      window cannot be shown.
- The context menu and the workflow management window share one management command layer over the
  shared workflow screenshot service. Each command receives the workflow's stable name, and the
  layer rechecks the active-session interlock immediately before it dispatches.
- **Open folder** verifies at dispatch time that the folder exists, is an owned workflow folder
  directly inside the resolved output root, and is not itself a linked folder; File Explorer
  opens only when that verification succeeds.

#### Workflow management window

- A library-owned window (`Window_WorkflowScreenshots_Manage`, registered with
  `Helper_WorkflowScreenshotInternalWindows` before first show and unregistered on close, so it is
  never captured and does not appear in the workflow list) shows all workflows with:
    - workflow name, capture mode (Screenshots or Video), completion status, step or video count,
      and last activity timestamp; the redesigned list shows a mode icon, secondary text and a
      green Completed or amber Incomplete status pill with a glyph and text.
    - a detail pane with the workflow's notes, folder path, manifest and sidecar file names.
- The window offers the same eight commands as the context menu, plus inline editing for step names
  and workflow notes. The redesigned footer isolates `Delete…` at the left, groups `Open review`,
  `Edit steps…` and a `More actions` menu (`Rename…`, `Edit details…`, `Open folder`,
  `Manage workflows…`) at the right, and keeps one accent primary action, `Resume capture`, at the
  far right; the same commands, enable rules and automation identifiers apply.
- Management actions are disabled while a capture or recording session is active; the actions are
  re-enabled as soon as the session stops.
- Errors (locked file, invalid name, target exists) are shown in an `InfoBar` without closing the
  window or losing the edit.

#### Workflow operations

- **Rename:** validates both names with `Helper_WorkflowScreenshotName.TryNormalize` and runs as one
  journaled transaction. Before any path changes it builds and validates the complete old-to-new
  map of the workflow folder, manifest, activity log, controls file, review sidecar, annotation
  spec, `raw/` and `annotated/` step files and video. It refuses the rename when the name is
  invalid, the name is unchanged, a destination collides case-insensitively with another folder or
  file (a change of letter case alone is allowed), the workflow contains a linked path, the
  metadata cannot be read, or a session is active. Under the output-root writer lock it writes a
  durable journal (`.mtm-rename.journal.json`) with the original metadata text, stages the folder
  and files through unique temporary names on the same volume, updates only structured name and
  path fields (`workflowName`, `activityFileName`, step and video file names, review and annotation
  source and output references that embed the workflow name), validates the staged inventory and
  bytes, then moves the staged folder to the new name and removes the journal. Notes, user text,
  custom output paths and image or video bytes are never rewritten. Any failure before the commit
  rolls the workflow back to its original folder and names; a rollback that cannot finish keeps the
  journal and reports `RenameRecoveryRequired`. A later rename or `RecoverPendingRenameAsync`
  recovers an interrupted journal idempotently.
- **Delete:** requires an explicit confirmation that names the exact workflow and the exact full
  folder path the operator saw; a request without confirmation is refused with
  `ConfirmationRequired`, and a confirmed request whose name or folder no longer matches the folder
  resolved under the output-root writer lock is refused with `ConfirmationMismatch` or
  `TargetMissing` and changes nothing. Delete is refused while a capture or recording session is
  active, checked from live session state before and after the lock, and while another management
  action holds the lock (`Busy`). Delete runs through the shared scoped deletion primitive: the
  target must be an owned workflow folder inside the output root with no linked path
  (`UnownedTarget`), the operation is journaled to `.mtm-delete.journal.json` before the first
  change, the owned folder is moved on the same volume to a private holding folder
  `.mtm-staging/<operationId>` (the visible folder is never deleted in place and no file inside it
  is rewritten), the held copy is then removed and the journal cleared. A failed move changes
  nothing (`DeleteFailed`); a held copy that cannot be removed is moved back to its original
  folder and reported with `CleanupFailed` and a cleanup notice; a restore that cannot finish keeps
  the journal and reports `DeleteRecoveryRequired` with the leftover holding path. Sibling
  workflows, unowned folders and other files in the output root stay byte-identical.
- **Start Over:** replaces an existing workflow folder through the same shared staged deletion
  primitive. The initialize window resolves the exact workflow name and absolute folder path once
  before opening the confirmation dialog, which shows that name, the wrapped folder path and the
  consequence text, keeps **Cancel** as the default so Escape cannot delete, and disables the
  destructive button while the replacement runs. A cancelled or dismissed dialog changes nothing:
  no folder moves, no session starts and no journal is written. A confirmed Start Over first moves
  the previous take to the private holding folder, then writes and validates the replacement
  folders, manifest, controls file and activity log at the workflow folder, and only then removes
  the held copy; the previous take is therefore never deleted before the new take exists. A failed
  move or a failed replacement preparation restores the byte-identical previous take and leaves no
  journal or holding copy; a held copy that cannot be removed after the replacement is ready keeps
  the new take visible and reports `CleanupNotice` and `LeftoverPath`. Starting over a name with
  no existing folder simply starts a new take without staging or a confirmation, and video Start
  Over follows the same order.
- **Recovery:** an unfinished delete or start over is recovered by the next management action for
  the same output root (list, delete, rename, list steps, edit steps, edit details or Start Over)
  and by `RecoverPendingDeleteAsync`. Recovery is derived from both the journal phase and the file
  system: a `Planned` or `Held` journal restores the previous take, a `ReplacementPrepared` journal
  removes the held copy and clears the journal, and a stale journal for an already-restored or
  already-removed folder is cleared without touching anything else. A second recovery pass changes
  nothing, an invalid journal (wrong schema version, name, original folder or holding path) is kept
  and reported as `DeleteRecoveryRequired`, and the workflow list recovers best-effort without
  blocking on a held lock.
- **Edit steps:** for screenshot workflows, lists the steps with number, file name, step name,
  trigger, and timestamp in manifest order. The operator can:
    - Rename a step (`stepName` in the manifest) alone; no file, number, order or reference changes.
    - Delete a step after an explicit confirmation naming the step.
    - Reorder steps (move up / move down); a move that would leave the list is refused.
    - When a step is deleted or reordered, the remaining steps stay mapped by their original
      manifest index and are renumbered contiguously from `-001` in `raw/` and `annotated/`,
      keeping the zero-padding width of the existing step file names. Every affected file moves
      to a unique temporary name in its own folder first, so swaps and longer reorder cycles
      never collide. The manifest's `steps` order, step numbers and file names follow; the review
      sidecar's frame `source` and `output` names and the annotation spec's `source` and `output`
      paths are repointed when they embed the old step file name, and frames or annotation
      entries for a deleted step are removed. Custom output paths that do not embed the old step
      file name, ordinary user text, step names, triggers, timestamps and image pixel bytes are
      preserved; source hashes are unchanged because pixel content is unchanged. Repeated identical
      images are mapped by old file name, never by hash.
    - The edit runs as one journaled transaction under the output-root writer lock: a durable
      journal (`.mtm-step-edit.journal.json`) records the moves and original metadata text before
      any change, any failure before commit (including a locked annotated file) rolls every move
      and metadata rewrite back and reports `StepEditFailed`, and an interrupted journal is
      recovered idempotently by the next step edit, rename or `RecoverPendingStepEditAsync`.
    - Edit steps is not available for video workflows, which have no steps.
- **Resume capture:** reopens an existing screenshot workflow in its folder instead of starting a
  new folder. New captures append at the next step number; existing steps and files are untouched;
  the manifest `completion` returns to `inProgress` with `endedAtUtc` and `workflowCompletedAtUtc`
  cleared. New interaction-log entries append under a new session marker, and a legacy
  `schemaVersion` 1 activity log keeps its earlier entries and is rewritten at the current version.
  Resume refuses an active session, a busy output folder, a damaged run (a gap in the saved step
  numbers, a missing raw image, or a raw image the manifest does not list), a file already at the
  next step's name, and a video workflow, changing nothing. Edit steps is the repair for a damaged
  run.
- **Edit details:** edits the workflow display name (same rules as **Rename**), an optional
  free-text `notes` field on the manifest, and the completion status
  (`inProgress` / `completed` / `incomplete`). Capture mode is shown read-only. Completion status
  governs the timestamps from the service clock: In progress clears both `endedAtUtc` and
  `workflowCompletedAtUtc`; Completed records both when missing; Incomplete records `endedAtUtc`
  when missing and clears `workflowCompletedAtUtc`. Saving the same status again, or saving only
  the notes, keeps every recorded date. A save of a locked manifest fails with `SaveFailed` and
  leaves the manifest unchanged with no temporary file left beside it.
- **Open review** opens the workflow in `Window_WorkflowScreenshots_Review` for screenshot
  workflows. **Open folder** opens the workflow folder in File Explorer.

#### Host impact

- The host application needs no code change for right-click behavior; the control wires the menu
  to the attached `IService_WorkflowScreenshotService`.
- The service interface exposes the operations this feature needs (list workflows, resume
  workflow, rename, delete, edit steps, edit details, open review) so hosts can also call them
  programmatically.

### Video Capture Mode

#### Capture mode choice

- The initialize window offers a capture mode choice at session start: **Screenshots** (default) or
  **Video**.
- The last mode used is remembered per user in the settings file and pre-selected the next time.
- Starting a session in Video mode arms a recording session; all other session rules (workflow
  name, output folder, existing-name handling, Start new take, Start Over, Stop) apply the same.

#### Recording format and pipeline

- Output format: MP4 container, H.264 video, 30 frames per second, no audio track.
- Encoding uses the Windows built-in Media Foundation H.264 encoder (no new third-party NuGet
  dependency).
- Frames are captured from the same app windows the screenshot capture uses:
    - The active host app window (foreground app window, falling back to the host window).
    - Open popup windows (ComboBox dropdowns, flyouts, menus) are composited into the frame in
      screen position, as they are for screenshots.
    - When another host app window is born after recording starts (for example a print preview
      window), recording switches to that window while it is open and returns to the previous
      window when it closes.
    - Library-owned windows (initialize, review, workflow management) are never recorded.

#### Recording lifecycle and toolbar transport

- **Start:** clicking **Capture Now** or pressing the Capture Now hotkey in a video session starts
  the recording. Recording begins on the first UI Automation trigger that occurs after Capture Now
  is clicked or the hotkey is pressed.
- **Transport:** once recording is initialized, the main toolbar button turns into a recording
  transport with **Play/Resume**, **Pause**, and **Stop** controls and a visible recording state.
  The controls are keyboard-focusable with readable automation names (`Play recording`,
  `Pause recording`, `Stop recording`).
- **Pause:** stops capturing frames; the recorded duration excludes paused time. Play resumes
  recording.
- **Stop:** finalizes the MP4, ends the video session, and returns the toolbar to the normal camera
  button. The Start / Stop session hotkey and **Stop Capture** in the initialize window also
  finalize the recording and end the session; workflow completion finalizes it as well.
- If the encoder fails or the recorded window disappears permanently, the video is finalized with
  the frames captured so far, the error is reported in the initialize window, and the session ends
  as `incomplete`.

#### Video output layout

- A video session writes one file per session into the workflow folder:
  `docs/Tutorial Screenshots/{WorkflowName}/{WorkflowName}.mp4`.
- A video workflow folder does not create `raw/` or `annotated/` PNG folders.
- The manifest records `captureMode: "video"` and a `video` object with the file name, start and
  end UTC timestamps, width, height, frame rate, and duration in milliseconds; `steps` is empty.
- The review window and annotation pipeline remain screenshot-only. See **Assumptions**.

### Remove Repo Auto-Detection (Auto Mode)

This change removes the repo-local workflow auto-detection feature only. Automatic capture on UI
change is a separate feature and stays (see **Settled-Frame Automatic Capture**).

#### Removed

- `workflow-triggers.json` loading, caching, and matching:
  `Service_WorkflowScreenshotTriggerConfigStore`, `Service_WorkflowScreenshotTriggerDetector`,
  `Service_WorkflowScreenshotTriggerSignalHistory`, and the trigger types in
  `Model_WorkflowScreenshotTriggers.cs` (`Enum_WorkflowScreenshotTriggerKind`,
  `Model_WorkflowScreenshotTriggerConfig`, `Model_WorkflowScreenshotWorkflowTrigger`,
  `Model_WorkflowScreenshotTrigger`, the match explanation and skipped-workflow records).
- The **Auto-detect workflow** `ToggleSwitch`, the detected-name read-only state, the
  **Why this name?** / capture-details match explanation, **Use wildcard match**, and
  `AutoDetectStatusMessage` UI in the initialize window. The workflow name field is always editable.
- The per-repo setting `Model_WorkflowScreenshotSettings.AutoDetectWorkflowsByRepo` and its
  `IsAutoDetectEnabledForRepo` / `SetAutoDetectForRepo` helpers.
- From `IService_WorkflowScreenshotService`: `IsAutoDetectEnabled`, `AutoDetectedWorkflowName`,
  `IsAutoWorkflowActive`, `NotifyWorkflowTrigger`, the `WorkflowTriggerSignal` event, and
  `GetRecentWorkflowTriggerSignals`.
- From the toolbar button: the green auto-active dot, the "auto mode active" tooltip and automation
  text, and the green-dot state tracking.

#### Kept

- Automatic capture on UI change: the settings toggle, settle delay, minimum change percentage, the
  UI observer, input hooks, UI poll loop, and window tracker.
- Explicit capture paths: `NotifyWorkflowStepAsync`, `CaptureNowAsync`, and the global hotkeys.
- All four capture triggers (`SessionStart`, `WorkflowStep`, `UiChange`, `Manual`), capture target
  selection, session generations, and popup compositing.

#### Compatibility

- Existing `workflow-triggers.json` files are left on disk untouched and are no longer read or
  written. README and docs stop documenting the trigger configuration.
- An existing `settings.json` containing `autoDetectWorkflowsByRepo` loads without error; the key
  is ignored and dropped the next time settings are saved.

### Settled-Frame Automatic Capture

This change applies only to automatic capture on UI change (trigger `UiChange`). Session-start,
workflow-step, and manual captures keep their current single-capture behavior.

- After UI activity, the library no longer saves a single frame taken after one settle delay.
  Instead it fires captures repeatedly:
    1. Wait `AutoCaptureSettleDelayMs` (the existing setting; default 700 ms; range 100–5000 ms).
    2. Capture the target window.
    3. Compare the capture with the previous one.
    4. When the frames do not match, wait the settle delay again and repeat.
- Two consecutive frames **match** when their pixel difference is at most a tiny tolerance of
  0.05% of pixels, so a blinking text caret does not stop a frame from being considered settled.
- When **5 consecutive frames match**, the last of those frames is the settled frame; the earlier
  frames are discarded and never written to disk.
- The settled frame is then passed through the existing minimum-change check
  (`AutoCaptureMinimumChangePercent` against the last saved state of that window). Interactive
  state changes (checkbox, toggle, selection, popup activity) keep bypassing that threshold as they
  do today.
- **Timeout:** if no run of 5 matching frames occurs within 10 seconds or 20 captures, whichever
  comes first, the last captured frame is passed through the minimum-change check and saved with a
  warning record in the interaction log. The warning does not stop the session.
- New UI activity during a settling run cancels the run and restarts from the debounce.
- Other app windows are still tracked and diffed independently per window.

### Popup Transparency Fix

#### Problem

When a ComboBox dropdown, Flyout, MenuFlyout, or context menu is open, the popup is captured with
`PrintWindow` and composited over its owner window. `PrintWindow` renders the popup's transparent
margin and drop shadow as opaque pure black, and the compositor currently draws it opaque. The
saved screenshot then shows a black band around the popup instead of the host window behind it.

Measured in `docs/Tutorial Screenshots/Print Single Rack Label/raw/Print Single Rack Label-009.png`
(1380 × 725): the dropdown body is `rgb(54,54,54)`, followed by a pure-black band from x=380 to
x=390 (pure black, `rgb(0,0,0)`), followed by the host window at `rgb(43,43,43)`. The margin
outside the rounded corners is filled with the same opaque black.

#### Requirement

- A saved screenshot must match the on-screen appearance of the open popup: the popup's
  translucent/shadow margin reveals the window behind it, the rounded corners are smooth and
  anti-aliased, and there is no pure-black halo or black square in the corner margins.
- The popup's real content must keep full fidelity: near-black dark-theme surfaces and content
  inside the popup (for example the `rgb(54,54,54)` surface) must not become transparent.
- The result must not depend on the host window's background color and must work in light and dark
  themes.
- The fix applies to every composited popup surface: ComboBox dropdowns, Flyouts, MenuFlyouts, and
  context menus.

#### Approach constraints

- Distinguish the transparent margin from popup content using the popup's actual content region
  (DWM extended frame bounds or window shape), recover edge alpha for the rounded surface, and
  composite it over the base window capture with source-over blending in screen position.
- Alternatively, capture the composed screen region with an API that preserves DWM composition.
  Any approach is acceptable when the acceptance criteria below are met.
- The change lives in the popup capture/compose path; the base window capture is unchanged.

### Semantic Interaction Log

This change applies to both screenshot and video sessions.

#### File replacement

- The existing `{WorkflowName}.activity.json` is replaced by the semantic interaction log; the file
  name is kept and its `schemaVersion` is set to 2.
- The log records interactions semantically instead of only raw input coordinates and key codes.
  Each record carries a sequence number, UTC timestamp, elapsed milliseconds, category, and action.
- Library lifecycle events (`sessionStarted`, `sessionStopped`, `captureSaved`,
  `workflowCompleted`, `workflowIncomplete`) and host log events forwarded through
  `RecordAppLogEvent` stay in the log.

#### Recorded interactions

- **Mouse:** left, right, and middle clicks, double-clicks, and mouse wheel (with delta). Each
  record includes the window title and the control clicked.
- **Keyboard:** every key press is recorded (key name, modifiers, window title, and focused
  control).
- **Navigation keys as clicks:** Tab, Enter, Left, Right, Up, and Down are recorded as
  click-equivalent interaction records that carry the key name plus the control that had keyboard
  focus at the time, with the same control detail as a mouse click, so a reader treats them as
  navigation like a left/right click.
- **TextBox contents:** captured when focus leaves the textbox, when Enter or Tab is pressed, or on
  any UI change that is not a change inside the textbox the user is typing in. A TextBox value is
  never recorded while the user is still typing in that textbox.
- **Privacy:** PasswordBox and secret-field values are never recorded; the record notes that the
  field's value was redacted.

#### Control detail

Each interaction record identifies the control by:

- control type (UI Automation `ControlType`),
- name,
- automation ID,
- class name,
- bounding rectangle in screen pixels,
- window title.

Mouse records use the UI Automation element under the click point; keyboard records use the focused
element.

#### Companion `{WorkflowName}.controls.json`

- A separate companion file beside the manifest holds the full UI Automation detail for the
  controls referenced by the interaction log.
- It is formatted for an AI annotation agent to read quickly without spending many tokens: short
  keys, a deduplicated `controls` dictionary keyed by short stable IDs, and interaction records
  that reference those IDs instead of repeating verbose control data.
- It is written atomically like the manifest and activity log.

## Data and File Format Changes

| File | Change |
| --- | --- |
| `{WorkflowName}.json` manifest | `schemaVersion` 2: adds `captureMode` (`screenshots` default, `video` optional), optional `notes`, and optional `video` object (file name, start/end UTC, width, height, frame rate, duration ms). Readers accept version 1. |
| `{WorkflowName}.activity.json` | `schemaVersion` 2: semantic interaction log (see **Semantic Interaction Log**). |
| `{WorkflowName}.controls.json` | New companion: deduplicated UIA control descriptors referenced by the interaction log. |
| `{WorkflowName}.mp4` | New: one video per video session in the workflow folder. |
| `workflow-triggers.json` | No longer read or written; existing files left untouched. |
| `settings.json` | Removes `autoDetectWorkflowsByRepo`; adds the remembered last capture mode. Hotkey, settle delay, and minimum change keys are unchanged. |

## UX Requirements

- The toolbar context menu is a standard WinUI `MenuFlyout`; it is operable by mouse, keyboard
  (Shift+F10 / context-menu key, arrow keys, Enter, Escape), and exposes readable automation names.
- The workflow management window follows the repository WinUI 3 scaling rules: theme resources for
  colors, no fixed pixel sizes for text containers, 4-epx spacing, and a layout that works on
  narrow windows.
- The video transport controls on the toolbar show visible recording state and remain reachable
  while the host window has focus; once recording stops the camera button returns.
- Delete asks for a confirmation naming the exact workflow and full destination folder with Cancel
  as the safe default; the initialize window **Start Over** confirmation shows the exact workflow
  name, the wrapped absolute folder path and the consequence text with Cancel as the default
  button; rename and edit details validate inline; errors appear in an `InfoBar`.
- Settings copy no longer mentions auto-detect; the settle delay description explains that
  automatic captures repeat until the screen stops changing.

## Non-Functional Requirements

- **Offline:** no network access is added by any change.
- **No new third-party dependency:** video encoding uses Windows Media Foundation H.264.
- **Performance:** video recording sustains 30 fps on a typical host window without blocking UI
  input; the settled-frame capture is bounded to 10 seconds / 20 captures per UI change.
- **Safety:** file renames, deletes, and renumbers report failures without partial state; files of
  an active session are never touched by management actions; raw pixels are never rewritten.
- **Backward compatibility:** existing manifests, settings files, and annotation specs continue to
  load.
- **Testability:** Core logic — manifest v2 serialization, workflow rename/delete/renumber, step
  editing, settled-frame matching, interaction log models, and popup composition — is covered by
  xUnit tests in `MTM_WinUI3_Library.Workflow_Screenshots.Tests`.
- **Privacy:** password and secret fields are redacted from the interaction log.

## Acceptance Criteria

- Right-clicking the toolbar button lists existing workflows and opens the management window; the
  menu is unavailable while a session is active.
- Rename, delete, edit steps (with contiguous renumbering of `raw/` and `annotated/` files and
  manifest), edit details, resume capture (appending to the same folder and manifest), open
  review, and open folder all work from the context menu and the management window.
- Resuming a screenshot workflow adds new steps at the next step number without changing existing
  steps, and sets completion back to `inProgress`.
- A video session produces `{WorkflowName}.mp4` (H.264, 30 fps, no audio) with a manifest that
  records the video metadata; the initialize window offers the Screenshots/Video choice and
  remembers the last mode.
- In video mode, Capture Now starts recording on the first UI Automation trigger; the toolbar turns
  into Play/Pause/Stop; Stop finalizes the MP4, ends the session, and restores the camera button.
- A popup window born during a recording (for example Print Preview) is recorded while it is
  open, and the recording returns to the previous host window when it closes.
- No `workflow-triggers.json` is read; the initialize window has no auto-detect toggle, green dot,
  or "auto mode active" text; the solution builds with the auto-detect types and APIs removed.
- Existing settings files with `autoDetectWorkflowsByRepo` still load.
- Automatic UI-change capture fires repeatedly and saves only the last of 5 consecutive matching
  frames; earlier frames are never written; a never-settling UI saves the last frame after 10
  seconds / 20 captures and records a warning.
- A saved screenshot of an open ComboBox dropdown or flyout matches the on-screen translucent edge:
  no pure-black band or black corner margin, and dark-theme popup content is unchanged.
- `{WorkflowName}.activity.json` (schemaVersion 2) records all mouse buttons, wheel, every key
  press, Tab/Enter/arrows as click-equivalent records with the focused control, and TextBox
  contents at focus loss / Enter / Tab / non-textbox UI change — never while typing in that box,
  and never password contents.
- `{WorkflowName}.controls.json` exists beside the manifest with deduplicated control descriptors
  referenced by short IDs from the interaction log.
- All builds and the Workflow Screenshots tests pass.

## Assumptions

- The review window and annotation pipeline remain screenshot-only for video sessions; a video
  workflow is managed (list, rename, delete, open folder, edit details) but not reviewed or
  annotated in this version.
- Resume capture is available for screenshot workflows only. A video workflow cannot be appended to
  a finalized single MP4; starting a new recording uses the existing **Start new take** behavior.
- Workflow management actions are disabled while a capture or recording session is active.
- The manifest schema version changes to 2 and version 1 manifests keep loading.
- The settle delay setting keeps its 100–5000 ms range and 700 ms default; the repeat count (5
  matching frames) and timeout (10 s / 20 captures) are fixed, not user settings.

## Out of Scope

- Reinstating repo auto-detection or any `workflow-triggers.json` configuration.
- Audio capture (microphone or system audio), webcam, or voice-over.
- Video editing, trimming, merging, chapter markers, GIF export, or transcoding.
- Video review, video annotation, or frame extraction from video.
- Cloud upload, sharing, or network services.
- Rewriting pixel content during step edits (only file names and manifest metadata change).

## See Also

- [README.md](./README.md) — setup, settings, and output layout.
- [docs/annotation-spec.md](./docs/annotation-spec.md) — annotation workflow and spec.
- [Factory_Wayfinding_Spec.md](./Factory_Wayfinding_Spec.md) — the house spec format.
