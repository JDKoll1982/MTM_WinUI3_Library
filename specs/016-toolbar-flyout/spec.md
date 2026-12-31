# Feature Specification: Wire the toolbar flyout

## What changes

People can now right-click the workflow screenshots button in the title bar, or open the same menu from the keyboard, and see every saved workflow with the actions they can take on it: resuming a capture, opening the workflow for review, renaming it, editing its steps and details, deleting it and opening its folder, plus a way into workflow management. They meet the menu on the same toolbar button they already use to start a capture session, so they no longer have to open the capture window first, and the menu stays closed during a capture or recording session and explains itself when there are no workflows or a folder cannot be used.

## User Scenarios & Testing

### User Story 1 - The toolbar button keeps its click and gains a context menu that only works between sessions (Priority: P1)

An operator clicks the workflow screenshots button in the host application's title bar and the capture initialize window (the window that starts a new workflow session) opens exactly as before. Instead of clicking, they right-click the same button, or focus it and press the context-menu key or Shift+F10, and a standard Windows menu opens on the button with the saved workflows and their management actions. The menu only opens while no capture or recording session is running, whatever capture mode the last session used, and the host application added no code of its own to make it work.

**Why this priority**: every other part of this change hangs off this menu, and the existing left-click path must not regress. Card check C07.01.

**Independent Test**: with the test host window showing the toolbar button attached to the shared workflow screenshot service, left-click opens the initialize window; right-click, the context-menu key and Shift+F10 each open the menu; with a capture or recording session active the menu does not open in either mode.

**Acceptance Scenarios**:

1. **Given** the toolbar button is attached to the shared workflow screenshot service and no session is active, **When** the operator left-clicks it, **Then** the capture initialize window opens as before and the button keeps its existing automation identifier `WorkflowScreenshotButton`.
2. **Given** the toolbar button has keyboard focus and no session is active, **When** the operator presses the context-menu key or Shift+F10, **Then** the context menu opens on the button, with no context-menu code supplied by the host window.
3. **Given** a workflow exists in the output folder and no session is active, **When** the operator right-clicks the toolbar button, **Then** the same context menu opens anchored at the button.
4. **Given** a screenshot capture session is active, **When** the operator right-clicks the button or presses the context-menu key or Shift+F10, **Then** the menu does not open and no management command can be reached.
5. **Given** a video recording session is active, **When** the same actions are tried, **Then** the menu does not open.
6. **Given** no session is active and the last session was a video recording (or a screenshot capture), **When** the context menu is opened, **Then** it opens and lists the workflows.

### User Story 2 - The menu lists saved workflows and their management commands, with the right restrictions per mode (Priority: P1)

Opening the menu shows an `Existing workflows` submenu and, separately, a `Manage workflows…` command. Under `Existing workflows` every workflow folder found in the output folder (the folder the library writes workflow folders into, `docs/Tutorial Screenshots` by default) appears once, sorted by workflow name, and each workflow opens its own submenu listing `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Open folder`, in that order. A video workflow shows `Resume capture`, `Open review` and `Edit steps…` disabled, because those work on screenshot workflows only, while its other four commands stay enabled. `Manage workflows…` is present while idle and leads to the workflow management window, which the following card builds; this card records the entry point and the contract that window consumes.

**Why this priority**: the list is the map people act through, and a wrong restriction would invite a person to run an action the service refuses. Card check C07.02.

**Independent Test**: open the menu against an output folder holding a video workflow and two screenshot workflows; confirm the sorted nested entries, the seven commands in order under each workflow, the disabled items for the video workflow, and the separate `Manage workflows…` command.

**Acceptance Scenarios**:

1. **Given** three workflows named "Receive material", "Add container" and "Print Single Rack Label" in the output folder, **When** the menu opens, **Then** `Existing workflows` lists exactly those three sorted by name and each opens its own submenu.
2. **Given** the submenu of a screenshot workflow, **When** it opens, **Then** it lists `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Open folder`, all enabled, in that order.
3. **Given** the submenu of a video workflow, **When** it opens, **Then** `Resume capture`, `Open review` and `Edit steps…` are disabled and `Rename…`, `Edit details…`, `Delete…` and `Open folder` are enabled.
4. **Given** the menu is open while idle, **When** `Manage workflows…` is chosen, **Then** the shared workflow screenshot service's management entry point is called once, and the `04-manager` result records that entry point and the contract the management window must honour.
5. **Given** a capture or recording session is active, **When** the menu is requested, **Then** it does not open and none of these commands can be reached.

