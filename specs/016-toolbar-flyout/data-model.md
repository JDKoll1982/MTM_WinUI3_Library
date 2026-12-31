# Data model: Wire the toolbar flyout

No stored file format, schema version, manifest field or Core type changes. The new types are in-memory menu and command models in the WinUI library project; the persisted workflow, manifest and list records are read unchanged.

## Entity overview

| Entity | New or reshaped | Owner | Lifecycle |
| --- | --- | --- | --- |
| `Model_WorkflowScreenshotWorkflowSummary` | existing, read-only | Core | Built by `ListWorkflows()`; never written by this feature. |
| `Model_WorkflowScreenshotWorkflowListResult` | existing, read-only | Core | Fresh from `ListWorkflows()` each time the menu opens. |
| `Model_WorkflowScreenshotToolbarMenu` | new | WinUI library | Rebuilt from the list result on every `MenuFlyout.Opening`. |
| `Model_WorkflowScreenshotToolbarMenuItem` | new | WinUI library | One node per menu entry; immutable once built. |
| `Enum_WorkflowScreenshotToolbarMenuCommand` | new | WinUI library | Names the command a menu item dispatches. |
| `Service_WorkflowScreenshotManagementCommands` | new | WinUI library | One instance per service; shared by the toolbar menu and the management window (C08). |
| `IService_WorkflowScreenshotService.OpenWorkflowFolderAsync` / `OpenManagementWindow` | new members | WinUI library | Additive to the existing interface. |
| `Model_WorkflowScreenshotDestructiveRequest` | existing | Core | Carries the `Delete…` confirmation identity. |
| `Model_WorkflowScreenshotManagementResult` | existing | Core | Returned unchanged by every dispatched command. |

## `Model_WorkflowScreenshotWorkflowSummary` (existing, read as input)

Fields the menu consumes:

| Field | Type | Menu use |
| --- | --- | --- |
| `Name` | `string` | The stable workflow identity passed to every command and embedded in automation names. Exact value, case preserved. |
| `DirectoryPath` | `string` | The full folder path the `Delete…` confirmation and `Open folder` request carry. |
| `CaptureMode` | `Enum_WorkflowScreenshotCaptureMode` (`Screenshots` \| `Video`) | Drives the video restrictions (FR-005). |
| `HasManifest` | `bool` | False disables all six manifest-dependent commands. |
| `Diagnostics` | `IReadOnlyList<string>` | Shown as disabled message items at the top of that workflow's submenu; non-empty also disables the manifest-dependent commands. |
| `Completion`, `StepCount`, `VideoCount`, `LastActivityUtc`, `Notes`, `IsLegacy` | existing | Not rendered by this feature; already used by other surfaces. |

`Model_WorkflowScreenshotWorkflowListResult`:

| Field | Type | Menu use |
| --- | --- | --- |
| `Workflows` | `IReadOnlyList<Model_WorkflowScreenshotWorkflowSummary>` | One submenu per entry, in the order the service returns (already sorted by name). |
| `Diagnostics` | `IReadOnlyList<string>` | Shown as disabled message items under `Existing workflows`; no workflow entries are built when the root cannot be resolved. |

## `Enum_WorkflowScreenshotToolbarMenuCommand` (new)

| Value | Label | Service operation |
| --- | --- | --- |
| `ResumeCapture` | `Resume capture` | `ResumeWorkflowAsync(name)` |
| `OpenReview` | `Open review` | `OpenReviewAsync(name)` |
| `Rename` | `Rename…` | `RenameWorkflowAsync(name, newName)` |
| `EditSteps` | `Edit steps…` | `ListWorkflowStepsAsync(name)` then `EditWorkflowStepsAsync(name, request)` |
| `EditDetails` | `Edit details…` | `EditWorkflowDetailsAsync(name, newName, notes, completion)` |
| `Delete` | `Delete…` | `DeleteWorkflowAsync(name, confirmation)` |
| `OpenFolder` | `Open folder` | `OpenWorkflowFolderAsync(name)` |
| `ManageWorkflows` | `Manage workflows…` | `OpenManagementWindow()` |

Per-workflow enum order is the seven values `ResumeCapture` through `OpenFolder`, matching the required menu order (FR-004). `ManageWorkflows` is the separate top-level command.

## `Model_WorkflowScreenshotToolbarMenu` (new)

| Field | Type | Meaning |
| --- | --- | --- |
| `ExistingWorkflowsHeader` | `Model_WorkflowScreenshotToolbarMenuItem` | The `Existing workflows` submenu; automation name `Existing workflows`. |
| `Workflows` | `IReadOnlyList<Model_WorkflowScreenshotToolbarMenuItem>` | One workflow submenu per list entry, sorted by name. |
| `Messages` | `IReadOnlyList<Model_WorkflowScreenshotToolbarMenuItem>` | Disabled list-level message items (empty-folder message or list diagnostics). |
| `ManageWorkflows` | `Model_WorkflowScreenshotToolbarMenuItem` | The separate `Manage workflows…` command, automation name `Manage workflows`; always enabled while the menu is shown. |
| `HasWorkflows` | `bool` | True when `Workflows` is non-empty and the root resolved. |

