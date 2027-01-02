# MTM_WinUI3_Library

Reusable WinUI 3 libraries shared across MTM desktop applications.

## Projects

| Project | Purpose |
| --- | --- |
| `MTM_WinUI3_Library.Workflow_Screenshots` | WinUI 3 library: top-bar button, initialize window, global hotkeys, automatic and explicit capture, and an embeddable settings page. |
| `MTM_WinUI3_Library.Workflow_Screenshots.Core` | Platform-neutral core: workflow naming, repo root resolution, settings store, session manifest, image diff, annotation spec and SkiaSharp renderer. |
| `MTM_WinUI3_Library.Workflow_Screenshots.Cli` | Command-line annotation renderer (`workflow-shots render`). |
| `MTM_WinUI3_Library.Workflow_Screenshots.Tests` | xUnit + FluentAssertions unit tests for the platform-neutral Core, CLI and workflow behavior. |
| `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` | Windows-targeted xUnit + FluentAssertions facade tests for the WinUI 3 library service. |
| `MTM_WinUI3_Library.Factory_Wayfinding.Core` | Preview: offline map models, validation/store, search ranking, single-floor routing and calibration. |
| `MTM_WinUI3_Library.Factory_Wayfinding` | Preview: WinUI 3 `FactoryMapControl` and `FactoryWayfindingPage` with local Mapsui layers, search, details, routing, back stack and `AddFactoryWayfinding` DI registration; positioning providers and map editor are not implemented yet. |
| `MTM_WinUI3_Library.Factory_Wayfinding.Cli` | `factory-map` map validation, search, route inspection, CSV draft import and benchmark. |
| `MTM_WinUI3_Library.Factory_Wayfinding.Tests` | xUnit tests for the Factory Wayfinding Core and CLI (xUnit `Assert`). |
| `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` | Windows-targeted xUnit tests for the `AddFactoryWayfinding` options contract, lifetimes and map source precedence (xUnit `Assert`). |

## Requirements

- Workflow Screenshots: Windows 10 1809 or later (x64)
- Factory Wayfinding (preview): declared minimum Windows 10 build 19041 (x64), from the `Mapsui.WinUI` 5.2.0 package target; runtime verified only on Windows 11 build 26200
- .NET 10 SDK and Windows App SDK 2.7.0
- Repository root auto-detected by walking up to `.git`, or set in settings / `MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT`

## Factory Wayfinding (preview)

Preview status: the offline Core engine, CLI, tests and read-only WinUI map control/page (Milestone
2.1) are implemented. Manual/QR/GPS/BLE positioning providers, the map editor, signed MSIX
installation, hardware tests and Windows 10 build 19041 runtime tests are not implemented or were
not run in this milestone. No employee data, radio calls, remote map content or real floor imports
are used.

Tested commands:

```powershell
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -p:Platform=x64
dotnet build MTM_WinUI3_Library.Factory_Wayfinding/MTM_WinUI3_Library.Factory_Wayfinding.csproj -p:Platform=x64
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- validate maps/demo/map.json F1 dock rack
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- search maps/demo/map.json "Rack A-12" --from d
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- walk maps/demo/map.json a12
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- benchmark
```

Import appends rack, press or equipment rows to a new draft beside the plan and refuses existing output:

```powershell
New-Item -ItemType Directory -Force scratch\demo | Out-Null
Copy-Item maps\demo\map.json,maps\demo\floor.svg,maps\demo\import.csv scratch\demo\
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- import scratch\demo\map.json scratch\demo\import.csv scratch\demo\draft.json
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- validate scratch\demo\draft.json
```

Key APIs: `Service_FactoryMapStore` (`LoadAsync`, `Validate`, `SaveAsync` with atomic replace and
`map.previous.json` backup), `Service_AssetSearch.Search` and `Service_Route.FindRoute` /
`FindRouteToAsset`. `FactoryMap.ReadDemo` reads the synthetic demo map for the DI snippet in
[`docs/MTM_Wayfinding_Starter/docs/Host.md`](docs/MTM_Wayfinding_Starter/docs/Host.md).

