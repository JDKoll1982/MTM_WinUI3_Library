---
name: mtm-library-attach
description: 'Attach MTM Workflow Screenshots or MTM Factory Wayfinding to a specified WinUI 3 host repository after asking placement and integration questions, then build and verify the host integration.'
---

# Attach an MTM WinUI library

Use this skill when asked to attach either current MTM library to a specified host repository:

- **Workflow Screenshots** (`MTM_WinUI3_Library.Workflow_Screenshots`)
- **Factory Wayfinding** (`MTM_WinUI3_Library.Factory_Wayfinding`)

Inspect the host repository before editing. Preserve unrelated changes and existing host
customizations; never overwrite a host companion skill or customize the library inside the host.
Do not commit, push, publish, release or merge without explicit authorization. Keep real
credentials, floor plans, employee data and location data out of the host and our evidence.

Read the current library sources and docs first:

- Workflow Screenshots: `README.md` Host integration, `MTM_WinUI3_Library.Workflow_Screenshots.csproj`,
  `Infrastructure/ServiceCollectionExtensions.cs`, `Services/IService_WorkflowScreenshotService.cs`,
  `Controls/WorkflowScreenshotTitleBarButton.xaml`, `Views/View_WorkflowScreenshots_Settings.xaml.cs`,
  `docs/annotation-spec.md` when annotation work is in scope, and the host companion skill.
- Factory Wayfinding: `docs/MTM_Wayfinding_Starter/docs/Host.md` (or the migrated guide directory),
  `MTM_WinUI3_Library.Factory_Wayfinding.csproj`, `ServiceCollectionExtensions.cs`, the Core/CLI
  projects and the relevant `mtm-wayfinding-*` skills.

If the library is already referenced, prefer `mtm-library-verify` or ask whether the user wants an
update instead of attaching it twice.

## Required questions before edits

Use the `ask_user` tool with a structured form. Ask one focused form per topic and combine
questions only when they share the same decision. **Do not assume** placement, host structure or
packaging. Every answer must be recorded in the final report. Ask at least:

1. **Target and library:** exact host repository path and branch; which library to attach
   (Workflow Screenshots / Factory Wayfinding / both); library checkout path and revision/version;
   whether to use a `ProjectReference` to the checkout or a package reference.
2. **Host wiring points:** host project `.csproj` path, solution file, target framework, x64
   confirmation, packaged or unpackaged mode, DI composition-root file/class, and main window type.
3. **Initializer UI placement:** where the initializer/capture/wayfinding trigger should live.
   Ask for the exact file and container (for example custom title bar, standard title bar area,
   navigation pane, command bar, menu, settings tile, dedicated page, or hotkey-only), and whether
   the host uses a custom title bar. Ask for the settings page placement and page header mapping if
   the host has a settings shell. Ask for any keyboard shortcut/automation expectations.
4. **Initializer lifecycle:** which window instance receives the trigger, when window content and
   `DispatcherQueue` exist, and whether the host creates windows per session or reuses one window.
5. **Workflow Screenshots specifics:** application name for the manifest; whether to wire
   `NotifyWorkflowStepAsync` / `NotifyWorkflowTrigger` and which host events/pages call them; whether
   to create `workflow-triggers.json` and which repo root/output folder it should use; whether to add
   the settings page; whether hotkey defaults are acceptable or need host settings.
6. **Factory Wayfinding specifics:** which local `maps/<site>/` folder and site name the host uses;
   whether to ship the synthetic demo map or an approved host map; read-only distribution path and
   separate writable draft path for an editor host; whether the host expects any future GPS, BLE,
   QR or camera features (which affects manifest capabilities and future providers); and whether the
   host minimum OS can be `10.0.19041.0` for the WinUI project. If the host is below 19041, ask
   before raising it; otherwise attach Core only or stop and report the incompatibility.
7. **Factory Wayfinding UI status:** explicitly tell the user that the current preview implements
   Core, CLI and DI registration only; `FactoryMapControl`, `FactoryWayfindingPage`,
   `FactoryMapEditorPage`, GPS/BLE/manual providers and sensor integration are not yet implemented.
   Ask where those entry points should eventually be placed and record the requested placement as a
   host integration note/TODO. Never paste references to controls, pages, providers or manifest
   capabilities that do not exist yet.
8. **Verification and scope:** whether build/tests may run, whether a host launch check is allowed
   (packaged and/or unpackaged), which existing tests or map fixtures to use, and whether only a
   plan/report is wanted instead of edits.

Reuse the existing `mtm-screenshot-publish` rule for host differences: put host-specific choices
in a companion skill or explicitly reported host notes, never in the shared library skill.

## Attach procedure

### Common

1. Inspect `git status`, the host solution, shared props, target frameworks and package versions.
   Capture a baseline build/test if safe. Note existing references so the library is not registered
   twice.