### User Story 3 - Each command runs through the shared service, and folders that cannot be used are explained (Priority: P1)

Choosing a command passes the workflow's stable name (the workflow name the list was built from) to the shared workflow screenshot service (the library service the toolbar button, the initialize window and the review window already use) through one management command layer that the workflow management window will reuse. `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…` and `Delete…` run the matching shared service operation, collecting only the input that operation needs, and `Delete…` runs only after a confirmation naming the exact workflow and folder. `Open folder` opens File Explorer only after the service has verified at that moment that the folder is an owned workflow folder inside the resolved output folder. When there are no workflows, or the output folder or a workflow folder cannot be used, the menu says so in plain words instead of offering commands that cannot work; a refused command leaves the workflow exactly as it was and shows the service's message.

**Why this priority**: commands that act on the wrong folder or fail silently could lose a person's work. Card check C07.03.

**Independent Test**: against a temporary output folder holding synthetic workflows, drive each command through the shared command layer and the live menu; confirm each calls the matching shared service operation with the workflow name, that `Open folder` opens Explorer only after a successful verification and refuses a removed or unowned folder, that a video workflow's screenshot-only commands never dispatch, and that an empty output folder and an unreadable workflow folder are explained.

**Acceptance Scenarios**:

1. **Given** a saved screenshot workflow "Print Single Rack Label", **When** `Resume capture` is chosen, **Then** the shared service's `ResumeWorkflowAsync` is called once with that workflow name and the session state follows the result.
2. **Given** a saved screenshot workflow, **When** `Open review` is chosen, **Then** the shared service's `OpenReviewAsync` is called once with that workflow name.
3. **Given** a workflow, **When** `Rename…`, `Edit steps…` or `Edit details…` is chosen and the operator supplies the change, **Then** the matching shared service operation (`RenameWorkflowAsync`, `ListWorkflowStepsAsync` with `EditWorkflowStepsAsync`, `EditWorkflowDetailsAsync`) runs for that workflow with the supplied values.
4. **Given** the workflow folder exists and is an owned workflow folder inside the resolved output root, **When** `Open folder` is chosen, **Then** File Explorer opens at that folder.
5. **Given** the workflow folder was removed, or is not an owned folder inside the resolved output root, **When** `Open folder` is chosen, **Then** File Explorer does not open and the reason is shown.
6. **Given** a video workflow, **When** its submenu is inspected, **Then** `Resume capture`, `Open review` and `Edit steps…` cannot be activated, and a direct attempt to dispatch them calls no shared service operation and returns a refusal.
7. **Given** `Delete…` is chosen, **When** the confirmation appears, **Then** it shows the exact workflow name and full folder path the operator saw, Cancel is the default button so Escape cannot delete, and cancelling changes nothing; **When** the operator confirms, **Then** the shared service's `DeleteWorkflowAsync` runs with that confirmed request naming the workflow and folder.
8. **Given** the output folder holds no workflows, **When** the menu opens, **Then** `Existing workflows` shows an explanatory disabled entry saying there are no workflows and no workflow entries are listed.
9. **Given** the output folder cannot be resolved, or a workflow folder has no readable manifest or discovery diagnostics, **When** the menu opens, **Then** the service's diagnostic text explains the problem and every command that cannot run is disabled.
10. **Given** a command is refused (for example busy, damaged run, target missing, invalid name, active session), **When** it returns, **Then** the workflow's folder and files are unchanged and the message shows the service's reason.

### User Story 4 - The menu is fully usable from the keyboard, and a session that starts mid-menu blocks the action (Priority: P1)

A keyboard user reaches the toolbar button, opens the menu, moves through the submenus with the arrow keys, activates a command with Enter and leaves with Escape, landing back on the toolbar button. Every item reads clearly to a screen reader and names the workflow it applies to. If a capture or recording session starts between the menu opening and the operator choosing a command, the command does not run: the control rechecks the service's active-session interlock immediately before it dispatches and reports that management is unavailable while a session is active. After any command or dialog finishes, keyboard focus returns to the toolbar button.

**Why this priority**: keyboard access and the interlock recheck are the safety net for the destructive commands. Card check C07.04.

