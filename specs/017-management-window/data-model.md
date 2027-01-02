# Data model: Workflow management window

No stored file format, schema version, manifest field or Core type changes. The persisted workflow, manifest, activity, controls, review, annotation and video records are read unchanged. The new entities are in-memory view, projection, draft and host models in the WinUI library project, built from the existing Core list and step results, and every mutation is delegated to the existing shared management command path.

## Entity overview

| Entity | New or reshaped | Owner | Lifecycle |
| --- | --- | --- | --- |
| `Model_WorkflowScreenshotWorkflowSummary` | existing, read-only | Core | Fresh from the service list on open, on activation, after each successful action and when `Manage workflows…` is chosen again. |
| `Model_WorkflowScreenshotStepListRow` / `Model_WorkflowScreenshotStepListResult` | existing, read-only | Core | Fresh from `ListWorkflowStepsAsync` when the selected workflow's steps are listed. |
| `Model_WorkflowScreenshotStepEditRequest` | existing, read-only | Core | Built per step operation (rename, move up, move down, delete) and passed through the shared command path. |
| `Model_WorkflowScreenshotDestructiveRequest` | existing, read-only | Core | Built from the delete confirmation; carries the exact workflow name and folder path the operator saw. |
| `Model_WorkflowScreenshotManagementResult` | existing, read-only | Core | Returned unchanged by every dispatched command; projected into the InfoBar. |
| `Service_WorkflowScreenshotManagementCommands` | existing, unchanged | WinUI library | The one shared command path the window calls; never bypassed. |
| `Model_WorkflowScreenshotManagementView` | new | WinUI library | Pure projection built from a list result, a selection, a search query and session state. |
| `ViewModel_WorkflowScreenshots_Manage` | new | WinUI library | One per management window; holds selection, drafts, commands, busy and paused state. |
| `Window_WorkflowScreenshots_Manage` / `Service_WorkflowScreenshotManagementWindow` | new | WinUI library | One management window per service; registered as an internal window while open. |
| Rename, Edit details and Delete dialog drafts | new | WinUI library | One draft per open dialog; discarded on close and preserved after a refusal. |

## Existing entities read as input

### `Model_WorkflowScreenshotWorkflowSummary`

Read by the window and never written by this feature. The projection consumes:

| Field | Type | Window use |
| --- | --- | --- |
| `Name` | `string` | Stable workflow identity (exact, case preserved). Row label, search key, every command argument and the selection key. |
| `DirectoryPath` | `string` | Detail pane folder path, delete confirmation text, delete request `ExpectedFolderPath`. |
| `CaptureMode` | `Enum_WorkflowScreenshotCaptureMode` (`Screenshots` \| `Video`) | Row mode text (`Screenshots` or `Video`) and the video restrictions (FR-010). |
| `Completion` | `Enum_WorkflowScreenshotWorkflowCompletion` (`InProgress` \| `Completed` \| `Incomplete`) | Row completion text (`In progress`, `Completed`, `Incomplete`); edit details `Completion` choice. |
| `StepCount` / `VideoCount` | `int` | Row count: `StepCount` for `Screenshots`, `VideoCount` for `Video` (FR-005). |
| `LastActivityUtc` | `DateTimeOffset?` | Row last-activity text rendered in local time; empty when null. |
| `Notes` | `string?` | Detail pane notes (or a clear empty state); seeded into the inline notes draft and the edit details draft. |
| `ManifestFileName`, `ActivityFileName`, `ControlsFileName`, `ReviewFileName`, `AnnotationFileName`, `VideoFileName` | `string` | The six exact file names in the detail pane, each marked present or not present (FR-007). |
| `HasManifest` | `bool` | False disables every workflow action except `Open folder` (FR-011). |
| `Diagnostics` | `IReadOnlyList<string>` | Shown in the detail pane; non-empty disables every workflow action except `Open folder` (FR-011). |
| `IsLegacy` | `bool` | Not rendered; carried unchanged by other surfaces. |

