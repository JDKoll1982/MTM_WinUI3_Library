# Verification report: Position freshness in active sessions (W02)

**Feature**: `specs/021-position-freshness` · **Card**: W02 (origin-policy) · **Branch**: `021-position-freshness` · **Base commit**: `263bebc`

**Scope built**: Core `PositionFreshnessResolver` plus `PositionPolicy.MaximumAge`, the `ViewModel_FactoryWayfinding` wiring (optional `TimeProvider`, `AttachDispatcher`, `EndPositionSession`, outcome application), two lines in `FactoryWayfindingPage.xaml.cs`, the hand-written `FakeTimeProvider` linked into the WinUI test project, the new Core and WinUI test classes, and the positioning paragraph in `docs/factory-wayfinding/README.md`.

**New files**: `MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs`, `MTM_WinUI3_Library.Factory_Wayfinding.Tests/FakeTimeProvider.cs`, `MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs`, `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs`, `specs/021-position-freshness/mtm-verification.md`, `specs/021-position-freshness/mtm-mcp.json`.

**Modified files**: `MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs`, `MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_Factory_Wayfinding.cs`, `MTM_WinUI3_Library.Factory_Wayfinding/Views/FactoryWayfindingPage.xaml.cs`, `MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionPolicyTests.cs`, `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj`, `docs/factory-wayfinding/README.md`, `MTM_DeepSeek/tasks/W02.md`, `MTM_DeepSeek/.run/W02.json`.

**Files left untouched**: `FactoryMapControl.xaml.cs`, `FactoryWayfindingPage.xaml`, `OriginPolicy.cs`, the map schema and validator, map store, route service, search, calibration, CLI, TestHost, `Factory_Wayfinding_Spec.md`, package references and `.gitignore` (already covers `bin/`, `obj/`, `TestResults/`, `artifacts/`). `git status --short` lists only the files above plus `specs/021-position-freshness/`.

**Who owns which section**: sections 1 to 7 and 9 were written by the implement step from runs it performed. Section 8 names the four local review gates, which the orchestrator dispatches as independent agents after implement; their lines stay pending here.

## 1. Build and formatting hygiene (T013)

| Check | Command | Exit | Observation |
| --- | --- | --- | --- |
| Solution build | `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo` | 0 | `Build succeeded. 0 Warning(s) 0 Error(s)`, 14.50 s, every project including both Wayfinding test projects and the TestHost |
| Formatting | `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` | 0 | no files reported; only the tool's workspace-loading warning line |
| TODO/FIXME/HACK/XXX scan | `rg -n "TODO|FIXME|HACK|XXX"` over `Positioning.cs`, `PositionFreshness.cs`, `ViewModel_FactoryWayfinding.cs`, `FactoryWayfindingPage.xaml.cs`, `FakeTimeProvider.cs`, `PositionFreshnessResolverTests.cs`, `PositionPolicyTests.cs`, `ViewModel_FactoryWayfindingPositionTests.cs`, the WinUI test csproj and `docs/factory-wayfinding/README.md` | 1 | no matches (ripgrep exit 1 means nothing found) |
| SonarQube | sonarqube MCP `search_my_sonarqube_projects` | n/a | the connected server lists three projects (`MTM_Waitlist`, `MTM_WIP_Application`, `MTM_Receiving_Application`); none covers `MTM_WinUI3_Library`, so no server-side findings exist for the touched files. Recorded as `unavailable` with a local-analyzer fallback in [mtm-mcp.json](./mtm-mcp.json) |

## 2. Failing reproduction, then the fix

### 2.1 W02.01 stale host sample accepted (T003 red, T008 green)

Test: `ViewModel_FactoryWayfindingPositionTests.SetPositionAsync_WithOnlyStaleReadings_LeavesNoCurrentPositionAndNoRoute`.

Against the unmodified view model (`dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64 --nologo --filter "FullyQualifiedName~ViewModel_FactoryWayfindingPositionTests"`, exit 1):

```text
[xUnit.net 00:00:00.18]     MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.ViewModel_FactoryWayfindingPositionTests.SetPositionAsync_WithOnlyStaleReadings_LeavesNoCurrentPositionAndNoRoute [FAIL]
  Failed MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.ViewModel_FactoryWayfindingPositionTests.SetPositionAsync_WithOnlyStaleReadings_LeavesNoCurrentPositionAndNoRoute [69 ms]
  Error Message:
   Assert.Null() Failure: Value is not null
Expected: null
Actual:   PositionSample { Source = Beacon, FloorId = F1, X = 74, Y = 30, Timestamp = 1/2/2027 11:40:05 AM +00:00, Accuracy = , Zone = E, CheckpointId = , Latitude = , Longitude = , BeaconId = b, Rssi = -62 }
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 79 ms - MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.dll (net10.0)
```

