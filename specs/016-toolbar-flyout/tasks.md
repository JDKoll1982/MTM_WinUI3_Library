# Tasks: Wire the toolbar flyout

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order. Each card check appears on exactly one task line: the four checks sit on T011, T012, T013 and T017. The shared menu layer (the menu models, the projection helper, the management command layer, the two additive service members and the Explorer helper) is built in Phase 2 because the toolbar control in Phase 3 and every story after it consume it. Three files are touched by more than one phase, and every task that touches one of them is a single-task wave in the stated order: `Controls/WorkflowScreenshotTitleBarButton.xaml.cs` (T010, T015, T016), the two new WinUI test classes (T001 and T012; T002, T013 and T017) and `specs/016-toolbar-flyout/mtm-verification.md` (T011, T018, T019, T020, T025, T026). All tests run in `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` without a live WinUI window; the live checks run against the built TestHost with the WinApp tools. Nothing here commits, pushes, adds a package or creates a hosted workflow.

## Phase 1: Setup

None: the library project, the WinUI facade test project with xUnit 2.9.3 and FluentAssertions 8.10.0, the TestHost and `eng/verify-ci.ps1` already exist, and this change adds no package, project file, folder or host code. The three new test classes join the existing `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project under its `Unit` folder.

## Phase 2: Foundational

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Models/Model_WorkflowScreenshotToolbarMenu.cs, MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotToolbarMenu.cs, MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotExplorer.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs, MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs, MTM_WinUI3_Library.Workflow_Screenshots/Infrastructure/ServiceCollectionExtensions.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotToolbarMenuTests.cs, MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs

### Tests

**Wave 1 — test first (fails today: `Helper_WorkflowScreenshotToolbarMenu`, `Model_WorkflowScreenshotToolbarMenu` and `Service_WorkflowScreenshotManagementCommands` do not exist yet, so the new test classes cannot compile):**

- [x] T001 [P] [US2] Add the menu projection reproduction in the new class `Helper_WorkflowScreenshotToolbarMenuTests` (namespace `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit`): a `Model_WorkflowScreenshotWorkflowListResult` holding three screenshot workflows named "Receive material", "Add container" and "Print Single Rack Label" plus one video workflow projects to an `Existing workflows` header submenu whose entries are the workflows in the order the service returned them, each entry a submenu listing `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Open folder` in that order, and the video workflow leaves exactly `Resume capture`, `Open review` and `Edit steps…` disabled · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotToolbarMenuTests.cs

- [x] T002 [P] [US3] Add the command layer reproduction in the new class `Service_WorkflowScreenshotManagementCommandsTests` (namespace `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit`) with a recording fake `IService_WorkflowScreenshotService`: with `IsCapturing` true, `ResumeCaptureAsync("Print Single Rack Label")` returns `SessionActive` and the fake records no call; with `IsCapturing` false the same call reaches `ResumeWorkflowAsync` exactly once with the exact workflow name and returns the service result unchanged · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — independent (different files):**

- [x] T003 [P] Add `Models/Model_WorkflowScreenshotToolbarMenu.cs` with `Model_WorkflowScreenshotToolbarMenu`, `Model_WorkflowScreenshotToolbarMenuItem` and `Enum_WorkflowScreenshotToolbarMenuCommand`: the per-workflow enum values `ResumeCapture`, `OpenReview`, `Rename`, `EditSteps`, `EditDetails`, `Delete` and `OpenFolder` in that order plus the separate `ManageWorkflows` value, immutable menu and item records, and a nullable command so a header or disabled message item carries none (data-model.md Model_WorkflowScreenshotToolbarMenu.ExistingWorkflowsHeader, Workflows, Messages, ManageWorkflows, HasWorkflows; Model_WorkflowScreenshotToolbarMenuItem.Command, Label, AutomationName, IsEnabled, IsSubmenu, WorkflowName, FolderPath, CaptureMode, Children, Messages; Enum_WorkflowScreenshotToolbarMenuCommand) · MTM_WinUI3_Library.Workflow_Screenshots/Models/Model_WorkflowScreenshotToolbarMenu.cs

- [x] T004 [P] Add `Helpers/Helper_WorkflowScreenshotExplorer.cs` with `OpenFolder(string folderPath)` that starts File Explorer at a folder with the same `explorer.exe` `ProcessStartInfo` pattern `ViewModel_WorkflowScreenshots_Initialize` already uses · MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotExplorer.cs

- [x] T005 [P] Add the two additive XML-documented members `Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName)` and `Model_WorkflowScreenshotManagementResult OpenManagementWindow()` to `IService_WorkflowScreenshotService`, leaving every existing member unchanged (data-model.md IService_WorkflowScreenshotService.OpenWorkflowFolderAsync, OpenManagementWindow) · MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — independent (different files):**

- [x] T006 [P] Add `Helpers/Helper_WorkflowScreenshotToolbarMenu.cs` with the pure `Build(Model_WorkflowScreenshotWorkflowListResult)` projection returning the whole menu tree: the `Existing workflows` header submenu holding one submenu per workflow in the order the service returned it (names differing only by letter case both appear), each workflow submenu starting with its diagnostic message items and then the seven commands in order, the separate `Manage workflows…` command, the disabled `No workflows found in the output folder.` item for an empty list, list-level diagnostics as disabled message items with no workflow entries when the root could not be resolved, the enable rules (a video workflow disables `Resume capture`, `Open review` and `Edit steps…` and keeps `Rename…`, `Edit details…`, `Delete…` and `Open folder` enabled; `HasManifest` false or any workflow diagnostic disables the six manifest-dependent commands and keeps `Open folder` enabled; a screenshot workflow enables all seven; `Manage workflows…` stays enabled), the exact labels including the four ellipses, the automation names (`Existing workflows`, `Actions for <workflow>`, `<command label without ellipsis>, <workflow>`, `Manage workflows`, message text) and `HasWorkflows` true only when the root resolved and the list is non-empty (data-model.md Model_WorkflowScreenshotToolbarMenu.ExistingWorkflowsHeader, Workflows, Messages, ManageWorkflows, HasWorkflows; Model_WorkflowScreenshotToolbarMenuItem.Command, Label, AutomationName, IsEnabled, IsSubmenu, WorkflowName, FolderPath, CaptureMode, Children, Messages; Model_WorkflowScreenshotWorkflowSummary.Name, DirectoryPath, CaptureMode, HasManifest, Diagnostics; Model_WorkflowScreenshotWorkflowListResult.Workflows, Diagnostics) · MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotToolbarMenu.cs

- [x] T007 [P] Add `Services/Service_WorkflowScreenshotManagementCommands.cs` taking `IService_WorkflowScreenshotService` with one async method per command: `ResumeCaptureAsync`, `OpenReviewAsync`, `RenameAsync`, `ListStepsAsync`, `EditStepsAsync`, `EditDetailsAsync`, `DeleteAsync`, `OpenFolderAsync` and `ManageWorkflowsAsync`. Every method funnels through one private dispatch that rechecks `_service.IsCapturing` first and returns `SessionActive` with the message `A capture or recording session is active. Stop it before managing workflows.` and no service call, then looks the workflow name up in a fresh `ListWorkflows()` with ordinal case-sensitive comparison and refuses a missing name as `TargetMissing` with `The workflow "<name>" was not found.`, refuses a video workflow for the screenshot-only commands without dispatching (`VideoResumeUnsupported` for resume, `VideoReviewUnsupported` for review, `VideoStepsUnsupported` for `ListStepsAsync` and `EditStepsAsync`), and finally calls the matching `IService_WorkflowScreenshotService` operation once and returns its result unchanged: `ResumeWorkflowAsync`, `OpenReviewAsync`, `RenameWorkflowAsync`, `ListWorkflowStepsAsync` then `EditWorkflowStepsAsync`, `EditWorkflowDetailsAsync`, `DeleteWorkflowAsync` with the confirmed request, `OpenWorkflowFolderAsync`, `OpenManagementWindow` (data-model.md Service_WorkflowScreenshotManagementCommands.ResumeCaptureAsync, OpenReviewAsync, RenameAsync, ListStepsAsync, EditStepsAsync, EditDetailsAsync, DeleteAsync, OpenFolderAsync, ManageWorkflowsAsync; Model_WorkflowScreenshotManagementResult.Success, ErrorCode, ErrorMessage, WorkflowName) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs

- [x] T008 [P] Implement `OpenWorkflowFolderAsync` and `OpenManagementWindow` in `Service_WorkflowScreenshots`: resolve the repository root, run the Core `ValidateReadOperationAsync` under the output-root writer lock, confirm the verified directory still exists, open it only through a new optional `Action<string>? openFolder = null` constructor parameter that defaults to `Helper_WorkflowScreenshotExplorer.OpenFolder`, return the Core refusal unchanged with Explorer never called on any failure, and return `Fail("NotAvailable", "Workflow management is not available yet.")` from `OpenManagementWindow` (data-model.md IService_WorkflowScreenshotService.OpenWorkflowFolderAsync, OpenManagementWindow; Model_WorkflowScreenshotManagementResult.Success, ErrorCode, ErrorMessage) · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — single task (needs the command layer class from T007):**

- [x] T009 Register `Service_WorkflowScreenshotManagementCommands` in `AddWorkflowScreenshots` beside the shared `IService_WorkflowScreenshotService` registration, so the toolbar control and the management window resolve the same command layer · MTM_WinUI3_Library.Workflow_Screenshots/Infrastructure/ServiceCollectionExtensions.cs

## Phase 3: User Story 1 (P1) — the toolbar button keeps its click and gains a context menu that only works between sessions

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs

**Tests**: no windowless test can open a flyout, so this story's test is the live inspection in T011 against the built TestHost.

**Note**: the projection the menu shows is `Helper_WorkflowScreenshotToolbarMenu.Build` (T006) and the command layer it dispatches through is T007, both built in Phase 2 so the control can consume them here.

### Implementation

**Wave 1 — single task (the control's context flyout):**

- [x] T010 In `UpdateState` assign `CaptureButton.ContextFlyout` a `MenuFlyout` only while a service is attached and `IsCapturing` is false, and clear it to null while no service is attached or a capture or video session is active, so right-click, the context-menu key and Shift+F10 open the menu in both capture modes only while idle; keep `OnClick` calling `_service?.OpenInitializeWindow()`, the `WorkflowScreenshotButton` automation identifier and the `RecordingDot` indicator unchanged, and keep the host free of any context-menu code; rebuild the items on `MenuFlyout.Opening` from a fresh `ListWorkflows()` through `Helper_WorkflowScreenshotToolbarMenu.Build`, mapping each submenu to `MenuFlyoutSubItem` and each command to `MenuFlyoutItem` with `IsEnabled`, the exact `Label` and `AutomationProperties.SetName` from the item's `AutomationName`; return focus to `CaptureButton` on `MenuFlyout.Closed` (data-model.md Model_WorkflowScreenshotToolbarMenuItem.Label, AutomationName, IsEnabled, IsSubmenu, Children, Messages) · MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs

**⟶ Wait for Wave 1 to finish, then:**

### Tests

**Wave 2 — live inspection with the WinApp tools (needs the built TestHost with T010's control):**

- [x] T011 C07.01 Build the TestHost, launch it against synthetic workflows under a temporary output root, and observe with the WinApp tools: left-click still opens the initialize window and the button keeps `WorkflowScreenshotButton` and the recording dot; right-click, the context-menu key and Shift+F10 each open the menu with no context-menu code added to the TestHost window; with a screenshot capture session active and with a video recording session active the menu opens in neither mode; record the observed behaviour and any difference in the feature verification report · specs/016-toolbar-flyout/mtm-verification.md

**Checkpoint**: the toolbar button keeps its left click and opens an idle-only context menu on right-click, the context-menu key and Shift+F10 in both modes; T011's live observation passes and the reproduction tests from Phase 2 pass.

## Phase 4: User Story 2 (P1) — the menu lists saved workflows and their management commands, with the right restrictions per mode

**Files**: none new; the projection this story describes is `MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotToolbarMenu.cs` (T006)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotToolbarMenuTests.cs (extended)

### Tests

**Wave 1 — single task (extends the test class T001 created with the full menu contract):**

- [x] T012 C07.02 Extend `Helper_WorkflowScreenshotToolbarMenuTests` with the full menu set: sorted workflow submenus with names differing only by letter case both kept, the seven commands in their exact order and labels with the ellipsis on `Rename…`, `Edit steps…`, `Edit details…` and `Delete…`, all seven enabled for a screenshot workflow and exactly `Resume capture`, `Open review` and `Edit steps…` disabled for a video workflow, the separate `Manage workflows…` command always enabled, the automation names (`Existing workflows`, `Actions for <workflow>`, `Resume capture, Print Single Rack Label`, `Manage workflows`, message text), the disabled `No workflows found in the output folder.` item for an empty list, list-level diagnostics as disabled message items with no workflow entries when the root cannot be resolved, workflow diagnostics at the top of that submenu disabling the six manifest-dependent commands and keeping `Open folder` enabled, and `HasWorkflows` true only when the root resolved and the list is non-empty (data-model.md Model_WorkflowScreenshotToolbarMenu.Workflows, Messages, ManageWorkflows, HasWorkflows; Model_WorkflowScreenshotToolbarMenuItem.Command, Label, AutomationName, IsEnabled, IsSubmenu, WorkflowName, FolderPath, CaptureMode, Children, Messages; Model_WorkflowScreenshotWorkflowListResult.Workflows, Diagnostics) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Helper_WorkflowScreenshotToolbarMenuTests.cs

### Implementation

None in this phase: the projection that produces this structure is T006 and the flyout that shows it is T010, both built before this phase so the menu works end to end; this story is proven by T012.

**Checkpoint**: every menu structure, label, order, enable rule, message and automation name the story states is pinned by `Helper_WorkflowScreenshotToolbarMenuTests`, which passes without a live window.

## Phase 5: User Story 3 (P1) — each command runs through the shared service, and folders that cannot be used are explained

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs (new)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs (extended), MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs (new)

### Tests

**Wave 1 — independent (different files; the command layer they drive was built in T007 and T008):**

- [x] T013 C07.03 Extend `Service_WorkflowScreenshotManagementCommandsTests` with every command's dispatch against the recording fake: `Resume capture` calls `ResumeWorkflowAsync`, `Open review` calls `OpenReviewAsync`, `Rename…` calls `RenameWorkflowAsync`, `Edit steps…` calls `ListWorkflowStepsAsync` then `EditWorkflowStepsAsync`, `Edit details…` calls `EditWorkflowDetailsAsync`, `Delete…` calls `DeleteWorkflowAsync` with the confirmed request naming the workflow and folder, `Open folder` calls `OpenWorkflowFolderAsync`, `Manage workflows…` calls `OpenManagementWindow`, each with the exact workflow name and exactly one call; a video workflow refuses `Resume capture`, `Open review`, `ListStepsAsync` and `Edit steps…` with `VideoResumeUnsupported`, `VideoReviewUnsupported` and `VideoStepsUnsupported` and calls nothing; a workflow deleted or renamed after the menu was built is refused as `TargetMissing` with no call; a service refusal comes back with its `ErrorCode` and `ErrorMessage` unchanged (data-model.md Service_WorkflowScreenshotManagementCommands.ResumeCaptureAsync, OpenReviewAsync, RenameAsync, ListStepsAsync, EditStepsAsync, EditDetailsAsync, DeleteAsync, OpenFolderAsync, ManageWorkflowsAsync; Model_WorkflowScreenshotManagementResult.Success, ErrorCode, ErrorMessage, WorkflowName) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs

- [x] T014 [P] Add the verified-folder tests in the new class `Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests`, driving the real service built over a temporary output root with a recording `openFolder` delegate and synthetic workflows: `OpenWorkflowFolderAsync` succeeds and calls the delegate exactly once with the workflow's own folder for an owned workflow folder directly inside the resolved output root; a removed folder, a folder replaced by a directory junction and a name that is not a workflow in the output root each return the Core refusal with the delegate uncalled (data-model.md IService_WorkflowScreenshotService.OpenWorkflowFolderAsync; Model_WorkflowScreenshotManagementResult.Success, ErrorCode, ErrorMessage) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (the control dispatches every command through the shared layer):**

- [x] T015 Wire the menu item click in `WorkflowScreenshotTitleBarButton.xaml.cs`: a clicked command item asks `Service_WorkflowScreenshotManagementCommands` to run it with the item's exact `WorkflowName` and the item's `FolderPath` for `Delete…`, and a failed result shows its `ErrorCode` and `ErrorMessage` in a `ContentDialog` on the control's own `XamlRoot` instead of failing silently; the next open rebuilds the list because `MenuFlyout.Opening` reads a fresh `ListWorkflows()` (data-model.md Model_WorkflowScreenshotToolbarMenuItem.Command, WorkflowName, FolderPath; Model_WorkflowScreenshotManagementResult.Success, ErrorCode, ErrorMessage) · MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — single task (the input each command needs):**

- [x] T016 Add the command input dialogs to `WorkflowScreenshotTitleBarButton.xaml.cs` on the control's `XamlRoot`: `Rename…` asks for the new name and calls `RenameAsync`; `Edit steps…` lists the workflow's steps through `ListStepsAsync` and asks for the step, the operation and the new step name with the delete operation not the default, then calls `EditStepsAsync`; `Edit details…` asks for the display name, notes and completion and calls `EditDetailsAsync`; `Delete…` shows the exact workflow name and full folder path the menu item carried with `Cancel` as the default button and the delete as the primary, calls `DeleteAsync` only after confirmation, and sends nothing when cancelled; a cancelled or dismissed dialog changes nothing and focus returns to `CaptureButton` (data-model.md Model_WorkflowScreenshotDestructiveRequest.Action, WorkflowName, ExpectedFolderPath, Confirmed; Model_WorkflowScreenshotToolbarMenuItem.WorkflowName, FolderPath) · MTM_WinUI3_Library.Workflow_Screenshots/Controls/WorkflowScreenshotTitleBarButton.xaml.cs

**Checkpoint**: every menu command reaches its matching `IService_WorkflowScreenshotService` operation through the one shared command layer with the exact workflow name, `Open folder` opens Explorer only for a verified folder, an empty or unusable folder is explained, and `Delete…` sends nothing without a confirmation naming the workflow and folder; T013 and T014 pass.

## Phase 6: User Story 4 (P1) — the menu is fully usable from the keyboard, and a session that starts mid-menu blocks the action

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs (extended) plus the live keyboard inspection in T018

**Note**: the interlock recheck lives in the command layer's single dispatch (T007) and the refusal dialog is T015, so this story adds its tests and its live keyboard observation.

### Tests

**Wave 1 — single task (extends the test class T002 created and T013 extended):**

- [x] T017 C07.04 Extend `Service_WorkflowScreenshotManagementCommandsTests` with the interlock recheck: with the menu built while idle and `IsCapturing` turned true before the command runs, every command (`ResumeCaptureAsync`, `OpenReviewAsync`, `RenameAsync`, `ListStepsAsync`, `EditStepsAsync`, `EditDetailsAsync`, `DeleteAsync`, `OpenFolderAsync` and `ManageWorkflowsAsync`) returns `SessionActive` with the message `A capture or recording session is active. Stop it before managing workflows.` and the recording fake proves zero service calls; with `IsCapturing` false again the same call reaches its service operation once; and the automation name each menu item carries states what it does and, for a per-workflow item, names the exact workflow it applies to (data-model.md Model_WorkflowScreenshotToolbarMenuItem.AutomationName, Command, WorkflowName; Model_WorkflowScreenshotManagementResult.ErrorCode, ErrorMessage) · MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/Service_WorkflowScreenshotManagementCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task (live keyboard, screen-reader and focus inspection with the WinApp tools):**

- [x] T018 [US4] Observe the built TestHost with the WinApp tools by keyboard only: Tab to the toolbar button, open the menu with the context-menu key and with Shift+F10, move with the right and down arrow keys into a workflow submenu, activate a command with Enter, press Escape to close the submenu and again to close the menu, and confirm the screen-reader names read as `Actions for <workflow>` and `Resume capture, <workflow name>` and that focus lands back on the toolbar button after the menu closes and after a cancelled dialog; record the observed behaviour and any difference in the feature verification report · specs/016-toolbar-flyout/mtm-verification.md

**Checkpoint**: a session that starts after the menu opened blocks every command with `SessionActive` and zero service calls, every item carries a readable automation name naming its workflow, and the live keyboard and focus observation confirms arrow, Enter, Escape and focus restoration; T017 passes.

## Phase 7: User Story 5 (P2) — the behaviour is pinned by tests and evidenced by live inspection of both views

**Files**: specs/016-toolbar-flyout/mtm-verification.md (extended), MTM_DeepSeek/.run/C07.json, specs/016-toolbar-flyout/mtm-mcp.json, MTM_DeepSeek/tasks/C07.md

**Tests**: the automated and live checks above are this story's evidence; no new test file.

### Implementation

**Wave 1 — single task (the observed toolbar menu view):**

- [x] T019 [US5] Compare the live TestHost menu at normal and narrow window widths with the `03-toolbar-menu` guide and picture and record the `03-toolbar-menu` result: the control names (`WorkflowScreenshotTitleBarButton`, `CaptureButton`, `WorkflowScreenshotButton`, `RecordingDot`), the automation names and focus order of `Existing workflows`, each `Actions for <workflow>` submenu and the seven commands, the differences from the picture and the observed behaviour · specs/016-toolbar-flyout/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task (the management window contract result):**

- [x] T020 [US5] Record the `04-manager` result as the distinct contract for the management window owned by the following card, without claiming a live management window: the `OpenManagementWindow` entry point on `IService_WorkflowScreenshotService` returning `NotAvailable` with `Workflow management is not available yet.` until the window exists, the shared `Service_WorkflowScreenshotManagementCommands` layer the window reuses, the exact workflow name from `ListWorkflows()` as identity, the same per-mode enable rules (video disables `Resume capture`, `Open review` and `Edit steps…`), the error display of `ErrorCode` and `ErrorMessage` without closing the surface, the `IsCapturing` recheck before every dispatch, and the observed `Manage workflows…` result that reports the command is not available yet instead of failing silently (data-model.md IService_WorkflowScreenshotService.OpenManagementWindow; Service_WorkflowScreenshotManagementCommands.ManageWorkflowsAsync) · specs/016-toolbar-flyout/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3 — independent (different files):**

- [x] T021 [P] [US5] Write the card run record: one distinct result for each of the four card checks in `results`, the two distinct view results in `views` (`03-toolbar-menu` observed live, `04-manager` the recorded contract), the repository-relative `evidence_files` including the tests and this feature report, and the exact `verification` commands with their counts and exit codes · MTM_DeepSeek/.run/C07.json

- [x] T022 [P] [US5] Record all five MCP dispositions for this feature in `servers` (`serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`) with status, tool, target, reason, fallback and result, following `MTM_DeepSeek/MCP.md`, and keep failed or missing checks visible · specs/016-toolbar-flyout/mtm-mcp.json

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4 — single task (tick each checkbox only now that its test or inspection passed):**

- [x] T023 [US5] Tick the four card checkboxes in `MTM_DeepSeek/tasks/C07.md` now that each check's test or inspection has passed, keeping the local check IDs and wording unchanged · MTM_DeepSeek/tasks/C07.md

**Checkpoint**: the card run record holds one distinct result per check and two distinct view results, all five MCP dispositions are recorded, and the card checkboxes are ticked only where the evidence exists.

## Phase 8: Polish

**Files**: Workflow_Screenshots_Spec.md, specs/016-toolbar-flyout/mtm-verification.md

**Wave 1 — independent (different files):**

- [x] T024 [P] Update the narrative specification's **Context menu** section to record that the context menu and the management window share one management command layer, that `Open folder` verifies the folder inside the resolved output root at dispatch time and opens Explorer only then, and that `Manage workflows…` calls the shared service entry point and reports that management is not available yet until the management window exists · Workflow_Screenshots_Spec.md

- [x] T025 [P] Validate against Success Criteria: run the focused new WinUI facade tests, the full `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` project, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project, the Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` reporting zero warnings and zero errors, `python -B eng/check-layout.py .` and `pwsh -NoProfile -File eng/verify-ci.ps1`; record the commands, test counts and exit codes, with the suite floors Factory Wayfinding 89, Workflow Screenshots 335 or more and WinUI facade 2 or more · specs/016-toolbar-flyout/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task (the four gate lines, recorded after the validation and the installed checks actually ran):**