WinUI surfaces: `AddFactoryWayfinding(options => ...)` registers `FactoryWayfindingOptions`,
`IService_FactoryWayfindingMapProvider`, `ViewModel_FactoryWayfinding`, `FactoryWayfindingPage`
and `FactoryMapControl`. The map source follows one precedence, enforced at registration and
applied at every load: `ValidatedMap`, then `MapFilePath`, then a complete `SiteRoot` + `Site` pair. A source that loses
precedence is never read and never chooses the plan folder, `PlanDirectory` applies to a validated
map only, and a lone `SiteRoot` or `Site` is rejected at registration with a message naming the
missing half. Only a validated map also registers `FactoryMap`, `IAssetSearchService` and
`IRouteService`; the validated-map overload remains for demos.
`FactoryMapControl` renders separate in-memory layers for the local floor plan (sanitized SVG
rasterized locally, or PNG/JPEG), asset footprints, route, accuracy ring, origin, selection halo
and pins. The page provides search with debounce, result selection, details card, Show on map,
Take me there, route steps, status/live region, map zoom/fit, keyboard shortcuts (Ctrl+F, Down,
Enter, Escape) and a back stack that restores query, selection and result scroll. Hosts supply a
window-scoped page after `DispatcherQueue` and `XamlRoot` exist and pass starting points through
`ViewModel_FactoryWayfinding.SetPositionAsync(PositionSample)`; subscribe to `StartPointRequested`
to focus the host's check-in UI. There is no network or tile layer.

### Local wayfinding test window

Run the WinUI test harness (x64, local synthetic demo map only):

```powershell
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.TestHost/MTM_WinUI3_Library.Factory_Wayfinding.TestHost.csproj -p:Platform=x64
```

The harness hosts the production `FactoryWayfindingPage` over `maps/demo/map.json` and `floor.svg`
and adds simulated starting-point, edge-closure, reset and reload controls. It lets you search
assets, focus map pins, select manual checkpoints, simulated 5 m GPS, rejected 80 m GPS or a
simulated beacon, view turn-by-turn steps, click pins and test detours. Pass
`--map <path-or-directory>` to load another local validated map folder. All locations are simulated:
no radio calls or network access.

Milestone 2 projection verification samples local snapshot pixels for both the sanitized SVG plan
and a raster PNG plan across fit, zoom-in and zoom-out profiles, checking every asset pin, all four
floor corners and memory-only layers:

```powershell
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.TestHost/MTM_WinUI3_Library.Factory_Wayfinding.TestHost.csproj -p:Platform=x64 -- --verify --verify-output artifacts\wayfinding-m2-verification.log
```

Verified runtime and remaining gaps: the page, map layers, hit testing, zoom, search, details, back
stack and projection verification were exercised on Windows 11 build 26200 x64; Windows 10 build
19041 runtime, signed MSIX installation, GPS/BLE hardware tests and local CI execution
(eng/verify-ci.ps1) were not performed in that session.

## Host integration

1. Add a `ProjectReference` to `MTM_WinUI3_Library.Workflow_Screenshots.csproj`.
2. Register the services in your DI composition root:

   ```csharp
   using MTM_WinUI3_Library.Workflow_Screenshots.Infrastructure;

   services.AddWorkflowScreenshots(options => options.AppName = "My WinUI 3 App");
   ```

3. Place the top-bar button in your title bar markup:

   ```xml
   xmlns:wfs="using:MTM_WinUI3_Library.Workflow_Screenshots.Controls"

   <wfs:WorkflowScreenshotTitleBarButton x:Name="WorkflowScreenshotButton" />
   ```

4. Attach the service on the UI thread once the window content exists:

   ```csharp
   WorkflowScreenshotButton.Service = workflowScreenshotService;
   workflowScreenshotService.Attach(this);
   ```

   The service opens the initialize window from the button, registers the global hotkeys, observes
   the host window for UI changes, and updates the title-bar dot: a green dot shows when repo
   auto-detect is enabled and a configured workflow is triggered or a capture session is running;
   a red dot shows while a manual capture session is active with auto-detect off.

5. Add the settings page to your settings module (the Receiving app adds a tile to the Configuration
   hub that navigates to `View_WorkflowScreenshots_Settings`):

   ```csharp
   // Requires the page to be created through DI so its ViewModel is injected.
   var page = ActivatorUtilities.CreateInstance<View_WorkflowScreenshots_Settings>(serviceProvider);
   settingsFrame.Content = page;
   ```

   Add a header mapping in your settings window for `View_WorkflowScreenshots_Settings` if your
   settings shell looks up page headers by type name.

6. Optional: report workflow steps explicitly and auto-stop on completion:

   ```csharp
   _ = workflowScreenshotService.NotifyWorkflowStepAsync(
       "Receiving - Enter PO Number",
       isWorkflowComplete: false);
   ```

   Pass `isWorkflowComplete: true` on the final step. The call is a no-op while no capture session
   is active. Even while idle, the call is reported as a `hostCall` trigger signal for repo
   auto-detection. Hosts can report other auto-detection signals explicitly:

   ```csharp
   workflowScreenshotService.NotifyWorkflowTrigger(
       Enum_WorkflowScreenshotTriggerKind.PageNavigation,
       "ReceivingPage");
   ```