`SetPositionAsync` validated only through `OriginPolicy`, which never reads `Timestamp`, so the stale beacon sample became `CurrentPosition`. The red test also proved the stale path was routed from: `SetPositionAsync` had calculated a route and steps after the satellite sample arrived.

T003 inspection of the two drift items that could not be asserted before the seams existed:

- No `TimeProvider` and no clock-driven timer existed in Core or the adapter: `PositionPolicy.Resolve` took a `DateTimeOffset now` parameter whose only caller was `PositionPolicyTests.cs`, and the only `CreateTimer` in the WinUI project was the page's scroll-commit `DispatcherQueueTimer`.
- No window-scoped pin existed: `PositionPolicy.Resolve`'s `pinned` parameter was passed only by `PositionPolicyTests.cs`; the view model held no pin and no resolver.

After the T006, T007, T008 and T009 changes the same filtered run passed (part of `Passed! - Failed: 0, Passed: 53, Skipped: 0, Total: 53, Duration: 216 ms`), with no further edit to the T003 test.

### 2.2 W02.01 Core contract (T004, T005 compile-red, T006-T008 green)

`dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -c Release -p:Platform=x64 --nologo` against the unchanged Core, exit 1:

```text
PositionPolicyTests.cs(48,68): error CS0117: 'PositionPolicy' does not contain a definition for 'MaximumAge'
PositionPolicyTests.cs(54,36): error CS0117: 'PositionPolicy' does not contain a definition for 'MaximumAge'
PositionPolicyTests.cs(63,36): error CS0117: 'PositionPolicy' does not contain a definition for 'MaximumAge'
PositionFreshnessResolverTests.cs(14,34): error CS0246: The type or namespace name 'PositionFreshnessResolver' could not be found
```

After `PositionPolicy.MaximumAge`, `PositionFreshness.cs` and the view model wiring: Core `Passed! - Failed: 0, Passed: 100, Skipped: 0, Total: 100` (89 baseline + 4 `MaximumAge` cases + 7 resolver cases) and WinUI `Passed! - Failed: 0, Passed: 53, Total: 53`. Two test-expectation corrections were made during this stage and both were the test's fault, not the product's: `Pin_...` expected `Pin(Source.Manual)` to return the beacon instead of the pinned manual reading, and the WinUI test file needed `using MTM_WinUI3_Library.Factory_Wayfinding.Tests;` for the linked `FakeTimeProvider`.

### 2.3 W02.02 expiry and loss outcomes (T010)

WinUI project `Passed! - Failed: 0, Passed: 58, Skipped: 0, Total: 58` after adding the five T010 cases.

### 2.4 W02.03 boundaries (T011)

Core `Passed! - Failed: 0, Passed: 107, Skipped: 0, Total: 107` and WinUI `Passed! - Failed: 0, Passed: 63, Skipped: 0, Total: 63`. One assertion in `LossWhileARouteCalculationIsRunning_LeavesNoRoutePublished` was corrected on its first run: a sample rejected by the origin policy keeps its rejection text in `RouteMessage` (`Satellite GPS fix rejected: accuracy 80 m ...`) rather than the starting-point prompt, which is the existing wording rule.

## 3. Live Windows observation (T014)

TestHost: unchanged synthetic `MTM_WinUI3_Library.Factory_Wayfinding.TestHost` built Release x64 (`eng/verify-libraries.ps1` builds it: `0 Warning(s) 0 Error(s)`), demo map, simulated choices only. Environment: Windows 11 Home build 26300, display 3440x1440 at 96 DPI (100% scale), session unlocked.

`winapp` MCP calls used: `launch_app`, `check_session_status`, `get_snapshot`, `click_element` (`TestHarness.ReloadMap`, the `Rack A-12` list item, `Wayfinding.Route`), `select_option` (`TestHarness.Location` → `Simulated GPS · 5 m accuracy (D-01)`), `take_screenshot`, `get_focused_element`, `element_exists` (`Wayfinding.SelectedTitle`, `Wayfinding.Steps`), `read_element`, `find_elements`, `restore_window`, `close_app`. `list_windows` failed once with `AutomationId [#30011] is not supported`; the first `take_screenshot` captured the wrong foreground window until `restore_window` brought the TestHost forward, and both are noted rather than hidden.

Sequence run: click `TestHarness.ReloadMap` (restamps the simulated choices through `BuildLocationChoices`) → select `Simulated GPS · 5 m accuracy (D-01)` → click `Rack A-12 · Rack · Die storage ...` (the item label then showed `70.4 m direct`) → click `Wayfinding.Route` ("Take me there").

Observed while fresh (screenshot `artifacts/wayfinding-w02/with-route-fresh.png`, gitignored local artifact):

