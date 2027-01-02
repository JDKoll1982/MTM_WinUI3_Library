# Contracts: Workflow management window

This feature exposes no CLI and changes no stored file format or schema version. Its contract is a
**UI contract** (the library-owned management window, its three dialogs, its step editor, and the
identifiers and copy a consumer or test codes against), the **changed management entry point** on
the shared WinUI service, the **reused shared management command layer**, the **library exports**
built through `AddWorkflowScreenshots`, and the **verification and evidence identifiers**. All
pinned identifiers below are copied exactly from the specification's "Exact values to keep"
section.

## 1. UI contract — workflow management window

### Views and guide references

| View ID | Surface | Guide | Picture |
| --- | --- | --- | --- |
| `04-manager` | Workflow management window | `MTM_DeepSeek/ui/04-manager.md` | `MTM_DeepSeek/ui/04-manager.png` |
| `09-rename` | Rename dialog | `MTM_DeepSeek/ui/09-rename.md` | `MTM_DeepSeek/ui/09-rename.png` |
| `10-details` | Edit details dialog | `MTM_DeepSeek/ui/10-details.md` | `MTM_DeepSeek/ui/10-details.png` |
| `05-steps` | Step editor | `MTM_DeepSeek/ui/05-steps.md` | `MTM_DeepSeek/ui/05-steps.png` |
| `11-delete` | Delete confirmation | `MTM_DeepSeek/ui/11-delete.md` | `MTM_DeepSeek/ui/11-delete.png` |

The window is `Window_WorkflowScreenshots_Manage` at
`MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Manage.xaml`. Its title
is `Workflow Screenshots Management`. Its view model is `ViewModel_WorkflowScreenshots_Manage`,
which exposes `SelectedWorkflow`, `DraftNotes`, `SelectedStep` and `IsBusy`. The window binds with
`x:Bind` only; code-behind holds window, registration, dialog, focus and activation plumbing.

### Manager window (`04-manager`)

- Left column: search box above a scrolling workflow list. Right column: detail pane. An InfoBar
  row sits above the command row; the inline notes editor and step editor sit in the detail area.
- Each list row shows the five summary fields from `Model_WorkflowScreenshotWorkflowSummary`:
  workflow name, capture mode (`Screenshots` or `Video`), completion status (`In progress`,
  `Completed` or `Incomplete`), step count for a screenshot workflow or video count for a video
  workflow, and last activity time (local).
- The detail pane shows the workflow's notes (or a clear empty state), the full selectable folder
  path, and the exact manifest file name plus the activity, controls, review, annotation and video
  sidecar file names from the list result. Every absent file is marked as not present.
- The search box filters the list case-insensitively by workflow name as the operator types. A
  search that matches nothing shows `No workflows match the search.`; clearing it restores the
  full list. An output folder with no workflows shows `No workflows found in the output folder.`.
- Inline notes editing: a multiline box with save and cancel. Saving an empty string is allowed.
  Cancel restores the saved notes. Save commits through the shared management path and refreshes
  the row and detail pane.
- Inline step-name editing on a screenshot workflow: change one step's name and save; the change
  is sent once as one `Rename` operation through the shared path, the list refreshes, and the new
  name appears in the step list and detail. Image bytes are never changed.
- Selecting a row after a refresh keeps the same workflow selected (under its new name after a
  rename) and scrolls its row into view. After a delete the nearest remaining workflow is selected,
  or none when the list is empty.
- The narrow layout uses a `VisualStateManager` with `AdaptiveTrigger.MinWindowWidth` to stack the
  detail pane below the list rather than squeezing it; the step editor stacks its columns into rows
  at the narrow width. No horizontal scrolling is forced.

### Command row

Exact order and labels, matching the title-bar workflows menu plus the window's own command:

`Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`, `Open folder`, `Manage workflows…`

`Existing workflows` is the existing title-bar menu header and is reused unchanged.

### Enable rules