**Independent Test**: with the test host window, drive the menu by keyboard only (Tab to the button, context-menu key, right arrow into a workflow submenu, down arrow, Enter, Escape) and confirm readable automation names naming the workflow, focus returning to the button, and the refusal when a session is active.

**Acceptance Scenarios**:

1. **Given** the toolbar button has keyboard focus and the menu is open, **When** the operator presses the right arrow key to enter a workflow submenu, moves with the down arrow key and presses Enter, **Then** the focused command runs.
2. **Given** a workflow submenu is open, **When** the operator presses Escape, **Then** the submenu closes and focus returns to its entry in the parent menu; **When** Escape is pressed again, **Then** the menu closes and focus is on the toolbar button.
3. **Given** any menu item, **When** assistive technology reads it, **Then** its automation name states what the command does and, for a per-workflow command, the workflow it applies to (for example "Resume capture, Print Single Rack Label").
4. **Given** the menu was opened while idle, **When** a capture or recording session starts before a command is chosen, **Then** the command is not dispatched, no shared service operation runs, and the result explains that management is unavailable while a session is active.
5. **Given** a dialog opened from the menu is cancelled or finishes, **When** it closes, **Then** keyboard focus returns to the toolbar button.

### User Story 5 - The behaviour is pinned by tests and evidenced by live inspection of both views (Priority: P2)

The menu projection, mode restrictions, folder verification, interlock recheck and automation names are pinned by focused automated tests that run without a live window, and the live test host window is inspected with the WinApp tools (or a recorded blocker with a verifiable fallback, as the project MCP playbook allows) and compared with the `03-toolbar-menu` guide and its picture at normal and narrow widths. The `04-manager` guide and picture are recorded as the distinct contract for the management window and its shared command layer, because that window belongs to the following card. Each of C07.01 to C07.04 sits on its own numbered task line with its own evidence result in the card run file, all five MCP dispositions are recorded beside the feature tasks, and the local CI gate passes with zero warnings and zero errors.

**Why this priority**: the card carries a native visual check, and every claimed result must be traceable to a real test or a real inspection.

**Independent Test**: run the new tests and the full Workflow Screenshots suites, run the local CI gate, and inspect the test host with WinApp; confirm the card run file records distinct results for `03-toolbar-menu` and `04-manager` and the MCP record lists all five servers.

**Acceptance Scenarios**:

1. **Given** the automated test suites, **When** the new menu tests run, **Then** they cover sorted workflow entries, the seven commands in order, video mode restrictions, empty and unavailable folder explanations, the verified-folder rule for `Open folder`, the interlock recheck before dispatch, the `Delete…` confirmation identity and the automation names.
2. **Given** the built test host, **When** the toolbar button is exercised with WinApp at normal and narrow window widths, **Then** the observed menu, keyboard and focus behaviour is compared with the `03-toolbar-menu` guide and recorded under that view identifier.
3. **Given** the `04-manager` guide and picture, **When** this card's evidence is written, **Then** the result for that view is the contract for the management window (entry point, shared command layer, workflow identity, mode restrictions, error display) and is distinct from the observed `03-toolbar-menu` result.
4. **Given** `MTM_DeepSeek/tasks/C07.md`, **When** the card is left, **Then** each of C07.01 to C07.04 has exactly one numbered task line and one evidence result, and each checkbox is ticked only after its test or inspection passed.
5. **Given** `pwsh -NoProfile -File eng/verify-ci.ps1`, **When** it runs locally, **Then** local CI passes with zero warnings and zero errors and all suites green (Factory Wayfinding 89, Workflow Screenshots 335 or more, WinUI facade 2 or more).

## Edge Cases

