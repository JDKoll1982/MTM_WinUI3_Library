# Research: Wire the toolbar flyout

## Decision: the menu projection is a pure helper in the WinUI library project, not Core

A new `Helper_WorkflowScreenshotToolbarMenu` and its models (`Model_WorkflowScreenshotToolbarMenu`, `Model_WorkflowScreenshotToolbarMenuItem`, `Enum_WorkflowScreenshotToolbarMenuCommand`) live in the WinUI library project. `Build(Model_WorkflowScreenshotWorkflowListResult)` returns the complete menu tree: the `Existing workflows` submenu, one submenu per workflow sorted by name, the seven commands in order, the separate `Manage workflows…` command, the disabled message items for an empty list and for diagnostics, the enabled flags and the automation names. The helper uses no WinUI type, so the WinUI facade test project pins it without a window.

**Rationale**: the projection describes what the menu shows (labels, order, automation names, enabled state). The spec's rules put new UI types in the WinUI library project and keep Core platform-neutral. The existing WinUI test project already references the library and FluentAssertions and runs in the local CI gate.

**Alternatives considered**: putting the model and helper in Core (would put menu labels and automation strings into a project that owns workflow and file semantics); building the items directly in the control's code-behind with no separate model (no way to pin the rules without a live window).

## Decision: the menu is a standard `ContextFlyout`, attached only while idle

`CaptureButton.ContextFlyout` is assigned the `MenuFlyout` while a service is attached and `IsCapturing` is false, and cleared to null while a session is active or no service is attached. `MenuFlyout.Opening` rebuilds the items from a fresh `ListWorkflows()` and `MenuFlyout.Closed` returns focus to the button.

**Rationale**: Microsoft Learn, "Contextual commanding for collections and lists" and "Menu flyout and menu bar", state that a context menu attached through `UIElement.ContextFlyout` is opened by right-click and by the keyboard Shift+F10 and Menu key, and that `ContextRequested` does not fire when a `ContextFlyout` is set. `FlyoutBase.Opening` is `public event System.EventHandler<object> Opening` (Microsoft Learn, FlyoutBase.Opening, Windows App SDK 2.0), so it cannot cancel an open; detaching the flyout for the duration of a session is the mechanism that makes the menu idle-only in both Screenshot and Video mode. Light dismiss menus trap keyboard focus until dismissed (Microsoft Learn, "Menu flyout and menu bar"), which gives the arrow, Enter and Escape behaviour and lets the control return focus to the button on close.

**Alternatives considered**: handling `ContextRequested` and showing the flyout by hand (loses the built-in keyboard and placement behaviour and duplicates what `ContextFlyout` does); checking `IsCapturing` inside `Opening` and clearing items (the flyout would still open as an empty menu, which the spec forbids).

## Decision: the shared management command layer is a WinUI service class with one dispatch path

A new `Service_WorkflowScreenshotManagementCommands` in the WinUI library `Services` folder takes `IService_WorkflowScreenshotService` and exposes one async method per command plus `ListStepsAsync`. Every method funnels through one private dispatch: recheck `_service.IsCapturing`, look the workflow up in a fresh `ListWorkflows()`, refuse a video workflow for the screenshot-only commands and a missing workflow as `TargetMissing`, then call the matching service operation once and return its result unchanged.

**Rationale**: the layer wraps `IService_WorkflowScreenshotService` (a WinUI project interface), and the spec says the toolbar menu and the C08 management window both use it. The live `IsCapturing` check is the interlock recheck immediately before dispatch, and looking the workflow up at dispatch time catches a workflow renamed or deleted while the menu was open. The `SessionActive` refusal uses the same code and message the Core commands already return.

**Alternatives considered**: extending the Core `Service_WorkflowScreenshotWorkflowCommands` (it has no access to the WinUI service and the active session state); putting the dispatch in the toolbar control's click handler (not reusable by the management window and not testable without a window); a single `ExecuteAsync(command, request)` entry point only (the per-command methods keep the input types explicit for the dialogs and the tests, while the private dispatch stays the single place the interlock is checked).