2. Add the reference in the host project file. Keep `x64` and the host's supported target
   framework intact; do not silently lower dependency constraints or change minimum OS. Mirror the
   library's existing package versions when the host also references
   `Microsoft.WindowsAppSDK` 2.7.0, `CommunityToolkit.Mvvm` 8.4.2,
   `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.9, `SkiaSharp` 3.119.4 or
   `Mapsui.WinUI` 5.2.0. Resolve only real restore issues; ask before adding a new package feed or
   changing a dependency version.
3. Make the smallest surgical host edit at the answered integration points. Keep unrelated files,
   formatting and customizations untouched.
4. Build the changed host project/solution for x64, run the relevant host tests and perform the
   allowed launch checks. Record warnings, skipped checks, failed cases and Windows-only gaps.

### Workflow Screenshots

1. Add a `ProjectReference` (or approved package reference) to
   `MTM_WinUI3_Library.Workflow_Screenshots.csproj`; add the CLI project only if the host needs the
   renderer command in its own build.
2. Register services in the resolved composition root:
   `services.AddWorkflowScreenshots(options => options.AppName = "<answered name>");`
   Keep the service singleton pattern; do not replace the library's registrations.
3. Add `xmlns:wfs="using:MTM_WinUI3_Library.Workflow_Screenshots.Controls"` and place
   `<wfs:WorkflowScreenshotTitleBarButton x:Name="WorkflowScreenshotButton" />` in the answered UI
   container. If the host's title bar cannot host a XAML control there, use the host surface the
   user selected and report the deviation; do not invent a fake button.
4. On the UI thread, once the host window content exists, resolve
   `IService_WorkflowScreenshotService`, assign `WorkflowScreenshotButton.Service = service`, and
   call `service.Attach(window)` exactly once for that window. Ensure this happens after
   `DispatcherQueue` and window content exist; never attach before content is set and never share
   one window's service state across unrelated windows.
5. If the user chose the settings page, resolve `View_WorkflowScreenshots_Settings` through DI
   (`ActivatorUtilities.CreateInstance<View_WorkflowScreenshots_Settings>(serviceProvider)` or the
   host's DI navigation factory). Add the settings route/tile/header mapping at the answered
   location; do not construct the page with `new` because it requires its ViewModel.
6. Wire optional host signals only when answered: call
   `NotifyWorkflowStepAsync("<step>", isWorkflowComplete: false)` at real step boundaries and pass
   `true` on the final step; call
   `NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind.PageNavigation, "<Page>")` or another
   supported trigger kind at the host event. If creating `workflow-triggers.json`, place it at the
   answered repo root/output location without real screenshots or private data.
7. Confirm repo-root/output behavior: `.git` walk-up, settings override, or
   `MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT`; default output is `docs/Tutorial Screenshots`; hotkeys
   default to `Ctrl+Shift+F9` (capture now) and `Ctrl+Shift+F10` (start/stop). Report conflicts and
   host overrides.

### Factory Wayfinding

1. Check the host minimum OS: the WinUI project targets `net10.0-windows10.0.22621.0` with minimum
   `10.0.19041.0` and requires x64. Attach the WinUI project only when this is acceptable; the Core
   project is `net10.0` and can be attached separately for non-UI use. State the declared minimum
   OS separately from Workflow Screenshots (which remains 17763 in this library).
2. Add the approved `ProjectReference`/package to
   `MTM_WinUI3_Library.Factory_Wayfinding.csproj` (or Core only). Optionally reference the CLI
   project only if the host needs `factory-map` tools. Do not add Mapsui tile/remote-map packages,
   network fallbacks or Wi-Fi APIs.
3. Arrange local map content at the answered path/package location. Copy `map.json` and its plan
   (`floor.svg`, PNG or JPEG) as `Content` into the host output/package, for example
   `maps/<site>/map.json` and `maps/<site>/floor.svg`. Never resolve the map from the process
   current directory. Validate the map before publishing it with `Service_FactoryMapStore.Validate`
   or `factory-map validate`; use the synthetic `maps/demo` fixture unless an approved local map is
   explicitly supplied. Keep a separate writable, access-controlled draft folder for an editor
   host; never write into the read-only distribution path.
4. Register the validated snapshot in the composition root:
   ```csharp
   using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "maps", "demo", "map.json"));
   FactoryMap demo = FactoryMap.ReadDemo(stream);
   services.AddFactoryWayfinding(demo);
   ```
   The current extension registers one read-only `FactoryMap` plus `IAssetSearchService` and
   `IRouteService` only. Production loading belongs on a worker with validation before publishing
   the immutable snapshot. Do not register employee/window state as a singleton.
5. Do not add a wayfinding page, map control, editor, provider or manifest capability that the
   installed library does not implement. If the user selected a future UI entry point, record it
   in the host integration note/TODO along with the requested location and leave host compilation
   clean. If a later library revision actually provides the controls, read its current API/docs and
   verify `DispatcherQueue`/`XamlRoot`-bound window-scoped creation, provider start/stop before
   scope disposal, and no cross-window position leakage.
6. For a packaged host, only after the related feature exists and the user confirms it will be
   used, merge supported `DeviceCapability` entries (`bluetooth`, and `location` only when GNSS is
   enabled) after ordinary capabilities in `Package.appxmanifest`, without duplicates. Add no
   internet/network-discovery capability; camera QR requires a separate device review. The library
   does not grant permissions. Unpackaged location still requires foreground access.
7. Verify local-only behaviour: run the host build/tests, resolve search/route from the registered
   map, run `factory-map validate`/`search`/`walk` on the shipped map if useful, and scan production
   sources for prohibited remote/radio APIs. Do not claim GPS, BLE, QR, editor, hardware or full UI
   verification that the current library does not support.

## Report

Return: questions and answers, changed paths, library revision and package versions, commands run
with outcomes, any failing cases, Windows-only or preview gaps, preserved host customizations, and
the next incomplete task. Never mark a hardware or packaged test as passed based on mocks or a
build alone.