| Condition | Enabled commands |
| --- | --- |
| Idle, screenshot workflow with readable manifest and no diagnostics | All eight commands, inline notes editor and inline step-name editing |
| Video workflow | `Rename…`, `Edit details…`, `Delete…`, `Open folder`, `Manage workflows…` enabled; `Resume capture`, `Open review` and `Edit steps…` disabled; no step list or inline step editing shown |
| Diagnostics or no readable manifest | Only `Open folder` enabled; diagnostics shown; every other command and inline editor disabled |
| Capture or video session active (`IsCapturing` true) | Every command disabled, including inline saves and dialog primary buttons; the paused message explains the lockout |
| One command running (`IsBusy` true) | Every command disabled until it finishes; any draft is kept |
| No workflows or no selection | Every per-workflow action disabled |

A session that starts while a dialog is open disables the dialog's primary button and refuses
submission; stopping the session re-enables it without closing the dialog. A command dispatched
after a session starts is refused by the shared path with `SessionActive` and changes nothing.

### Automation identifiers and names

Every interactive control carries a stable `AutomationProperties.AutomationId` using the
`Workflow.Manager` or `Workflow.Steps` prefix and a readable `AutomationProperties.Name`. These are
the contract identifiers consumers and UI-automation tests may assert:

| Prefix | Identifiers |
| --- | --- |
| `Workflow.Manager` — manager window | `Workflow.Manager.Search`, `Workflow.Manager.List`, `Workflow.Manager.Detail`, `Workflow.Manager.Paused`, `Workflow.Manager.Error`, `Workflow.Manager.ResumeCapture`, `Workflow.Manager.OpenReview`, `Workflow.Manager.Rename`, `Workflow.Manager.EditSteps`, `Workflow.Manager.EditDetails`, `Workflow.Manager.Delete`, `Workflow.Manager.OpenFolder`, `Workflow.Manager.ManageWorkflows`, `Workflow.Manager.Notes`, `Workflow.Manager.Save`, `Workflow.Manager.Cancel` |
| `Workflow.Manager` — rename dialog | `Workflow.Manager.RenameDialog`, `Workflow.Manager.RenameName`, `Workflow.Manager.RenameConfirm`, `Workflow.Manager.RenameCancel`, `Workflow.Manager.RenameError` |
| `Workflow.Manager` — edit details dialog | `Workflow.Manager.DetailsDialog`, `Workflow.Manager.DetailsName`, `Workflow.Manager.DetailsNotes`, `Workflow.Manager.DetailsCompletion`, `Workflow.Manager.DetailsMode`, `Workflow.Manager.DetailsSave`, `Workflow.Manager.DetailsCancel`, `Workflow.Manager.DetailsError` |
| `Workflow.Manager` — delete confirmation | `Workflow.Manager.DeleteDialog`, `Workflow.Manager.DeleteConfirm`, `Workflow.Manager.DeleteCancel`, `Workflow.Manager.DeleteError` |
| `Workflow.Steps` — step editor | `Workflow.Steps.List`, `Workflow.Steps.StepName`, `Workflow.Steps.SaveStepName`, `Workflow.Steps.Cancel`, `Workflow.Steps.MoveUp`, `Workflow.Steps.MoveDown`, `Workflow.Steps.Delete`, `Workflow.Steps.Announcement`, `Workflow.Steps.DeleteDialog`, `Workflow.Steps.DeleteConfirm`, `Workflow.Steps.DeleteCancel`, `Workflow.Steps.DeleteError` |

The suggestion examples `Workflow.Manager.List` (workflow list) and `Workflow.Manager.Save`
(inline notes save) are pinned by the specification's "Exact values to keep". Existing automation
identifiers stay unchanged: `WorkflowScreenshotButton`, `Initialize.WorkflowName`,
`Initialize.CaptureMode`, `Initialize.CaptureMode.Screenshots`, `Initialize.CaptureMode.Video`.

