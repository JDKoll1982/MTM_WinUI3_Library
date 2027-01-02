# Implementation Plan: Workflow management window

## Summary

The change adds one library-owned window, `Window_WorkflowScreenshots_Manage`, and its `ViewModel_WorkflowScreenshots_Manage`, reachable from `Manage workflows…` on the title-bar button. The window lists every workflow the shared service returns, shows the selected workflow's notes, folder path and exact manifest and sidecar file names, and offers the seven per-workflow actions, `Manage workflows…` and the inline notes and step-name editors. Every action, inline save and dialog commit goes through the existing `Service_WorkflowScreenshotManagementCommands`, never the service's management operations, and the window registers with `Helper_WorkflowScreenshotInternalWindows` before it is first shown and unregisters on close. A pure helper, `Helper_WorkflowScreenshotManagementView`, holds the row, detail, action, selection and refusal projection so the behaviour is pinned by windowless tests, and the view model keeps session lockout live through `StateChanged` with marshalling injected by the window. No package and no Core change.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots/
  Windows/
    Window_WorkflowScreenshots_Manage.xaml          # new: search, list, detail, InfoBar, command row, step editor panel, narrow visual states
    Window_WorkflowScreenshots_Manage.xaml.cs       # new: internal-window registration, dialogs, focus plumbing, activation reload
  ViewModels/
    ViewModel_WorkflowScreenshots_Manage.cs         # new: rows, selection, drafts, commands, lockout, dispatcher hook
  Helpers/
    Helper_WorkflowScreenshotManagementView.cs      # new: pure row, detail, action, selection and refusal projection
  Models/
    Model_WorkflowScreenshotManagementView.cs       # new: row, file, action, error, step row and rename validation models
  Services/
    IService_WorkflowScreenshotManagementWindow.cs  # new: single management window host contract
    Service_WorkflowScreenshotManagementWindow.cs   # new: opens or activates the one management window
    IService_WorkflowScreenshotService.cs           # changed: OpenManagementWindow XML doc
    Service_WorkflowScreenshots.cs                  # changed: OpenManagementWindow delegates to the window host
  Infrastructure/
    ServiceCollectionExtensions.cs                  # changed: register the manage view model, window and window host
MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/Unit/
    Helper_WorkflowScreenshotManagementViewTests.cs                  # new: projection, filter, enable rules, selection, refusal text
    ViewModel_WorkflowScreenshots_ManageTests.cs                     # new: lockout, re-enable, draft and selection preservation
    Service_WorkflowScreenshots_OpenManagementWindowTests.cs         # new: entry point opens through the window host
    Service_WorkflowScreenshots_OpenWorkflowFolderAsyncTests.cs      # changed: obsolete NotAvailable expectation reworded
Workflow_Screenshots_Spec.md                         # changed: the management entry point opens the window
```

**Structure Decision**: the window, its view model, the pure helper and the two host types live in the existing WinUI library beside `Window_WorkflowScreenshots_Initialize` and `Helper_WorkflowScreenshotToolbarMenu`; the helper is the only public surface new tests call, and the view model is constructible without a UI thread because it holds no WinUI runtime call and receives its marshaller from the window.

## Call paths

```calls Open the management window through the shared entry point
  ManageWorkflowsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs:89
    OpenManagementWindow() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotService.cs:138
~     OpenManagementWindow() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:386
+       OpenOrActivate() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/IService_WorkflowScreenshotManagementWindow.cs
+       OpenOrActivate() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementWindow.cs
+         Window_WorkflowScreenshots_Manage **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Manage.xaml.cs
          Register() @ MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotInternalWindows.cs:13
```
note: The host returns its result unchanged, so a window that cannot be shown still returns `NotAvailable`; an open window is activated, which reloads its list.

```calls Dispatch a dialog commit through the shared management path
+ CommitRenameAsync() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Manage.cs
    RenameAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs:38
      ExecuteAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotManagementCommands.cs:101
        RenameWorkflowAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:232
```
note: Inline step-name saves and step editor operations take the same path through `EditStepsAsync`; the view model never calls the service's management methods.

```calls Lock window commands from the session state change
  RaiseStateChanged() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1463
+   OnServiceStateChanged() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Manage.cs
+     ApplySessionState() @ MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Manage.cs
+     NotifyCanExecuteChanged() @ MTM_WinUI3_Library.Workflow_Screenshots/ViewModels/ViewModel_WorkflowScreenshots_Manage.cs
+     IsActionEnabled() **new** @ MTM_WinUI3_Library.Workflow_Screenshots/Helpers/Helper_WorkflowScreenshotManagementView.cs
```
note: The window hands the view model a marshaller that posts to its own dispatcher, and closing the window disposes the view model, which drops the subscription.

## States

```states Management window commands and dialogs
Ready: List and detail are shown and the selected workflow's allowed commands are enabled. (start) shows manager
Busy: One command is running and every command waits with its draft kept.
Refused: The service refused; the InfoBar shows the code with its message and the selection and draft stay. shows manager
Paused: A capture or recording session is active and every command is disabled. shows manager
Steps: The step editor is open for the selected screenshot workflow. shows steps
Dialog: The rename, edit details or delete dialog is open over the window.
Ready -> Busy: command dispatched
Busy -> Ready: action succeeds
Busy -> Refused: service refuses
Refused -> Ready: error dismissed or the next action succeeds
Ready -> Paused: session starts
Paused -> Ready: session stops
Ready -> Steps: edit steps chosen
Steps -> Ready: editor closes
Ready -> Dialog: rename, details or delete chosen
Dialog -> Ready: cancel or save succeeds
grid:
Ready | Busy | Refused | Paused
Steps | Dialog | . | .
```
note: Closing the window from any state hides open dialogs, unregisters the internal window and drops the service subscription; a refusal inside a dialog keeps that dialog open with its own InfoBar.

## Screens

```screen manager Workflow management window
title: Workflow Screenshots Management (new)
row:
  field: Search box (new) (1)
  list: Workflow list with name, mode, completion, step or video count and last activity (new) (2)
