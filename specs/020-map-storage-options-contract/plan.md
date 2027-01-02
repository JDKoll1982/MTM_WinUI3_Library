# Implementation Plan: Factory Wayfinding options contract — one documented map source rule

**Branch**: `020-map-storage-options-contract` | **Date**: 2027-01-02 | **Spec**: [spec.md](./spec.md)

## Summary

The registration extension and the map provider both encode a map-source rule that the options
documentation and the host guide contradict. This plan makes one rule true everywhere: the
validated map wins over a map file path, a map file path wins over a complete `SiteRoot` + `Site`
pair, and a source that loses is never read, including when the plan image folder is chosen. A
lone `SiteRoot` or a lone `Site` is rejected at registration with a message naming both settings,
whatever else is configured.

The change stays inside the WinUI adapter: the guard in `ServiceCollectionExtensions` (moved to
the `Infrastructure` folder its namespace already names), the plan-folder resolution inside
`Service_FactoryWayfindingMapProvider.LoadAsync`, and the XML docs on the options and both
overloads. Namespace, type, both overloads, option names, lifetimes and the conditional Core
registrations do not change.

Two non-obvious choices, both forced by the layout contract in `eng/check-layout.py`: the new
automated checks go into a **new Windows-targeted test project**
`MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`, because that contract pins the existing
`MTM_WinUI3_Library.Factory_Wayfinding.Tests` to `net10.0` and it cannot reference the
`net10.0-windows10.0.22621.0` adapter; and that test project takes a test-only
`Microsoft.Extensions.DependencyInjection` reference at `10.0.9`, the version the repository
already pins in `MTM_WinUI3_Library.Workflow_Screenshots.TestHost`, so nested scopes can be
exercised through a real container.

**Contract impact (called out per constitution principle VI).** A host that sets one half of the
site pair beside another working source loses that configuration: registration now throws
`ArgumentException` where it previously ignored the stray half and started. No other existing
configuration changes outcome, and the precedence order itself is unchanged from what the
provider already did at load time.

## Project Structure

```text
MTM_WinUI3_Library.Factory_Wayfinding/                        # adapter, TFM unchanged
├── Infrastructure/
│   ├── FactoryWayfindingOptions.cs                           # changed: docs only, the rule stated once
│   └── ServiceCollectionExtensions.cs                        # moved from the project root + changed: partial-pair guard, source rule
├── Services/
│   └── IService_FactoryWayfindingMapProvider.cs              # changed: plan folder follows the winning source
MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/            # new: net10.0-windows10.0.22621.0, x64, xUnit Assert
├── MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj  # new: references the adapter and Core, links the demo map
├── ServiceCollectionExtensionsTests.cs                       # new: W12.01 and W12.02 through the registration surface
└── Service_FactoryWayfindingMapProviderTests.cs              # new: W12.03 sources, plan folders, direct Core registrations
MTM_WinUI3_Library.Workflow_Screenshots.slnx                  # changed: lists the new test project
eng/verify-libraries.ps1                                      # changed: Wayfinding branch runs the new test project
eng/check-layout.py                                           # changed: the layout contract names the new project and its TFM
docs/factory-wayfinding/README.md                             # changed: host guide states precedence and the pair rule
README.md                                                     # changed: the WinUI surfaces paragraph states the same rule
```

**Structure Decision**: everything that changes behaviour lives in the existing WinUI adapter;
the existing `net10.0` test project and Core are untouched. The one new project is a test
project, mirroring the `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests` precedent, because
that is the only way the registration and provider can be exercised from a test without
weakening `eng/check-layout.py`'s framework contract or moving WinUI registration into Core.

## Call paths

```calls register a map source
  AddFactoryWayfinding(Action<FactoryWayfindingOptions>) @ MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs:27
~   hasSite @ MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs:38
~   ValidatedMap @ MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs:39
    SearchLimit @ MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs:46
    AddSingleton @ MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs:63
```
note: the file moves to `Infrastructure/` in the same change; the guards stay ahead of the first `AddSingleton`.

```calls load the effective map
  LoadAsync() @ MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs:32
~   ResolvePlanDirectory @ MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs:39
~   Publish @ MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs:62
~   Publish @ MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs:88
-   ResolvePlanDirectory @ MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs:144
+   ResolveValidatedMapPlanDirectory @ MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs:143
```
note: the plan folder follows the winning source only, so the explicit `PlanDirectory` stays a validated-map setting.