- Status block `Wayfinding.Status` text read from the screenshot: `Satellite GPS ±5 m · ready for directions.`
- The map drew the position marker and its accuracy ring at D-01 (label `GPS ±5 m`) and the route line; `get_focused_element` returned the step `[ListItem] "01 Head east — Walk 60 m"`.
- Walking directions panel: `Rack A-12 · 100 m along walkable aisles · direct 70.4 m`, steps `01 Head east — Walk 60 m` and `02 Turn left toward north — Walk 40 m along Aisle 14`; selected asset panel kept `Rack A-12` with `70.4 m direct (same floor)`.

Observed after the limit with no further input (20 s wait, screenshot `artifacts/wayfinding-w02/after-expiry-with-route.png`):

- Status block text: `No location selected — search and map still work. Choose a starting point to route.`
- The drawn marker, accuracy ring and route line were gone; `element_exists(Wayfinding.Steps)` returned `false`.
- `element_exists(Wayfinding.SelectedTitle)` returned `true` with name `Rack A-12`; the selected asset panel showed `No same-floor starting point selected.`
- Walking directions panel stayed with `Rack A-12 · starting point required` and `Choose a starting checkpoint. Choose a starting point to calculate the route.`
- `get_focused_element` returned `[ComboBox] AutomationId="TestHarness.Location"` — the host's `OnStartPointRequested` focused the starting-point control when `StartPointRequested` was raised.
- An earlier attempt without a selected route (`artifacts/wayfinding-w02/after-expiry.png`) showed the same no-location status and a marker-free map after the same limit.

Not observed or not claimable here: `SourceText` is not a separate on-screen element (the page binds `StatusText` into `Wayfinding.Status`, whose UIA `Name` is fixed to `Positioning source`, so the wording was read from the screenshot, not the UIA tree); a screen-reader announcement of the status was not verified; the pin and the "Choose a source" pane have no host control in this card. The TestHost process was closed afterwards (`close_app`, then a process check returned 0 TestHost processes).

## 4. Gate receipts (T015)

**Gate runs the new tests** — `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding`, exit 0:

```text
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -c Release -p:Platform=x64 --nologo
Passed!  - Failed:     0, Passed:   107, Skipped:     0, Total:   107, Duration: 1 s - MTM_WinUI3_Library.Factory_Wayfinding.Tests.dll (net10.0)
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64 --nologo
Passed!  - Failed:     0, Passed:    63, Skipped:     0, Total:    63, Duration: 212 ms - MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.dll (net10.0)
dotnet build MTM_WinUI3_Library.Factory_Wayfinding.TestHost/MTM_WinUI3_Library.Factory_Wayfinding.TestHost.csproj -c Release -p:Platform=x64 --nologo
Build succeeded.
    0 Warning(s)
    0 Error(s)
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli/... -- validate maps/demo/map.json F1 dock rack
Valid map: maps/demo/map.json (revision 1, site demo)
dotnet run --project MTM_WinUI3_Library.Factory_Wayfinding.Cli/... -- walk maps/demo/map.json a12
100 m  dock > bend > mid > rack
EXIT=0
```

Counts against the previous card's final gate: `MTM_WinUI3_Library.Factory_Wayfinding.Tests` 89 → 115 at closeout (+26: 4 `MaximumAge` cases, 17 resolver facts at the implement run, 3 requirements-follow-up resolver cases and 5 post-gate resolver cases listed in section 8) and `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` 50 → 63 (+13: 1 T003, 2 T005, 5 T010, 5 T011). The gate block above is the T015 run that measured 107 and 63; the requirements follow-up brought Core to 110 and the section 8 fixes brought it to 115, confirmed by the final section 10 run (`115` and `63`).

**Fails when the new tests fail.** With `Assert.Equal(1, raised)` temporarily changed to `Assert.Equal(2, raised)` in `PositionFreshnessResolverTests.Changed_IsRaisedOnceWhenTheSatelliteLimitPasses_AndNotWhileTheOutcomeStaysTheSame`:

```text
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/... -c Release -p:Platform=x64 --nologo
[xUnit.net 00:00:00.16]     MTM_WinUI3_Library.Factory_Wayfinding.Tests.PositionFreshnessResolverTests.Changed_IsRaisedOnceWhenTheSatelliteLimitPasses_AndNotWhileTheOutcomeStaysTheSame [FAIL]
   Assert.Equal() Failure: Values differ
Failed!  - Failed:     1, Passed:   106, Skipped:     0, Total:   107, Duration: 1 s
CORE_EXIT=1
pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding
   9 |  … if ($LASTEXITCODE -ne 0) { throw "$Executable exited $LASTEXITCODE" }
     | dotnet exited 1
GATE_EXIT=1
```

With `Assert.Null(viewModel.CurrentPosition)` temporarily changed to `Assert.NotNull(viewModel.CurrentPosition)` in `ViewModel_FactoryWayfindingPositionTests.Expiry_WithNoRouteRequested_RaisesNoStartPointRequest_AndKeepsTheSelection`:

```text
dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/... -c Release -p:Platform=x64 --nologo
[xUnit.net 00:00:00.27]     MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.ViewModel_FactoryWayfindingPositionTests.Expiry_WithNoRouteRequested_RaisesNoStartPointRequest_AndKeepsTheSelection [FAIL]
   Assert.NotNull() Failure: Value is null
Failed!  - Failed:     1, Passed:    62, Skipped:     0, Total:    63, Duration: 196 ms
WINUI_EXIT=1
pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding
     | dotnet exited 1
GATE_EXIT=1
```

Both edits were restored; `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` re-ran green (`Passed! ... 107`, `Passed! ... 63`, `Build succeeded. 0 Warning(s) 0 Error(s)`, `GATE_EXIT=0`).

## 5. Check-to-test map, integration contract and observations (T016)

### W02.01 — TimeProvider, one resolver per window, 15 s / 8 s limits, future stamps, pin, loss clears marker and route, target retained, check-in offered (T003, T005; implementation T006-T009)

- Reproduction: `ViewModel_FactoryWayfindingPositionTests.SetPositionAsync_WithOnlyStaleReadings_LeavesNoCurrentPositionAndNoRoute` (section 2.1).
- Core, fake clock only (`MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs`): `Current_ReadsTheInjectedClock_SoASatelliteReadingIsCurrentAtTheLimitAndGoneASecondLater`, `Current_UsesTheBeaconLimit_SoABeaconReadingIsCurrentAtEightSecondsAndGoneAtNine`, `Offer_AFutureReadingIsNeverCurrentUntilTheClockReachesItsTimestamp`, `Current_PrefersSatelliteThenBeaconThenManualAndKeepsTheLastOfferedReadingPerSource`, `Offer_AManualCheckInNeverAgesOut`, `Pin_SuppressesEveryOtherSource_AndLeavesCurrentNullWhenThePinnedSourceHasNoFreshReading`, `PinnedSource_SuppressesOtherSourcesAndRaisesNothingWhileThePinnedSourceIsAbsent`, `TwoResolversOnSeparateClocks_KeepIndependentCurrentReadings`.
- Age limits: `PositionPolicyTests.MaximumAge_ReturnsTheExistingLimitForEachSensor` (15 s, 8 s), `MaximumAge_ReturnsNullForManualCheckIn`, `MaximumAge_ReturnsNullForAnUndefinedSource_AndResolveStillRejectsIt`; the existing `Resolve_PrefersSatelliteThenBeaconThenManual_AndAppliesExpiryAndOverride` still passes unchanged.
- View model (`ViewModel_FactoryWayfindingPositionTests`, fake clock + temp demo map): `TimerExpiry_WithNoFurtherSample_ClearsPositionRouteAndSteps_AndOffersCheckInOnce`, `SetPositionAsync_AFutureStampedSample_IsNeverShownOrUsedAsTheStartingPoint`.
- Live: section 3 (status label, marker, ring, route, steps, focus on the starting-point control).

### W02.02 — expiry with no events empties position, accuracy ring, route and steps; target and route request survive; check-in prompt offered (T010)

- `ViewModel_FactoryWayfindingPositionTests`: `Expiry_AtTheLimitAndOneTickLater_ClearsTheBoundPositionRouteAndSteps_AndKeepsTheTarget` (position current at 15 s, null one tick later with no `SetPositionAsync`, `ActiveRoute` null, `Steps` empty, `SelectedAsset` kept, `IsRouteRequested` true, `StartPointRequested` once, route message carries `Choose a starting point to calculate the route.`, status is the no-location wording, `SourceText` is `Source: none`), `Expiry_WithNoRouteRequested_RaisesNoStartPointRequest_AndKeepsTheSelection`, `ManualCheckIn_StaysCurrentWhileTheClockPassesBothSensorLimits`, `RejectedSampleForASource_DropsItsReadingAtOnce_AndAFreshReadingOfAnotherSourceBecomesCurrent`, `AcceptedReadings_KeepTheSourceLabels_AndARejectedSampleKeepsTheOriginRejectionText` (`Source: Satellite GPS ±5 m`, `Source: Beacon · B-14 approx. Aisle 14`, `Source: Manual · D-01 Receiving dock`, and the verbatim origin rejection text). The accuracy ring follows the same bound `CurrentPosition`: `FactoryMapControl.UpdatePositionLayers` clears both layers when it is null (unchanged, verified by reading `Controls/FactoryMapControl.xaml.cs:673-761` and by the live capture in section 3).

### W02.03 — fake-clock boundaries: at the limit and one tick later, no new callbacks, forced source loss, concurrent windows, map reload, session end (T011)