`Model_WorkflowScreenshotWorkflowListResult.Workflows` preserves the order the service returns (already sorted by name); the window never re-sorts. `Model_WorkflowScreenshotWorkflowListResult.Diagnostics` is shown when the root cannot be resolved and leaves the list empty.

### `Model_WorkflowScreenshotStepListRow` / `Model_WorkflowScreenshotStepListResult`

Read-only step rows for the selected screenshot workflow. A row carries `StepNumber` (1-based), `FileName`, `StepName`, `Trigger` (`SessionStart` \| `WorkflowStep` \| `UiChange` \| `Manual`) and `CapturedAtUtc`. The request index is the 0-based position of the row in the listed steps (`StepNumber - 1` while steps stay contiguous), the 0-based manifest index `Model_WorkflowScreenshotStepEditRequest` expects. A failed step list result (`Success == false`) is projected into the error InfoBar and leaves the draft and selection intact.

### `Model_WorkflowScreenshotStepEditRequest`

Existing record `(int StepIndex, string Operation, string? NewStepName, bool Confirmed)`. `Operation` is one of the constants `Rename`, `MoveUp`, `MoveDown` or `Delete`. One request carries exactly one operation (FR-012):

| Operation | `StepIndex` | `NewStepName` | `Confirmed` |
| --- | --- | --- | --- |
| `Rename` (inline step name save or step editor rename) | `StepNumber - 1` | The edited step name | `false` |
| `MoveUp` / `MoveDown` | `StepNumber - 1` | `null` | `false` |
| `Delete` | `StepNumber - 1` | `null` | `true` only after the confirmation is accepted |

### `Model_WorkflowScreenshotDestructiveRequest` and `Model_WorkflowScreenshotManagementResult`

The delete confirmation builds `Model_WorkflowScreenshotDestructiveRequest` with `Action = Delete`, `WorkflowName` equal to the selected row's exact `Name`, `ExpectedFolderPath` equal to the selected row's exact `DirectoryPath` and `Confirmed = true` only when the destructive `Delete workflow` button is chosen; a cancel or Escape sends nothing. Every command result is `Model_WorkflowScreenshotManagementResult`: `Success`, `ErrorCode`, `ErrorMessage`, `WorkflowName`, `CleanupNotice` and `LeftoverPath`. A failure keeps the window or dialog open; a `CleanupNotice` or `LeftoverPath` is shown alongside the code and message.

## New entities

### `Model_WorkflowScreenshotManagementView` (in-memory projections)

A public static pure helper (beside `Helper_WorkflowScreenshotToolbarMenu`) returning records in `Models/Model_WorkflowScreenshotManagementView.cs`. It owns the projection only; it performs no I/O and calls no service.

**Row record** — one per listed workflow, immutable once built:

| Field | Type | Meaning |
| --- | --- | --- |
| `Name` | `string` | Exact workflow name; selection key and search key. |
| `CaptureModeText` | `string` | `Screenshots` or `Video`. |
| `CompletionText` | `string` | `In progress`, `Completed` or `Incomplete`. |
| `CountText` | `string` | `StepCount` for a screenshot workflow, `VideoCount` for a video workflow. |
| `LastActivityText` | `string` | Local date and time of `LastActivityUtc`; empty when null. |
| `DirectoryPath` | `string` | Exact folder path carried to details, delete and open-folder. |
| `HasManifest` / `Diagnostics` | `bool` / `IReadOnlyList<string>` | Enable-rule inputs and diagnostic display. |
| `IsVideo` | `bool` | Derived from `CaptureMode`; drives the video restrictions. |

**File record** — one per manifest or sidecar name in the detail pane:

| Field | Type | Meaning |
| --- | --- | --- |
| `Role` | enum or string | Manifest, Activity, Controls, Review, Annotation or Video. |
| `FileName` | `string` | The exact name from the summary; never invented. |
| `IsPresent` | `bool` | Result of the injected `Func<..., bool>` presence probe; false renders a not-present mark. |

