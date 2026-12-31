# Contracts: Wire the toolbar flyout

This feature exposes no CLI and changes no stored file format or schema version. Its contract is a
**UI contract** (the toolbar context menu and the identifiers consumers and tests code against), the
**additive members of the shared WinUI service interface**, and the **library exports** that the
following management-window card (`C08`) consumes. All identifiers below are copied exactly from the
specification's "Exact values to keep" section.

## 1. UI contract — toolbar context menu

### Control identifiers

| Identifier | Value |
| --- | --- |
| Toolbar control | `WorkflowScreenshotTitleBarButton` |
| Button | `CaptureButton` |
| Automation identifier (unchanged) | `WorkflowScreenshotButton` |
| Capturing indicator (unchanged) | `RecordingDot` |

The host attaches the service through the control's existing `Service` property; no host code is
added. Left click keeps opening the initialize window. Right-click, the context-menu key and
Shift+F10 on the focused button open a standard WinUI `MenuFlyout` attached as
`CaptureButton.ContextFlyout`. The flyout is attached only while a service is attached and
`IsCapturing` is false, so the menu cannot open while either a screenshot capture or a video
recording session is active. The menu is built fresh from `ListWorkflows()` on every open.

### Menu labels (exact)

- `Existing workflows` — header submenu
- `Manage workflows…` — separate top-level command, enabled whenever the menu is shown (idle)
- Per-workflow commands, in this order: `Resume capture`, `Open review`, `Rename…`, `Edit steps…`,
  `Edit details…`, `Delete…`, `Open folder`

### Structure and enable rules

- Under `Existing workflows`: one submenu per workflow from the service list, in the order the
  service returns (sorted by workflow name); names differing only by letter case both appear.
- Empty list with no diagnostics: a disabled message item `No workflows found in the output folder.`
- List-level diagnostics: disabled message items under `Existing workflows`.
- Screenshot workflow: all seven commands enabled.
- Video workflow: `Resume capture`, `Open review` and `Edit steps…` disabled; `Rename…`,
  `Edit details…`, `Delete…` and `Open folder` enabled.
- Workflow with `HasManifest` false or discovery diagnostics: disabled diagnostic message items at
  the top of that workflow's submenu, the six manifest-dependent commands (`Resume capture`,
  `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`) disabled, `Open folder`
  enabled.

### Automation names

- `Existing workflows` submenu: `Existing workflows`
- Each workflow submenu: `Actions for <workflow>`
- Each of the seven commands: `<command label without ellipsis>, <workflow>` (for example
  `Resume capture, Print Single Rack Label`)
- `Manage workflows…`: `Manage workflows`
- Disabled message items: the message text

### Delete confirmation

`Delete…` requires an explicit confirmation showing the exact workflow name and full folder path
the operator saw (carried from the workflow list the menu was built from). Cancel is the default
button so Escape cannot delete. A cancelled confirmation changes nothing; a confirmed one passes a
`Model_WorkflowScreenshotDestructiveRequest` naming the confirmed workflow and folder to
`DeleteWorkflowAsync`.

### Keyboard and focus

Arrow keys move through the menu and into submenus, Enter activates the focused command, Escape
closes the current submenu and then the menu, and focus returns to `CaptureButton` after the menu
closes and after any dialog opened from the menu closes.

## 2. Shared service API — `IService_WorkflowScreenshotService`

### Existing members the menu dispatches to

`ListWorkflows`, `ResumeWorkflowAsync`, `OpenReviewAsync`, `RenameWorkflowAsync`,
`ListWorkflowStepsAsync`, `EditWorkflowStepsAsync`, `EditWorkflowDetailsAsync`,
`DeleteWorkflowAsync`, and the `IsCapturing` interlock.

### Additive members

| Member | Behaviour |
| --- | --- |
| `Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName)` | Resolves the repo root, verifies at dispatch time that the folder is an existing owned workflow folder directly inside the resolved output root with no linked path (through the Core read validation under the output-root writer lock), and only then opens File Explorer at that folder through `Helper_WorkflowScreenshotExplorer`. On failure returns the refusal and Explorer is not opened. |
| `Model_WorkflowScreenshotManagementResult OpenManagementWindow()` | Management window entry point. Until the following card (`C08`) builds `Window_WorkflowScreenshots_Manage`, returns `Fail("NotAvailable", "Workflow management is not available yet.")` so the command never fails silently. |

Both members carry XML docs, are additive to the published interface (implemented by the library's
own `Service_WorkflowScreenshots`, so no host change), and are registered through the existing
`AddWorkflowScreenshots` extension.

`Service_WorkflowScreenshots` takes an optional constructor delegate
`Action<string>? openFolder = null` defaulting to `Helper_WorkflowScreenshotExplorer.OpenFolder`,
so tests can prove Explorer is called only for a verified folder; dependency injection uses the
default.

### Error codes (exact)

`InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestMissing`,
`ManifestUnreadable`, `VideoResumeUnsupported`, `VideoReviewUnsupported`, `ResumeDamaged`,
`ResumeConflict`, `ResumeFailed`, `TargetMissing`, `ConfirmationRequired`,
`ConfirmationMismatch`, `StepEditFailed`, `SaveFailed`, `OperationFailed`.

The new `OpenManagementWindow` placeholder result uses the additional code `NotAvailable`.

