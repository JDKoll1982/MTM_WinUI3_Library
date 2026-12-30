---
name: mtm-library-verify
description: 'Verify an already attached MTM Workflow Screenshots or MTM Factory Wayfinding library in a specified WinUI 3 host repository, including initializer trigger placement and library-specific host requirements, without changing code unless asked.'
---

# Verify an attached MTM WinUI library

Use this skill to audit an existing attachment of **Workflow Screenshots** or **Factory Wayfinding**
in a specified host repository. Default to read-only: do not edit, commit, push or publish unless
the user explicitly requests fixes. Preserve unrelated changes and host customizations.

Read the current library host-integration docs first:

- Workflow Screenshots: `README.md` Host integration, `ServiceCollectionExtensions.cs`,
  `IService_WorkflowScreenshotService.cs`, `WorkflowScreenshotTitleBarButton.xaml(.cs)`,
  `View_WorkflowScreenshots_Settings`, and `docs/annotation-spec.md` if screenshot output is in
  scope.
- Factory Wayfinding: `docs/MTM_Wayfinding_Starter/docs/Host.md` (or migrated guide directory),
  `ServiceCollectionExtensions.cs`, the WinUI and Core project files, and the relevant
  `mtm-wayfinding-*` skills.

If the library is not referenced yet, report "not attached" and use `mtm-library-attach`; do not
treat a partial host setup as verified.

## Required questions before checking

Ask with `ask_user` and do not assume placement or packaging. Ask at least:

1. Exact host repository path and branch; which library is being verified (Workflow Screenshots /
   Factory Wayfinding / both); library checkout path or referenced package version/revision.
2. Host project/solution path, target framework, x64 configuration, packaged or unpackaged mode,
   and whether launching the host is permitted.
3. **Where is the initializer UI trigger/button expected to be, and where is it actually placed?**
   Request the exact file/container and whether a custom title bar, navigation pane, command bar,
   menu, settings tile, dedicated page or hotkey-only trigger is used. Ask which window receives
   the attachment and when window content/`DispatcherQueue` become available.
4. For Workflow Screenshots: whether the settings page and its header mapping are expected; which
   host events/pages should report workflow steps or triggers; whether a
   `workflow-triggers.json` exists and where; expected repo root/output folder/app name/hotkeys;
   whether staged `docs/Tutorial Screenshots` or manifests exist and must stay private.
5. For Factory Wayfinding: where `maps/<site>/map.json` and its plan live in output/package;
   read-only distribution path and any writable draft path; whether the host uses the synthetic
   demo map or an approved local map; whether GPS, BLE, QR or camera features are expected now or
   later (capability and manifest checks); whether the host minimum OS is at least 19041 and
   whether it has been tested on its declared minimum OS.
6. Whether verification may build/test/launch, and where to write evidence. Keep real floor plans,
   employee data, credentials and location/device identifiers out of evidence.

If a placement answer is unavailable, inspect the host and report the observed location as
"observed" rather than "approved", and flag it as an open question.

## Checks to perform

### Common

- Confirm the host references the library in tracked project files (`ProjectReference` or approved
  package), inspect actual referenced path/version, and confirm no duplicate or conflicting
  registrations.
- Inspect `git status` and diffs; do not overwrite or stage host customizations. Record baseline
  and whether changes are present before verification.
- Confirm host x64, target framework and declared minimum OS are compatible. Do not silently accept
  an unsupported target or a lowered dependency constraint.
- Check package graph/transitive versions and restore/build warnings. Build the host project or
  solution for x64 if permitted; run relevant host tests; record failures and skipped checks.
- Confirm no prohibited dependencies/APIs (WiFi/WLAN, cloud maps, remote content, HttpClient/tile
  layers where the library design forbids them) exist in host integration code.

### Workflow Screenshots

- `AddWorkflowScreenshots` is present once in the DI composition root; `AppName` is set as intended
  or the documented default is understood. Services are resolved through DI.
