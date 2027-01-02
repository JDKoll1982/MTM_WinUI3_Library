# Tasks: Factory Wayfinding options contract

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads, so the task ids stay unbolded; wave headings and join lines give the dependency order. Each card check sits on exactly one task line: W12.01 on T008, W12.02 on T012 and W12.03 on T013.

The whole change stays inside the WinUI adapter, its XML documentation, the new test project and the host documents. `MTM_WinUI3_Library.Factory_Wayfinding.Core`, `MTM_WinUI3_Library.Factory_Wayfinding.Tests`, `ViewModel_FactoryWayfinding`, `Factory_Wayfinding_Spec.md` and the TestHost are not edited, no package version changes and `.gitignore` already covers `bin/`, `obj/` and `TestResults/`. The combination table in `data-model.md` is the contract the guard and the provider must both satisfy. Verification is local only through the repository scripts; nothing here commits, pushes or creates a hosted workflow.

Three paths are opened once and extended by single-task waves in the stated order, and every other path named below has exactly one owner task:

- `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs` is created by T005, extended by T008 (Phase 3) and T013 (Phase 6).
- `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs` is created by T009, extended by T011 (Phase 4) and T012 (Phase 5).
- `specs/020-map-storage-options-contract/mtm-verification.md` is created by T016 and extended by T017, T018, T022 and T023.

Every other path has one owner: the new project file in T001, the solution in T002, `eng/verify-libraries.ps1` in T003, `eng/check-layout.py` in T004, `Services/IService_FactoryWayfindingMapProvider.cs` in T006, `Infrastructure/FactoryWayfindingOptions.cs` in T007, `Infrastructure/ServiceCollectionExtensions.cs` in T010, `docs/factory-wayfinding/README.md` in T014, `README.md` in T015, `mtm-mcp.json` in T019, `MTM_DeepSeek/.run/W12.json` in T020 and `MTM_DeepSeek/tasks/W12.md` in T021.

## Phase 1: Setup

**Files**: MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj, MTM_WinUI3_Library.Workflow_Screenshots.slnx, eng/verify-libraries.ps1, eng/check-layout.py

**Wave 1: single task (the new project file)**

- [x] T001 Create the new Windows-targeted xUnit project `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` because `eng/check-layout.py` pins the existing `net10.0` Wayfinding test project and a `net10.0` project cannot reference the Windows-targeted adapter: `TargetFramework` `net10.0-windows10.0.22621.0`, `TargetPlatformMinVersion` `10.0.19041.0` to match the adapter it references, `Platforms`, `Platform` and `PlatformTarget` `x64`, `RuntimeIdentifiers` `win-x64`, `WindowsPackageType` `None`, `WindowsSdkPackageVersion` `10.0.28000.87`, `IsPackable` false, `IsTestProject` true, xUnit `Assert` with `xunit` 2.9.3, `xunit.runner.visualstudio` 3.1.5, `Microsoft.NET.Test.Sdk` 18.7.0, `Microsoft.WindowsAppSDK` 2.7.0 and `Microsoft.Windows.SDK.BuildTools` 10.0.28000.2957, a test-only `Microsoft.Extensions.DependencyInjection` 10.0.9 for `BuildServiceProvider` and `CreateScope`, project references to the adapter and Core, and the demo map linked into the output as `demo.json` with `floor.svg` (research.md D1, D2, D3) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: independent (different files)**

- [x] T002 [P] List the new project in the solution with its x64 platform so the layout contract's solution-membership check passes and the Release x64 solution build compiles it (research.md D10) · MTM_WinUI3_Library.Workflow_Screenshots.slnx

- [x] T003 [P] Run the new project inside the Wayfinding branch of the local gate: add `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64` beside the existing `$way.Tests` test line so `eng/verify-ci.ps1 -Library Wayfinding` executes the new checks (FR-013; SC-006; research.md D1) · eng/verify-libraries.ps1

- [x] T004 [P] Add the new project to the layout contract's required list by making the `.WinUI.Tests` suffix apply to the Wayfinding family too, so its `net10.0-windows10.0.22621.0` framework, its references and its solution membership are pinned and dropping the project fails the gate (research.md D10) · eng/check-layout.py

**Checkpoint**: the new project exists, is in the solution, is executed by the Wayfinding gate and is pinned by the layout contract.

## Phase 2: Foundational

None: the feature adds no shared type, provider or persistence. Each production file is owned by one story phase (`Services/IService_FactoryWayfindingMapProvider.cs` by US1, `Infrastructure/ServiceCollectionExtensions.cs` by US2), and the only shared prerequisite is the test project from Phase 1. Every story is assertable as soon as Phase 1 is done.