**Detail record** — one per selected workflow: `NotesText` (empty state text when notes are empty), `FolderPath` (selectable), the six `File` records in a fixed order, `Diagnostics` and the `HasSteps` flag (`CaptureMode == Screenshots`).

**Action record** — one per command in guide order (FR-009):

| Order | Command | Label | Enabled when |
| --- | --- | --- | --- |
| 1 | `ResumeCapture` | `Resume capture` | Screenshot workflow, manifest present, no diagnostics, not paused, not busy. |
| 2 | `OpenReview` | `Open review` | Same as `Resume capture` (FR-010). |
| 3 | `Rename` | `Rename…` | Manifest present, no diagnostics, not paused, not busy. |
| 4 | `EditSteps` | `Edit steps…` | Same as `Resume capture` (FR-010). |
| 5 | `EditDetails` | `Edit details…` | Same as `Rename`. |
| 6 | `Delete` | `Delete…` | Same as `Rename`. |
| 7 | `OpenFolder` | `Open folder` | Always enabled for a selected workflow unless paused or busy (even when diagnostics exist or the manifest is missing, FR-011). |
| 8 | `ManageWorkflows` | `Manage workflows…` | Enabled unless paused or busy; not workflow-scoped, so it stays available when no row is selected (FR-014). |

Every action carries `AutomationId` (prefix `Workflow.Manager`), `AutomationName` and `IsEnabled`. When no workflow is selected, actions 1 to 7 are disabled and inline editors are unavailable. Inline notes save and inline step-name save follow the same rule as `Rename` and `EditSteps` respectively (FR-011, research D4).

**Step row record** — one per listed step: `StepNumber`, `StepIndex` (`StepNumber - 1`), `FileName`, `StepName`, `TriggerText` and `CapturedAtText` (local time). `CanMoveUp` is false on the first row and `CanMoveDown` on the last (FR-012).

**Refusal record** — projected from a management result: `IsError`, `Title` (`Workflow management`), `Text` (`{ErrorCode}: {ErrorMessage}`), `CleanupNotice`, `LeftoverPath` and `IsOpen`. It is shown in the InfoBar of the window or of the dialog that caused it, is dismissible, never takes focus and is cleared by the next successful action (FR-016, FR-017).

**Rename validation record** — projected from the current workflow name plus the draft: `IsValid` (via `Helper_WorkflowScreenshotName.TryNormalize`), `IsChanged` (ordinal inequality against the current name, so a letter-case-only change is changed and allowed), `Message` (the normalization error, or `Choose a different workflow name.` for the Core `SameName` case) and `CanSubmit` (`IsValid && IsChanged`). `CanSubmit` drives the Enter path and the primary button (FR-018).

### `ViewModel_WorkflowScreenshots_Manage` (in-memory state)

| Member | Type | Rule |
| --- | --- | --- |
| `Rows` | observable collection of row records | Rebuilt from a fresh service list on open, activation, success and `Manage workflows…` (FR-024, FR-027). |
| `SearchQuery` | `string` | Case-insensitive substring filter on `Name`; a no-match message when nothing matches; clearing restores every row (FR-006). |
| `SelectedWorkflow` | row record, nullable | Identity carried across a refresh; after a rename it is the new name; after a delete it is the nearest remaining row or null on an empty list (FR-013). |
| `SelectedDetail` | detail record, nullable | Projected from the selected row. |
| `DraftNotes` | `string` | Seeded from `Notes` when a row is selected; restored to the saved notes on cancel; empty is a valid saved value. |
| `HasUnsavedNotes` | `bool` | True when `DraftNotes` differs from the saved notes. |
| `Steps` | observable collection of step row records | Empty for a video workflow; no step list or step editing is shown (FR-010). |
| `SelectedStep` | step row record, nullable | Cleared for a video workflow; re-selected on the moved step after a move (FR-012). |
| `DraftStepName` | `string` | Draft for the one step being renamed; sent once as a `Rename` request. |
| `IsPaused` | `bool` | `_service.IsCapturing`, covering screenshot and video sessions (FR-014). |
| `PausedMessage` | `string` | `A capture or recording session is active. Stop it before managing workflows.` |
| `IsBusy` | `bool` | True while one command runs; every command and dialog primary button is disabled (FR-019). |
| `Error` | refusal record, nullable | Set by a refusal, cleared by a success or dismissal; never clears `DraftNotes`, `DraftStepName`, `SearchQuery` or `SelectedWorkflow` (FR-016). |
| `StatusAnnouncement` | `string` | Polite announcement for a moved step's new position and status changes (FR-023). |

