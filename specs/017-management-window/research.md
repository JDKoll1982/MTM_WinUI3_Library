# Phase 0 Research: Workflow management window

Each entry records a decision the plan settles before design. Facts about the codebase were
confirmed against source in this run; platform facts come from the Microsoft Learn and Context7
lookups recorded below.

## D1. How the shared service entry point reaches the window

**Decision.** `Service_WorkflowScreenshots.OpenManagementWindow()` delegates to a new
`IService_WorkflowScreenshotManagementWindow` (implementation
`Service_WorkflowScreenshotManagementWindow`), passed through one new optional constructor
parameter. The implementation owns the single `Window_WorkflowScreenshots_Manage` instance:
`OpenOrActivate()` activates the open window, otherwise resolves one through the transient factory
registered in `AddWorkflowScreenshots`, hooks its `Closed` event, activates it and returns
`Model_WorkflowScreenshotManagementResult.Ok()`. The service marshals through the attached host
window's `DispatcherQueue` exactly as `OpenInitializeWindow` does, and calls the host directly when
no host window is attached, which is the windowless test path. With no host registered the service
keeps returning the existing `NotAvailable` refusal unchanged.

**Rationale.** `Service_WorkflowScreenshots.OpenInitializeWindow` and `OpenReviewAsync` construct
their windows directly, which cannot be exercised in a windowless test. The host seam lets a
focused test call the shared entry point and observe an open rather than `NotAvailable`, keeps one
window per service, and breaks the DI cycle because the host holds a `Func<Window_WorkflowScreenshots_Manage>`
resolved lazily in the composition root instead of depending on `IService_WorkflowScreenshotService`.

**Alternatives considered.** Constructing the window inside the service (untestable windowless, and
circular when the view model needs `Service_WorkflowScreenshotManagementCommands`); a bare
`Func<Model_WorkflowScreenshotManagementResult>` constructor parameter (no place for XML docs or a
named seam, and still needs a single-instance holder); `InternalsVisibleTo` for tests (does not
make a WinUI window constructible without a UI thread).

## D2. The windowless-testable seam

**Decision.** Add `Helper_WorkflowScreenshotManagementView`, a public static pure helper beside
`Helper_WorkflowScreenshotToolbarMenu`, returning records in `Models/Model_WorkflowScreenshotManagementView.cs`.
It owns the row projection (five summary fields, detail notes, folder path and the six manifest and
sidecar file names with present or not-present marking through an injected `Func<..., bool>`),
case-insensitive search filtering with the no-match message, the ordered action list with labels,
automation identifiers and enable rules, selection resolution by name, selection after delete, the
rename draft validation (`Helper_WorkflowScreenshotName.TryNormalize` plus the Core `SameName`
message), the refusal InfoBar text from a management result (code, message, cleanup notice and
leftover path), and the step row projection with trigger and local time text. The view model holds
no WinUI runtime call: its dispatcher is injected by the window through
`AttachDispatcher(Action<Action>)`, which defaults to inline execution, so the view model itself is
constructible and testable in the WinUI facade test project.

**Rationale.** The spec's verification plan asks for tests of projection, summary fields, detail
fields and absent-file marking, filtering, enable rules, session lockout and re-enable, and refusal
state that preserves drafts and selection. `Helper_WorkflowScreenshotToolbarMenu` is the verified
precedent for pure projection beside a WinUI surface, and `ViewModel_WorkflowScreenshots_Initialize`
shows the CommunityToolkit `[ObservableProperty]` partial-property style (`[RelayCommand]` with
`CanExecute` generating relay commands). The existing Initialize view model calls
`DispatcherQueue.GetForCurrentThread()` inside `OnServiceStateChanged`; the new view model avoids
that static WinRT call so a test process without a dispatcher can construct it.

**Alternatives considered.** Testing the window only through UI Automation (slow, no draft-state
assertions); exposing `Helper_WorkflowScreenshotInternalWindows` or adding `InternalsVisibleTo`
(rejected, see D6); duplicating Core validation inside the window (the service stays the only
authority; the helper only mirrors `InvalidName` and `SameName` for the Enter key rule FR-018).