Status and error messages are announced politely; every interactive control has a non-empty
automation identifier and readable name. Every command and editable field is reachable with the
keyboard alone in a logical focus order. All colours come from theme resources, no literal colours
or fixed font sizes are added, spacing follows the four-pixel scale (16 outer padding, 12 between
groups, 8 between related controls, 4 inside dense sections), and text wraps or ends in an ellipsis
in flexible containers rather than fixed heights.

### Dialogs

- **Rename dialog (`09-rename`)** — ContentDialog owned by the management window, with `XamlRoot`
  taken from the window root. Title names the current workflow; a `New workflow name` box holds the
  current name selected on open; `Rename` and `Cancel` buttons; an inline InfoBar inside the dialog.
  Escape and `Cancel` close without acting; Enter submits only a valid, changed name; an invalid,
  unchanged or colliding name keeps the dialog open with the refusal in the dialog's InfoBar and the
  typed text intact; the dialog closes and the list refreshes only after the service succeeds; a
  session starting while the dialog is open disables submission.
- **Edit details dialog (`10-details`)** — ContentDialog with `Display name`, multiline `Notes`, a
  `Completion` choice of `In progress`, `Completed` and `Incomplete`, a read-only capture mode line,
  `Save` and `Cancel`. It scrolls inside itself on short windows, disables `Save` while the operation
  runs, marks a failed field inline next to that field, and returns focus to the control that opened
  it.
- **Delete confirmation (`11-delete`)** — ContentDialog showing the exact workflow name, the wrapped
  absolute folder path and what deleting does, with `Cancel` as the default and an explicitly
  destructive `Delete workflow` button. Escape never deletes. The confirmed delete carries the exact
  workflow name and folder path the operator saw (a `Model_WorkflowScreenshotDestructiveRequest`).
  The list entry is removed only after the service confirms; a failed delete keeps the selection
  and shows the refusal in an InfoBar.

Rename and delete use `ContentDialog.DefaultButton = ContentDialogButton.Close` so Enter never
deletes. All three dialogs move focus into the dialog on open and return focus to the opening
control on close. `PrimaryButtonClick` keeps the dialog open (`args.Cancel = true`) until the service
succeeds.

### Step editor (`05-steps`)

`Edit steps…` shows the step editor for the selected screenshot workflow. A step list shows number,
file name, step name, trigger and time from `Model_WorkflowScreenshotStepListResult` /
`Model_WorkflowScreenshotStepListRow`, stacked into rows at narrow widths. One step operation runs
at a time through `EditStepsAsync`, using `Model_WorkflowScreenshotStepEditRequest`:

- Inline step name with `Save step name` and `Cancel` sends one `Rename` request.
- `Move up` is disabled on the first step; `Move down` is disabled on the last. A move keeps the
  moved step selected and announces its new position politely.
- `Delete step` asks for confirmation before anything changes and sends a `Delete` request with
  `Confirmed = true`.
- `This workflow has no screenshot steps to edit.` is shown when the workflow has no steps.
- No image or video bytes are decoded or rewritten; the service performs the transaction.

### Error InfoBar

A refusal from the service is shown in an InfoBar with its exact error code and message in the form
`{code}: {message}`, inside the window or inside the dialog that caused it. The title
`Workflow management` is reused from the existing toolbar dialog. A non-empty `CleanupNotice` and
`LeftoverPath` from `Model_WorkflowScreenshotManagementResult` are shown with the refusal. The
InfoBar is dismissible, never takes focus away from an edit in progress, leaves the draft text and
selection intact, and clears on the next successful action.

### Internal-window exclusion

`Window_WorkflowScreenshots_Manage` calls `Helper_WorkflowScreenshotInternalWindows.Register(this)`
in its constructor before it is first shown, so it is excluded from workflow discovery and from
every host capture or recording while open. On `Closed` it calls
`Helper_WorkflowScreenshotInternalWindows.Unregister(this)`. `Helper_WorkflowScreenshotInternalWindows`
stays internal; `Register`, `Unregister` and `Contains` are unchanged.

