# verify-tasks report: Factory Wayfinding options contract (W12)

**Date**: 2027-01-02 · **Feature**: `specs/020-map-storage-options-contract` · **Branch**: `020-map-storage-options-contract` · **Base commit**: `c5f6287` · **Scope**: `all` (branch diff + uncommitted + untracked; git available, not shallow)
**Completed tasks parsed**: 22 (`T001`–`T021`, `T023`; `T022` is open by design)
**Fresh session advisory**: this run was executed in a session that did not perform `/speckit.implement`. Hooks: none registered under `before_verify-tasks` / `after_verify-tasks` in `.specify/extensions.yml`.

## Execution evidence gathered this run

| Command | Exit | Observed summary |
| --- | --- | --- |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` | 0 | guard `Source tripwire passed`; Wayfinding tests `Passed: 89, Failed: 0, Skipped: 0`; WinUI tests `Passed: 48, Failed: 0, Skipped: 0`; TestHost build `0 Warning(s) 0 Error(s)`; CLI validate + walk green |
| `pwsh -NoProfile -File eng/verify-ci.ps1` (full gate, Both) | 0 | `Local CI passed in 88.6s.` (layout, library verification, formatting, Spec Kit setup 33/33) |
| `python -B MTM_DeepSeek/tools/flow.py lint` | 0 | `51 cards, 180 checks. References and dependency graph passed.` |
| `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/... -c Release -p:Platform=x64 --no-build --list-tests` | 0 | 48 cases total: 30 `Service_FactoryWayfindingMapProviderTests`, 18 `ServiceCollectionExtensionsTests`, of which **10** are partial-pair `…_Throws…` tests |
| `Select-String -Pattern 'TODO\|FIXME\|HACK\|XXX'` over the two production files, options, provider, both new test classes, `TestSupport.cs`, both guides | – | no matches |
| `pwsh -NoProfile -File .specify/scripts/powershell/check-prerequisites.ps1 -Json` | 0 | `FEATURE_DIR=specs/020-map-storage-options-contract`; `spec.md`, `plan.md`, `tasks.md` present |

Not re-runnable read-only (historical receipts, checked for consistency with the tree instead): the T005/T009 red runs, the T017 deliberate break/revert runs, and the SonarQube MCP call (recorded `unavailable` with a local fallback in `mtm-mcp.json`).

## Summary scorecard

| Verdict | Count |
| --- | --- |
| ✅ VERIFIED | 22 |
| 🔍 PARTIAL (code) | 0 |
| 🔍 PARTIAL (record) | 0 |
| ⚠️ WEAK | 0 |
| ❌ NOT_FOUND | 0 |
| ⏭️ SKIPPED | 0 |

**Gate verdict: PASS — no phantom completions.** Every `[x]` task is backed by files in the tree, a diff in the `all` scope, and/or an executed green run re-performed in this session.

## Record errata (non-verdict-changing; fix before closing T022)

1. `specs/020-map-storage-options-contract/mtm-verification.md:125` — "the nine `AddFactoryWayfinding_WithA...Site..._Throws...` tests in `ServiceCollectionExtensionsTests`" is off by one: the class contains **10** partial-pair rejection tests (`--list-tests` shows 10 `_Throws` cases in that class; 18 cases in the class total).
2. `MTM_DeepSeek/.run/W12.json:6` (`results.W12.01`) — "plus 9 partial-pair tests pass" is the same off-by-one: **10** partial-pair tests pass.
3. Minor wording (no action strictly required): `tasks.md` T005 says the harness puts `map.json` and `floor.svg` in `maps/<site>` under the application base directory; `Service_FactoryWayfindingMapProviderTests.cs:578` `CreateValidatedSource` writes only `floor.svg` there (`map.json` is only in the temporary site folder, `CreateSite` line 609). The plan check only needs the plan file (`FactoryMapValidator.ValidatePlan`), so the red/green logic is unaffected.

## Verified items

| Task | Verdict | Evidence summary |
| --- | --- | --- |
| T001 | ✅ VERIFIED | `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj` matches the task exactly: net10.0-windows10.0.22621.0, min 10.0.19041.0 (= adapter), x64, win-x64, `WindowsPackageType None`, SDK 10.0.28000.87, IsPackable false, IsTestProject true, xunit 2.9.3, runner 3.1.5, Test.Sdk 18.7.0, WindowsAppSDK 2.7.0, BuildTools 10.0.28000.2957, DI 10.0.9, refs to adapter + Core, demo linked as `demo.json` + `floor.svg` |
| T002 | ✅ VERIFIED | `MTM_WinUI3_Library.Workflow_Screenshots.slnx` diff is exactly the 3 added lines with `<Platform Project="x64" />` |
| T003 | ✅ VERIFIED | `eng/verify-libraries.ps1` adds the `dotnet test …WinUI.Tests… -c Release -p:Platform=x64` line beside the existing Wayfinding test line; gate run executed it (`48 passed`) |
| T004 | ✅ VERIFIED | `eng/check-layout.py` applies `.WinUI.Tests` to both families; pins solution membership, `net10.0-windows10.0.22621.0`, references; `python -B eng/check-layout.py .` passed (inside verify-ci) |
| T005 | ✅ VERIFIED | `Service_FactoryWayfindingMapProviderTests` created, namespace `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`, temp-folder harness, unique site under `<BaseDirectory>/maps/<site>` removed in `Dispose`, reproduction test `LoadAsync_WithAValidatedMapBesideACompleteSitePair_PublishesTheValidatedMapPlanFolder` present and passing (see erratum 3) |
| T006 | ✅ VERIFIED | `Services/IService_FactoryWayfindingMapProvider.cs`: `ResolvePlanDirectory` deleted, `ResolveValidatedMapPlanDirectory` added (PlanDirectory → maps/`map.Site` → null); map-file branch publishes its own directory, site branch publishes `<SiteRoot>/<Site>`; losing sources never read; reload/cancel/failure paths untouched |
| T007 | ✅ VERIFIED | `Infrastructure/FactoryWayfindingOptions.cs` diff is XML documentation only — no member, default or type change; states precedence, losing-source rule, PlanDirectory validated-map-only, blank = not set, lone-half rejection |
| T008 (W12.01) | ✅ VERIFIED | 15 `LoadAsync_*` tests cover the full matrix: precedence combos, each source alone, equal text, whitespace, explicit PlanDirectory (validated uses it, file/site ignore it), no-site/no-plan → null, reload generation; all pass |
| T009 | ✅ VERIFIED | `ServiceCollectionExtensionsTests` created with the lone-`SiteRoot`-beside-`MapFilePath` reproduction asserting `ArgumentException` naming both settings |
| T010 | ✅ VERIFIED | File moved (root file gone, `RM` rename in git); namespace was already `…Infrastructure`; diff vs `c5f6287` shows only the two doc blocks, the partial-pair guard ahead of the zero-source guard, and `hasSite = hasSiteRoot && hasSiteName`; zero-source message and the three range checks byte-identical; registrations unchanged |
| T011 | ✅ VERIFIED | 10 partial-pair `_Throws` tests (lone SiteRoot/Site alone and beside validated map, map file, every source + two whitespace cases) assert both names, the missing half, `ParamName == "configure"`, unchanged collection; complete pair registers |
| T012 (W12.02) | ✅ VERIFIED | Reflection pin of namespace/type/two overloads; eight option properties; Infrastructure namespace exposes only the two types; both overloads give identical descriptors; real `BuildServiceProvider` + `CreateScope` `Assert.Same` for options/provider, session visible across; view model fresh per resolution; page/control transient descriptors only |
| T013 (W12.03) | ✅ VERIFIED | Zero-source verbatim message (unset + blank), each source alone, two/three sources register (winner asserted by the T008 load tests in the same class), partial pair rejected, direct Core services only with ValidatedMap, three range checks incl. 5-case GPS theory — all 30 provider cases pass |
| T014 | ✅ VERIFIED | `docs/factory-wayfinding/README.md` diff replaces "Configure one source" with the precedence rule, plan folder per source, PlanDirectory scope, lone-half rejection with the exact messages, validated-map-only direct registrations, and the new test command; no stale wording remains |
| T015 | ✅ VERIFIED | `README.md` diff: project table row, tested-commands entry, "WinUI surfaces" paragraph with precedence, partial-pair rejection, validated-map-only Core registrations |
| T016 | ✅ VERIFIED | Solution build + `dotnet format --verify-no-changes` re-run green inside `verify-ci` (exit 0); no TODO/FIXME/HACK/XXX in the named files; SonarQube limitation recorded honestly in the report and `mtm-mcp.json` |
| T017 | ✅ VERIFIED | Gate output re-confirmed: new project's `dotnet test` line runs with `48` passing; `check-layout.py` logic produces `Solution missing MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` when the entry is dropped (verified by reading the script); slnx diff is exactly the 3 added lines; break/revert runs are historical receipts consistent with the tree |
| T018 | ✅ VERIFIED | Report holds the check-to-test map (each `W12.0x` named once there, lines 117/127/137), the combination contract, red-then-green receipts for T005/T009, untouched-files observation, docs-vs-data-model review; see erratum 1 |
| T019 | ✅ VERIFIED | `mtm-mcp.json` has `card: W12` and all five servers with the fields required by `MTM_DeepSeek/MCP.md` for each status (`serena`/`microsoft-learn` used; `context7`/`winapp` out-of-scope with reason; `sonarqube` unavailable with reason+fallback+result) |
| T020 | ✅ VERIFIED | `MTM_DeepSeek/.run/W12.json` bound (`feature_dir` set, status open), one result per check key, six `evidence_files` incl. both test classes and the report, exact commands with counts/exit codes; see erratum 2 |
| T021 | ✅ VERIFIED | `MTM_DeepSeek/tasks/W12.md` diff is only `[ ]` → `[x]` on W12.01–W12.03; ids and wording unchanged |
| T023 | ✅ VERIFIED | `verify-ci.ps1` exit 0 re-run (88.6 s, full gate with the WinUI tests inside it); `flow.py lint` exit 0 re-run (51 cards, 180 checks); commands/counts/exit codes written into §6 of the report |

Machine-parseable verdict lines:

| T001 | ✅ VERIFIED | csproj matches every pinned property and package |
| T002 | ✅ VERIFIED | slnx adds the project with x64 platform |
| T003 | ✅ VERIFIED | verify-libraries.ps1 executes the new project; 48 pass |
| T004 | ✅ VERIFIED | check-layout.py pins the new project; layout passes |
| T005 | ✅ VERIFIED | test class + harness + reproduction present and green |
| T006 | ✅ VERIFIED | ResolveValidatedMapPlanDirectory replaces ResolvePlanDirectory |
| T007 | ✅ VERIFIED | XML docs only, no member/default/type change |
| T008 | ✅ VERIFIED | 15 precedence and plan-folder tests pass |
| T009 | ✅ VERIFIED | lone SiteRoot reproduction present |
| T010 | ✅ VERIFIED | moved to Infrastructure, guard added, ranges byte-identical |
| T011 | ✅ VERIFIED | 10 partial-pair rejection tests pass |
| T012 | ✅ VERIFIED | namespace, overloads, eight options, scopes pinned |
| T013 | ✅ VERIFIED | zero/one/multi/incomplete + direct Core + range checks pass |
| T014 | ✅ VERIFIED | host guide updated and matches runtime |
| T015 | ✅ VERIFIED | root README updated and matches runtime |
| T016 | ✅ VERIFIED | build, format, marker scan, CI green; SonarQube limitation recorded |
| T017 | ✅ VERIFIED | gate runs new tests; layout failure path confirmed by script logic |
| T018 | ✅ VERIFIED | check-to-test map + receipts + doc review present (erratum: fifteen vs ten count wording) |
| T019 | ✅ VERIFIED | five MCP dispositions per MCP.md schema |
| T020 | ✅ VERIFIED | W12.json bound with per-check results and receipts (erratum: count wording) |
| T021 | ✅ VERIFIED | three card boxes ticked, wording unchanged |
| T023 | ✅ VERIFIED | verify-ci exit 0, flow lint exit 0, recorded in report |

## Flagged items

None. No `NOT_FOUND`, `PARTIAL (code)`, `PARTIAL (record)` or `WEAK` verdicts. The three record errata above are wording/count inaccuracies inside the evidence artifacts; they do not change any task verdict, but the two off-by-one counts should be corrected (`nine` → `ten` / `9` → `10`) before the T022 gate lines are recorded.

## Unassessable items

None.
