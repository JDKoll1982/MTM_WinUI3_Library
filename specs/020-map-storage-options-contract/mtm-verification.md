# Verification report: Factory Wayfinding options contract (W12)

**Feature**: `specs/020-map-storage-options-contract` · **Card**: W12 (map-storage) · **Branch**: `020-map-storage-options-contract` · **Base commit**: `c5f6287`

**Scope built**: WinUI adapter registration and map provider, options XML documentation, a new Windows-targeted xUnit project `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`, the host guide and the root README.
**New files**: `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj`, `Service_FactoryWayfindingMapProviderTests.cs`, `ServiceCollectionExtensionsTests.cs`, `TestSupport.cs`.

**Files left untouched**: `MTM_WinUI3_Library.Factory_Wayfinding.Core`, `*.Cli`, `MTM_WinUI3_Library.Factory_Wayfinding.Tests`, `MTM_WinUI3_Library.Factory_Wayfinding.TestHost`, `ViewModels/ViewModel_FactoryWayfinding.cs`, `Factory_Wayfinding_Spec.md`, and the C08/E02/F02 Screenshots sources. `git diff --stat c5f6287` lists only the registration and provider files, `Infrastructure/FactoryWayfindingOptions.cs`, the solution, both guides, `eng/check-layout.py`, `eng/verify-libraries.ps1` and the card checkboxes in `MTM_DeepSeek/tasks/W12.md`; the new test project, the feature folder and `MTM_DeepSeek/.run/W12.json` are the only new paths.

**Who owns which section**: sections 1 to 7 and 9 were written by the implement step from runs it performed. Section 8 names the four local review gates, which the orchestrator dispatches as independent agents after implement; their lines stay `pending` here until those agents run.

## 1. Build and formatting hygiene (T016)

| Check | Command | Exit | Observation |
| --- | --- | --- | --- |
| Solution build | `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo` | 0 | `Build succeeded. 0 Warning(s) 0 Error(s)`, 13.10 s, the new test project compiled inside the solution |
| Formatting | `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` | 0 | no files reported; only the tool's workspace-loading warning line |
| TODO/FIXME/HACK/XXX scan | `rg -n "TODO|FIXME|HACK|XXX"` over the two production files, the map provider, both new test classes, the two guides and the four wired files | 1 | no matches (ripgrep exit 1 means nothing found) |
| SonarQube | sonarqube MCP `search_my_sonarqube_projects` | n/a | the connected server lists three projects (`MTM_Waitlist`, `MTM_WIP_Application`, `MTM_Receiving_Application`); none covers `MTM_WinUI3_Library`, so no server-side findings exist for the touched files. Recorded as `unavailable` with a local-analyzer fallback in [mtm-mcp.json](./mtm-mcp.json) |

One warning was produced during the work and fixed before this section was written: `xUnit2013` (`Assert.Equal(1, services.Count)`) in `ServiceCollectionExtensionsTests`; it became `var remaining = Assert.Single(services); Assert.Equal(typeof(string), remaining.ServiceType);`. Every later build reported 0 warnings.

## 2. Failing reproduction, then the fix

### 2.1 W12.01 plan-folder coupling (T005 red, T006 green)

Test: `Service_FactoryWayfindingMapProviderTests.LoadAsync_WithAValidatedMapBesideACompleteSitePair_PublishesTheValidatedMapPlanFolder`.

Against the unmodified provider (`dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64`, exit 1):

```text
Failed MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.Service_FactoryWayfindingMapProviderTests.LoadAsync_WithAValidatedMapBesideACompleteSitePair_PublishesTheValidatedMapPlanFolder [233 ms]
  Error Message:
   Assert.Equal() Failure: Strings differ
  Expected: "C:\\Users\\johnk\\Source\\repos\\MTM_WinUI3_Li"···
  Actual:   "C:\\Users\\johnk\\AppData\\Local\\Temp\\factory"···
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 241 ms
```