## 2. Shared service API

### Management entry point — `IService_WorkflowScreenshotService.OpenManagementWindow`

`OpenManagementWindow()` changes from the placeholder `NotAvailable` refusal to the management
window entry point:

- `Service_WorkflowScreenshots.OpenManagementWindow()` delegates to the new
  `IService_WorkflowScreenshotManagementWindow` implementation
  `Service_WorkflowScreenshotManagementWindow` through one new optional constructor parameter.
- `IService_WorkflowScreenshotManagementWindow` exposes `OpenOrActivate()`. The implementation owns
  the single `Window_WorkflowScreenshots_Manage` instance: it activates the open window (which
  reloads its list), otherwise resolves one through the transient factory registered by
  `AddWorkflowScreenshots`, hooks its `Closed` event, activates it and returns
  `Model_WorkflowScreenshotManagementResult.Ok()`.
- The service marshals through the attached host window's `DispatcherQueue` exactly as
  `OpenInitializeWindow` does, and calls the host directly when no host window is attached (the
  windowless test path). With no host registered it returns the existing refusal unchanged
  (`NotAvailable`, `Workflow management is not available yet.`); a window that cannot be shown still
  returns the host's result unchanged.
- One management window exists per shared service; choosing `Manage workflows…` again activates it
  and reloads its list instead of opening another.

Existing members reused unchanged: `ListWorkflows`, `ResumeWorkflowAsync`, `OpenReviewAsync`,
`RenameWorkflowAsync`, `EditWorkflowDetailsAsync`, `ListWorkflowStepsAsync`, `EditWorkflowStepsAsync`,
`DeleteWorkflowAsync`, `OpenWorkflowFolderAsync`, `StateChanged`, `IsCapturing`, `ActiveWorkflowName`.
Existing models reused unchanged: `Model_WorkflowScreenshotWorkflowSummary`,
`Model_WorkflowScreenshotManagementResult`, `Model_WorkflowScreenshotStepEditRequest`,
`Model_WorkflowScreenshotStepListResult`, `Model_WorkflowScreenshotStepListRow`.

### Shared management command layer

Every action, inline save and dialog commit in the window goes through
`Service_WorkflowScreenshotManagementCommands` and never calls the service's management operations
directly. Methods: `ResumeCaptureAsync`, `OpenReviewAsync`, `RenameAsync`, `ListStepsAsync`,
`EditStepsAsync`, `EditDetailsAsync`, `DeleteAsync`, `OpenFolderAsync`, `ManageWorkflowsAsync`.

Each dispatch rechecks immediately before calling the service:

1. `_service.IsCapturing` is true → refusal `SessionActive` with message
   `A capture or recording session is active. Stop it before managing workflows.` and no service call.
2. Fresh `ListWorkflows()` lookup by exact workflow name; missing → refusal `TargetMissing`.
3. Video workflow for a screenshot-only command → refusal without dispatch:
   `VideoResumeUnsupported` (`Resume capture is available for screenshot workflows only.`),
   `VideoReviewUnsupported` (`Review is available for screenshot workflows only.`),
   `VideoStepsUnsupported` (`Edit steps is not available for video workflows, which have no steps.`).
4. Calls the matching service operation once and returns its result unchanged:

| Window action | Shared command method | Service operation |
| --- | --- | --- |
| `Resume capture` | `ResumeCaptureAsync` | `ResumeWorkflowAsync` |
| `Open review` | `OpenReviewAsync` | `OpenReviewAsync` |
| `Rename…` / inline step name | `RenameAsync` / `EditStepsAsync` | `RenameWorkflowAsync` / `EditWorkflowStepsAsync` |
| `Edit steps…` | `ListStepsAsync`, `EditStepsAsync` | `ListWorkflowStepsAsync`, `EditWorkflowStepsAsync` |
| `Edit details…` / inline notes | `EditDetailsAsync` | `EditWorkflowDetailsAsync` |
| `Delete…` | `DeleteAsync` | `DeleteWorkflowAsync` with the confirmed `Model_WorkflowScreenshotDestructiveRequest` |
| `Open folder` | `OpenFolderAsync` | `OpenWorkflowFolderAsync` |
| `Manage workflows…` | `ManageWorkflowsAsync` | `OpenManagementWindow` |