The view model holds no WinUI runtime call: the window injects its dispatcher through `AttachDispatcher(Action<Action>)`, defaulting to inline execution, and `Dispose` unsubscribes from `StateChanged` and makes any posted callback a no-op (FR-025).

### Dialogs and their drafts

Each dialog is a `ContentDialog` owned by the management window, attached to the window root's `XamlRoot`, with its own in-memory draft and its own inline refusal record.

| Dialog | Draft fields | Commit | Refusal applies to | Default / Enter |
| --- | --- | --- | --- | --- |
| Rename | `NewName` (opened pre-filled and fully selected) | `RenameAsync(currentName, newName)` through the shared path | Dialog InfoBar; dialog stays open, draft kept (FR-018) | Enter submits only when `CanSubmit`; `Cancel` is the close path |
| Edit details | `DisplayName`, `Notes`, `Completion` (`In progress` \| `Completed` \| `Incomplete`), read-only `CaptureMode` | One `EditDetailsAsync(currentName, newName, notes, completion)`; `Save` disabled while `IsBusy` | Field-level inline mark next to the failed field plus the dialog InfoBar (FR-019) | `Save` / `Cancel`; focus returns to the opener |
| Delete | `WorkflowName` and `FolderPath` snapshotted from the selected row (read-only) | `DeleteAsync(workflowName, Model_WorkflowScreenshotDestructiveRequest)` with `Confirmed = true` | Window InfoBar; selection kept, row stays until the service confirms (FR-020) | `Cancel` is the default button; only the destructive `Delete workflow` button deletes; Escape never deletes |

### Window host and window

| Type | Responsibility | State it owns |
| --- | --- | --- |
| `IService_WorkflowScreenshotManagementWindow` / `Service_WorkflowScreenshotManagementWindow` | Single-instance host for the management window per service: `OpenOrActivate()` activates the open window or resolves one, hooks `Closed` and activates it, returning `Model_WorkflowScreenshotManagementResult.Ok()`, or the window support's refusal unchanged (for example `NotAvailable`) when it cannot be shown (FR-002). | One nullable window reference; cleared on `Closed`. |
| `Window_WorkflowScreenshots_Manage` | The library-owned window: registers with `Helper_WorkflowScreenshotInternalWindows` before first show, unregisters on `Closed`, attaches the dispatcher, builds the three dialogs, moves focus into and back out of dialogs and reloads the list on `Activated` (FR-003, FR-023, FR-024, FR-025). | No business state; references the view model and the dialogs. |

Relationships:

```text
Service_WorkflowScreenshots
  └── IService_WorkflowScreenshotManagementWindow (1 per service)
        └── Window_WorkflowScreenshots_Manage (0..1)
              ├── ViewModel_WorkflowScreenshots_Manage (1)
              │     ├── Rows -> selected row -> Detail, Actions
              │     ├── Steps -> selected step
              │     └── Error (InfoBar)
              ├── Rename dialog draft (0..1)
              ├── Edit details dialog draft (0..1)
              └── Delete confirmation draft (0..1)
every command commit
  └── Service_WorkflowScreenshotManagementCommands
        └── IService_WorkflowScreenshotService
```