- `xmlns:wfs` and `WorkflowScreenshotTitleBarButton` (or the answered host trigger) exist in the
  expected UI container, with no duplicate buttons. The button keeps its accessible name/tooltip
  and `AutomationId=WorkflowScreenshotButton`.
- On the UI thread after window content exists, the resolved `IService_WorkflowScreenshotService`
  is assigned to `WorkflowScreenshotButton.Service` and `Attach(window)` is called once per window.
  Verify ordering and that a second window does not leak or reuse the wrong attachment.
- If the settings page is expected: `View_WorkflowScreenshots_Settings` is resolved through DI
  (not `new`), is reachable from the answered settings surface, and has any required header
  mapping. If no settings page is wired, report whether that matches the user's answer.
- Repo root resolution/output folder/hotkeys: verify `.git` walk-up or configured override;
  expected `docs/Tutorial Screenshots` output; hotkey status is observable (including conflicts)
  in the initialize window/settings; auto-detect config `workflow-triggers.json` location is
  correct when expected.
- Optional host signals: confirm `NotifyWorkflowStepAsync` is called at real workflow steps and
  passes `isWorkflowComplete: true` on the final step; confirm
  `NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind.PageNavigation, ...)` (or another
  supported trigger) is wired where the user expected. Missing optional wiring is a finding, not
  an automatic failure.
- If launching is permitted, verify the initializer opens from the answered trigger, the
  initialize window stays usable, settings open via DI, and the app remains offline. Use synthetic
  data only and do not publish or commit captured screenshots unless authorized.

### Factory Wayfinding

- Report the current preview scope accurately: Core, CLI and DI registration exist;
  `FactoryMapControl`, `FactoryWayfindingPage`, `FactoryMapEditorPage`, GPS/BLE/manual providers
  and hardware integration are future work. Do not pass verification for controls or providers
  that do not exist, and flag any host reference to non-existent library types.
- Reference/target check: WinUI project requires `net10.0-windows10.0.22621.0`, x64 and minimum
  OS `10.0.19041.0`; Core is `net10.0`. The declared minimum OS must be stated separately from
  Workflow Screenshots.
- DI registration: `AddFactoryWayfinding(validatedMap)` is called with a validated `FactoryMap`
  snapshot; the current extension registers search and route only. Check that no employee/window
  state is registered as a singleton.
- Map content: `map.json` and its local plan are copied as `Content` into the answered
  output/package path; the host does not load from the process current directory; map validation
  happens before publishing; a separate writable draft path is reserved for editor hosts. Run
  `factory-map validate`/`search`/`walk` (or Core validation) against the shipped map if useful.
- Local-only/offline: no remote map/tile dependencies, no network fallback, no Wi-Fi/WLAN APIs,
  no cloud map key. Inspect configured Mapsui layers if a map control host exists; memory-layer
  local raster is expected. Run the source tripwire on relevant library usage where possible.
- Initializer/UI entry point: record the requested and observed placement (navigation item,
  button, page route, command bar, etc.) as an integration note/TODO if the controls are not yet
  implemented. Never count a TODO or placeholder as a working UI test.
- Packaged host: inspect `Package.appxmanifest` only for capabilities the host actually uses;
  `bluetooth` and (only with GNSS enabled) `location` belong after ordinary capabilities, with no
  duplicates, no internet/network-discovery capability and no duplicate declarations. Camera QR is
  a separate device review. Verify packaged and unpackaged modes separately where permitted.
- Session/provider lifecycle for future UI: confirm documented window-scoped creation after
  `DispatcherQueue`/`XamlRoot`, provider enablement on foreground user action, stop before scope
  disposal, no cross-window position leakage, no coordinate/identifier logging, and no stored
  employee location. Flag missing documentation as a gap.
- Never mark GPS, BLE, QR, camera, editor, performance or hardware checks as passed from mocks,
  unit tests or a build alone.

## Report

Return a compact verification table with Pass / Fail / Blocked / Not applicable per check,
observed initializer placement versus answered expectation, referenced library revision and package
versions, commands run and exact outcomes, warnings/failures, privacy or offline findings, and the
next corrective task. Do not modify files unless the user explicitly asks for fixes.