- Core: `Changed_IsRaisedOnceWhenTheSatelliteLimitPasses_AndNotWhileTheOutcomeStaysTheSame`, `Changed_IsRaisedOnceWhenTheBeaconLimitPasses_AtTheLimitStillFresh`, `WhenTheHigherPriorityReadingExpires_TheStillFreshLowerReadingTakesOverInTheSameEvaluation`, `NoCallbackFiresAfterReset_HoweverFarTheClockAdvances`, `NoCallbackFiresAfterDispose_HoweverFarTheClockAdvances`, `AfterAReadingIsDropped_NoExpiryCallbackForItFiresOnTheClock`, `ReportLoss_DropsTheReadingBeforeItsLimit_AndReleasesThePinItHeld`, `PinAndLossOnOneResolver_LeaveAnotherResolverAndItsTimerUntouched`, `ClockMovingBackwards_RejectsAPreviouslyFreshReadingUntilTheClockReachesItAgain`.
- View model: `TwoWindowsWithSeparateClocks_ExpireIndependently`, `ReloadMapAsync_KeepsAStillValidReading_AndDropsOneTheReloadedMapRejects` (the missing-floor wording `The selected floor is not part of the loaded map. Choose a starting point.`), `EndPositionSessionAndDispose_ClearTheShownPosition_AndStopTheTimer`, `LoadWithoutAMap_LeavesNothingShown_AndRaisesNothingAsTheClockAdvances`, `LossWhileARouteCalculationIsRunning_LeavesNoRoutePublished`.
- Coverage limit recorded honestly: the "pin survives a map reload" half of T011 is not directly assertable through the window because `ViewModel_FactoryWayfinding` exposes no pin control in this card (spec Non-goals: no pin control). It rests on `ApplySession` not resetting the resolver (proved by the reload test keeping a still-valid reading) plus the resolver's `Pin`/`ReportLoss` tests (pin survives offers and expires only on its own loss, which drops the pin).

### Red-then-green receipts for T003, T005, T010 and T011

T003: executed red (section 2.1 assertion text) then green at T008. T005, T010 and T011 cannot compile against the pre-change tree, so their red is the recorded compile failure (`CS0117 MaximumAge`, `CS0246 PositionFreshnessResolver`) and their green is each run in sections 2.2 to 2.4 and 4.

### The two drift items no assertion could reach before the seams existed

Covered in section 2.1 (no `TimeProvider`/clock timer; no window-scoped pin outside the unused `PositionPolicy.Resolve` parameter).

### What the fake clock cannot show, and is not claimed here

That the real `FactoryMapControl` clears the drawn marker and accuracy ring on the settled frame (observed live in section 3 on the synthetic TestHost, not proved by the fake clock), that the status and source text read correctly to a screen reader, and anything about the "Choose a source" pane. No real GNSS, Bluetooth, hardware, packaging or multi-monitor DPI check was made; simulated positions are not hardware evidence.

### Integration contract for the position-source view (24-beacon)

- The window's `ViewModel_FactoryWayfinding` creates its one `PositionFreshnessResolver` with the window's options (`MaximumGpsAccuracyMetres`) and its `TimeProvider` (optional constructor parameter, default `TimeProvider.System`; no DI registration or option added).
- A host still hands samples to `SetPositionAsync` as today; a null sample clears the window; a sample the origin policy rejects reports loss for that source.
- `CurrentPosition` null clears both position layers, so `FactoryMapControl` needs no change.
- The offer of check-in is the existing starting-point prompt in `RouteMessage` and `StartPointRequested`; the host focuses its starting-point control.
- A source may be pinned through `PositionFreshnessResolver.Pin` and reported lost through `ReportLoss`; the pane's own controls are left to the later card. A pinned-source expiry removes the origin, keeps the target and returns selection to automatic when the pin is released by the loss.
- The resolver is released with the window's session: `EndPositionSession()` on page unload, `Dispose()` on the view model, `Reset()` on a load that finds no map. Nothing is persisted, logged or shared.

### Differences from the 24-beacon concept

The concept shows a compact status button plus a pane with automatic/manual/sensor overrides and forget; this card builds none of those controls. It delivers the per-window resolver, its pin and loss contract, the view model wiring, the status wording and the check-in offer the pane will code against. Guide 24's "polite status announcements on meaningful transitions" is partly supported by the existing `AutomationProperties.LiveSetting="Polite"` on `Wayfinding.Status`; the resolver raises `Changed` only on a real outcome change, but the announcement itself was not verified.

## 6. MCP dispositions (T017)

Recorded with their actual observations in [mtm-mcp.json](./mtm-mcp.json): `serena` used (`find_symbol` on `PositionFreshnessResolver`, `find_referencing_symbols` on `PositionPolicy.MaximumAge`), `microsoft-learn` used (fetched the `TimeProvider.CreateTimer` page for the net-10.0 contract), `context7` out of scope (no third-party API touched; `TimeProvider` is framework), `winapp` used (the T014 live observation with TestHost screenshots), `sonarqube` unavailable with the local analyzer, test and format fallback.