## Validation rules

Rules the window enforces before dispatch, and the shared service refusals it never duplicates but displays. The window mirrors nothing that the service owns; it only prevents an obviously invalid submit (Enter/primary-button enable) and never pre-empts the service's answer.

| Rule | Source | Where enforced | Refusal code shown |
| --- | --- | --- | --- |
| One management window per service; a repeat `Manage workflows…` activates the open window and reloads its list. | FR-001, FR-027 | Window host | — (existing refusal unchanged when the window cannot be shown: `NotAvailable`) |
| Register as internal before first show; unregister on close; excluded from discovery and capture. | FR-003 | Window constructor and `Closed` | — |
| Every action, inline save and dialog commit goes through `Service_WorkflowScreenshotManagementCommands`. | FR-004 | View model | — |
| Workflow name: trimmed, 1 to 80 characters, not `.` or `..`, no trailing period or space, no invalid file-name characters, not a reserved Windows device name. | FR-018 | `Helper_WorkflowScreenshotName.TryNormalize` in the rename validation projection; rechecked by the service | `InvalidName` |
| Rename must change the name (ordinal); a letter-case-only change is allowed. | FR-018, edge cases | Rename validation projection; service rechecks | `SameName` |
| Rename target must not already exist. | FR-018 | Service | `SameName` |
| Notes may be empty; notes and step names leave image and video bytes untouched. | FR-008, edge cases | Shared command path | `StepEditFailed`, `SaveFailed` |
| Step operation is one of `Rename`, `MoveUp`, `MoveDown`, `Delete`; `Move up` disabled on the first step, `Move down` on the last; `Delete` requires confirmation. | FR-012 | Step row projection (`CanMoveUp`, `CanMoveDown`) and delete confirmation; service rechecks | `ConfirmationRequired`, `ConfirmationMismatch`, `StepEditInvalidMap` |
| Video workflows disable `Resume capture`, `Open review`, `Edit steps…` and have no step list or inline step editing. | FR-010 | `IsActionEnabled`; shared command layer rechecks | `VideoResumeUnsupported`, `VideoReviewUnsupported`, `VideoStepsUnsupported` |
| A workflow with diagnostics or no readable manifest disables every workflow action except `Open folder`. | FR-011 | `IsActionEnabled` | `ManifestMissing`, `ManifestUnreadable`, `UnownedTarget` |
| No workflow selected, or the folder holds no workflows: every workflow action disabled. | Edge cases | `IsActionEnabled` | — |
| Any active screenshot or video session disables every command, inline save and dialog primary button. | FR-014 | `IsPaused` from `StateChanged`; shared command layer rechecks on dispatch | `SessionActive` |
| A dispatch racing a session start changes nothing. | FR-015 | Shared command layer | `SessionActive` |
| Delete carries the exact workflow name and folder path shown; a failed delete keeps the row and selection. | FR-020 | Delete confirmation draft; service | `TargetMissing`, `DeleteFailed`, `CleanupFailed`, `DeleteRecoveryRequired` |
| A missing target refreshes the list to what exists and shows the refusal. | FR-016, US5 scenario 5 | View model after refusal | `TargetMissing` |
| A refusal keeps the draft and selection and is shown with its code and message, plus any cleanup notice and leftover path; a success clears it. | FR-016, FR-017, edge cases | Refusal projection and `Error` | returned code unchanged |
| After a successful action the list and details reload; selection follows the new name after a rename, the nearest remaining row after a delete, or none on an empty list, and the row scrolls into view. | FR-013 | View model | — |