- The output folder resolves but holds no workflows: `Existing workflows` explains there are none; `Manage workflows…` stays available.
- The repository root or output folder cannot be resolved: the menu shows the service's diagnostic text and no workflow entries.
- A workflow folder has no readable manifest, or the workflow list reports diagnostics for it: the entry is shown with the diagnostic, and the commands that need a readable manifest are disabled.
- A video workflow: `Resume capture`, `Open review` and `Edit steps…` are disabled; `Rename…`, `Edit details…`, `Delete…` and `Open folder` stay enabled.
- A workflow is renamed or deleted after the menu opened and before a command runs: the command fails with the service's error (`TargetMissing`, `UnownedTarget`, `ManifestMissing`) and nothing is opened or changed.
- A capture or recording session starts after the menu opens: the recheck before dispatch refuses the command without calling the service.
- Another management action holds the output folder lock (`Busy`): the command returns the service's busy message and the workflow is unchanged.
- A screenshot workflow with a damaged run: `Resume capture` is offered and the service refuses it with `ResumeDamaged`; the message explains that Edit steps is the repair.
- A session starts while the Delete confirmation is open: the confirmation is refused by the service with `SessionActive` and nothing is deleted.
- Two workflows whose names differ only by letter case: both entries appear, each entry acts on the exact workflow name it was built from.
- A long workflow list: the submenu scrolls, and the workflow entries stay in the order the service returns (sorted by name).
- The toolbar control has no service attached: left-click does nothing and the menu is not offered.
- The workflow folder is replaced by a linked folder or moved outside the output root: `Open folder` verification fails, Explorer does not open, and the reason is shown.
- A dialog opened from the menu is cancelled: nothing changes, and focus returns to the toolbar button.

## Requirements › Functional Requirements

- **FR-001** (C07.01): Left-clicking the toolbar button MUST still open the workflow capture initialize window, and the button MUST keep its existing automation identifier `WorkflowScreenshotButton` and its capturing indicator dot.
- **FR-002** (C07.01): The toolbar button MUST offer a standard WinUI context menu (`MenuFlyout`) that opens on right-click, on the context-menu key and on Shift+F10 while the button has keyboard focus, with no context-menu code added to the host application.
- **FR-003** (C07.01): The context menu MUST be available only while no capture or recording session is active, in both Screenshot and Video mode; while a session is active the menu MUST NOT open and no management command may be dispatched from it.
- **FR-004** (C07.02): The menu MUST contain an `Existing workflows` submenu, a separate `Manage workflows…` command, and, under `Existing workflows`, exactly one entry per workflow in the output folder sorted by workflow name, each a submenu whose commands are, in order, `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…` and `Open folder`.
- **FR-005** (C07.02): For a video workflow `Resume capture`, `Open review` and `Edit steps…` MUST be disabled while `Rename…`, `Edit details…`, `Delete…` and `Open folder` stay enabled; for a screenshot workflow all seven commands MUST be enabled.
- **FR-006** (C07.02): `Manage workflows…` MUST be enabled while idle and MUST call the shared service's management entry point once; the management window itself is owned by the following card, so this card's `04-manager` result MUST record the entry point and the contract that window consumes, and the command MUST NOT fail silently while the window does not exist yet.
- **FR-007** (C07.03): Each command MUST act on the workflow the menu was opened for, identified by the workflow name, and MUST call the shared service (`IService_WorkflowScreenshotService`) through one shared management command layer that the management window can reuse: `Resume capture` calls `ResumeWorkflowAsync`, `Open review` calls `OpenReviewAsync`, `Rename…` calls `RenameWorkflowAsync`, `Edit steps…` uses `ListWorkflowStepsAsync` and `EditWorkflowStepsAsync`, `Edit details…` calls `EditWorkflowDetailsAsync`, and `Delete…` calls `DeleteWorkflowAsync` with the confirmed request.
- **FR-008** (C07.03): `Open folder` MUST open File Explorer only for a folder verified at dispatch time as an existing owned workflow folder inside the resolved output root; when the verification fails, Explorer MUST NOT open and the reason MUST be reported.
- **FR-009** (C07.03): An empty output folder MUST be explained by a disabled entry under `Existing workflows`, and an unavailable output folder or an unreadable workflow folder MUST be explained with the service's diagnostic text, with every command that cannot run disabled.
- **FR-010** (C07.03): A refused command MUST leave the workflow's folder and files unchanged and MUST show the service's error code or message (for example `VideoResumeUnsupported`, `VideoReviewUnsupported`, `ResumeDamaged`, `TargetMissing`, `Busy`, `InvalidName`, `SessionActive`); after a command that changes the workflow list (resume, rename, delete, edit details) the next open of the menu MUST show the updated list.
- **FR-011** (C07.03): `Delete…` MUST require an explicit confirmation that shows the exact workflow name and full folder path the operator saw, with Cancel as the default button so Escape cannot delete; a cancelled confirmation MUST change nothing, and a confirmed one MUST pass the confirmed workflow and folder request to `DeleteWorkflowAsync`.
- **FR-012** (C07.04): Every menu item, including the `Existing workflows` header, each workflow entry and each of its seven commands, MUST expose a readable automation name that states what it does and, for per-workflow commands, names the workflow it applies to.
- **FR-013** (C07.04): Arrow keys MUST move through the menu and into submenus, Enter MUST activate the focused command, Escape MUST close the current submenu and then the menu and return focus to the toolbar button, and focus MUST return to the toolbar button when a dialog opened from the menu closes.
- **FR-014** (C07.04): Immediately before dispatching any command, the control MUST recheck the service's active-session interlock; if a session became active after the menu opened, the command MUST NOT run, no shared service operation may be called, and the result MUST explain that management is unavailable while a session is active.
- **FR-015**: Focused automated tests in the Workflow Screenshots test projects MUST pin the menu projection and the shared command layer: sorted workflow entries, the seven commands and their order, video mode restrictions, empty and unavailable folder explanations, the verified-folder rule for `Open folder`, the `Delete…` confirmation identity, the interlock recheck before dispatch and the automation names, without needing a live window.
- **FR-016**: Live Windows verification of the test host with the WinApp tools (or a recorded blocker with a verifiable fallback per `MTM_DeepSeek/MCP.md`) MUST record distinct results for the view identifiers `03-toolbar-menu` and `04-manager` in `MTM_DeepSeek/.run/C07.json`, all five MCP dispositions in `specs/016-toolbar-flyout/mtm-mcp.json`, one distinct T-numbered task line per check `C07.01` to `C07.04`, and the local CI gate `pwsh -NoProfile -File eng/verify-ci.ps1` passing with zero warnings and zero errors.
- **FR-017**: Existing capture, initialize, review, resume, rename, delete, edit steps, edit details and video behaviour and their tests MUST keep passing, no new package may be added, the workflow management window and its dialogs belong to the following card, and no commit or push may be made.

