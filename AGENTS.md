# AGENTS.md — MTM_WinUI3_Library

Reusable WinUI 3 libraries for MTM desktop applications. Work autonomously inside the repository's conventions, privacy rules and verification gate.

## Project map

| Project | Purpose |
| --- | --- |
| `MTM_WinUI3_Library.Workflow_Screenshots` | WinUI 3 library: top-bar button, initialize window, global hotkeys, automatic and explicit capture, and embeddable settings page. |
| `MTM_WinUI3_Library.Workflow_Screenshots.Core` | Platform-neutral core: workflow naming, repo root resolution, settings store, session manifest, image diff, annotation spec and SkiaSharp renderer. |
| `MTM_WinUI3_Library.Workflow_Screenshots.Cli` | Command-line annotation renderer, validator and spec scaffolder (`workflow-shots`: `render`, `validate`, `scaffold-spec`). |
| `MTM_WinUI3_Library.Workflow_Screenshots.TestHost` | Disposable WinUI 3 capture lab: title-bar button, preview window, dropdown/flyout, synthetic fields and simulated write failure for manual/UI checks. |
| `MTM_WinUI3_Library.Workflow_Screenshots.Tests` | xUnit + FluentAssertions tests for Screenshots Core, CLI and workflow behavior. |
| `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` | Windows-targeted xUnit + FluentAssertions facade tests for the WinUI 3 library service (for example `ResumeWorkflowAsync`). |
| `MTM_WinUI3_Library.Factory_Wayfinding` | Preview WinUI 3 `FactoryMapControl` and `FactoryWayfindingPage`: Mapsui floor layers, search, details, routing, back stack and `AddFactoryWayfinding` DI registration. |
| `MTM_WinUI3_Library.Factory_Wayfinding.Core` | Preview offline Core: map models, validation/store concurrency, search ranking, single-floor routing, origin policy and calibration. |
| `MTM_WinUI3_Library.Factory_Wayfinding.Cli` | `factory-map` CLI: map validation, search, route inspection, CSV draft import and benchmark. |
| `MTM_WinUI3_Library.Factory_Wayfinding.TestHost` | Local WinUI wayfinding harness over the synthetic demo map: simulated positions, edge closure, reload and projection verification. |
| `MTM_WinUI3_Library.Factory_Wayfinding.Tests` | xUnit tests for Wayfinding Core and CLI (xUnit `Assert`). |
| `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` | Windows-targeted xUnit tests for the Wayfinding WinUI adapter: `AddFactoryWayfinding` registration guards, source precedence and map provider (xUnit `Assert`). |

## Requirements

- .NET 10 SDK, Windows, x64 only (`Platforms=x64`, `PlatformTarget=x64`, solution config `x64`).
- Windows App SDK 2.7.0; WinUI projects, `*.TestHost` and `*.WinUI.Tests` target `net10.0-windows10.0.22621.0`, while `*.Core`, `*.Cli` and the platform-neutral `*.Tests` target `net10.0`.
- `MTM_WinUI3_Library.Workflow_Screenshots` supports Windows 10 build 17763 or later; Factory Wayfinding declares build 19041 minimum and is runtime-verified on Windows 11 build 26200.
- No network, tile layers, employee data or site data in production code; demo maps and fixtures are synthetic.

## Build, test and run

Commands are from the repository root. Always pass `-p:Platform=x64` when building or testing outside the solution default.

```powershell
# Solution build and all test suites
dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -p:Platform=x64
dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests/MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -p:Platform=x64
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64

# Individual WinUI library build
dotnet build MTM_WinUI3_Library.Factory_Wayfinding/MTM_WinUI3_Library.Factory_Wayfinding.csproj -p:Platform=x64
```

### Factory Wayfinding CLI and TestHost

```powershell
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- validate maps/demo/map.json F1 dock rack
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- search maps/demo/map.json "Rack A-12" --from d
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- walk maps/demo/map.json a12
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- benchmark

New-Item -ItemType Directory -Force scratch\demo | Out-Null
Copy-Item maps\demo\map.json,maps\demo\floor.svg,maps\demo\import.csv scratch\demo\
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- import scratch\demo\map.json scratch\demo\import.csv scratch\demo\draft.json
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli -- validate scratch\demo\draft.json

# WinUI harness (synthetic demo map only)
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.TestHost/MTM_WinUI3_Library.Factory_Wayfinding.TestHost.csproj -p:Platform=x64
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.TestHost/MTM_WinUI3_Library.Factory_Wayfinding.TestHost.csproj -p:Platform=x64 -- --verify --verify-output artifacts\wayfinding-m2-verification.log
```