Invariants:

- `Workflows.Count` equals the list result's workflow count when the root resolved; zero when it did not.
- When the root cannot be resolved, `Messages` carries the list diagnostics and `Workflows` is empty (FR-009).
- When the root resolved, holds no workflows and reports no diagnostics, `Messages` carries the single disabled `No workflows found in the output folder.` item.
- `ManageWorkflows.IsEnabled` is always true (the menu is attached only while idle, FR-003/FR-006).

## `Model_WorkflowScreenshotToolbarMenuItem` (new)

| Field | Type | Meaning |
| --- | --- | --- |
| `Command` | `Enum_WorkflowScreenshotToolbarMenuCommand?` | Null for a header or disabled message item. |
| `Label` | `string` | Exact text shown, including the ellipsis on `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Manage workflows…`. |
| `AutomationName` | `string` | Readable name set on the flyout item (FR-012). |
| `IsEnabled` | `bool` | False for headers that cannot run, message items and restricted commands. |
| `IsSubmenu` | `bool` | True for `Existing workflows` and each workflow entry. |
| `WorkflowName` | `string?` | The exact list-name for per-workflow items; null for list-level items. |
| `FolderPath` | `string?` | The exact folder path the list reported, carried to the `Delete…` confirmation. |
| `CaptureMode` | `Enum_WorkflowScreenshotCaptureMode?` | Informational for the control; restrictions are already applied to `IsEnabled`. |
| `Children` | `IReadOnlyList<Model_WorkflowScreenshotToolbarMenuItem>` | Submenu items: diagnostic message items first, then the seven commands in order. |
| `Messages` | `IReadOnlyList<string>` | Diagnostic lines shown as disabled message items. |

Automation-name rule: per-workflow command items use `<label without ellipsis>, <workflow name>` (for example `Resume capture, Print Single Rack Label`); a workflow submenu uses `Actions for <workflow name>`; message items use their message text; headers and `Manage workflows…` use the label without the ellipsis (`Existing workflows`, `Manage workflows`).

## Enable rules (FR-005, FR-009, research "enable rules")

| Condition on a workflow entry | `Resume capture`, `Open review`, `Edit steps…` | `Rename…`, `Edit details…`, `Delete…` | `Open folder` |
| --- | --- | --- | --- |
| Screenshots mode, `HasManifest` true, no diagnostics | enabled | enabled | enabled |
| Video mode, `HasManifest` true, no diagnostics | disabled | enabled | enabled |
| `HasManifest` false or any workflow diagnostic | disabled | disabled | enabled |

## `Service_WorkflowScreenshotManagementCommands` (new)

| Member | Signature | Behaviour |
| --- | --- | --- |
| `ResumeCaptureAsync` | `Task<Model_WorkflowScreenshotManagementResult> ResumeCaptureAsync(string workflowName)` | Interlock recheck, lookup, video refusal, then `ResumeWorkflowAsync`. |
| `OpenReviewAsync` | `Task<Model_WorkflowScreenshotManagementResult> OpenReviewAsync(string workflowName)` | Interlock recheck, lookup, video refusal, then `OpenReviewAsync`. |
| `RenameAsync` | `Task<Model_WorkflowScreenshotManagementResult> RenameAsync(string workflowName, string newName)` | Interlock recheck, lookup, then `RenameWorkflowAsync`. |
| `ListStepsAsync` | `Task<Model_WorkflowScreenshotStepListResult> ListStepsAsync(string workflowName)` | Interlock recheck, lookup, video refusal, then `ListWorkflowStepsAsync`. |
| `EditStepsAsync` | `Task<Model_WorkflowScreenshotManagementResult> EditStepsAsync(string workflowName, Model_WorkflowScreenshotStepEditRequest request)` | Interlock recheck, lookup, video refusal, then `EditWorkflowStepsAsync`. |
| `EditDetailsAsync` | `Task<Model_WorkflowScreenshotManagementResult> EditDetailsAsync(string workflowName, string? newName, string? notes, Enum_WorkflowScreenshotWorkflowCompletion? completion)` | Interlock recheck, lookup, then `EditWorkflowDetailsAsync`. |
| `DeleteAsync` | `Task<Model_WorkflowScreenshotManagementResult> DeleteAsync(string workflowName, Model_WorkflowScreenshotDestructiveRequest confirmation)` | Interlock recheck, lookup, then `DeleteWorkflowAsync(name, confirmation)`. |
| `OpenFolderAsync` | `Task<Model_WorkflowScreenshotManagementResult> OpenFolderAsync(string workflowName)` | Interlock recheck, lookup, then `OpenWorkflowFolderAsync`. |
| `ManageWorkflowsAsync` | `Task<Model_WorkflowScreenshotManagementResult> ManageWorkflowsAsync()` | Interlock recheck, then `OpenManagementWindow()`. |