## 3. Library exports — `MTM_WinUI3_Library.Workflow_Screenshots`

All new types live in the WinUI library project (none in `*.Core`), use file-scoped namespaces
matching their folders, and follow the repository type prefixes.

| Path | Types |
| --- | --- |
| `Helpers/Helper_WorkflowScreenshotToolbarMenu.cs` | `Helper_WorkflowScreenshotToolbarMenu` — pure projection; `Build(Model_WorkflowScreenshotWorkflowListResult)` returns the complete menu tree (labels, order, enable rules, automation names, empty and diagnostic messages). No WinUI type. |
| `Models/Model_WorkflowScreenshotToolbarMenu.cs` | `Model_WorkflowScreenshotToolbarMenu`, `Model_WorkflowScreenshotToolbarMenuItem`, `Enum_WorkflowScreenshotToolbarMenuCommand` |
| `Services/Service_WorkflowScreenshotManagementCommands.cs` | `Service_WorkflowScreenshotManagementCommands` — the single management command layer over `IService_WorkflowScreenshotService`, one async method per command plus `ListStepsAsync`, registered by `AddWorkflowScreenshots` |
| `Helpers/Helper_WorkflowScreenshotExplorer.cs` | `Helper_WorkflowScreenshotExplorer` — opens File Explorer at a verified folder |

### `Service_WorkflowScreenshotManagementCommands` contract

Methods: `ResumeCaptureAsync`, `OpenReviewAsync`, `RenameAsync`, `ListStepsAsync`,
`EditStepsAsync`, `EditDetailsAsync`, `DeleteAsync`, `OpenFolderAsync`, `ManageWorkflowsAsync`.

Every command funnels through one private dispatch (`ExecuteAsync`) that, immediately before
calling the service operation:

1. Rechecks `_service.IsCapturing`; if true, returns a refusal with error code `SessionActive` and
   message `A capture or recording session is active. Stop it before managing workflows.` with no
   service call.
2. Looks the workflow up in a fresh `ListWorkflows()`; a missing workflow is refused as
   `TargetMissing`.
3. Refuses a video workflow for the screenshot-only commands (`Resume capture`, `Open review`,
   `Edit steps…`) without dispatching: `VideoResumeUnsupported`, `VideoReviewUnsupported` and
   `VideoStepsUnsupported` (the existing Core step-edit refusal).
4. Calls the matching service operation once and returns its result unchanged:
   - `Resume capture` → `ResumeWorkflowAsync`
   - `Open review` → `OpenReviewAsync`
   - `Rename…` → `RenameWorkflowAsync`
   - `Edit steps…` → `ListWorkflowStepsAsync` and `EditWorkflowStepsAsync`
   - `Edit details…` → `EditWorkflowDetailsAsync`
   - `Delete…` → `DeleteWorkflowAsync` with the confirmed `Model_WorkflowScreenshotDestructiveRequest`
   - `Open folder` → `OpenWorkflowFolderAsync`

The workflow's stable identity is the workflow name from the list the menu was built from.

## 4. Consumer contract for the workflow management window (`C08`)

The `04-manager` view is owned by the following card; this card records the contract that window
consumes:

- **Entry point:** `OpenManagementWindow` on `IService_WorkflowScreenshotService` (placeholder result
  `NotAvailable` until `C08` fills it with `Window_WorkflowScreenshots_Manage`).
- **Shared command layer:** the management window reuses `Service_WorkflowScreenshotManagementCommands`
  rather than calling the service directly.
- **Workflow identity:** the exact workflow name from `ListWorkflows()`.
- **Mode restrictions:** the same per-mode enable rules as the menu (video disables `Resume capture`,
  `Open review`, `Edit steps…`).
- **Error display:** show `Model_WorkflowScreenshotManagementResult.ErrorCode` and `ErrorMessage`
  without closing the surface or losing edits; recheck `IsCapturing` before every dispatch.

## 5. Verification and evidence identifiers (exact)

- Card ID `C07`; card check IDs `C07.01`, `C07.02`, `C07.03`, `C07.04`
- Feature directory `specs/016-toolbar-flyout`; task file `MTM_DeepSeek/tasks/C07.md`; evidence file
  `MTM_DeepSeek/.run/C07.json`; MCP record `specs/016-toolbar-flyout/mtm-mcp.json`
- UI view IDs `03-toolbar-menu`, `04-manager`; UI guides `MTM_DeepSeek/ui/03-toolbar-menu.md`,
  `MTM_DeepSeek/ui/03-toolbar-menu.png`, `MTM_DeepSeek/ui/04-manager.md`,
  `MTM_DeepSeek/ui/04-manager.png`
- MCP server keys `serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`
- Verification gate command `pwsh -NoProfile -File eng/verify-ci.ps1`
- Baseline suite counts Factory Wayfinding 89, Workflow Screenshots 335, WinUI facade 2; target
  framework `.NET 10`; Windows App SDK `2.7.0`; platform `x64`
- New test classes in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests`:
  `Helper_WorkflowScreenshotToolbarMenuTests`, `Service_WorkflowScreenshotManagementCommandsTests`,
  `Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests`

## Explicit non-changes

- No stored file format, schema version or Core error code changes.
- No new package, no hosted workflow, no host application code.
- `AutoActiveDot` stays removed; `RecordingDot` is unchanged.