### Workflow Screenshots CLI and TestHost

```powershell
dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.Cli -- scaffold-spec --workflow-dir "<repo>\docs\Tutorial Screenshots\<WorkflowName>"
dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.Cli -- validate --workflow-dir "<workflow dir>"
dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.Cli -- render --workflow-dir "<workflow dir>"

# Disposable x64 capture lab
dotnet build MTM_WinUI3_Library.Workflow_Screenshots.TestHost/MTM_WinUI3_Library.Workflow_Screenshots.TestHost.csproj -c Release -p:Platform=x64
dotnet run --project MTM_WinUI3_Library.Workflow_Screenshots.TestHost/MTM_WinUI3_Library.Workflow_Screenshots.TestHost.csproj -c Release -p:Platform=x64
```

## Conventions

- Type prefixes: `Service_`, `IService_`, `ViewModel_`, `View_`, `Window_`, `Helper_`, `Model_`, `Enum_`. Async methods end in `Async`; namespaces are file-scoped and match folder paths; test classes are named after the type they pin.
- `Directory.Build.props` sets `LangVersion=latest`, `Nullable=enable`, `ImplicitUsings=enable` and x64 platforms. Do not weaken these or introduce Windows dependencies into `*.Core`.
- Core is platform-neutral. Keep WinUI/windowing interop in the WinUI adapter; use constructor injection and one `Add...` DI extension (`AddWorkflowScreenshots`, `AddFactoryWayfinding`).
- Views use `x:Bind` only; ViewModels use `[ObservableProperty]` and `[RelayCommand]`; keep business logic out of code-behind.
- Every behavioral change adds focused xUnit tests in the matching `*.Tests` project. Screenshots tests use FluentAssertions; Wayfinding tests use xUnit `Assert`. Do not use production captures as fixtures.
- File formats carry schema versions and round-trip through dedicated stores. Keep README, `docs/`, narrative `*_Spec.md` files and checklists synchronized with code.
- `.editorconfig` is the style source of truth. Do not introduce new warnings.

## Spec-driven development (SpecKit)

- Constitution: `.specify/memory/constitution.md`.
- Core flow: `/speckit.specify` -> `/speckit.plan` -> `/speckit.tasks` -> `/speckit.implement`; follow with `/speckit.verify.run`, `/speckit.review.run` and, for test-heavy work, `/speckit.tdd.verify`.
- Feature specs live in `specs/<NNN>-<slug>/` (`spec.md`, `plan.md`, `tasks.md`); `.spec-context.json` records Companion state. Narrative baselines are `Workflow_Screenshots_Spec.md` and `Factory_Wayfinding_Spec.md`.
- Validate setup after SpecKit changes and regenerate command wrappers with `pwsh -File tools\spec-kit\sync-command-skills.ps1 -RemoveStale`.

```powershell
pwsh -NoProfile -File tools\spec-kit\verify-setup.ps1
```

## MCP servers

Configured in workspace-root `.mcp.json`; do not duplicate into `.vscode/mcp.json`.

| Server | Use when | Notes |
| --- | --- | --- |
| `serena` | Symbol search, references and safe edits across the C#/WinUI codebase | Requires `serena` on `PATH`; falls back to targeted `rg`/file reads if LSP is unavailable. |
| `microsoft-learn` | Microsoft, WinUI 3, Windows App SDK and .NET API or platform questions | HTTP; requires network access. |
| `context7` | Version-accurate third-party library docs (xUnit, FluentAssertions, Mapsui, SkiaSharp, etc.) | stdio via `npx`; requires Node.js and network on first download. |
| `winapp` | Windows UI automation, screenshots and interaction checks for WinUI 3 TestHosts | stdio via `npx`; requires Node.js; use only against synthetic/local fixtures, never production data. |

## Tool routing

Full inventory, versions, current availability and fallbacks: [docs/agent-environment.md](docs/agent-environment.md). Do not edit extension or MCP server core files.