The workflow's stable identity is the exact workflow name from `ListWorkflows()`.

### Error codes (exact)

`SessionActive`, `TargetMissing`, `Busy`, `InvalidName`, `InvalidOutputRoot`, `ManifestMissing`,
`ManifestUnreadable`, `SameName`, `RenameFailed`, `RenameInvalidMap`, `RenameRecoveryRequired`,
`UnownedTarget`, `ConfirmationRequired`, `ConfirmationMismatch`, `DeleteFailed`, `CleanupFailed`,
`DeleteRecoveryRequired`, `StepEditFailed`, `StepEditInvalidMap`, `StepEditRecoveryRequired`,
`SaveFailed`, `OperationFailed`, `ResumeDamaged`, `ResumeConflict`, `ResumeFailed`, `NotAvailable`,
`RepoRootMissing`, `VideoResumeUnsupported`, `VideoReviewUnsupported`, `VideoStepsUnsupported`.

### Existing messages (exact)

- `A capture or recording session is active. Stop it before managing workflows.`
- `Resume capture is available for screenshot workflows only.`
- `Review is available for screenshot workflows only.`
- `Edit steps is not available for video workflows, which have no steps.`
- `No workflows found in the output folder.`
- No-match search message: `No workflows match the search.`
- Empty step list message: `This workflow has no screenshot steps to edit.`

### Dialog copy (exact)

`Rename`, `Cancel`, `Save`, `Delete workflow`, `New workflow name`, `Display name`, `Notes`,
`Completion`, `Step`, `Operation`, `In progress`, `Completed`, `Incomplete`, `Screenshots`, `Video`.

Step editor button labels: `Move up`, `Move down`, `Delete step`, `Save step name`, `Cancel`.

## 3. Library exports — `MTM_WinUI3_Library.Workflow_Screenshots`

No new package and no Core change. New types live in the WinUI library project, use the repository
type prefixes and file-scoped namespaces, and register through the single existing
`AddWorkflowScreenshots` extension.

| Path | Types and surface |
| --- | --- |
| `Windows/Window_WorkflowScreenshots_Manage.xaml`, `Windows/Window_WorkflowScreenshots_Manage.xaml.cs` | `Window_WorkflowScreenshots_Manage` — constructor takes `ViewModel_WorkflowScreenshots_Manage`; sets `Title = "Workflow Screenshots Management"`; registers with `Helper_WorkflowScreenshotInternalWindows.Register(this)` before first show; calls `ViewModel.AttachDispatcher(...)`; `Closed` unregisters and disposes the view model; `Activated` reloads the list; owns the three dialogs and focus plumbing |
| `ViewModels/ViewModel_WorkflowScreenshots_Manage.cs` | `ViewModel_WorkflowScreenshots_Manage` — `SelectedWorkflow`, `DraftNotes`, `SelectedStep`, `IsBusy`, `AttachDispatcher(Action<Action>)`, `CommitRenameAsync`, `OnServiceStateChanged`, `ApplySessionState`, `NotifyCanExecuteChanged`, `Dispose`; subscribes to `StateChanged` and unsubscribes on dispose; holds no WinUI runtime call |
| `Helpers/Helper_WorkflowScreenshotManagementView.cs` | `Helper_WorkflowScreenshotManagementView` — public static pure helper; row/detail projection, search filter and no-match message, ordered action list with labels and enable rules, selection resolution and post-delete selection, rename draft validation, refusal text, step row projection; `IsActionEnabled` |
| `Models/Model_WorkflowScreenshotManagementView.cs` | Row, file, action, error, step row and rename validation models returned by the helper |
| `Services/IService_WorkflowScreenshotManagementWindow.cs` | `IService_WorkflowScreenshotManagementWindow` — single management-window host contract with `OpenOrActivate()` |
| `Services/Service_WorkflowScreenshotManagementWindow.cs` | `Service_WorkflowScreenshotManagementWindow` — implements `OpenOrActivate()`, owns the single `Window_WorkflowScreenshots_Manage` instance |
| `Services/IService_WorkflowScreenshotService.cs` | XML documentation update for `OpenManagementWindow` (signature unchanged, additive contract only) |
| `Services/Service_WorkflowScreenshots.cs` | `OpenManagementWindow` delegates to the window host; one new optional constructor parameter; existing behaviour unchanged |
| `Infrastructure/ServiceCollectionExtensions.cs` | `AddWorkflowScreenshots` registers the manage view model, the window and the window host |
| `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotManagementViewTests.cs` | Projection, filter, enable rules, selection and refusal text tests |
| `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/ViewModel_WorkflowScreenshots_ManageTests.cs` | Lockout, re-enable, draft and selection preservation tests |
| `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_OpenManagementWindowTests.cs` | Entry point opens through the window host |
| `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs` | Existing obsolete `NotAvailable` expectation reworded |
| `Workflow_Screenshots_Spec.md` | Management entry point opens the window |

