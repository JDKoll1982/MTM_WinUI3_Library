# Implementation Plan: Wire the Toolbar Flyout

## Summary

The workflow screenshots title-bar button keeps its left click and gains a standard WinUI context menu that opens on right-click, the context-menu key and Shift+F10 while no capture or recording session is running. The menu lists every saved workflow sorted by name under `Existing workflows`, with the seven management commands on each workflow and a separate `Manage workflows…` command, applying the video restrictions and the manifest diagnostics the service reports. A new pure projection helper in the WinUI library turns the service's workflow list into menu items with readable automation names, and a new shared management command layer rechecks the active-session interlock immediately before it calls the matching `IService_WorkflowScreenshotService` operation, so the management window card C08 reuses the same layer. The shared service gains two additive operations: `OpenWorkflowFolderAsync`, which verifies an owned workflow folder inside the resolved output root at dispatch time and only then opens File Explorer, and `OpenManagementWindow`, the management entry point that C08 fills with the window and that this card answers with a clear not-available-yet result.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots/
  Controls/
    WorkflowScreenshotTitleBarButton.xaml.cs       # changed: attach or detach CaptureButton.ContextFlyout from service state, build the MenuFlyout from the projection on Opening, dispatch through the shared layer, run the input and confirmation dialogs, return focus to CaptureButton
  Helpers/
    Helper_WorkflowScreenshotToolbarMenu.cs        # new: pure projection of Model_WorkflowScreenshotWorkflowListResult into menu items (labels, order, enable rules, automation names, empty and diagnostic messages)
    Helper_WorkflowScreenshotExplorer.cs           # new: opens File Explorer at a verified folder with the explorer.exe pattern the initialize view model already uses
  Models/
    Model_WorkflowScreenshotToolbarMenu.cs         # new: menu model, menu item model and command enum the projection returns
  Services/
    IService_WorkflowScreenshotService.cs          # changed: additive OpenWorkflowFolderAsync and OpenManagementWindow members with XML docs
    Service_WorkflowScreenshotManagementCommands.cs # new: the single management command layer over IService_WorkflowScreenshotService, with the interlock recheck before every dispatch
    Service_WorkflowScreenshots.cs                 # changed: OpenWorkflowFolderAsync verifies the owned folder under the output lock and then opens Explorer; OpenManagementWindow returns the not-available-yet result; optional folder opener for tests
  Infrastructure/
    ServiceCollectionExtensions.cs                 # changed: register Service_WorkflowScreenshotManagementCommands beside the shared service
MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/
  Unit/
    Helper_WorkflowScreenshotToolbarMenuTests.cs   # new: sorted entries, seven commands in order, video restrictions, empty and diagnostic messages, automation names
    Service_WorkflowScreenshotManagementCommandsTests.cs # new: one call per command, interlock recheck, video refusal, gone workflow refusal
    Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs # new: verified folder opens Explorer; removed or linked folder does not
Workflow_Screenshots_Spec.md                       # changed: context menu section records the shared command layer, the verified Open folder rule and the C08 entry point
specs/016-toolbar-flyout/
  plan.md research.md data-model.md contracts/ tasks.md mtm-mcp.json
```

**Structure Decision**: the menu model and projection helper live in the WinUI library project, not Core, because they describe what the menu shows (labels, order, automation names, enabled state); they carry no WinUI type, so the WinUI facade tests pin them without a live window, and the command layer sits beside the service it wraps; no Core type changes because every operation and verification already exists in `Service_WorkflowScreenshotWorkflowCommands`.

## Call paths

```calls toolbar menu opens and builds the workflow list
  OnServiceStateChanged() @ MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs:55
~   UpdateState() @ MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs:67
+     OnMenuOpening() @ MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs:96
        ListWorkflows() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:163
          List() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:57
            List() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCatalog.cs:14
+     Build() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotToolbarMenu.cs
```
note: UpdateState attaches the flyout only while idle, and each open rebuilds the items from a fresh ListWorkflows so a changed workflow list shows on the next open.

```calls a menu command dispatches through the shared layer
+ OnMenuCommandClick() @ MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs:96
+   ExecuteAsync() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs
    IsCapturing @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:98
    ListWorkflows() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs:86
    ResumeWorkflowAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs:89
    OpenReviewAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs:125
    DeleteWorkflowAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs:105
+   OpenWorkflowFolderAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs:125
```
note: ExecuteAsync rechecks IsCapturing first, looks the workflow up in the fresh list for its mode and existence, and only then calls the matching service operation.

```calls verified open folder
+ OnMenuCommandClick() @ MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs:96
+   OpenFolderAsync() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs
+     OpenWorkflowFolderAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:343
      ValidateReadOperationAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:682
        TryResolveOwnedTarget() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:759
          IsDirectChildWithoutLinks() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCatalog.cs:100