- `serena`: use first for symbol navigation, references and rename-impact analysis in C# before falling back to grep; read/write project memories for durable context. Current `.serena/project.yml` has `language_servers: []`; if LSP is unavailable, use `mtm-local.csharp-xaml-graph`, C# Dev Kit and targeted `rg`, and record the fallback.
- `microsoft-learn`: query before guessing WinUI 3, Windows App SDK or .NET APIs and behaviour; not for third-party library docs.
- `context7`: query version-accurate docs before using or guessing Mapsui, SkiaSharp, FluentAssertions, xUnit or other third-party APIs; resolve the library id first and record the pinned version.
- `winapp`: use for native UI verification against the relevant TestHost (UIA tree, control actions, screenshots, geometry) before claiming UI works. John's PC is fast: avoid fixed multi-second pauses between winapp steps; use short bounded waits/polling (roughly 100–250 ms) only when the UI is not ready, and proceed as soon as the expected state is verified. If unavailable, run the TestHost and record a manual observation or blocked check; never claim UI success without evidence. If `launch_app` fails for an unpackaged TestHost, start it with `Start-Process` and use `attach_to_pid`.
- `sonarqube`: check changed files with SonarQube for IDE / the user-level MCP server before closeout. If the repository has no bound project or the server is unavailable, record that and rely on local analyzers/tests; never claim a clean SonarQube scan.
- `Todo Tree`: scan touched areas for `TODO`, `FIXME`, `HACK`, `XXX` before closeout; fallback `rg -n "TODO|FIXME|HACK|XXX" <paths>`. Report hits or state none found.
- `MSBuild Binlog Analyzer`: when a build is slow, incremental rebuilds are unexplained or a build fails mysteriously, capture `dotnet build ... -bl:artifacts\binlogs\build.binlog`, load it in the analyzer and inspect errors/rebuild reasons/slow targets; do not use it for routine green builds. Fallback: `-v:diag`.
- `mtm-local.csharp-xaml-graph`: use for C#/XAML dependency, binding and convention/workflow audits; verify findings against source before treating them as truth.
- C# Dev Kit/C#, PowerShell, Python extensions support editing and scripts; `eng\verify-ci.ps1` remains the source of truth for done. LM Studio provider is optional local inference only and never authoritative for repo facts or docs.

## Guardrails

- Never commit secrets, tokens, credentials, real employee/site data, production captures or private window content. Use synthetic fixtures only.
- Do not commit generated `bin/`, `obj/`, `artifacts/`, `TestResults/` or scratch files.
- Back up before overwriting: map saves replace atomically and preserve `map.previous.json`; never remove a backup before replacement succeeds.
- Stage before promote: write temporary files/journals, validate the complete staged result and only then promote. A failed render or workflow mutation must leave existing outputs untouched; recover interrupted journals idempotently.
- Raw captures are immutable. Review must never clean, rename, reconcile or delete raw files.
- Ask John before deleting any files, branches, folders, artifacts or data. Do not run destructive commands without explicit approval.
- Do not commit or push without John's explicit instruction. Do not rewrite shared history.
- Local CI only: this project never uses GitHub Actions or any hosted CI. Do not create `.github/workflows/*.yml`, do not trigger hosted workflows, and rely on the local gate below.

## Verification gate

`eng\verify-ci.ps1` is the single local-only verification gate. Run it from the repository root before reporting any work as done:

```powershell
pwsh -NoProfile -File eng\verify-ci.ps1
```

The gate prints timed progress for each stage and exits non-zero on the first failure:

1. Repository layout contract (`eng/check-layout.py`, which also rejects hosted workflow files).
2. Release x64 solution build, all unit-test suites (Wayfinding, Screenshots Core and WinUI facade) and library-specific checks (`eng/verify-libraries.ps1 -Library Both`). Pass `-Library Wayfinding` or `-Library Screenshots` for a focused run.
3. Formatting check (`dotnet format --verify-no-changes`).
4. Spec Kit setup verification when the `specify` CLI is installed (otherwise it reports `SKIP`).

Report the command outcome, warning counts, timing and any skipped or blocked checks.

## Acceptance rule

- Never report a task as done without running the verification gate and pasting its actual results: command, exit code, stage timings, warning/error counts and any skipped or blocked checks. Do not summarize or invent a result that was not run.
- Maker/checker separation: after implementing, pause and re-read your full diff with fresh eyes before finishing. List concrete defects, risks or gaps found (correctness, edge cases, regressions, privacy/security, tests, documentation) and resolve or explicitly report each one. A green build alone is not acceptance.
- Do not commit or push the completed work until John explicitly approves it.
