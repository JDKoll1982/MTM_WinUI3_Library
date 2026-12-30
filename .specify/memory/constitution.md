<!--
Sync Impact Report
- Version: template → 1.0.0
- Modified principles: none (template filled with 7 concrete principles)
- Added sections: Architecture and Technical Constraints; Development Workflow and Quality Gates
- Removed sections: none
- Templates requiring updates: .specify/templates/plan-template.md (the Constitution Check gates resolve to these principles; no edit required), .specify/templates/spec-template.md (no change), .specify/templates/tasks-template.md (no change)
- Follow-up TODOs: none
-->

# MTM_WinUI3_Library Constitution

## Core Principles

### I. Library-First and Host-Agnostic Boundaries (Non-Negotiable)

`*.Core` projects are platform-neutral: no WinUI, Windows App SDK, or windowing types. WinUI projects expose controls, windows and ViewModels, and every public surface is registered through one `Add...` DI extension in `Infrastructure/ServiceCollectionExtensions.cs`. Host applications compose the library through that extension and a `ProjectReference`; no host-specific code, employee data or site data belongs in the library.

### II. Naming and Namespace Discipline (Non-Negotiable)

Type names use the repository prefixes: `Service_`, `Helper_`, `Model_`, `ViewModel_`, `View_`, `Window_`, `IService_`. Namespaces are file-scoped and match the folder path. Async methods end with `Async`. Test classes are named after the type they pin.

### III. WinUI 3 View Purity

Views use `x:Bind` only; ViewModels expose state via `[ObservableProperty]` and `[RelayCommand]`, keep business logic out of code-behind, and update UI only through bindings and dispatcher-safe calls. Layouts stay DPI- and resolution-independent, following the WinUI 3 scaling policy: theme resources over literal colours, responsive layout instead of fixed-size traps, automation properties on interactive and live surfaces.

### IV. Offline, Local-Only and Privacy Safe

No network or tile layers. Screenshots, manifests, activity logs and annotations stay on the local machine under the host's repo root. Raw captures are immutable: annotation renders compose from a sanitized intermediate, a failed render leaves existing annotated files untouched, and opening a run for review never deletes or moves raw files. Demo maps and test data are synthetic; no real employee, radio or floor-import data is committed.

### V. Test-Backed Behaviour

Every behavioural change adds or updates focused xUnit tests in the matching `*.Tests` project. `MTM_WinUI3_Library.Workflow_Screenshots.Tests` uses FluentAssertions; `MTM_WinUI3_Library.Factory_Wayfinding.Tests` uses xUnit `Assert`. Tests are deterministic and cover the edge cases of the behaviour they add, not coverage targets. Validation commands: `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx`, `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj`, `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -p:Platform=x64`.

### VI. Small, Complete, Documented Surfaces

Public service interfaces carry XML docs; options are validated in one place; file formats carry explicit schema versions and round-trip through dedicated stores. README, `docs/`, the module `*_Spec.md` files and checklists stay in sync with code. New public API is additive where practical, and a breaking change to a published host contract is called out in the spec and the plan.

### VII. Build and Platform Constraints

Target framework is .NET 10 with Windows App SDK 2.7.0 and `Platforms=x64`; `Directory.Build.props` sets `LangVersion=latest`, `Nullable=enable` and `ImplicitUsings=enable`. Workflow Screenshots supports Windows 10 1809 or later (x64). Factory Wayfinding declares Windows 10 build 19041 as its minimum (from the Mapsui.WinUI 5.2.0 target) and is runtime-verified only on Windows 11 build 26200. No new warnings are introduced, and the Problems panel is left clean for files touched.

## Architecture and Technical Constraints

- Layout: a platform-neutral `*.Core` (Models, Contracts, Services, Helpers, Serialization, Validation), a WinUI 3 UI library (Controls, Views, Windows, ViewModels, Services, Helpers, Infrastructure), a CLI project, a test project and, for Wayfinding, a TestHost.
- Dependency injection: constructor injection only; registration through `AddWorkflowScreenshots(...)` or `AddFactoryWayfinding(...)`; no static service locators.
- File contract stability: manifests, annotation specs, review sidecars and settings files keep their documented schema versions; unknown or malformed input is rejected in preflight rather than partially written.
- Dependencies: prefer the existing stack (Mapsui.WinUI, SkiaSharp, Microsoft.Extensions.DependencyInjection, CommunityToolkit.Mvvm, xUnit, FluentAssertions); a new package needs a reason in the spec or plan.

## Development Workflow and Quality Gates

- Spec-driven: work is specified with Spec Kit (`specs/<NNN>-<slug>/spec.md`, then `plan.md` and `tasks.md`) before implementation; the Constitution Check gate in `plan.md` must pass.
- Narrative specs: `Workflow_Screenshots_Spec.md` and `Factory_Wayfinding_Spec.md` describe the shipped baseline; feature-level changes live under `specs/`.
- Verification: run the narrowest useful `dotnet build` and `dotnet test`; run `pwsh -File tools/spec-kit/verify-setup.ps1` when the Spec Kit wiring changes.
- After `/speckit.implement`, run `/speckit.verify.run` for spec adherence, `/speckit.review.run` for code quality, and `/speckit.tdd.verify` for test-heavy work.
- Reviews: check principle compliance (Core purity, naming, `x:Bind`, privacy, tests); deviations require a recorded waiver in the plan.

## Governance

- Authority: this constitution governs technical decisions in this repository; conflicts resolve in favour of these principles.
- Amendments: proposed through a spec or plan change with rationale and migration notes; bump the version (MAJOR for a breaking change or removal of a principle, MINOR for a new or expanded principle, PATCH for a clarification) and update the Sync Impact Report and the Last Amended date.
- Compliance: reviews and checklists reference the Core Principles; unused complexity must be justified; waivers are recorded and time-boxed.

**Version**: 1.0.0 | **Ratified**: 2026-12-30 | **Last Amended**: 2026-12-30