+     OpenFolder() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotExplorer.cs
```
note: the folder is re-derived and verified inside the output lock at dispatch time, and Explorer opens only when that verification returns the directory.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs:77-78 hl=77
        var capturing = _service.IsCapturing;
        RecordingDot.Visibility = capturing ? Visibility.Visible : Visibility.Collapsed;
```
pin 77 `_service.IsCapturing`: the same capturing flag governs the context flyout, which is detached while a session is active so the menu cannot open in either mode.

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs
    if (_service.IsCapturing)
    {
        return Model_WorkflowScreenshotManagementResult.Fail(
            SessionActiveCode,
            "A capture or recording session is active. Stop it before managing workflows.");
    }
```
pin 1 `_service.IsCapturing`: the live interlock is rechecked here immediately before the layer calls the service operation, so a session that starts while the menu is open blocks the command with no service call.

## States

```states toolbar menu and session interlock
Idle: No capture or recording session is running and the context menu is attached to the button. (start)
Active: A screenshot capture or video recording session is running and the context menu is detached.
MenuOpen: The context menu is open, built fresh from the workflow list. (proposed) shows toolbarmenu
Input: A rename, edit steps, edit details, delete confirmation or message dialog is open. (proposed)
Idle -> Active: start a capture or video session
Active -> Idle: stop the session
Idle -> MenuOpen: right-click, context-menu key or Shift+F10 (proposed)
MenuOpen -> Idle: Escape, light dismiss or a command chosen
MenuOpen -> Input: a command that needs input or confirmation (proposed)
Input -> Idle: the dialog closes and focus returns to the button (proposed)
grid:
Idle | Active | MenuOpen | Input
.    | .      | .        | .
.    | .      | .        | .
```
note: a session that starts while the menu is open moves the service to Active and the recheck before dispatch refuses the command; a dialog that opens during a session is refused by the service with SessionActive.

## Screens

```screen toolbarmenu Toolbar context menu
title: Workflow screenshots
row:
  button: Workflow screenshots button (changed) (1)
list: Existing workflows | Manage workflows… (new) (2)
text: Existing workflows submenu (new) (3)
row:
  text: Sorted workflow entry per workflow (new) (4)
  text: No workflows message (new)
text: Workflow submenu commands in order (new) (5)
list: Resume capture | Open review | Rename… | Edit steps… | Edit details… | Delete… | Open folder
```
1: **Capture button.** Left click still opens the initialize window; right-click, the context-menu key and Shift+F10 open the menu only while no session is active.
2: **Top level.** `Existing workflows` opens the workflow entries; `Manage workflows…` is a separate command that calls the shared management entry point.
3: **Header submenu.** Carries the empty-folder message, the service list diagnostics and one submenu per workflow.
4: **Workflow entries.** Sorted by name; a workflow submenu starts with its diagnostic line when the list reports one, then the seven commands.
5: **Commands.** In this order for every workflow; video workflows disable Resume capture, Open review and Edit steps, and unreadable manifests disable the manifest-dependent commands.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS - no Core type changes; the menu model, projection helper, command layer, service additions and Explorer helper are all in the WinUI library; the new command layer is registered through `AddWorkflowScreenshots`; the TestHost keeps its existing `Service` assignment with no host glue. |
| II. Naming and Namespace Discipline | PASS - new types follow the repository prefixes (`Service_WorkflowScreenshotManagementCommands`, `Helper_WorkflowScreenshotToolbarMenu`, `Helper_WorkflowScreenshotExplorer`, `Model_WorkflowScreenshotToolbarMenu`, `Enum_WorkflowScreenshotToolbarMenuCommand`), async methods end with `Async`, namespaces are file-scoped and match their folders, and each test class is named after the type it pins. |
| III. WinUI 3 View Purity | PASS - no new XAML binding; the control code-behind only maps the projection to `MenuFlyoutItem` and `MenuFlyoutSubItem`, shows `ContentDialog`s on its own `XamlRoot` and returns focus, while the restrictions, interlock and service calls live in the unit-tested projection and command layer; the menu uses the platform flyout and dialog surfaces with theme resources, and every item carries an automation name. |
| IV. Offline, Local-Only and Privacy Safe | PASS - local files only; Explorer opens only for a folder verified inside the resolved output root; Delete runs only after a confirmation naming the exact workflow and full folder path with Cancel as the default; tests use synthetic workflows under an owned temporary root. |
| V. Test-Backed Behaviour | PASS - focused xUnit with FluentAssertions in the WinUI test project pin the projection, the mode restrictions, the empty and diagnostic messages, the automation names, the command-layer dispatch, the interlock recheck and the verified-folder rule; the failing reproduction is written first and the existing suites stay green. |
| VI. Small, Complete, Documented Surfaces | PASS - the two new `IService_WorkflowScreenshotService` members are additive and carry XML docs, no stored schema changes, no new package, and the narrative `Workflow_Screenshots_Spec.md` context menu section is brought in step with the shared command layer and the verified Open folder rule. |
| VII. Build and Platform Constraints | PASS - .NET 10, Windows App SDK 2.7.0, x64 only; no new warning; verification stays local through `eng/verify-ci.ps1`; no hosted workflow, commit or push. |

MTM-CONSTITUTION: PASS