Every method funnels through one private dispatch and returns the service result unchanged.

Dispatch validation order:

1. `_service.IsCapturing` true → `Fail("SessionActive", "A capture or recording session is active. Stop it before managing workflows.")`, no service call (FR-014).
2. Lookup `workflowName` in a fresh `_service.ListWorkflows()` with ordinal, case-sensitive comparison:
   - not found → `Fail("TargetMissing", "The workflow \"<name>\" was not found.")`, no service call.
   - found → keep the exact `Name` and `CaptureMode` for the next checks. A manifest problem is not pre-judged here: the menu already disabled those commands, and a direct dispatch gets the service's own refusal unchanged (`ManifestMissing`, `ManifestUnreadable`, `UnownedTarget`).
3. Screenshot-only command on a video workflow → `Fail("VideoResumeUnsupported", …)` for `ResumeCapture`, `Fail("VideoReviewUnsupported", …)` for `OpenReview`, `Fail("VideoStepsUnsupported", …)` for `ListStepsAsync` and `EditStepsAsync`, no service call (FR-005, US3 scenario 6).
4. Otherwise call the matching `IService_WorkflowScreenshotService` operation once.

## Service additions (`IService_WorkflowScreenshotService`)

| Member | Input | Result |
| --- | --- | --- |
| `OpenWorkflowFolderAsync(string workflowName)` | Exact workflow name from the list | `Ok(workflowName)` only after the Core read validation (`ValidateReadOperationAsync`: output root, name, session check, writer lock, pending-delete recovery, owned target, direct child without links), the directory re-check and the Explorer call succeed; otherwise the Core refusal unchanged, Explorer never called (FR-008). |
| `OpenManagementWindow()` | none | Currently `Fail("NotAvailable", "Workflow management is not available yet.")`; card C08 replaces the body with the window activation and keeps the signature (FR-006). |

`Service_WorkflowScreenshots` takes an optional `Action<string>? openFolder = null` constructor parameter defaulting to `Helper_WorkflowScreenshotExplorer.OpenFolder`, so tests record the call without starting `explorer.exe`.

## `Model_WorkflowScreenshotDestructiveRequest` (existing, used by `Delete…`)

| Field | Value from the menu |
| --- | --- |
| `Action` | `Delete` (`Model_WorkflowScreenshotDestructiveRequest.DeleteAction`) |
| `WorkflowName` | Exact `Model_WorkflowScreenshotToolbarMenuItem.WorkflowName` |
| `ExpectedFolderPath` | Exact `Model_WorkflowScreenshotToolbarMenuItem.FolderPath` |
| `Confirmed` | True only after the confirmation dialog's delete button is chosen; `Cancel` is the default button. |

An unconfirmed request is refused with `ConfirmationRequired`; a mismatch is refused with `ConfirmationMismatch`; a cancelled dialog sends nothing (FR-011).

## Error codes exposed unchanged (FR-010)

`InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestMissing`, `ManifestUnreadable`, `VideoResumeUnsupported`, `VideoReviewUnsupported`, `ResumeDamaged`, `ResumeConflict`, `ResumeFailed`, `TargetMissing`, `ConfirmationRequired`, `ConfirmationMismatch`, `StepEditFailed`, `SaveFailed`, `OperationFailed`, plus `NotAvailable` from the management entry point until C08. No new Core error code is introduced.

## States — toolbar menu and session interlock

| State | Meaning | Allowed transitions |
| --- | --- | --- |
| `Idle` | No session active; `CaptureButton.ContextFlyout` holds the `MenuFlyout`. | `Idle → Active` (capture or video session starts); `Idle → MenuOpen` (right-click, context-menu key, Shift+F10). |
| `Active` | Screenshot capture or video recording session running; `ContextFlyout` is null. | `Active → Idle` (session stops). Menu cannot open (FR-003). |
| `MenuOpen` | Menu visible, items built fresh from `ListWorkflows()` on `Opening`. | `MenuOpen → Idle` (Escape, light dismiss, command chosen); `MenuOpen → Input` (command needs a dialog); `MenuOpen → Active` (session starts; next dispatch is refused by the recheck). |
| `Input` | Rename, edit steps, edit details, delete confirmation or message dialog open on the control's `XamlRoot`. | `Input → Idle` (dialog closes; focus returns to `CaptureButton`). |

Focus rule: after the menu closes and after any dialog closes, focus returns to `CaptureButton` (FR-013).

## Persistence and round-trip

None of the new models are serialized. The only filesystem effects are the existing Core operations and the read-only Explorer call; the existing manifest, journals and schema versions round-trip unchanged.