The error codes the window can surface are the existing set unchanged: `SessionActive`, `TargetMissing`, `Busy`, `InvalidName`, `InvalidOutputRoot`, `ManifestMissing`, `ManifestUnreadable`, `SameName`, `RenameFailed`, `RenameInvalidMap`, `RenameRecoveryRequired`, `UnownedTarget`, `ConfirmationRequired`, `ConfirmationMismatch`, `DeleteFailed`, `CleanupFailed`, `DeleteRecoveryRequired`, `StepEditFailed`, `StepEditInvalidMap`, `StepEditRecoveryRequired`, `SaveFailed`, `OperationFailed`, `ResumeDamaged`, `ResumeConflict`, `ResumeFailed`, `NotAvailable`, `RepoRootMissing`, `VideoResumeUnsupported`, `VideoReviewUnsupported`, `VideoStepsUnsupported`. No new error code is introduced.

## State transitions

### Management window lifecycle

| State | Meaning | Allowed transitions |
| --- | --- | --- |
| `Ready` | List and detail shown; the selected workflow's allowed commands are enabled. (start) | `Ready → Busy` (command dispatched); `Ready → Paused` (session starts); `Ready → Steps` (edit steps chosen); `Ready → Dialog` (rename, details or delete chosen); `Ready → Closed` (window closed). |
| `Busy` | One command is running; every command waits with its draft kept. | `Busy → Ready` (action succeeds); `Busy → Refused` (service refuses). |
| `Refused` | The service refused; InfoBar shows code and message, selection and draft stay. | `Refused → Ready` (error dismissed or the next action succeeds); `Refused → Busy` (retry dispatched). |
| `Paused` | A screenshot or video session is active; every command, inline save and dialog primary button is disabled. | `Paused → Ready` (session stops; re-enabled on the first state notification, without reopening). |
| `Steps` | The step editor is open for the selected screenshot workflow. | `Steps → Ready` (editor closes). |
| `Dialog` | The rename, edit details or delete dialog is open over the window. | `Dialog → Ready` (cancel or save succeeds). |

Transitions not listed are not taken; `Paused` can be entered from `Ready`, `Steps` or `Dialog` when a session starts (the dialog's primary button disables and refuses submission, but the dialog stays open). Closing the window from any state hides open dialogs, unregisters the internal window, unsubscribes `StateChanged` and drops the instance, so a pending update reaches nothing (FR-025). A refusal inside a dialog keeps that dialog open with its own InfoBar; a refusal outside a dialog is shown in the window InfoBar with selection and draft preserved.

### Selection and refresh

| Event | Selection after | Draft |
| --- | --- | --- |
| List loaded on open or activation | Previous selection if its name still exists, otherwise none | `DraftNotes` re-seeded from the saved notes for the selected row; `DraftStepName` cleared |
| Rename succeeds | Renamed workflow under its new name | Cleared on success; dialog closed |
| Edit details succeeds | Same workflow | Details draft cleared; `DraftNotes` re-seeded |
| Step name, move or delete succeeds | Same workflow; for a step move, the moved step; for a step delete, the nearest remaining step or none | `DraftStepName` cleared on success |
| Workflow delete succeeds | Nearest remaining workflow, or none when the list is empty | Cleared |
| Refusal | Unchanged | Preserved exactly as typed |
| Inline cancel | Unchanged | Restored to the saved value |

### Session interlock

| State | Meaning | Transitions |
| --- | --- | --- |
| `Unlocked` | `IsCapturing` false | `Unlocked → Locked` on `StateChanged` with `IsCapturing` true, or on a `SessionActive` refusal. |
| `Locked` | `IsPaused` true; every command disabled; paused message shown | `Locked → Unlocked` on `StateChanged` with `IsCapturing` false; commands recomputed and re-enabled at once. |

A command that was enabled when the session started is refused by the shared command layer with `SessionActive` and changes nothing (FR-015).

## Persistence and round-trip

None of the new models are serialized. Every create, read, rename, delete and step edit is performed by the existing Core operations through `Service_WorkflowScreenshotManagementCommands`; the existing manifest, activity log, controls file, review file, annotation file, video file, journals and schema versions round-trip unchanged. The only residue of the feature is in-memory view state that is discarded when the window closes.