Both candidate plan folders held `map.json` and `floor.svg`, so the load succeeded either way and only the published `FactoryWayfindingSession.PlanDirectory` differed: the provider took the losing site pair's folder instead of `maps/<ValidatedMap.Site>`.

After deleting `ResolvePlanDirectory(FactoryMap, string?)` and adding `ResolveValidatedMapPlanDirectory(FactoryMap)` in `Services/IService_FactoryWayfindingMapProvider.cs` (same command, exit 0):

```text
Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1, Duration: 71 ms
```

### 2.2 W12.01 / W12.03 partial-pair acceptance (T009 red, T010 green)

Test: `ServiceCollectionExtensionsTests.AddFactoryWayfinding_WithALoneSiteRootBesideAMapFilePath_ThrowsNamingBothSettings`.

Against the unmodified guard (same project, `--filter "FullyQualifiedName~ServiceCollectionExtensionsTests"`, exit 1):

```text
Failed MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.ServiceCollectionExtensionsTests.AddFactoryWayfinding_WithALoneSiteRootBesideAMapFilePath_ThrowsNamingBothSettings [11 ms]
  Error Message:
   Assert.Throws() Failure: No exception was thrown
Expected: typeof(System.ArgumentException)
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 19 ms
```

After `git mv MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs MTM_WinUI3_Library.Factory_Wayfinding/Infrastructure/ServiceCollectionExtensions.cs` and adding the partial-pair guard ahead of the zero-source guard, the range checks and the first `AddSingleton` (exit 0):

```text
Passed!  - Failed:     0, Passed:    16, Skipped:     0, Total:    16, Duration: 159 ms
```

### 2.3 Correction made while writing the precedence matrix (T008)

The first run of the T008 matrix reported 4 failures of 15; all four were the test's own fault, not the product's: `FactoryMap` is a record whose members are arrays, so record equality compared array references and a map loaded from disk is never equal to the map the test serialized. Those assertions now compare `Site` and `Floors.Length`, and `Assert.Same` is used only where the provider republishes the same validated instance. Re-run: `Passed! - Failed: 0, Passed: 15, ...`.

## 3. Gate receipts (T017)

The new Windows-targeted project loads the WinUI adapter cleanly in a plain xUnit process: it builds a `ServiceProvider`, resolves the options, the provider and `ViewModel_FactoryWayfinding` (a real resolution, not a descriptor), and calls `LoadAsync` and `CreateScope` with no XAML thread. `FactoryWayfindingPage` and `FactoryMapControl` are only named in `typeof` and read from `ServiceDescriptor`; they are never constructed. No fallback from `research.md` D1 was needed.

**Runs the new project** — `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding`, exit 0:

```text
python -B eng/wayfinding/guard.py .
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -c Release -p:Platform=x64 --nologo
Passed!  - Failed:     0, Passed:    89, Skipped:     0, Total:    89, Duration: 1 s - MTM_WinUI3_Library.Factory_Wayfinding.Tests.dll (net10.0)
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64 --nologo
Passed!  - Failed:     0, Passed:    48, Skipped:     0, Total:    48, Duration: 195 ms - MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.dll (net10.0)
dotnet build MTM_WinUI3_Library.Factory_Wayfinding.TestHost/MTM_WinUI3_Library.Factory_Wayfinding.TestHost.csproj -c Release -p:Platform=x64 --nologo
    0 Warning(s)
    0 Error(s)
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli/... -- validate maps/demo/map.json F1 dock rack
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli/... -- walk maps/demo/map.json a12
EXIT=0
```

The block above is the T017 run. The independent gate agents re-ran the same project at 48 tests (verify.run: `Passed: 48, Failed: 0`, 190 ms; review.run: 48/48), and the final gate run after the section 8 follow-ups printed `Passed: 50, Failed: 0, Skipped: 0, Total: 50` (207 ms).