`Helper_WorkflowScreenshotManagementView` is the only public surface new tests call; the view
model is constructible without a UI thread because its marshaller defaults to inline execution.
`AddWorkflowScreenshots` remains the single registration extension; no new package or dependency.
The host application needs no code change.

## 4. Verification and evidence identifiers (exact)

- Card ID `C08`; card check IDs `C08.01`, `C08.02`, `C08.03`, `C08.04`; card file
  `MTM_DeepSeek/tasks/C08.md`; evidence file `MTM_DeepSeek/.run/C08.json`; feature directory
  `specs/017-management-window`; MCP record `specs/017-management-window/mtm-mcp.json`;
  verification report `specs/017-management-window/mtm-verification.md`
- UI view IDs `04-manager`, `09-rename`, `10-details`, `05-steps`, `11-delete`; guides and pictures
  `MTM_DeepSeek/ui/04-manager.md`, `MTM_DeepSeek/ui/04-manager.png`,
  `MTM_DeepSeek/ui/09-rename.md`, `MTM_DeepSeek/ui/09-rename.png`,
  `MTM_DeepSeek/ui/10-details.md`, `MTM_DeepSeek/ui/10-details.png`,
  `MTM_DeepSeek/ui/05-steps.md`, `MTM_DeepSeek/ui/05-steps.png`,
  `MTM_DeepSeek/ui/11-delete.md`, `MTM_DeepSeek/ui/11-delete.png`
- MCP server keys `serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`
- Verification gate `pwsh -NoProfile -File eng/verify-ci.ps1`; focused mode
  `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; test projects
  `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests`, `MTM_WinUI3_Library.Workflow_Screenshots.Tests`;
  test host `MTM_WinUI3_Library.Workflow_Screenshots.TestHost`; solution
  `MTM_WinUI3_Library.Workflow_Screenshots.slnx`
- Baseline suite counts Factory Wayfinding 89, Workflow Screenshots 335, WinUI facade 36; target
  framework `.NET 10`; Windows App SDK `2.7.0`; platform `x64`

## Explicit non-changes

- No CLI, no stored file format change, no schema version change, no Core change, no host
  application change, no new package or dependency.
- Protected paths and prohibitions: `copilot-muse-bridge/`, test host `MarqueeText` and NuGet
  changes, unrelated libraries, existing generated files, `.github/workflows/*.yml`.
- The title-bar workflows menu, initialize window, review window, capture pipeline, video
  recording, hotkeys and settings are unchanged.