## Decision: two additive service members, `OpenWorkflowFolderAsync` and `OpenManagementWindow`

`IService_WorkflowScreenshotService` gains `Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName)` and `Model_WorkflowScreenshotManagementResult OpenManagementWindow()`, both with XML docs. `Service_WorkflowScreenshots.OpenWorkflowFolderAsync` resolves the repo root, calls the Core `ValidateReadOperationAsync` (output root, name, session check, output-root writer lock, pending delete recovery, owned target, direct child without links), confirms the directory still exists, and only then opens Explorer through a new `Helper_WorkflowScreenshotExplorer`. `OpenManagementWindow` returns `Fail("NotAvailable", "Workflow management is not available yet.")` until card C08 builds the window.

**Rationale**: the owned-folder verification lives in the Core commands behind the service; the UI layer cannot prove ownership or link status from `GetWorkspaceState`. The entry point matches the existing `OpenInitializeWindow` naming and is the single place C08 will change to activate `Window_WorkflowScreenshots_Manage`. Both members are additive to a published interface, and the library itself implements the interface, so no host change is needed.

**Alternatives considered**: verifying the folder in the management command layer from `ListWorkflows()` and `ResolveRepoRoot()` (duplicates the owned-target and link rules and loses the writer lock); making the management entry point a void that does nothing yet (the command would fail silently, which the spec forbids).

## Decision: the Explorer opener is an optional constructor delegate on the service

`Service_WorkflowScreenshots` takes an optional `Action<string>? openFolder = null` constructor parameter, defaulting to `Helper_WorkflowScreenshotExplorer.OpenFolder`, so a test can construct the real service with a recording delegate and prove that Explorer is called only for a verified folder.

**Rationale**: `OpenWorkflowFolderAsync` must be pinned by tests, and launching `explorer.exe` in a test is not acceptable in local CI. The existing tests already construct `Service_WorkflowScreenshots` directly, and the dependency injection container uses the default for an optional parameter.

**Alternatives considered**: a new `IService_WorkflowScreenshotFolderOpener` interface (an interface with one implementation, against the concise rule); an internal hook with `InternalsVisibleTo` on the WinUI library (adds an assembly visibility grant for one test).

## Decision: enable rules follow mode, manifest readability and list diagnostics

- A video workflow disables `Resume capture`, `Open review` and `Edit steps…` and keeps `Rename…`, `Edit details…`, `Delete…` and `Open folder` enabled.
- A workflow with `HasManifest` false or any discovery diagnostic disables the six manifest-dependent commands (`Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`) and keeps `Open folder` enabled; the diagnostics are shown as disabled message items at the top of that workflow's submenu.
- List-level diagnostics are shown as disabled message items under `Existing workflows`; an empty list with no diagnostics shows a disabled `No workflows found in the output folder.` message.
- `Manage workflows…` stays enabled whenever the menu is shown, which is only while idle.

**Rationale**: the Core destructive validation refuses a folder without a readable manifest as an unowned target, and the rename, details, steps, review and resume operations all need the manifest, while the read validation accepts a legacy folder and the folder itself can still be opened. The spec's edge case says commands that need a readable manifest are disabled and the workflow entry shows the diagnostic.

**Alternatives considered**: disabling only by mode (a folder without a manifest would offer commands the service refuses); enabling Delete for an unreadable folder (the service refuses it as an unowned target).

## Decision: every menu item gets an explicit automation name

The projection sets an automation name on each item: `Existing workflows`; `Actions for <workflow>` on each workflow submenu; `<command label without ellipsis>, <workflow>` on each of the seven commands (for example `Resume capture, Print Single Rack Label`); `Manage workflows`; and the message text on each disabled message item. The control applies it with `AutomationProperties.SetName` on the `MenuFlyoutSubItem` and `MenuFlyoutItem`.

**Rationale**: the spec pins the example wording and asks every item, including the headers and workflow entries, to state what it does and name the workflow.