## Phase 3: User Story 1 (P1): One written rule decides which map source wins

**Files**: MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs, MTM_WinUI3_Library.Factory_Wayfinding/Infrastructure/FactoryWayfindingOptions.cs

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs

### Tests

**Wave 1: failing reproduction first (no production file is edited before this test is red for the stated reason)**

- [x] T005 [US1] Create the new test class `Service_FactoryWayfindingMapProviderTests` (namespace `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`) with the isolated temporary-folder harness the provider tests drive, copying the linked demo `map.json` and `floor.svg` into a temporary folder per test and leaving the repository untouched, plus the first failing reproduction: a validated map whose `Site` is a unique test name, with no explicit `PlanDirectory`, registered beside a complete `SiteRoot` plus `Site` pair that points at a different temporary folder; the harness puts `map.json` and `floor.svg` both in that temporary site folder and in `maps/<site>` under the application base directory (unique name, removed after the test) so the plan check passes either way and only the plan folder differs; today the published `FactoryWayfindingSession.PlanDirectory` is the site pair's folder, while the assertion expects `maps/<ValidatedMap.Site>` under the application base directory, so it fails now (research.md D4; FR-002; data-model.md Map source selection row 1) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs

### Implementation

**Wave 1: single task (the plan folder follows the winning source)**

- [x] T006 [US1] Change `Service_FactoryWayfindingMapProvider.LoadAsync` so the plan folder comes from the branch that already won: delete `ResolvePlanDirectory(FactoryMap, string?)` and add `ResolveValidatedMapPlanDirectory(FactoryMap)` returning the explicit `PlanDirectory` when set, otherwise `maps/<map.Site>` when `map.Site` is non-blank, otherwise null so the plan check is skipped; the map-file branch keeps publishing the map file's own directory and the site branch keeps publishing `<SiteRoot>/<Site>`, so `PlanDirectory` is ignored for both; no branch reads another source's setting, a losing source is never opened, and the reload generation, cancellation and failure paths stay as they are (data-model.md FactoryWayfindingOptions.PlanDirectory, FactoryWayfindingOptions.MapFilePath, FactoryWayfindingOptions.SiteRoot, FactoryWayfindingOptions.Site, FactoryWayfindingOptions.ValidatedMap, FactoryWayfindingSession.SourcePath, FactoryWayfindingSession.PlanDirectory; FR-001, FR-002, FR-003; SC-002; research.md D4) · MTM_WinUI3_Library.Factory_Wayfinding/Services/IService_FactoryWayfindingMapProvider.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: independent (different files)**

- [x] T007 [P] [US1] State the source rule once in the XML documentation of `FactoryWayfindingOptions`: a validated map wins over a map file path, a map file path wins over a complete `SiteRoot` plus `Site` pair, a losing source is not read and does not choose the plan folder, `PlanDirectory` is a validated-map setting that is ignored for a map file or a site pair, a blank value counts as not set, and a lone `SiteRoot` or `Site` is rejected at registration; no member, default or type changes (data-model.md FactoryWayfindingOptions.ValidatedMap, FactoryWayfindingOptions.MapFilePath, FactoryWayfindingOptions.SiteRoot, FactoryWayfindingOptions.Site, FactoryWayfindingOptions.PlanDirectory; FR-009, FR-012) · MTM_WinUI3_Library.Factory_Wayfinding/Infrastructure/FactoryWayfindingOptions.cs

- [x] T008 [P] [US1] W12.01 Assert the documented precedence through the public registration and load surface in the same test class: every combination of the data model's source table publishes the highest-precedence source, so a validated map beside a map file path and a complete site pair publishes the validated map, a map file path beside a complete site pair publishes the map file, and each source alone publishes itself; two settings holding equal text are still two sources and obey the order; a losing source whose file, folder or map is missing or corrupt never fails the load; the published plan folder is `PlanDirectory` when set or `maps/<ValidatedMap.Site>` otherwise for a validated map, the map file's own folder for a map file path and `<SiteRoot>/<Site>` for a site pair, and an explicit `PlanDirectory` is ignored for the file and site paths; where a validated map has no explicit `PlanDirectory` the harness prepares `maps/<site>` under the application base directory with a unique site name and removes it afterwards, and a validated map with a blank `Site` and no `PlanDirectory` publishes no plan folder and skips the plan check; a blank or whitespace-only value counts as not set; reloading keeps the same source and publishes the next generation; the partial-pair rejection half of the same check is asserted on T011 once the guard exists (data-model.md Map source selection; FR-001, FR-002, FR-003; SC-002) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs

**Checkpoint**: the plan folder follows the winning source for the file, site and validated-snapshot paths, a losing source is never read, and the documented order matches the published session (W12.01's precedence half).

## Phase 4: User Story 2 (P1): A half-written site setting is refused at registration

**Files**: MTM_WinUI3_Library.Factory_Wayfinding/Infrastructure/ServiceCollectionExtensions.cs (moved from the project root, which the move deletes)

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs

### Tests

**Wave 1: failing reproduction first (the guard is not edited before this test is red for the stated reason)**

- [x] T009 [US2] Create the new test class `ServiceCollectionExtensionsTests` (namespace `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`) with the reproduction: a lone `SiteRoot` beside a valid `MapFilePath` registers without throwing today, so asserting `ArgumentException` whose message names both `SiteRoot` and `Site` fails now (research.md D5, D6; FR-004) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs

### Implementation

**Wave 1: single task (the registration file, moved and guarded)**

- [x] T010 [US2] Move `ServiceCollectionExtensions.cs` from the project root into `Infrastructure/` with the namespace `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure`, the type `ServiceCollectionExtensions` and both `AddFactoryWayfinding` overloads unchanged, then add the partial-pair guard ahead of the zero-source guard, the range checks and the first `AddSingleton`: a non-blank `SiteRoot` with a blank `Site` throws `ArgumentException` with `Factory Wayfinding requires both SiteRoot and Site. Site is missing.` and a non-blank `Site` with a blank `SiteRoot` throws the same way with `SiteRoot is missing.`, whatever else is configured; keep the zero-source message `Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.` and the three range checks byte-identical; add every registration only after all guards pass so a rejected registration leaves the caller's collection unchanged; leave the registrations, the conditional Core registrations and every lifetime as they are; both overload summaries state the precedence order, the partial-pair rejection and which registrations follow a validated map (data-model.md FactoryWayfindingOptions.SiteRoot, FactoryWayfindingOptions.Site, FactoryWayfindingOptions.ValidatedMap, FactoryWayfindingOptions.MapFilePath, FactoryWayfindingOptions.SearchLimit, FactoryWayfindingOptions.SearchDebounce, FactoryWayfindingOptions.MaximumGpsAccuracyMetres; FR-004, FR-005, FR-006, FR-007, FR-008, FR-012; research.md D5, D6, D8) · MTM_WinUI3_Library.Factory_Wayfinding/Infrastructure/ServiceCollectionExtensions.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the pair assertions)**

- [x] T011 [US2] Assert the partial-pair matrix in `ServiceCollectionExtensionsTests`: a lone `SiteRoot` and a lone `Site` each throw `ArgumentException` whose message names both `SiteRoot` and `Site` and names the missing half, alone and beside a validated map, beside a map file path and beside the other source settings; a whitespace-only `SiteRoot` with a `Site` beside a valid map file path throws the same way because whitespace is not set; a rejected registration adds no descriptor to the caller's service collection; a complete pair registers normally (data-model.md Map source selection rows 5 and 6; FR-004, FR-006; SC-003) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs

**Checkpoint**: a half-written site setting stops the registration whatever else is configured, the message names the missing half, and a rejected registration changes nothing (W12.01's pair-rejection half).

## Phase 5: User Story 3 (P1): Existing hosts keep resolving the same services from the same namespace

**Files**: none: US3 adds no production edit; it pins the surface T010 preserves.

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs

### Tests

**Wave 1: single task (the compatibility and scope assertions)**

- [x] T012 [US3] W12.02 Pin the current namespace compatibility and the scopes: through reflection and a real `ServiceProvider`, `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure.ServiceCollectionExtensions` still exposes exactly the two `AddFactoryWayfinding` overloads, one taking a `FactoryMap` and one taking an `Action<FactoryWayfindingOptions>`, and `FactoryWayfindingOptions` still exposes exactly the eight public option properties with no new public option, enum or strict mode, so both overloads configured the same way give the same registrations and the same source rule; `FactoryWayfindingOptions` and `IService_FactoryWayfindingMapProvider` resolve to the same instances from the root provider and from a nested `CreateScope()`, and a session published through one is visible to the other, so a scope can never pick a different source; `ViewModel_FactoryWayfinding` returns a fresh instance per resolution; `FactoryWayfindingPage` and `FactoryMapControl` are transient and map to their own types, asserted from the registered `ServiceDescriptor` and never constructed because their constructors call `InitializeComponent()` (data-model.md Registration lifetimes; FR-008, FR-009, FR-011; SC-004; research.md D2) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs

### Implementation

None: the surface, the option names and the lifetimes are preserved by T010 without a further edit.

**Checkpoint**: both overloads, every option name and the scoped lifetimes hold from the same namespace with no new public default.

## Phase 6: User Story 4 (P1): An empty configuration fails with a message that lists the ways to configure

**Files**: none: the zero-source message, the range checks and the conditional Core registrations already exist; this story asserts them.

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs

### Tests

**Wave 1: single task (the sources and registration assertions)**

- [x] T013 [US4] W12.03 Assert zero, one, multiple and incomplete sources and the direct Core registrations: a registration with every source unset, and one with every source empty or whitespace, throws `ArgumentException` with the exact message `Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.`; each of the three sources alone registers; two and three sources together register and keep the winner; a partial pair is rejected with a message naming both settings; `FactoryMap`, `IAssetSearchService` and `IRouteService` resolve from the container only when `ValidatedMap` is set and never for a map file path or a complete site pair, while the options, the map provider and the view model still resolve for all three sources and the page and control keep their transient descriptors (asserted from the descriptors, never constructed); `SearchLimit` below one, a negative `SearchDebounce` and a non-finite or non-positive `MaximumGpsAccuracyMetres` still throw `ArgumentOutOfRangeException` (data-model.md Map source selection, Registration lifetimes; FR-005, FR-007, FR-010; SC-001, SC-005) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs

### Implementation

None: no production file changes for this story.

**Checkpoint**: zero, one, multiple and incomplete sources each have their documented outcome and the direct Core registrations follow a validated map only.

## Phase 7: Polish

**Files**: docs/factory-wayfinding/README.md, README.md, specs/020-map-storage-options-contract/mtm-verification.md, specs/020-map-storage-options-contract/mtm-mcp.json, MTM_DeepSeek/.run/W12.json, MTM_DeepSeek/tasks/W12.md

**Wave 1: independent (different files)**

- [x] T014 [P] Update the host guide `docs/factory-wayfinding/README.md`: replace "Configure one source" with the precedence rule (validated map, then map file path, then a complete `SiteRoot` plus `Site` pair, a losing source is never read and never chooses the plan folder), the plan folder per source with `PlanDirectory` a validated-map setting, the registration-time rejection of a lone `SiteRoot` or `Site` naming the missing half, that only a validated map additionally registers the direct `IAssetSearchService` and `IRouteService` instances, and the new test command beside the existing gate note (FR-012; SC-001) · docs/factory-wayfinding/README.md

- [x] T015 [P] Update the root `README.md`: the "WinUI surfaces" paragraph states the same precedence rule, the partial-pair rejection and that the direct Core registrations follow a validated map only, and the project table plus the tested commands list the new `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` project and its `dotnet test` command (FR-012) · README.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (build and formatting hygiene, and the report's opening section)**

- [x] T016 Run the build and formatting hygiene pass over the four production files and the two new test classes (`IService_FactoryWayfindingMapProvider.cs`, `Infrastructure/ServiceCollectionExtensions.cs`, `Infrastructure/FactoryWayfindingOptions.cs`, `ServiceCollectionExtensionsTests.cs`, `Service_FactoryWayfindingMapProviderTests.cs`): `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64` reports zero errors and no new warning, `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` exits 0 after any needed `dotnet format` run on those files, no `TODO`, `FIXME`, `HACK` or `XXX` is left in them, and they are checked against the local SonarQube server, then open the feature verification report with those observed results or their limitations (SC-006; constitution VII) · specs/020-map-storage-options-contract/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3: single task (the gate executes the new project and fails without it)**

- [x] T017 Prove the Wayfinding gate runs the new Windows-targeted tests and fails when they are missing or red: `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` prints the new project's `dotnet test` line with a non-zero pass count; then break one assertion in `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ServiceCollectionExtensionsTests.cs` and observe `eng/verify-libraries.ps1 -Library Wayfinding` exit non-zero, and delete the new `<Project>` entry from `MTM_WinUI3_Library.Workflow_Screenshots.slnx` and observe `python -B eng/check-layout.py .` fail with `Solution missing MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`; restore both edits and re-run the gate green, recording each observed line in the report (FR-013; SC-006) · specs/020-map-storage-options-contract/mtm-verification.md

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4: independent (different files)**

- [x] T018 [P] Extend the feature verification report with the check-to-test map for all three card checks, naming each check id once there, with the test names and files, the combination contract, the red-then-green receipts for T005 and T009, the observation that `Factory_Wayfinding_Spec.md` and the TestHost stay untouched, and any sentence in the host guide or the XML documentation that still disagrees with the data model (FR-012, FR-013; SC-001 to SC-006) · specs/020-map-storage-options-contract/mtm-verification.md

- [x] T019 [P] Record all five MCP dispositions for this feature in `servers` (`serena`, `microsoft-learn`, `context7`, `winapp`, `sonarqube`) with status, tool, target, reason, fallback and result, following `MTM_DeepSeek/MCP.md`, keeping every failed or missing check visible and recording `winapp` as out of scope because the card changes no screen · specs/020-map-storage-options-contract/mtm-mcp.json

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5: independent (different files)**

- [x] T020 [P] Bind the card and write the card run record: `python -B MTM_DeepSeek/tools/flow.py bind W12 specs/020-map-storage-options-contract` when it is not yet bound (run it before the first production edit if it was not done earlier), then one distinct result per card check key with the observed expected and actual outcome and its test or inspection path, the repository-relative `evidence_files` including both test classes and the feature report, and the exact `verification` commands with their counts and exit codes · MTM_DeepSeek/.run/W12.json

- [x] T021 [P] Tick the three card checkboxes in `MTM_DeepSeek/tasks/W12.md` now that each check's test or inspection has passed, keeping the local check ids and the wording unchanged · MTM_DeepSeek/tasks/W12.md

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6: single task (the four local review gates, from actual runs)**

- [x] T022 Run the installed `speckit.verify-tasks`, `speckit.verify.run`, `speckit.review.run` and `speckit.tdd.verify` checks for this feature and record the four gate lines (`verify-tasks: PASS ...`, `verify.run: PASS ...`, `review.run: PASS ...`, `tdd.verify: PASS ...`) with their real observations in the report, appending any task they create instead of closing a failed check · specs/020-map-storage-options-contract/mtm-verification.md

**⟶ Wait for Wave 6 to finish, then:**

**Wave 7: single task (the closing gate and lint)**

- [x] T023 Validate against Success Criteria: run `pwsh -NoProfile -File eng/verify-ci.ps1` (using `-Library Wayfinding` while iterating, then the full gate) and confirm it exits 0 with the new Windows-targeted test project executed inside it, run `python -B MTM_DeepSeek/tools/flow.py lint` and confirm it exits 0, and write the commands, counts and exit codes into the feature verification report before `python -B MTM_DeepSeek/tools/flow.py finish W12` is run from the closeout procedure (FR-013; SC-006) · specs/020-map-storage-options-contract/mtm-verification.md

**Checkpoint**: the guide and the XML documentation agree with the runtime, the build and format pass leaves no new warning, the Wayfinding gate provably runs the new tests, the evidence files and the card boxes are written from observed runs, and the local gate and the flow lint both exit 0.

## Dependencies & Execution Order

- Phase dependencies: Setup (Phase 1) blocks everything. Foundational (Phase 2) is empty. US1 (Phase 3) runs first, then US2 (Phase 4), then US3 (Phase 5), then US4 (Phase 6), then Polish (Phase 7). Each story phase waits for the one before it because its test class or its shared production file is extended in order.

- Waves per phase: Phase 1 has the new project file (T001), then the solution, gate and layout wiring in parallel (T002, T003, T004). Phase 3 has the failing reproduction (T005), then the provider change (T006), then the option documentation and the precedence matrix in parallel (T007, T008). Phase 4 has the failing reproduction (T009), then the moved and guarded registration file (T010), then the pair matrix (T011). Phase 5 is one test task (T012). Phase 6 is one test task (T013). Polish has the two documents in parallel (T014, T015), then the build and format pass (T016), then the gate proof (T017), then the report and the MCP dispositions in parallel (T018, T019), then the run record and the card tick in parallel (T020, T021), then the four review gates (T022), then the closing gate and lint (T023).

- Red then green: T005 is written against the unmodified provider and fails on the validated-map plan folder, and T009 is written against the unmodified guard and fails on the lone `SiteRoot`; T006 and T010 are the smallest changes that turn each one green. Neither reproduction is satisfied by the other story's fix, because the provider change never touches the guard and the guard change never touches the provider.

- Card checks: W12.01 on T008, with its partial-pair rejection half asserted on T011 and its reproduction on T005; W12.02 on T012; W12.03 on T013. Each check id appears on that one task line only.

- Test placement risk, settled by running: T005's first `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64` proves that the WinUI adapter assembly loads in a plain xUnit process and that resolving the options, the provider and the view model works without a XAML thread; `FactoryWayfindingPage` and `FactoryMapControl` are named only through service descriptors. If type loading fails there, the card stops and records the fallback named in `research.md` D1 rather than claiming a pass. The test project's `TargetPlatformMinVersion` stays at the adapter's `10.0.19041.0`; dropping it to the Screenshots value would put the test project below the project it references.