## Key Entities

- **Workflow entry** *(existing)*: the summary of one workflow folder found in the output folder, with its name, folder path, capture mode (Screenshots or Video), completion, step count, last activity and diagnostics. The menu lists one entry per workflow, sorted by name.
- **Workflow list result** *(existing)*: the sorted workflows plus the diagnostics for a missing root, skipped linked folders and malformed data that the menu repeats in plain words.
- **Shared workflow screenshot service** *(existing)*: `IService_WorkflowScreenshotService`, the single service behind the toolbar button, the initialize window and the review window; the menu commands call its management operations.
- **Management command layer** (new): the single place that takes a workflow's stable name and a command, rechecks the session interlock, calls the matching shared service operation and reports the result; the toolbar menu and the workflow management window both use it.
- **Workflow screenshots toolbar button** *(existing)*: the title bar control that hosts the button; left-click opens the initialize window and the context menu opens on right-click, the context-menu key and Shift+F10 while idle.
- **Workflow management window** (owned by the following card): the window the `04-manager` guide describes; this card records the contract it consumes rather than the window itself.

## Success Criteria › Measurable Outcomes

- **SC-001**: Left-click still opens the initialize window and the button's automation identifier `WorkflowScreenshotButton` is unchanged in 100 % of runs.
- **SC-002**: Right-click, the context-menu key and Shift+F10 each open the menu on an idle button, and with an active session 0 attempts open the menu in either mode.
- **SC-003**: With N workflows in the output folder, `Existing workflows` lists exactly N entries sorted by name, and each workflow submenu lists the seven commands in the required order.
- **SC-004**: A video workflow shows exactly 3 of its 7 commands disabled (`Resume capture`, `Open review`, `Edit steps…`) and a screenshot workflow shows 0 disabled.
- **SC-005**: Every dispatch calls the matching shared service operation once with the workflow name the menu was opened for, and 0 dispatches occur while a session is active.
- **SC-006**: `Open folder` opens Explorer in 1 of 1 attempts for a verified folder and in 0 of 1 attempts for a removed or unowned folder.
- **SC-007**: An empty output folder and an unavailable output folder or workflow folder each show an explanatory message, with 0 unworkable commands enabled.
- **SC-008**: The `Delete…` confirmation shows the exact workflow name and full folder path, cancels without any change, and a confirmed delete calls the shared service once.
- **SC-009**: Every per-workflow command exposes an automation name that contains the workflow name, and Escape returns focus to the toolbar button in 1 of 1 attempts.
- **SC-010**: A session that starts after the menu opens results in 0 shared service calls for the chosen command.
- **SC-011**: All automated suites pass (Factory Wayfinding 89, Workflow Screenshots 335 or more, WinUI facade 2 or more) and `pwsh -NoProfile -File eng/verify-ci.ps1` passes locally with zero warnings and zero errors.
- **SC-012**: The card evidence records one distinct result per check C07.01 to C07.04, distinct results for the views `03-toolbar-menu` and `04-manager`, and all five MCP dispositions in `specs/016-toolbar-flyout/mtm-mcp.json`.