## Capture behaviour

- **Top-bar button / Start-Stop hotkey:** opens the initialize window. Enter a file-name-safe workflow
  name and select **Start Capture**. If the name already exists, use **Start new take** to keep the
  previous run and start the next free ` - Take N` folder, or **Start Over** to permanently delete
  that workflow's folder and restart at step 1.
- **Initial capture:** step 1 is taken shortly after the session starts (trigger `SessionStart`). The
  capture gate stays held through the initial delay so a fast first step cannot reorder evidence.
- **Automatic capture:** after a UI change settles (`AutoCaptureSettleDelayMs`, default 700 ms), the
  app window is captured and compared with the previous capture. It is saved only when the changed-pixel
  percentage meets `AutoCaptureMinimumChangePercent` (default 1.5%). Trigger `UiChange`.
- **Popups and interactive state changes:** UI Automation show, state, value, selection and invoke
  events also trigger auto-capture. Open ComboBox dropdowns, Flyouts, MenuFlyouts and context menus
  are composited into their owner window capture in screen position, so the saved frame shows the
  open surface in context. Checkbox, toggle button, ToggleSwitch, radio button, slider and selection
  changes bypass the normal changed-pixel threshold so small state changes are still captured.
- **Other app windows:** during a session every capturable top-level window owned by the host app is
  monitored, not just the main window. Dialogs and secondary windows (for example a print preview
  window) are captured individually when they appear or change, and each window is diffed against its
  own previous capture. Manual and workflow-step captures target the foreground app window (falling
  back to the host window). The library's own initialize and review windows are excluded.
  `windowTitle` in the manifest identifies the captured window.
- **Explicit step API:** `NotifyWorkflowStepAsync` captures after a short settle (trigger `WorkflowStep`).
  A final step (`isWorkflowComplete: true`) bypasses the change threshold, records `completion:
  "completed"` and `workflowCompletedAtUtc` only after the frame is saved, then stops. If that capture
  is unavailable or fails, the session stays open with **Retry final step** and **Finish incomplete**.
  Stopping manually without a completed final step records `completion: "incomplete"`.
- **Manual capture:** `Capture Now` hotkey (default `Ctrl+Shift+F9`) or the **Capture Now** button in the
  active initialize window captures immediately (trigger `Manual`).
- **Activity log:** every session writes `<Workflow>.activity.json` beside the manifest from session
  start through stop. It records all mouse actions and keyboard actions in the host application's
  windows (secondary windows and popups included), plus app events forwarded through
  `RecordAppLogEvent` and library lifecycle/capture events. Hosts forward their logger output to
  `RecordAppLogEvent`; the MTM Receiving host does this through `Service_LoggingUtility` and a
  Serilog sink.
- **Stop:** `Start / Stop` hotkey (default `Ctrl+Shift+F10`) or **Stop Capture** ends the session.
- **Session generations:** delayed work from an earlier session cannot save to or close a newer
  session; raw PNGs are written through temporary files and promoted atomically.
- Hotkey registration failures (for example another app owns the chord) are reported in the settings
  page status and in the initialize window.

## Output layout

Everything is written under the resolved repo root:

```text
docs/Tutorial Screenshots/{WorkflowName}/
  {WorkflowName}.json                 # manifest: workflow, app, timestamps, completion, steps
  {WorkflowName}.activity.json        # mouse/keyboard/app event timeline for the session
  {WorkflowName}.annotations.json     # agent-authored markup spec (written separately)
  {WorkflowName}.review.json          # review sidecar: choices, alt text, blocking issues
  raw/
    {WorkflowName}-001.png
    {WorkflowName}-002.png
    ...
  annotated/
    {WorkflowName}-001.png            # rendered by workflow-shots
    ...
```

The manifest records each step's number, file name, UTC timestamp, trigger
(`SessionStart`, `WorkflowStep`, `UiChange`, `Manual`), optional step name, and window title. It
also stores `completion` (`inProgress`, `completed`, `incomplete`) and keeps
`workflowCompletedAtUtc` separate from `endedAtUtc`. Opening a workflow for review is
observational: it never removes or moves raw files. Manifest-unlisted PNGs stay in `raw/` and are
shown after the recorded steps with a warning. Explicit recovery remains a separate operation.

## Repo auto-detection