**Alternatives considered**: relying on the `Text` property alone (the ellipsis and the missing workflow name read poorly and cannot be pinned by a test).

## Decision: input dialogs live in the toolbar control and return focus to the button

The control shows `ContentDialog`s on its own `XamlRoot`: `Rename…` asks for the new name; `Edit steps…` lists the steps through `ListWorkflowStepsAsync` and offers the step, the operation and the new step name, with the delete operation not the default; `Edit details…` asks for the display name, notes and completion; `Delete…` shows the exact workflow name and the full folder path the menu item carried, with `Cancel` as the default button and the delete as the primary; a failed command shows the service's message in a message dialog. After every dialog and after the menu closes, focus returns to `CaptureButton`.

**Rationale**: the spec asks each command on this card to collect only the input its service operation needs and to show the service's result, while the rich management surfaces stay with C08. The initialize window already uses this dialog pattern for Start Over, including Cancel as the default and re-entry protection. The full folder path travels on the menu item from the list the operator saw, so the confirmation identity is exactly what was shown.

**Alternatives considered**: deferring the input to the manager window (the card's acceptance scenarios require `Rename…`, `Edit steps…`, `Edit details…` and `Delete…` to run the service operation from the menu); building the rich editing surfaces now (declared non-goal, owned by C08).

## Decision: tests in the WinUI facade test project, named after the types they pin

Three new test classes join `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests`: `Helper_WorkflowScreenshotToolbarMenuTests`, `Service_WorkflowScreenshotManagementCommandsTests` with a recording fake `IService_WorkflowScreenshotService`, and `Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests` that builds synthetic workflows in a temporary root and creates an external folder with a directory junction for the unowned case (the same `mklink /J` helper the Core tests use).

**Rationale**: the types under test live in the WinUI library project, the test project already has FluentAssertions and the service test scaffolding, and the spec's assumption puts the tests in the test project that fits the types. The existing suite counts stay intact and the new tests run in the same local CI gate.

**Alternatives considered**: adding the projection tests to the Core test project (the types are not in Core); a live-window UI test (the spec asks for tests that run without a live window; live checks are done with the WinApp tools on the test host).

## Decision: one documentation sync, no schema change

`Workflow_Screenshots_Spec.md`'s context menu section records that the context menu and the management window share one management command layer, that `Open folder` verifies the folder inside the resolved output root at dispatch time, and that `Manage workflows…` calls the shared service entry point until the management window card fills it in. No stored file format, schema version or Core error code changes.

**Rationale**: the narrative baseline already describes the context menu; these three facts are what this card adds to the shipped contract. The constitution asks the module spec to stay in step with the code.

**Alternatives considered**: editing `docs/workflow-screenshots/README.md` rollout checklist (it already names right-click and Shift+F10 as target behaviour and its version 2 wording stays accurate).

## Framework and tool facts confirmed for this plan

- Microsoft Learn "Menus and context menus" and "Menu flyout and menu bar": context menus are invoked by right click or the keyboard Shift+F10 and Menu button and attach through `UIElement.ContextFlyout`; a `MenuFlyout` holds `MenuFlyoutItem` and `MenuFlyoutSubItem`; light dismiss menus trap keyboard focus until dismissed.
- Microsoft Learn "Contextual commanding for collections and lists": `ContextRequested` does not fire when a `ContextFlyout` is specified.
- Microsoft Learn `FlyoutBase` and `FlyoutBase.Opening` (Windows App SDK 2.0): the flyout exposes `Opening` and `Closed`; `Opening` is `public event System.EventHandler<object> Opening`.
- Serena `s.lsp.find_symbol` and `s.lsp.find_referencing_symbols` over the C# language server: `WorkflowScreenshotTitleBarButton` is at 0-based lines 7-96 with `Service`, `OnClick`, `OnServiceStateChanged` and `UpdateState`, and has no C# references (the host mounts it from XAML); `IService_WorkflowScreenshotService` is at 0-based lines 8-125 with the eight management operations the spec lists, referenced from the service, the control, both view models, `AddWorkflowScreenshots` and the test host.