## Non-goals

- Building the workflow management window or its internal-window registration and rich editing states described by the `04-manager`, `05-steps`, `09-rename`, `10-details` and `11-delete` guides; that is the following card. This card records the entry point and the contract.
- Changing any Core workflow operation (resume, rename, delete, edit steps, edit details, review) or any of their error codes.
- Changing the initialize window, the review window, the capture pipeline, video recording, hotkeys or settings.
- Re-adding the removed `AutoActiveDot` or any auto-detected workflow state.
- New dependencies or packages; hosted CI or a `.github/workflows/ci.yml` file; committing or pushing the card's work.
- Other cards or unrelated refactoring.

## Rules for this change

- No new package; use the existing stack (.NET 10, Windows App SDK 2.7.0, x64 only).
- Follow the constitution: Views bind with `x:Bind`, state and commands live in a ViewModel or the shared command layer, views are DPI-independent with theme resources, and every interactive surface carries automation properties.
- Core stays platform-neutral: no WinUI or windowing types in `*.Core`; new UI and windowing types stay in the WinUI library project and register through the existing `AddWorkflowScreenshots` extension.
- The toolbar control attaches the service through its existing `Service` property with no host code change; the single management command layer is the only place the menu dispatches through.
- One distinct Spec Kit task per check `C07.01`, `C07.02`, `C07.03` and `C07.04`, each check ID on its own task line; each card checkbox is ticked only after its test or inspection passes.
- Never open Explorer for an unverified folder; never delete without a confirmation naming the exact workflow and folder; synthetic workflows only in evidence.
- English only for output, comments and commit-ready text.
- Local verification only through `eng/verify-ci.ps1`; never trigger GitHub Actions, never create `.github/workflows/ci.yml`; do not commit or push without John saying so.
- Keep the narrative `Workflow_Screenshots_Spec.md` and the module docs in sync where this change makes a statement stale; keep every stored schema version unchanged.

## Verification plan