## D3. Dialogs and focus

**Decision.** The rename, edit details and delete confirmations are `ContentDialog`s built in
`Window_WorkflowScreenshots_Manage.xaml.cs`, following the verified C07 pattern in
`WorkflowScreenshotTitleBarButton.xaml.cs` and `Window_WorkflowScreenshots_Initialize`'s start-over
dialog. Each dialog takes `XamlRoot` from the window's root layout element, keeps its draft and its
inline InfoBar text in the view model, and sets `DefaultButton = ContentDialogButton.Close` for
delete and rename so Enter never deletes; the dialog's `PrimaryButtonClick` always sets
`args.Cancel = true`, validates or dispatches once, and hides the dialog only after the service
succeeds. The rename dialog opens with the current name selected (`SelectAll` on `Opened`) and its
Enter path submits only a valid, changed name. Focus moves into the first field on `Opened` and
returns to the opening control when the dialog closes. The edit details dialog wraps its fields in
a `ScrollViewer` so `Save` and `Cancel` stay reachable on short windows, disables `Save` while the
operation runs, and marks a failed field inline next to that field.

**Rationale.** Microsoft Learn, "Dialog controls" (`https://learn.microsoft.com/windows/apps/develop/ui/controls/dialogs-and-flyouts/dialogs#create-a-dialog`):
in WinUI 3 a `ContentDialog` throws at runtime unless `XamlRoot` is set before `ShowAsync`, and a
`Window` has no `XamlRoot` property, so the root content element's `XamlRoot` is used. The
programmatic dialog is the existing verified copy in this repository, avoids three extra XAML
controls, and keeps `x:Bind` on the window XAML itself.

**Alternatives considered.** Three XAML `UserControl` dialogs with `x:Bind` (more files for the same
behaviour); inline panels for rename and details (the guide owners say Manage window ContentDialog).

## D4. Session lockout, busy state and the re-enable path