```calls pin the contract with tests
  AddFactoryWayfinding(Action<FactoryWayfindingOptions>) @ MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs:27
+   ServiceCollectionExtensionsTests **new** @ MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs
+   Service_FactoryWayfindingMapProviderTests **new** @ MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs
```

## Constitution Check

| Principle | Verdict | Assessment |
|---|---|---|
| I. Library-First and Host-Agnostic Boundaries | PASS | Core stays `net10.0` and platform-neutral and is not edited. The change is the adapter's registration and provider, which are WinUI by design. No host, employee or site data enters the library; tests build their own temporary folders and use the synthetic demo map. |
| II. Naming and Namespace Discipline | PASS | `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure`, `ServiceCollectionExtensions` and both `AddFactoryWayfinding` overloads keep their names. The registration file moves from the project root into `Infrastructure/`, which is the folder its namespace already names, so the profile is not renamed and no host import changes. New test classes are named after the types they pin. |
| III. WinUI 3 View Purity | PASS | No XAML, code-behind, binding or layout changes. `FactoryWayfindingPage` and `FactoryMapControl` are only named in registrations and asserted through service descriptors. |
| IV. Offline, Local-Only and Privacy Safe | PASS | No network, tile, remote asset or logging change. Tests create isolated temporary folders and copy the synthetic demo map; `eng/wayfinding/guard.py` stays green. |
| V. Test-Backed Behaviour | PASS | New xUnit tests using `Assert`, one distinct task per check `W12.01`, `W12.02`, `W12.03`, and the first test written demonstrates the drift before the fix. They run inside `eng/verify-libraries.ps1 -Library Wayfinding`, the gate the constitution names. |
| VI. Small, Complete, Documented Surfaces | PASS | No public option, enum, message contract or lifetime is added or renamed; options are validated in one place. XML docs on the options and both overloads, the host guide and the root README are updated in the same change. The tightening is called out in the spec and in this plan's contract-impact note. |
| VII. Build and Platform Constraints | PASS | No target framework, Windows App SDK, `Platforms=x64` or package version changes to any existing project; the new test project matches the Screenshots WinUI test project. No new warnings; touched files are left clean for the Problems panel and `dotnet format`. |

MTM-CONSTITUTION: PASS

## Verification

Real commands, in the order the implement step runs them. The `net10.0` Wayfinding suite was
observed green on this branch before any change: `dotnet test
MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj
-c Release -p:Platform=x64` reported 89 passed, 0 failed, 0 skipped (2027-01-02). Nothing below
is assumed to pass; each result is recorded as observed.

1. **Failing reproduction first**, in the new test project, before touching production code: a
   complete site pair beside a validated map currently becomes the plan folder, and a lone
   `SiteRoot` beside a valid map file path is currently accepted. Both tests must fail for those
   reasons, then pass after the change.
2. `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64` runs the new checks.
3. `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -c Release -p:Platform=x64` proves the 89 existing tests still pass.
4. `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` now runs the new project, the guard, the TestHost build and the CLI runs.
5. `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding` adds the layout contract, `dotnet format --verify-no-changes` and setup verification.
6. `python -B MTM_DeepSeek/tools/flow.py lint` keeps the card and check index valid.
7. Read `docs/factory-wayfinding/README.md` and the XML docs against the combination table in
   [data-model.md](./data-model.md) and record any sentence that still disagrees.

Test-placement risk, recorded because it can only be settled by running the suite: the new test
project loads the WinUI adapter assembly, so its first run proves that building a container and
resolving the options, provider and view model works in a plain xUnit process with no XAML
thread. `FactoryWayfindingPage` and `FactoryMapControl` are never constructed there, because
their constructors call `InitializeComponent()` and need the XAML runtime; their lifetimes are
asserted from the registered service descriptors. If type loading itself fails, the fallback is
recorded in `research.md` and the card stops rather than claiming a pass.

## Key decisions

Decision/why lines live in [research.md](./research.md). The combination table the guard and the
provider must both satisfy is in [data-model.md](./data-model.md); the surface others build
against is in [data-model.md](./data-model.md). No `contracts/` folder is written because the spec
names no new or changed interface: the registration surface, option names and messages either stay
as they are or change only inside the tables above.