row:
  text: Detail pane with notes, full folder path and exact manifest and sidecar file names (new) (3)
  text: Paused during a session message and dismissible error InfoBar (new) (4)
list: Resume capture | Open review | Rename… | Edit steps… | Edit details… | Delete… | Open folder | Manage workflows… (new) (5)
row:
  text: Rename dialog with the current name selected and an inline InfoBar (new)
  text: Edit details dialog with display name, notes, completion and read-only capture mode (new)
  text: Delete workflow confirmation with the exact name, wrapped folder path and Cancel default (new)
  text: Inline notes box and step name editor with Save and Cancel (new)
```
1: **Search box.** Filters by name in any letter case and shows a no-match message when nothing matches.
2: **Workflow list.** Each row shows the five summary fields; the selected row fills the detail pane and stays selected and scrolled into view after a refresh.
3: **Detail pane.** Shows notes, the full folder path and the exact manifest and sidecar names, marking absent files as not present.
4: **Session and error.** The paused message explains the lockout; the error InfoBar keeps the draft and selection, never takes focus and clears on the next success.
5: **Command row.** Guide order, disabled during sessions or by the video and diagnostic rules, each with a `Workflow.Manager` automation identifier.

```screen steps Step editor
title: Edit steps for the selected workflow (new)
row:
  text: Step list with number, file name, step name, trigger and time (new) (1)
  text: Inline step name box with save and cancel (new) (2)
row:
  button: Move up (new) (3)
  button: Move down (new)
  button: Delete step (new) (4)
  button: Save step name (new)
  button: Cancel (new)
  text: Step position announcement (new) (5)
```
1: **Step list.** Stacked into rows at the narrow width with no horizontal scrolling.
2: **Inline step name.** Sends one `Rename` request through the shared management path and leaves image bytes untouched.
3: **Move bounds.** Move up is disabled on the first step and Move down on the last; a move keeps the moved step selected and announces its new position.
4: **Delete step.** Asks for confirmation before anything changes.
5: **Announcement.** Announces the moved step's new position politely and keeps the editor reachable by keyboard.

## Code pins

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots/Windows/Window_WorkflowScreenshots_Manage.xaml.cs hl=8
public sealed partial class Window_WorkflowScreenshots_Manage : Window
{
    public Window_WorkflowScreenshots_Manage(ViewModel_WorkflowScreenshots_Manage viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Title = "Workflow Screenshots Management";
        Helper_WorkflowScreenshotInternalWindows.Register(this);
        ViewModel.AttachDispatcher(action => DispatcherQueue.HasThreadAccess ? action() : DispatcherQueue.TryEnqueue(() => action()));
        Closed += OnClosed;
        Activated += OnActivated;
    }
```
pin 8 `Register(this)`: registers the window as internal before it is shown, so it is excluded from scanning and capture; `OnClosed` unregisters it and disposes the view model.

## Constitution Check

| Principle | Assessment |
|---|---|
| I. Library-First and Host-Agnostic Boundaries | PASS: Core is unchanged; the window, view model, helper and window host live in the WinUI library and register through `AddWorkflowScreenshots` with existing services only. |
| II. Naming and Namespace Discipline | PASS: new types use the `Window_`, `ViewModel_`, `Helper_`, `Model_`, `IService_`, `Service_` prefixes, file-scoped namespaces match folders, async members end with `Async`, and tests are named after the type they pin. |
| III. WinUI 3 View Purity | PASS: the window binds with `x:Bind` only, state and commands live in the view model with `[ObservableProperty]` and `[RelayCommand]`, code-behind holds window, dialog, focus and view plumbing (the verified C07 dialog pattern), and layouts use theme resources, four-epx spacing and automation properties. |
| IV. Offline, Local-Only and Privacy Safe | PASS: no network is added, tests and live evidence use synthetic workflows, the window is excluded from capture while open, and step edits rewrite only metadata, never image or video bytes. |
| V. Test-Backed Behaviour | PASS: failing reproductions come first in the WinUI facade test project for the entry point, the helper projection and rules, and the view model lockout and refusal state. |
| VI. Small, Complete, Documented Surfaces | PASS: new public types and members carry XML documentation, the service change is additive (one optional constructor parameter and a new interface), `IService_WorkflowScreenshotService.OpenManagementWindow` XML doc and `Workflow_Screenshots_Spec.md` are updated where stale, and no schema version changes. |
| VII. Build and Platform Constraints | PASS: .NET 10, Windows App SDK 2.7.0, x64, no new package, no new warnings. |

MTM-CONSTITUTION: PASS