**Fails when the new tests fail** — with `Assert.Equal("demo", options.Site)` temporarily changed to `"broken-on-purpose"` in `ServiceCollectionExtensionsTests.cs`, the same command exited 1:

```text
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64 --nologo
  Error Message:
Expected: "broken-on-purpose"
Failed!  - Failed:     1, Passed:    47, Skipped:     0, Total:    48, Duration: 193 ms - MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.dll (net10.0)
     | dotnet exited 1
EXIT=1
```

**Fails when the project is dropped from the solution** — with the new `<Project>` entry removed from `MTM_WinUI3_Library.Workflow_Screenshots.slnx`:

```text
python -B eng/check-layout.py .
Solution missing MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests
CHECK_LAYOUT_EXIT=1
```

Both edits were restored; `python -B eng/check-layout.py .` printed `Layout checks passed` (exit 0), `git diff -- MTM_WinUI3_Library.Workflow_Screenshots.slnx` is exactly the three added lines, and the gate re-ran green (`Passed! ... 89` and `Passed! ... 48`, `0 Warning(s) 0 Error(s)`, `EXIT=0`).

## 4. Check-to-test map (T018)

The contract every check reads from is the combination table in [data-model.md](./data-model.md): validated map over map file path over a complete `SiteRoot` + `Site` pair; a partial pair rejected whatever else is set; a blank value counts as not set; only a validated map registers `FactoryMap`, `IAssetSearchService` and `IRouteService`.

### W12.01 — documented precedence, partial-pair rejection, file/site/validated paths (T008, with the pair half on T011)

File: `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/Service_FactoryWayfindingMapProviderTests.cs` (T008) and `ServiceCollectionExtensionsTests.cs` (T011). All of them drive the public `AddFactoryWayfinding` registration and `IService_FactoryWayfindingMapProvider.LoadAsync` over isolated temporary folders holding the linked synthetic demo map, with unique site names and an application `maps/<site>` folder removed after each test.

- Precedence: `LoadAsync_WithAValidatedMapBesideACompleteSitePair_PublishesTheValidatedMapPlanFolder`, `LoadAsync_WithAValidatedMapAndAMapFilePath_PublishesTheValidatedMapAndNeverOpensTheFile`, `LoadAsync_WithAMapFileAndACompleteSitePair_PublishesTheMapFileAndNeverOpensTheSite`, `LoadAsync_WithAllThreeSources_PublishesTheValidatedMapAndOpensNoLosingSource` (the losing map file holds `{ not a map` and the losing site folder does not exist), `LoadAsync_WithTwoSourcesHoldingEqualText_StillObeysPrecedence`, `LoadAsync_WithWhitespaceOnlySourceSettings_TreatsThemAsNotSet`, `LoadAsync_WithAWhitespaceMapFilePathBesideASitePair_UsesTheSitePair`.
- Each source alone and its plan folder: `LoadAsync_WithAValidatedMapAlone_PublishesThatMapAndItsApplicationPlanFolder`, `LoadAsync_WithAMapFileAlone_PublishesThatMapAndItsOwnFolder`, `LoadAsync_WithACompleteSitePairAlone_PublishesTheSiteMapAndItsSiteFolder`.
- Explicit plan directory: `LoadAsync_WithAValidatedMapAndAnExplicitPlanDirectory_PublishesThatDirectory`, `LoadAsync_WithAMapFileAndAnExplicitPlanDirectory_IgnoresThePlanDirectory`, `LoadAsync_WithASitePairAndAnExplicitPlanDirectory_IgnoresThePlanDirectory`.
- No site and no plan directory: `LoadAsync_WithAValidatedMapThatHasNoSiteAndNoPlanDirectory_PublishesNoPlanFolder`; reload: `LoadAsync_Reload_KeepsTheSameSourceAndPublishesTheNextGeneration`.
- Partial pair: the ten `AddFactoryWayfinding_WithA...Site..._Throws...` tests in `ServiceCollectionExtensionsTests`, covering a lone `SiteRoot` and a lone `Site` alone and beside a validated map, a map file path and every other source, plus the whitespace cases; each asserts the message names `SiteRoot`, `Site` and the missing half, `ParamName == "configure"`, and that the caller's service collection still holds exactly its one pre-existing descriptor.