The initialize window has an **Auto-detect workflow from this repo** toggle. The choice is
remembered per repository root in `settings.json`. When it is on, the library reads
`workflow-triggers.json` from the screenshots output folder (by default
`docs/Tutorial Screenshots/workflow-triggers.json`):

```json
{
  "schemaVersion": 1,
  "workflows": [
    {
      "name": "Receiving Guided",
      "triggers": [
        { "kind": "windowTitle", "value": "Receiving*" },
        { "kind": "pageNavigation", "value": "ReceivingPage" },
        { "kind": "hostCall", "value": "Receiving.Start" },
        { "kind": "uiChange" },
        { "kind": "hotkey" }
      ]
    }
  ]
}
```

- **Trigger kinds:** `windowTitle`, `pageNavigation`, `hostCall`, `uiChange`, and `hotkey`.
  `value` is an optional case-insensitive wildcard pattern (`*`, `?`); omit it to match any
  signal of that kind.
- **Signals:** window titles come from the host window; `pageNavigation` and `hostCall` come from
  `NotifyWorkflowTrigger(kind, value)` (and `NotifyWorkflowStepAsync` also raises `hostCall`);
  `uiChange` comes from the UI observer and input activity; `hotkey` comes from the Start / Stop
  hotkey.
- **Recent context:** the most recent `windowTitle`, `pageNavigation`, and `hostCall` signals are
  remembered, so opening the initialize window (or turning auto-detect on) after navigating or
  stepping through a workflow still proposes the matching workflow. The title-bar camera button
  shows a green dot when auto-detect is on for the current repo and a workflow is triggered or a
  capture session is running; tooltip and automation text name the triggered or captured workflow.
- **Suggest-only:** the detected workflow name is prefilled and the name field is read-only while
  auto-detection is active. Capture still starts only when you click **Start Capture**.
- **Existing workflows are skipped:** a configured workflow whose folder (or any `aliases` folder)
  already exists is never detected; the next matching available workflow is proposed instead.
  Optional `id` keeps an identity stable across display-name changes.
- **Why this name?:** a match explanation shows origin, signal value, exact or wildcard pattern,
  skipped occupied names and fallback reason. An occupied exact match offers **Start new take** (a
  fresh normalized ` - Take N` name) and a labeled wildcard alternative via **Use wildcard match**.
  A newer unrelated `pageNavigation` clears an older suggestion instead of leaving stale context.
- **Caching:** the trigger config is cached by root, output path and file modification stamp;
  `Refresh()` forces reload.
- **Fallback:** when no recent signal matches, the first configured workflow whose folder does not
  exist is proposed. When the repo has no `workflow-triggers.json`, the file is invalid, or every
  configured workflow already exists, the name field becomes editable for manual naming.

## Settings

The embedded settings page edits the per-user settings file
`%LOCALAPPDATA%\MTM_WinUI3_Library\Workflow_Screenshots\settings.json`:

| Setting | Default | Notes |
| --- | --- | --- |
| Capture Now hotkey | `Ctrl+Shift+F9` | Modifier combination + key |
| Start / Stop hotkey | `Ctrl+Shift+F10` | Must differ from Capture Now |
| Auto capture on UI change | on | Toggle |
| Auto capture settle delay | 700 ms | 100–5000 ms |
| Minimum screen change | 1.5 % | 0–100 % |
| Repository root override | blank | Blank uses env var / `.git` auto-detection |
| Output folder | `docs/Tutorial Screenshots` | Relative to repo root |
| Auto-detect workflow | per repo | Toggled in the initialize window; keyed by repo root |

Repository root resolution order:

1. Repository root override in settings (must exist)
2. `MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT` environment variable (must exist)
3. Walk up from the application folder to find `.git`
4. Walk up from the current working directory to find `.git`

## Annotation workflow

Raw captures are intentionally unmarked. After a workflow run:

1. Scaffold a starter spec:

   ```powershell
   dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.Cli -- scaffold-spec --workflow-dir "<repo>\docs\Tutorial Screenshots\<WorkflowName>"
   ```

2. Inspect each raw PNG and fill in `{WorkflowName}.annotations.json`.
3. Validate and render into `annotated/`:

   ```powershell
   dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.Cli -- validate --workflow-dir "<workflow dir>"
   dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.Cli -- render --workflow-dir "<workflow dir>"
   ```

`validate` and `render` share one preflight covering schema version, decoded bounds, unique leaf
output names, crop and annotation geometry, caption extents and zoom targets. Any zoom source or
destination that overlaps a redaction mask is rejected before output. `render` composes insets from
an opaque sanitized intermediate, applies a final solid-mask pass and stages the full batch before
promoting outputs, so a failed image leaves existing annotated files unchanged. Raw files are never
modified.

