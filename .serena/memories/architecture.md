# Architecture — MTM_WinUI3_Library

- Shared WinUI 3 solution `MTM_WinUI3_Library.Workflow_Screenshots.slnx`, 10 projects, x64 only, .NET 10.
- Workflow Screenshots family:
  - `MTM_WinUI3_Library.Workflow_Screenshots`: WinUI 3 adapter — title-bar button, initialize window, hotkeys, settings page, capture orchestration.
  - `MTM_WinUI3_Library.Workflow_Screenshots.Core`: platform-neutral `net10.0` — naming, repo root, settings store, manifest, activity, review, annotation/SkiaSharp renderer, transactional workflow rename/step edit, settled-frame policy, popup compositing, video session state machine.
  - `MTM_WinUI3_Library.Workflow_Screenshots.Cli` (`workflow-shots`): `render`, `validate`, `scaffold-spec`.
  - `MTM_WinUI3_Library.Workflow_Screenshots.TestHost`: synthetic WinUI capture lab (fictional rack, password box, modal popup, preview window, simulated write failure).
  - `MTM_WinUI3_Library.Workflow_Screenshots.Tests`: xUnit + FluentAssertions.
- Factory Wayfinding family (preview):
  - `MTM_WinUI3_Library.Factory_Wayfinding`: WinUI 3 `FactoryMapControl`, `FactoryWayfindingPage`, Mapsui layers, DI `AddFactoryWayfinding`.
  - `MTM_WinUI3_Library.Factory_Wayfinding.Core`: offline `net10.0` map models/validator/store concurrency+backup, search/route, `OriginPolicy`, calibration.
  - `MTM_WinUI3_Library.Factory_Wayfinding.Cli` (`factory-map`): validate/search/walk/import/benchmark.
  - `MTM_WinUI3_Library.Factory_Wayfinding.TestHost`: synthetic demo map harness with simulated positions and projection verification.
  - `MTM_WinUI3_Library.Factory_Wayfinding.Tests`: xUnit `Assert`.
- Narrative baselines: `Workflow_Screenshots_Spec.md`, `Factory_Wayfinding_Spec.md`. Feature specs: `specs/001-*` through `specs/012-*` with `.spec-context.json`.
- Boundaries: Core must stay platform-neutral; raw captures are immutable; demo maps/fixtures are synthetic; no network, tiles, employee or site data.