**Decision.** The view model exposes `IsPaused` (`_service.IsCapturing`, which covers screenshot and
video sessions), `PausedMessage` (the existing
`Service_WorkflowScreenshotManagementCommands.SessionActiveMessage` text) and `IsBusy`. Every
command's `CanExecute` is `Helper_WorkflowScreenshotManagementView.IsActionEnabled(command, row,
isCapturing, isBusy)`. `OnServiceStateChanged` posts `ApplySessionState` through the injected
marshaller, which flips `IsPaused` and calls `NotifyCanExecuteChanged()` on every command the moment
the service raises `StateChanged` after Stop. `Dispose` sets a disposed flag, unsubscribes from
`StateChanged` and makes any posted callback a no-op, so a closed window is never updated and
nothing throws. The shared command layer still rechecks `IsCapturing` on dispatch and returns
`SessionActive`, which is the FR-015 behaviour.

**Rationale.** `Service_WorkflowScreenshots.RaiseStateChanged` already raises `StateChanged` on the
host window's dispatcher when it can, and `StateChanged` fires on session start and stop
(`RaiseStateChanged` after `StartSessionAsync` and `StopSessionAsync`). Mirroring the existing
`Helper_WorkflowScreenshotToolbarMenu` enable rules (`HasManifest && Diagnostics.Count == 0`, video
disables `Resume capture`, `Open review` and `Edit steps…`) keeps the menu and the window in
agreement; the window adds `!IsPaused && !IsBusy` on top. Inline notes and step editing count as
actions, so a diagnostic or manifest-less workflow disables them too (FR-011).

**Alternatives considered.** Recomputing enablement from `StateChanged` on the UI thread only
(fails the windowless lockout test); a background timer or polling (not event driven, rejected by
the spec's "first state notification").

## D5. Narrow layout breakpoint

**Decision.** The window root holds a `VisualStateManager` with two `VisualState`s driven by
`AdaptiveTrigger.MinWindowWidth`: the wide state places the detail pane in the second column and the
narrow state moves it below the list in a second row, with the command row kept in the auto row.
The step list rows use their own `VisualStateManager` with an `AdaptiveTrigger` to stack the number,
file name, step name, trigger and time columns into rows. The breakpoint is taken from the measured
minimum content widths (list about 300 epx, detail about 420 epx, two 16 epx outer paddings and a
16 epx gap, about 768 epx, rounded to 800 epx) and is re-measured on the test host in C08.04 with
the measured values recorded in the task evidence.

**Rationale.** The spec asks for a visual state driven by an adaptive trigger on a measured content
width, and the construction recipe asks for a breakpoint chosen from measured minimum content
widths rather than a screen resolution. `AdaptiveTrigger` is evaluated against the window width in
effective pixels, which is the measured content width of the window. The review window uses a
code-behind `SizeChanged` handler with a fixed 900 breakpoint; the management window follows the
spec's visual-state requirement instead.

**Alternatives considered.** A code-behind `SizeChanged` handler (review window pattern, does not
satisfy FR-022); a fixed device-resolution check (rejected by the scaling policy).

## D6. Internal-window registration proof

**Decision.** The window registers with `Helper_WorkflowScreenshotInternalWindows.Register(this)`
in its constructor before `Activate()` and unregisters in `Closed`, exactly as
`Window_WorkflowScreenshots_Initialize` and `Window_WorkflowScreenshots_Review` do. No test seam is
added for it: the helper stays internal, and the contract is proved live on the test host (a host
capture taken with the window open does not contain it, and the registration is gone after close),
as the spec's assumptions allow.

**Rationale.** The existing helper tracks raw window handles and has no windowless surface; a
public probe or `InternalsVisibleTo` would add a test-only public surface. The card's C08.01 check
is an inspection check on the running test host.

**Alternatives considered.** Making `Helper_WorkflowScreenshotInternalWindows` public or adding a
public `Contains` wrapper (test-only public surface); an abstraction over register and unregister
delegates (an interface with one implementation, rejected by the simplicity rule).

## D7. Copy and identifiers reused, and the new ones added

**Decision.** Reuse the existing strings and identifiers verbatim: `Manage workflows…`, `Resume
capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`, `Open folder`,
`Existing workflows`, the C07 dialog headers and buttons (`New workflow name`, `Display name`,
`Notes`, `Completion`, `In progress`, `Completed`, `Incomplete`, `Screenshots`, `Video`, `Rename`,
`Save`, `Cancel`), `No workflows found in the output folder.`, the session-active message, the
three video refusal messages, and the `Workflow management` error title with `{code}: {message}`.
Add the management window title `Workflow Screenshots Management`, the destructive delete button
`Delete workflow`, the no-match message `No workflows match the search.`, the empty step list
message `This workflow has no screenshot steps to edit.` (the toolbar's existing string), and
automation identifiers using the
`Workflow.Manager` and `Workflow.Steps` prefixes listed in `contracts/management-window-ui.md`.

**Rationale.** The card and spec pin the labels and error codes; reusing the C07 strings keeps the
menu and the window consistent. The contract file is the single list the implementation and tests
read the identifiers from.

**Alternatives considered.** Inventing shorter labels or new error text (breaks the pinned values
and the shared command layer's messages).

## D8. External facts and tool dispositions

- Serena session `4c88a9ab` on project `MTM_WinUI3_Library` confirmed the three
  `OpenManagementWindow` sites: `IService_WorkflowScreenshotService` line 138,
  `Service_WorkflowScreenshots` line 386 returning `Fail("NotAvailable", "Workflow management is not available yet.")`,
  and the synthetic service in `Service_WorkflowScreenshotManagementCommandsTests`.
- Microsoft Learn "Dialog controls" confirmed the WinUI 3 `ContentDialog.XamlRoot` requirement
  before `ShowAsync`.
- Context7 `/communitytoolkit/dotnet` (v8.4.2) confirmed partial-property `[ObservableProperty]`
  with `On<Name>Changed` hooks and `[RelayCommand(CanExecute = ...)]`, matching the Initialize view
  model style; no new package is needed.
- SonarQube MCP was not reachable (no Docker engine, no project key); local build, the WinUI
  facade tests, review and `eng/verify-ci.ps1` stand in for it, and the disposition is recorded in
  `mtm-mcp.json` during verification.