- [x] T026 Run the installed verify-tasks, verify.run, review.run and tdd.verify checks for this feature and record the four gate lines (`verify-tasks: PASS ...`, `verify.run: PASS ...`, `review.run: PASS ...`, `tdd.verify: PASS ...`) in the feature verification report with their real receipts, leaving any failed check visible · specs/016-toolbar-flyout/mtm-verification.md

**Checkpoint**: the narrative specification is in step with the code, the local CI gate and the suite counts are recorded with real exit codes, and the four gate lines are recorded from actual runs.

## Dependencies & Execution Order

- Foundational (T001 and T002 reproduction tests, then the menu models, Explorer helper and interface members T003-T005, then the projection, command layer and service implementations T006-T008, then the DI registration T009) then User Story 1 (T010 control flyout, T011 live inspection) then User Story 2 (T012 projection tests) then User Story 3 (T013 command dispatch tests and T014 verified-folder tests in parallel, then T015 control dispatch and T016 input dialogs) then User Story 4 (T017 interlock tests, T018 live keyboard inspection) then User Story 5 (T019 toolbar view observation, T020 management contract, T021 card record and T022 MCP dispositions in parallel, T023 card checkboxes) then Polish (T024 narrative spec and T025 validation in parallel, then T026 gate lines). Every phase waits for the phase before it.
- Waves per phase: Phase 2: the two reproductions in parallel (T001, T002), then the models, Explorer helper and interface members (T003, T004, T005), then the projection, command layer and service implementations (T006, T007, T008), then the DI registration (T009). Story 1: the control (T010), then the live inspection (T011). Story 2: the projection tests (T012). Story 3: the dispatch and verified-folder tests in parallel (T013, T014), then the control dispatch (T015), then the input dialogs (T016). Story 4: the interlock tests (T017), then the live keyboard inspection (T018). Story 5: the toolbar view observation (T019), then the management contract (T020), then the card record and MCP dispositions in parallel (T021, T022), then the card checkboxes (T023). Polish: the narrative spec and the validation run in parallel (T024, T025), then the gate lines (T026).
- Shared files run as single-task waves in the stated order: `Controls/WorkflowScreenshotTitleBarButton.xaml.cs` is created with its flyout in T010 and extended in T015 and T016; `Helper_WorkflowScreenshotToolbarMenuTests.cs` is created in T001 and extended in T012; `Service_WorkflowScreenshotManagementCommandsTests.cs` is created in T002 and extended in T013 and T017; `specs/016-toolbar-flyout/mtm-verification.md` is created in T011 and extended in T018, T019, T020, T025 and T026. Every other path named above has exactly one owner task: the menu models, projection helper, Explorer helper, interface, command layer, shared service and DI registration in Phase 2 (T003-T009), `Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs` in T014, `MTM_DeepSeek/.run/C07.json` in T021, `specs/016-toolbar-flyout/mtm-mcp.json` in T022, `MTM_DeepSeek/tasks/C07.md` in T023 and `Workflow_Screenshots_Spec.md` in T024.
- Card checks: the toolbar button click and idle-only context menu check is proven by T011, the menu structure and mode restriction check by T012, the shared service dispatch and verified folder check by T013 together with T014, and the keyboard, automation name and interlock recheck check by T017 together with T018; each check ID appears on that one task line only.