## 7. Requirements check run by the implement step

A fresh worker that received only the seventeen Functional Requirements, the uncommitted diff and the project conventions returned `met` on fifteen requirements, `at risk` on FR-006 and `missing` on FR-015 (first answer found 2).

- FR-006 (`at risk`: the resolver's pin is correct and tested on the real `PositionFreshnessResolver`, but the view model never pins, so no window path exercises it): closed with a new test `PinnedSource_SuppressesOtherSourcesAndRaisesNothingWhileThePinnedSourceIsAbsent` pinning a source with every other source offered (fresh satellite, manual, stale beacon) and asserting `Current` stays null, `Changed` never fires across the clock advance, and the pin remains. The pin control itself is a spec non-goal for this card.
- FR-015 (`missing`: the Core fake-clock tests had no map-reload behaviour and combined Reset and Dispose in one test): closed by splitting into `NoCallbackFiresAfterReset_...` and `NoCallbackFiresAfterDispose_...`, and adding `AfterAReadingIsDropped_NoExpiryCallbackForItFiresOnTheClock` for the reload's rejected-reading drop at the Core boundary. The reload orchestration test (`ReloadMapAsync_KeepsAStillValidReading_...`) also uses the fake clock, with the temp demo map files the WinUI tests already use.

Three worker notes were recorded rather than changed: `ApplySession` no longer calls `CancelPendingWork` (as data-model.md specifies; results are still discarded by the session version and request counters, so only wasted work remains); `Reset()` stops the timer by rescheduling it to infinite rather than disposing it (same observable result, both tested); the split above already addresses the one-test-per-behaviour note.

## 8. Local review gates (T020) — independent agents dispatched by the orchestrator

Each gate below was run by its own independent agent after the implement step ended; the receipts are their observations, not the implement step's.

```text
verify-tasks: PASS 19/19 ticked tasks backed by reread code and rerun gates (110 Core + 63 WinUI green, verify-ci exit 0, lint 51 cards/180 checks, W02 screenshots corroborate live expiry); T020 gates honestly pending
verify.run: PASS 17/17 FR met, Core 110 + WinUI 63 passed, verify-ci exit 0 in 84.8s, 0 warnings, SC-006 spec-wording conflict only
review.run: PASS 110 Core + 63 WinUI tests, verify-ci exit 0 in 84.7s, 0 warnings, 1 Medium (far-future stamp throws in PositionFreshness.cs:236)
tdd.verify: PASS independent audit; installed speckit.tdd.verify Phase 0 BLOCKED (no .specify/memory/tdd-profile.md, no specs/021-position-freshness/tdd/test-list.md or tdd/cycle-log.md); Core 115/WinUI 63 green, all 9 deliberate mutants killed (clamp and overflow-guard now pinned by Advance_ReachesAFarFutureReading… and Offer_AReadingTenSecondsBeforeTheMaximumInstant…); report counts refreshed to 115
```

Gate findings and what the orchestrator did with them:

- **verify-tasks** returned PASS: all 20 ticked tasks (T001–T019, T021) backed by reread code and rerun gates (110 Core + 63 WinUI at that run, `verify-ci` exit 0 in 84.6s, lint exit 0, the three live screenshots corroborating the expiry observation), T020 honestly open. Minor notes: `PositionFreshnessResolver.Pin` has no production caller yet (the pin control and "Choose a source" pane are spec non-goals for this card; a later pane card codes against `Pin` and `ReportLoss`); the report's closing sentence said "eight commands" for seven receipted commands (corrected in section 10); the run form says "after 15 s" while section 3 records the 20 s wait that observed it (both mean past the 15 s limit); T010's pin-release assertion sits at the Core boundary because the window has no pin control (disclosed in section 5). None is a defect.
- **verify.run** returned PASS with 17/17 FRs met and one spec-artifact conflict: SC-006's literal "zero readings from before remain" on reload contradicted FR-011 and the tests where a still-valid reading survives reload and is re-validated. Fixed the spec wording (SC-006 now says a still-valid reading is kept and re-validated, a rejected or expired one is dropped, no callback from before the reload acts on stale state, and session end leaves zero readings and zero callbacks). Also fixed its doc-gap observation F4 by adding the non-page-host inline timer-thread caveat to `docs/factory-wayfinding/README.md`. Its LOW notes F2 (ApplySession does not cancel in-flight work; stale results still discarded by counters), F3 (dispatcher path exercised only by the live TestHost, not by automation), F5 (fire-and-forget `ApplyFreshnessAsync`), F6 (older sample replaces held reading, pre-decided in data-model.md) and F7 (test asserts the prompt with `Contains` because the expiry message is prefixed) were left and remain disclosed.
- **review.run** returned approve-with-notes: 0 High, 1 Medium, 8 Low. **M1 (fixed):** `NextEvaluation` computed `Timestamp + limit + 1 tick` before the future-stamp branch and passed the resulting due time straight to the timer, so a far-future host timestamp threw `ArgumentOutOfRangeException` (due time beyond the ~49.7-day timer ceiling) or overflowed for `DateTimeOffset.MaxValue`; because the reading was already stored, every later offer for any source threw too. Verified against the built Core assembly (`Offer(now+60d)` → dueTime 5183999977 > 4294967294; `Offer(DateTimeOffset.MaxValue)` → un-representable DateTime). Fixed in `Core/PositionFreshness.cs`: future branch returns the stamp before expiry arithmetic; a stamp within `limit + 1 tick` of `DateTimeOffset.MaxValue` never expires (overflow guard); `ScheduleLocked` clamps a due time above `uint.MaxValue - 1` ms to that ceiling and `OnTimer` re-reads the clock and re-arms. Also from its Low list: `Pin` now rejects an undefined `Source`; the type and `Offer` docs and `data-model.md` say "latest offered reading per source" (replacing any earlier held reading); the per-source test is renamed `Current_PrefersSatelliteThenBeaconThenManualAndKeepsTheLastOfferedReadingPerSource`; the README adds the "when a route was requested" qualifier for the check-in prompt; `EndPositionSession`'s doc states the page cancels its own work first. Kept and disclosed: `TryEnqueue`'s `false` and fire-and-forget exceptions (same pattern as the pre-existing `SetPosition`), older-sample replacement (pre-decided), dispatcher path only live-observed. Its own full gate run: `Local CI passed in 84.7s`, 110 Core + 63 WinUI.
- **tdd.verify** installed command is BLOCKED at Phase 0 (no `.specify/memory/tdd-profile.md`, no `tdd/test-list.md`, no `tdd/cycle-log.md`; the same repository-wide state recorded by cards 014–020). The independent audit confirmed the T003 red is exactly what commit `263bebc` does (`OriginPolicy` never reads `Timestamp`), rated test-first order LIKELY not PROVEN while uncommitted, and ran 9 deliberate mutants in a throwaway `%TEMP%` copy. Round 1 killed 7 of 9: two survived because `FakeTimeProvider.FakeTimer.Change` accepted any due time (no ~49.7-day ceiling like the real timer) and the far-future test only used `SetUtcNow`, so neither the clamp nor the overflow guard was pinned. Closed: `FakeTimer.Change` now rejects a due time above `uint.MaxValue - 1` ms like the real timer; `Advance_ReachesAFarFutureReadingThroughTheClampedTimer_AndItExpiresAfterItsLimit` advances 60 days through the clamped timer (becomes current at the stamp, still fresh at +15 s, gone one tick later, `Changed` twice) and `Offer_AReadingTenSecondsBeforeTheMaximumInstant_WhenTheClockIsAtThatInstant_StaysCurrentWithoutOverflow` pins the overflow guard; `Offer_AFarFutureReading_...`, `Offer_AReadingStampedAtTheMaximumInstant_...` and `Pin_AnUndefinedSource_IsRejected` cover the rest. Its follow-up round 2 re-ran the two survivors in a fresh copy: E (clamp removed) killed — `Failed: 2, Passed: 113, Total: 115`, `ArgumentOutOfRangeException: The due time exceeds the maximum a timer accepts`; F (overflow guard removed) killed — `Failed: 1, Passed: 114, Total: 115`, `ArgumentOutOfRangeException: … un-representable DateTime`. **All 9 mutants killed**, restored byte-identical, temp copies deleted. Residuals: `SetPositionAsync_WithOnlyStaleReadings_…` uses the real clock (stale stays stale, fails safe); re-arm after a timer callback is pinned by one test.

## 9. Implementation review at the risk tier the change set (implement step 8)

`python .specify/extensions/companion/scripts/write-context.py --feature-dir specs/021-position-freshness --risk` printed `Review depth: normal (11 files changed)`, so one independent read-only reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and then the diff. Verdict: `approve-with-notes`, 0 High, 2 Medium, 3 Low.

| Reviewer finding | Disposition |
| --- | --- |
| Medium: `Offer` overwrites the held reading for a source even when the offered sample is older, which can clear a fresh position | Declined as specified. data-model.md "Held readings" and research.md D5 decide that an offer replaces that source's reading even when older or future-stamped because it is the newest word from that source; the card's task T007 states the same. Recorded as a concern for the later provider/pane card |
| Medium: a timer outcome is applied inline when no dispatcher was attached, which would be a timer thread for a host that never constructs `FactoryWayfindingPage` | Declined as specified. research.md D8 and task T008 require inline application when the queue is null or owned by the calling thread, and forbid `DispatcherQueue.GetForCurrentThread()` in the constructor; the page always attaches its `DispatcherQueue` in its constructor before anything binds, which the live TestHost run exercised. Recorded as a concern |
| Low: `ApplySession` no longer cancels in-flight search and route work | Kept as data-model.md specifies; the session version and request counters still discard stale results. Recorded |
| Low: `EndPositionSession` clears the position but leaves route and steps | Task T008 and data-model.md limit `EndPositionSession` to resetting the resolver, the rejection text, the shown position and the source text; the page then unloads. Recorded |
| Low: `TimerExpiry_WithNoFurtherSample_...` duplicates the assertions of `Expiry_AtTheLimitAndOneTickLater_...` | Kept: tasks.md names the first under T005 (W02.01) and the second under T010 (W02.02), and each pins its own check |

### Post-gate fixes (orchestrator, after the independent gates in section 8)

The independent `review.run` gate found Medium M1 (far-future or maximum-instant timestamps threw in `PositionFreshnessResolver.NextEvaluation`/`ScheduleLocked` and poisoned later offers), and the `tdd.verify` audit showed the M1 guards were not pinned by any test. Both were fixed in `Core/PositionFreshness.cs` and `Tests/FakeTimeProvider.cs` with the five resolver tests named in section 8 (Core 110 → 115), and `Pin` now rejects an undefined `Source`. Documentation edits from the gates: `spec.md` SC-006 reworded to match FR-011, `docs/factory-wayfinding/README.md` non-page-host caveat and route-requested qualifier, `data-model.md` "latest offered reading" wording, `EndPositionSession` XML doc. The review's remaining Low items and the verify.run Low notes are kept and disclosed above; nothing else was changed in production code, and the TestHost, XAML and packages are untouched. Final state: Core 115 / WinUI 63 passed, 0 warnings, `dotnet format --verify-no-changes` exit 0, full `eng/verify-ci.ps1` exit 0 in 92.6s (section 10).

## 10. Local gate and flow lint (T021)

| Command | Exit | Observation |
| --- | --- | --- |
| `pwsh -NoProfile -File eng/verify-ci.ps1` (final, after the section 8 post-gate fixes) | 0 | `Local CI passed in 92.6s`: layout `PASS (0.1s)` (`Layout checks passed`); library verification `PASS (68.2s)` — `Source tripwire passed`, Wayfinding `115` passed, WinUI `63` passed (219 ms), TestHost build `0 Warning(s) 0 Error(s)`, CLI validate and walk, Screenshots `335` passed, Screenshots WinUI `150` passed, builds `0 Warning(s) 0 Error(s)`; formatting `PASS (20.9s)`; Spec Kit setup `PASS (3.4s)`, `All 33 checks passed.` |
| `pwsh -NoProfile -File eng/verify-ci.ps1` (after the requirements-follow-up tests) | 0 | tail recorded: `All 33 checks passed.`, `PASS  Spec Kit setup verification (3.4s)`, `Local CI passed in 87.5s.`; library verification ran with Wayfinding `110` passed and WinUI `63` passed |
| `pwsh -NoProfile -File eng/verify-ci.ps1` (interim, before the three follow-up tests) | 0 | `Local CI passed in 88.3s` with Wayfinding `107` passed, WinUI `63` passed, Screenshots `335` and `150` passed, 33 setup checks passed |
| `python -B MTM_DeepSeek/tools/flow.py lint` | 0 | `51 cards, 180 checks. References and dependency graph passed.` |
| `dotnet test ...Factory_Wayfinding.Tests -c Release -p:Platform=x64 --nologo` | 0 | `Passed! - Failed: 0, Passed: 110, Skipped: 0, Total: 110, Duration: 1 s` |
| `dotnet test ...Factory_Wayfinding.WinUI.Tests -c Release -p:Platform=x64 --nologo` | 0 | `Passed! - Failed: 0, Passed: 63, Skipped: 0, Total: 63, Duration: 180 ms` |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64 --nologo` | 0 | `0 Warning(s) 0 Error(s)`, 9.39 s |
| `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` | 0 | no files reported |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` | 0 | Wayfinding gate green after the follow-up tests |

The interim `verify-ci` run counted 107 Core tests; the three requirements-follow-up tests brought it to 110, the section 8 post-gate fixes brought it to 115, and the final run above measured `Local CI passed in 92.6s` with all stages green. The eight commands of the T021 run are recorded as `verified` receipts in `.spec-context.json` (the interim `verify-ci` run is documented in this table only). T020 was closed after the four independent gates in section 8 returned PASS and their follow-ups were applied; the orchestrator commits and pushes after `flow.py finish W02`.