### W12.02 — namespace compatibility, both overloads, nested scopes, no new public default (T012)

File: `ServiceCollectionExtensionsTests.cs`.

- `ServiceCollectionExtensions_KeepsItsNamespaceAndExactlyTheTwoAddFactoryWayfindingOverloads` (reflection over the public surface: namespace, type, exactly two overloads with the published parameter types and return type).
- `FactoryWayfindingOptions_ExposesExactlyTheEightExistingOptions` and `InfrastructureNamespace_ExposesOnlyTheOptionsAndTheRegistrationType` (no new option, enum or strict mode).
- `AddFactoryWayfinding_BothOverloadsConfiguredTheSameWay_RegisterTheSameServices` (identical descriptor sets from both overloads).
- `AddFactoryWayfinding_ResolvedFromANestedScope_SeesTheSameOptionsProviderAndSessionAsTheRoot` (real `BuildServiceProvider` and `CreateScope`, `Assert.Same` for options and provider, a session published through the scope is the root's `Current`).
- `AddFactoryWayfinding_ViewModel_IsCreatedPerResolution`, `AddFactoryWayfinding_PageAndControl_AreTransientRegistrationsOfTheirOwnTypes` (page and control read from `ServiceDescriptor`, never constructed).

### W12.03 — zero, one, multiple and incomplete sources, direct Core registrations (T013)

File: `Service_FactoryWayfindingMapProviderTests.cs`.

- Zero sources: `AddFactoryWayfinding_WithNoSourceSet_ThrowsTheDocumentedZeroSourceMessage`, `AddFactoryWayfinding_WithEverySourceBlankOrWhitespace_ThrowsTheDocumentedZeroSourceMessage`, both asserting the verbatim text `Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.` and an empty collection afterwards.
- One, two and three sources: `AddFactoryWayfinding_WithEachSourceAlone_RegistersAndResolvesTheAlwaysRegisteredServices`, `AddFactoryWayfinding_WithTwoAndThreeSourcesTogether_Registers`.
- Incomplete: `AddFactoryWayfinding_WithAPartialSitePair_ThrowsNamingBothSettings`.
- Direct Core registrations: `AddFactoryWayfinding_WithAValidatedMap_RegistersTheDirectCoreServices` (the same `FactoryMap` instance, plus `IAssetSearchService` and `IRouteService` resolve) against `AddFactoryWayfinding_WithAMapFilePath_RegistersNoDirectCoreService` and `AddFactoryWayfinding_WithACompleteSitePair_RegistersNoDirectCoreService` (all three resolve to `null` while options, provider and view model still resolve and the page and control keep their transient descriptors).
- Range checks: `AddFactoryWayfinding_WithASearchLimitBelowOne_...`, `AddFactoryWayfinding_WithANegativeSearchDebounce_...` and the five-case theory `AddFactoryWayfinding_WithAnInvalidMaximumGpsAccuracy_...` (`NaN`, ±infinity, `0`, `-5`).

### Totals

`MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`: **50 passed, 0 failed, 0 skipped** at closeout — the implement run and the three gate agents that re-ran it before the section 8 follow-ups measured **48 passed** (30 in `Service_FactoryWayfindingMapProviderTests`, 18 in `ServiceCollectionExtensionsTests`); the two extra cases are `LoadAsync_WithACancelledToken_ThrowsTheCancellationExceptionUnchanged` and `LoadAsync_WithASiteNameThatHasPathSeparators_ReportsAMapLoadIssueAndPublishesNothing`, and the nested-scope test now also resolves `ViewModel_FactoryWayfinding` inside the scope. `MTM_WinUI3_Library.Factory_Wayfinding.Tests`: **89 passed, 0 failed, 0 skipped** — unchanged from the baseline recorded in the plan.

### Documentation against the data model

`docs/factory-wayfinding/README.md`, `README.md`, the `FactoryWayfindingOptions` XML docs and both `AddFactoryWayfinding` overload summaries were read against the combination table in [data-model.md](./data-model.md). No sentence still says "configure one source" or "exactly one local map source"; the precedence order, the losing-source rule (including the plan folder), `PlanDirectory` as a validated-map-only setting, the blank-counts-as-not-set rule, the lone-half rejection with the missing half named, the verbatim zero-source message and the validated-map-only `FactoryMap`/`IAssetSearchService`/`IRouteService` registrations now match the runtime in every row.

## 5. MCP dispositions (T019)

Recorded with their actual observations in [mtm-mcp.json](./mtm-mcp.json): `serena` used (post-move symbol and reference check of `AddFactoryWayfinding`), `microsoft-learn` used (the .NET dependency injection article for singleton and scope semantics), `context7` out of scope (no third-party API touched), `winapp` out of scope (no screen changes), `sonarqube` unavailable with the local analyzer, test and format fallback.

## 6. Local gate and flow lint (T023)

| Command | Exit | Observation |
| --- | --- | --- |
| `pwsh -NoProfile -File eng/verify-ci.ps1` | 0 | `Local CI passed in 93.5s`: layout `PASS (0.1s)`; library verification `PASS (69.5s)` with, inside it, the Wayfinding guard, `89` existing Wayfinding tests, `48` new WinUI tests, the TestHost build (`0 Warning(s) 0 Error(s)`), the CLI validate and walk runs, `335` Screenshots tests and `150` Screenshots WinUI tests; formatting `PASS (20.4s)`; Spec Kit setup `PASS (3.5s)` |
| `pwsh -NoProfile -File eng/verify-ci.ps1` (final run after the section 8 follow-ups) | 0 | `Local CI passed in 85.1s`: layout `PASS (0.1s)` (`Layout checks passed`); library verification `PASS (61.7s)` — Wayfinding `89` passed, new WinUI `50` passed (207 ms), TestHost build `0 Warning(s) 0 Error(s)`, CLI validate and walk, Screenshots `335` passed, Screenshots WinUI `150` passed, builds `0 Warning(s) 0 Error(s)`; formatting `PASS (20.0s)`; Spec Kit setup `PASS (3.3s)`, all 33 checks passed |
| `python -B MTM_DeepSeek/tools/flow.py lint` | 0 | `51 cards, 180 checks. References and dependency graph passed.` |

## 7. Requirements check run by the implement step

A fresh worker that received only the thirteen Functional Requirements, the diff of this change and the project conventions returned `met` on all thirteen requirements, with no `missing`, `at risk` or `conflict` line in its first answer. Two observations it raised are recorded here rather than fixed:

- FR-001's "chosen once at registration" is satisfied by the registration guard rejecting bad combinations, while the provider still re-derives the winning branch from the singleton `FactoryWayfindingOptions` on each `LoadAsync`; a host that mutated the options object after registration would change the source. The spec's own contract keeps the options immutable in practice, and no requirement asks for a frozen snapshot.
- `ViewModel_FactoryWayfinding.ResolvePlanDirectory` keeps its fallbacks (research decision D7); it reads `session.PlanDirectory` first, and the provider now publishes a non-null plan folder for every branch that can produce a session except a validated map with neither a plan directory nor a site name.

## 8. Local review gates (T022) — independent agents dispatched by the orchestrator

Each gate below was run by its own independent agent after the implement step ended; the receipts are their observations, not the implement step's.

```text
verify-tasks: PASS 22/22 ticked tasks verified against tree; re-ran WinUI.Tests 48/48, Wayfinding.Tests 89/89, verify-libraries exit 0, verify-ci exit 0 (88.6s), flow lint exit 0; record errata: partial-pair test count is 10 not 9
verify.run: PASS 48/48 WinUI tests + 89/89 Core, build 0 warnings, verify-ci exit 0 (85.3s), 13/13 FRs evidenced
review.run: PASS approve-with-notes; verify-ci exit 0 in 86.4s, 48/48 new WinUI tests + 89/89 Wayfinding, layout/format/33 setup checks green, 0 High 0 Medium
tdd.verify: PASS independent audit only — installed speckit.tdd.verify is BLOCKED (no .specify/memory/tdd-profile.md, no tdd/test-list.md, no tdd/cycle-log.md); 48/48 tests pass exit 0, 7 of 7 deliberate mutants caught incl. pre-card revert of the plan-folder and partial-pair fixes, test-first order LIKELY not PROVEN (all work uncommitted over c5f6287)
```

Gate findings and what the orchestrator did with them:

- **verify-tasks** (22/22 verified, no phantoms; report at [verify-tasks-report.md](./verify-tasks-report.md)) reported two record errata: the partial-pair `_Throws` tests in `ServiceCollectionExtensionsTests` are **ten**, not nine. Both corrected before the remaining gates ran: the count sentence in section 4 and `MTM_DeepSeek/.run/W12.json` (`results.W12.01`). Its cosmetic note that T005 says the fixture writes `map.json` and `floor.svg` into `maps/<site>` while `CreateValidatedSource` writes only `floor.svg` is left as task history; plan validation reads only the plan file, so the red/green logic is unaffected.
- **verify.run** returned PASS with 0 CRITICAL/HIGH/MEDIUM and 7 LOW observations: G1 "chosen once at registration" wording versus per-load re-derivation; G2 the test `Dispose()` recursive `<BaseDirectory>/maps` delete; G3/G4 task wording; G5 page/control pinned by descriptor only (documented limitation, never claimed as resolved); G6 two untouched spec edge cases untested (cancelled load, unsafe site name); G7 constitution command list does not name the new test project. The two untouched edge cases G6 were added as the two new tests named in section 4; G5 and G7 are recorded limitations, not defects.
- **review.run** returned approve-with-notes, 0 High, 0 Medium, 6 Low, and judged G2 not must-change while recommending hardening. The orchestrator applied these follow-ups and re-ran the checks:
  1. `AGENTS.md` project map row and test command for `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`.
  2. Per-test cleanup: `Service_FactoryWayfindingMapProviderTests` records the application `maps/<site>` folders it creates in `_applicationFolders` and `Dispose()` deletes only those, then removes the bin `maps` folder only when empty — no recursive whole-tree delete; the redundant first phase of `DeleteDirectory` was folded into `DeleteEmptyDirectory`.
  3. Wording aligned with the runtime in all four places (`FactoryWayfindingOptions` XML docs, both `AddFactoryWayfinding` summary blocks, `docs/factory-wayfinding/README.md`, root `README.md`): one precedence, enforced at registration and applied at every load.
  4. `AddFactoryWayfinding_ResolvedFromANestedScope_SeesTheSameOptionsProviderAndSessionAsTheRoot` now also resolves `ViewModel_FactoryWayfinding` from the root and from the scope and asserts they are different instances, so the nested-scope rule covers the view model as well as options and provider identity.
  5. Two edge tests added to `Service_FactoryWayfindingMapProviderTests`: a cancelled token propagates `OperationCanceledException` unchanged and publishes no session; a site pair whose `Site` holds path separators reports one `MAP_LOAD_FAILED` issue naming the simple-folder-name rule and publishes nothing.
  After these edits: new WinUI tests **50 passed, 0 failed** (exit 0, 207 ms), `dotnet format --verify-no-changes` exit 0, and the full `eng/verify-ci.ps1` exit 0 in 85.1s as recorded in section 6.
- **tdd.verify** installed command is BLOCKED at Phase 0 because the repository has no `.specify/memory/tdd-profile.md` and the feature has no `tdd/test-list.md` or `tdd/cycle-log.md` (the same repository-wide state recorded by cards 014–019). Its independent audit ran in a throwaway copy under `%TEMP%`: 7 of 7 deliberate mutants were caught (reverting the plan-folder fix, disabling the partial-pair guards, making the map-file branch honour `PlanDirectory`, letting a map file outrank a validated map, counting whitespace as set, making the provider transient, resolving `maps/` for a blank site); the temp copy was deleted and the repository was unchanged. Test-first ordering is rated LIKELY rather than PROVEN because the whole card was uncommitted while the audit ran. Its MED findings were dispositioned as: root `README.md` wording fixed (follow-up 3); nested-scope view-model resolution added (follow-up 4); cancellation and unsafe-site edge tests added (follow-up 5); the eager multi-configuration tests (`WithEachSourceAlone_...`, `WithTwoAndThreeSourcesTogether_...`) and the duplicated `Describe`/`DescribeLoad` helpers are left as-is — each configuration still reports its own assertion failure message, the helpers are three lines each, and neither affects whether the card behaviours are pinned.

## 9. Implementation review at the risk tier the change set (implement step 8)

`python3 .specify/extensions/companion/scripts/write-context.py --feature-dir specs/020-map-storage-options-contract --risk` printed `Review depth: normal (14 files changed)`, so one independent read-only reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and then the diff.

| Reviewer finding | Disposition |
| --- | --- |
| Both new test classes carried the same five-descriptor assertion helpers and two copies of the demo-map loader | Accepted. Extracted `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/TestSupport.cs` (`DemoMaps.Load`, `RegistrationAssertions.AlwaysRegistered`, `RegistrationAssertions.Transient`) and both classes call it; the test count is unchanged at 48 |
| `_applicationMapFolders` and its cleanup loop in `Service_FactoryWayfindingMapProviderTests` were dead, because the recursive `DeleteDirectory(<BaseDirectory>/maps)` that follows removes the same tree | Accepted and deleted |
| The range-check tests pin validation the card did not change | Declined. FR-007 requires the range checks to stay and tasks.md T013 names those exact three assertions, so they stay in the file T013 names |
| The partial-pair test in the provider class repeats one in the registration class | Declined. tasks.md T013 requires the W12.03 task to assert that a partial pair is rejected with a message naming both settings, and names `Service_FactoryWayfindingMapProviderTests.cs` as its file |
| Already there: `Path.GetFullPath(_options.PlanDirectory)` in the validated branch, and the same call in `ViewModel_FactoryWayfinding`, are not inside a try/catch while the file and site branches are | Not changed. The line only moved within the rewritten method, the behaviour is the same as before the card, and the card's non-goals exclude changing how load failures are reported |
| Question: the docs say the source is chosen once at registration while `LoadAsync` re-reads the options object | Recorded as a concern in `.spec-context.json` and in section 7 |
| Question: why the tests write `maps/<site>` under the test binary's application base directory | That is the documented production plan folder for a validated map (FR-002 and the data-model table), so the fixture creates it there and removes it afterwards |

The implement step's reviewer deleted `_applicationMapFolders` as dead because the tree delete that followed removed the same folders; the later `review.run` gate judged the whole-tree delete a residual hazard and the orchestrator reinstated per-test tracking as `_applicationFolders` with the tree delete gone (section 8, follow-up 2). The implement step's concern that "the docs say the source is chosen once at registration while `LoadAsync` re-reads the options object" was resolved by wording the four doc sites as one precedence enforced at registration and applied at every load (section 8, follow-up 3); the runtime behaviour did not change.