1. Write failing reproduction tests first: a test that asks the toolbar button's menu projection for an output folder with synthetic workflows and asserts sorted entries, the seven commands in order and the video restrictions (fails today because no menu projection or command layer exists), and a test that dispatches a command while a session is active and asserts no service call (fails today for the same reason).
2. Add the smallest control and shared management command layer that turns both reproductions green: a standard context flyout on the existing button, a projection built from `ListWorkflows` each time the menu opens, commands routed through the shared layer with the interlock recheck before dispatch.
3. Add the regression tests for C07.01 to C07.04: left-click unchanged, idle-only in both modes, menu structure and order, video restrictions, empty and unavailable explanations, verified `Open folder`, `Delete…` confirmation identity, automation names, keyboard and focus contract and the interlock recheck.
4. Build the test host, launch it with synthetic workflows under a temporary output root, and inspect the menu with WinApp: right-click, context-menu key and Shift+F10, keyboard traversal, Enter, Escape and focus restoration; compare with the `03-toolbar-menu` guide and picture at normal and narrow widths.
5. Write the distinct `04-manager` contract result (entry point, shared command layer, workflow identity, mode restrictions, error display) without claiming a live management window.
6. Run the focused tests, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` suite and the WinUI facade tests.
7. Run `pwsh -NoProfile -File eng/verify-ci.ps1` and record its output.
8. Record one T-numbered task per check, tick each card checkbox only after its test or inspection passes, write the results and both view results into `MTM_DeepSeek/.run/C07.json`, record all five MCP dispositions in `specs/016-toolbar-flyout/mtm-mcp.json`, then run `flow.py finish`, `flow.py status` and `flow.py next` and confirm no blocked state.

## Assumptions

- "Idle-only in both modes" means the context menu opens only while no capture or recording session is active, and it is available for both Screenshots and Video workflows when idle; while a session is active the menu does not open at all.
- "Without host glue" means the button's standard WinUI context flyout provides right-click, the context-menu key and Shift+F10; the test host and any host need no new code because they already attach the service to the button's existing `Service` property.
- The workflow management window and the rename, edit steps, edit details and delete surfaces described by the `04-manager`, `05-steps`, `09-rename`, `10-details` and `11-delete` guides belong to the following card. On this card, `Manage workflows…` connects to the shared service's management entry point, the `04-manager` view entry is the contract for that window, and `Rename…`, `Edit steps…`, `Edit details…` and `Delete…` collect only the input the shared service operation needs and show the service's result.
- Until the management window exists, choosing `Manage workflows…` reports that workflow management is not available yet instead of failing silently.
- "Screenshot-only commands" are `Resume capture`, `Open review` and `Edit steps…`: video workflows have no steps, the service refuses video review with `VideoReviewUnsupported` and video resume with `VideoResumeUnsupported`, while rename, edit details, delete and open folder work for both modes.
- "Verified folder" means the folder is re-derived from the shared service's workflow list at dispatch time, exists on disk, and is an owned workflow folder inside the resolved output root; the initialize view model already opens Explorer after a folder existence check, and this card uses the same Explorer pattern only after the verification.
- The menu is built fresh from the service each time it opens, and the workflow name from that list is the stable identity passed to every command.
- The list order is the order the shared service returns, which is already sorted by workflow name.
- `AutoActiveDot` was already removed by an earlier change (spec 003); the control keeps its `RecordingDot` capturing indicator unchanged.
- Per-workflow automation names combine the command text and the workflow name, for example `Resume capture, Print Single Rack Label`.
- Automated tests for the projection and command layer live in the Workflow Screenshots test project that fits the types (the WinUI facade tests for WinUI-dependent parts, the Core tests for platform-neutral parts), using synthetic workflows under an owned temporary root.
- The card checkboxes in `MTM_DeepSeek/tasks/C07.md` are ticked only after their test or inspection passes, and the local CI runs only through `eng/verify-ci.ps1`.

## Exact values to keep

- Card ID `C07`; card check IDs `C07.01`, `C07.02`, `C07.03`, `C07.04`
- Feature directory `specs/016-toolbar-flyout`; task file `MTM_DeepSeek/tasks/C07.md`; evidence file `MTM_DeepSeek/.run/C07.json`; MCP record `specs/016-toolbar-flyout/mtm-mcp.json`
- UI view IDs `03-toolbar-menu`, `04-manager`; UI guides `MTM_DeepSeek/ui/03-toolbar-menu.md`, `MTM_DeepSeek/ui/03-toolbar-menu.png`, `MTM_DeepSeek/ui/04-manager.md`, `MTM_DeepSeek/ui/04-manager.png`
- Toolbar control `WorkflowScreenshotTitleBarButton`; button `CaptureButton`; automation identifier `WorkflowScreenshotButton`; capturing indicator `RecordingDot`
- Menu labels: `Existing workflows`, `Manage workflows…`, `Resume capture`, `Open review`, `Rename…`, `Edit steps…`, `Edit details…`, `Delete…`, `Open folder`
- Shared service `IService_WorkflowScreenshotService` with `ListWorkflows`, `ResumeWorkflowAsync`, `OpenReviewAsync`, `RenameWorkflowAsync`, `ListWorkflowStepsAsync`, `EditWorkflowStepsAsync`, `EditWorkflowDetailsAsync`, `DeleteWorkflowAsync`
- Error codes `InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestMissing`, `ManifestUnreadable`, `VideoResumeUnsupported`, `VideoReviewUnsupported`, `ResumeDamaged`, `ResumeConflict`, `ResumeFailed`, `TargetMissing`, `ConfirmationRequired`, `ConfirmationMismatch`, `StepEditFailed`, `SaveFailed`, `OperationFailed`
- MCP server keys `serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`
- Verification gate command `pwsh -NoProfile -File eng/verify-ci.ps1`
- Baseline suite counts Factory Wayfinding 89, Workflow Screenshots 335, WinUI facade 2; target framework `.NET 10`; Windows App SDK `2.7.0`; platform `x64`