4. Review a run with **Open previous run** in the initialize window or by calling
   `Service_WorkflowScreenshotReview.Load(workflowDirectory)`. The review surface opens in annotated
   mode at fit or actual size, shows an empty state when an annotated image is absent, and requires
   Original to inspect raw pixels (labeled as possibly private). It records choices in
   `{WorkflowName}.review.json` keyed by raw source SHA-256, keeps identical-pixel frames on separate
   choices, recalculates checks live as you edit, and prompts to save/discard/keep editing when
   closing with unsaved changes. Selected frames without alt text and flagged frames block the
   review; missing completion, privacy notes, decisions, and annotation files are warnings, and a
   full-workflow claim stays blocked until completion evidence is recorded. Review never modifies
   raw files and does not run recovery cleanup.

See [`docs/annotation-spec.md`](docs/annotation-spec.md) for the full spec and an example, and
[`docs/examples/annotations.example.json`](docs/examples/annotations.example.json) for a ready-to-edit sample.

## Build and test

```powershell
dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -p:Platform=x64
dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -p:Platform=x64
```

## Spec-driven development

The repository runs GitHub Spec Kit (`specify` CLI, Copilot integration) with the SpecKit
Companion recording each run in `specs/<NNN>-<slug>/.spec-context.json`. The project constitution
lives in [`.specify/memory/constitution.md`](.specify/memory/constitution.md).

- **Core flow:** `/speckit.specify` → `/speckit.plan` → `/speckit.tasks` → `/speckit.implement`
  (plus `clarify`, `analyze`, `checklist`, `converge`). Commands exist as agents/prompts under
  `.github/agents` and `.github/prompts`, and as `/speckit-*` skill wrappers under
  `.github/skills` generated by [`tools/spec-kit/sync-command-skills.ps1`](tools/spec-kit/sync-command-skills.ps1).
- **Companion:** `specify.defaultWorkflow` is `speckit-companion`; hooks in `.specify/extensions.yml`
  and `.github/hooks/speckit.json` record progress without a model in the loop.
- **Extensions:** `assess`, `bug`, `git`, `github`, `agent-context`, `companion`, `verify`,
  `verify-tasks`, `review`, `security-review`, `tdd`, `cleanup`, `doctor`.
- **Presets:** `constitution-sync`, `vscode-ask-questions`, `spec-review-layout`,
  `explicit-task-dependencies`, `toc-navigation`.
- **Upstream patches:** `verify` (v1.0.3) and `review` (v1.0.1) are installed from locally adjusted
  archives because their published manifests name scripts with a file extension
  (`load-config.sh`, `detect-changed-files.sh`), which `specify` 1.4.3 and 1.5.1 reject. Only the script
  artifact names changed (`-bash` / `-pwsh`); file paths are untouched. Re-apply the same rename
  when a newer release still fails validation.

```powershell
pwsh -File tools\spec-kit\verify-setup.ps1            # read-only setup check, exits non-zero on drift
pwsh -File tools\spec-kit\sync-command-skills.ps1 -RemoveStale   # regenerate /speckit-* skill wrappers
```

## MCP servers

Workspace-root [`.mcp.json`](.mcp.json) uses the portable `mcpServers` form and is read directly by
VS Code and the Copilot CLI. It is hand-maintained, holds no secrets and no machine paths, and is
not generated; do not mirror it into `.vscode/mcp.json`, because registering a server in both files
starts it twice.

| Server | Purpose | Transport | Requires |
|--------|---------|-----------|----------|
| `serena` | Semantic code navigation and editing through LSP | stdio | `uv tool install serena-agent` (`serena` on `PATH`) |
| `microsoft-learn` | Microsoft, WinUI 3, Windows App SDK and .NET documentation | HTTP (`https://learn.microsoft.com/api/mcp`) | Network access |
| `context7` | Version-accurate third-party library documentation | stdio via `cmd /c npx -y @upstash/context7-mcp` | Node.js (`npx`) |
| `winapp` | Windows UI automation for WinUI 3, WPF, WinForms and Win32 apps | stdio via `cmd /c npx -y winapp-mcp` | Node.js (`npx`) |

`cmd /c` wraps `npx` because it is a `.cmd` shim on Windows. `serena` writes its repository config
to `.serena/` on first launch (`--project-from-cwd`). `sonarqube` (`sonar run mcp`) is configured
once in the user-level Copilot config (`~/.copilot/mcp-config.json`) and is intentionally not
repeated here. The first start of `context7` and `winapp` needs network access to download the npm
packages.
