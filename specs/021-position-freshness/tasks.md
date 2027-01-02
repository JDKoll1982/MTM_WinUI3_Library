# Tasks: Position freshness in active sessions

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads, so the task ids stay unbolded; wave headings and join lines give the dependency order. Each card check sits on exactly one task line: W02.01 on T005, W02.02 on T010 and W02.03 on T011.

The whole change stays inside Wayfinding Core positioning, the WinUI view model plus two lines in the page code-behind, the two existing Wayfinding test projects, the positioning docs and the card's own evidence files. `FactoryMapControl`, `FactoryWayfindingPage.xaml`, `OriginPolicy`, the map schema, map store, route service, search, calibration, CLI, `Factory_Wayfinding_Spec.md` and the TestHost are not edited, no package is added or upgraded, and `.gitignore` already covers `bin/`, `obj/` and `TestResults/`, so Setup adds no ignore entry. Verification is local only through the repository scripts; nothing here commits, pushes or creates a hosted workflow.

Two test paths are opened once and extended by single-task waves in the stated order, and every other path named below has exactly one owner task:

- `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs` is created by T003 (Phase 3), extended by T005 (Phase 3), T010 (Phase 4) and T011 (Phase 5).
- `MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs` is created by T005 (Phase 3) and extended by T011 (Phase 5).

Every other path has one owner: `FakeTimeProvider.cs` in T001, the WinUI test project file in T002, `PositionPolicyTests.cs` in T004, `Positioning.cs` in T006, `PositionFreshness.cs` in T007, `ViewModel_FactoryWayfinding.cs` in T008, `FactoryWayfindingPage.xaml.cs` in T009, `docs/factory-wayfinding/README.md` in T012, `mtm-verification.md` in T013 (created there, appended by T014, T015, T016, T020 and T021, all inside Phase 6), `mtm-mcp.json` in T017, `MTM_DeepSeek/.run/W02.json` in T018 and `MTM_DeepSeek/tasks/W02.md` in T019.

## Phase 1: Setup

**Files**: MTM_WinUI3_Library.Factory_Wayfinding.Tests/FakeTimeProvider.cs, MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj

**Wave 1: single task (the hand-written test clock)**

- [x] T001 Create the test clock `FakeTimeProvider : TimeProvider` in the `net10.0` Wayfinding Tests project: override `GetUtcNow()` and `CreateTimer(TimerCallback, object?, TimeSpan, TimeSpan)`, returning a fake `ITimer` whose `Change(dueTime, period)` schedules one callback at a due moment and accepts `Timeout.InfiniteTimeSpan` to stop, expose `Advance(TimeSpan)` that moves the clock in order to each due moment, invokes that callback with `GetUtcNow()` equal to the due moment and then continues to the target, `SetUtcNow(DateTimeOffset)` for the future-stamp and backwards-clock cases, and a `Dispose()` that stops a timer from firing; no `Task.Delay`, no sleep, no real timer, because `NuGet.config` lists only the CommunityToolkit-Labs feed so `Microsoft.Extensions.TimeProvider.Testing` cannot be restored (research.md D11; FR-002, FR-015) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/FakeTimeProvider.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the one copy linked into the WinUI test project)**

- [x] T002 Link the same test clock into the Windows-targeted test project with `<Compile Include="..\MTM_WinUI3_Library.Factory_Wayfinding.Tests\FakeTimeProvider.cs" Link="FakeTimeProvider.cs" />` so the view-model tests drive the one copy and no package reference is added (research.md D11; FR-015) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj

**Checkpoint**: one hand-written fake clock compiles into both Wayfinding test projects, with no new package and no change to the Core project file.

## Phase 2: Foundational

None: the Core resolver and the age limits are US1's own deliverable (the spec's independent test for US1 is the resolver driven by a fake clock), so every production file has one owning story phase, and the only prerequisite shared by the three stories is the fake clock built in Phase 1.

## Phase 3: User Story 1 (P1): An out-of-date reading stops being shown on its own

**Files**: MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs, MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs, MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs, MTM_WinUI3_Library.Factory_Wayfinding/Views/FactoryWayfindingPage.xaml.cs

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs, MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionPolicyTests.cs, MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

### Tests

**Wave 1: failing reproduction first (no production file is edited before this test is red for the stated reason)**

- [x] T003 [US1] Create the test class `ViewModel_FactoryWayfindingPositionTests` (namespace `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`) with its temporary map folder holding `map.json` and `floor.svg` as the existing WinUI tests do, and its first test as the failing reproduction of today's drift: build the view model over the demo map, select Rack A-12 and request the route with `TakeMeThereAsync()` so a route request is live, then offer a satellite sample stamped two minutes before now and a beacon sample stamped nine seconds before now (both at valid demo-map coordinates) through `SetPositionAsync` and assert `CurrentPosition` is null, `ActiveRoute` is null, `Steps` is empty and `SourceText` is `Source: none`; today `SetPositionAsync` validates only through `OriginPolicy`, which never reads `Timestamp`, so the stale sample becomes `CurrentPosition` and a route with steps is calculated from it, and the test fails for that reason. In the same task record by inspection why the other two drift items have no assertion yet and cannot have one before the seams exist: no `TimeProvider` and no clock-driven timer exists anywhere in Core or the adapter (the only `CreateTimer` there is the page's scroll-commit `DispatcherQueueTimer`), and no window-scoped pin exists outside `PositionPolicy.Resolve`'s unused `pinned` parameter (research.md "Current implementation located"; FR-002, FR-004, FR-007, FR-013) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: independent (different files)**

- [x] T004 [P] [US1] Add the `PositionPolicy.MaximumAge` cases to the existing `PositionPolicyTests` class: `Source.Satellite` returns exactly 15 seconds, `Source.Beacon` exactly 8 seconds, `Source.Manual` null, and a cast undefined source value returns null and is still rejected by `Resolve`; the existing `Resolve` test keeps passing unchanged, so the inclusive boundary (`now - Timestamp == limit` still fresh), the `s.Timestamp <= now` future filter and the selection order stay as they are (data-model.md PositionPolicy.MaximumAge; FR-003, FR-005) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionPolicyTests.cs

- [x] T005 [P] [US1] W02.01 Assert the check through the public surface with the fake clock. In the new `PositionFreshnessResolverTests` class: one resolver per window, shown by two resolvers over two separate `FakeTimeProvider` clocks where advancing one leaves the other's `Current` unchanged; the injected `TimeProvider` read for every age decision, with a satellite reading current at 15 seconds and gone at 16, a beacon reading current at 8 seconds and gone at 9, a reading stamped after the clock never `Current` until the clock reaches its own timestamp, the order satellite then beacon then manual with the newest first, a manual check-in never ageing out, and a pinned source suppressing readings of every other source while `Current` stays null when the pinned source has no fresh reading. In the extended `ViewModel_FactoryWayfindingPositionTests`: the view model built with the fake clock shows the offered satellite reading, and after the clock passes the limit with no further `SetPositionAsync` call `CurrentPosition` is null, `ActiveRoute` is null and `Steps` is empty while `SelectedAsset` stays and `IsRouteRequested` stays true and `StartPointRequested` is raised once; a future-stamped sample is never shown or used as the starting point (data-model.md PositionFreshnessResolver.clock, PositionFreshnessResolver.Current, PositionFreshnessResolver.PinnedSource, PositionFreshnessResolver.Offer; FR-001, FR-002, FR-003, FR-004, FR-005, FR-006, FR-007, FR-009, FR-010) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs, MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

### Implementation

**Wave 1: single task (the age limits in one place)**

- [x] T006 [US1] Add `PositionPolicy.MaximumAge(Source)` returning `TimeSpan.FromSeconds(15)` for `Source.Satellite`, `TimeSpan.FromSeconds(8)` for `Source.Beacon` and `null` for `Source.Manual` or any other value, with XML documentation, and make the satellite and beacon branches of `PositionPolicy.Resolve` call it; the signature, the inclusive `now - s.Timestamp <= limit` boundary, the `s.Timestamp <= now` future filter, the finite-coordinate and floor guards, the pinned filter and the ordering stay exactly as they are (data-model.md PositionPolicy.MaximumAge; FR-003, FR-005; research.md D3) · MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the per-window resolver)**

- [x] T007 [US1] Create `PositionFreshnessResolver` in the Wayfinding Core root namespace on `net10.0` using only framework types: constructor `PositionFreshnessResolver(TimeProvider clock, double maximumGpsAccuracyMetres = 50d)` throwing for a null clock and for a non-finite or non-positive ceiling; `Source? PinnedSource`; `PositionSample? Current` always equal to `PositionPolicy.Resolve(held.Values, clock.GetUtcNow(), PinnedSource, maximum)`; `event EventHandler? Changed`; `Offer(PositionSample)`, `ReportLoss(Source)`, `Pin(Source?)` returning the new `Current` and raising no event; `Reset()` and `Dispose()`; one held reading per source in a `Dictionary<Source, PositionSample>` where an offer replaces that source's reading even when older or future-stamped; one `ITimer` from `clock.CreateTimer` due at the earliest moment the outcome can change (`Timestamp + limit + 1 tick` for a source with a limit stamped at or before now, `Timestamp` for a future-stamped reading, nothing for a manual reading or a boundary already passed, `Timeout.InfiniteTimeSpan` when nothing is due), whose callback returns at once when disposed, re-reads `clock.GetUtcNow()`, re-evaluates through `PositionPolicy.Resolve`, reschedules and raises `Changed` only when `Current` really changed; `ReportLoss` dropping the source's reading at once and clearing a pin on that source before re-evaluating; `Reset` dropping readings, pin and timer; one private lock per public member with the event invoked after it is released; XML documentation on the type and every public member (data-model.md PositionFreshnessResolver.clock, PositionFreshnessResolver.maximumGpsAccuracyMetres, PositionFreshnessResolver.PinnedSource, PositionFreshnessResolver.Current, PositionFreshnessResolver.Changed, PositionFreshnessResolver.Offer, PositionFreshnessResolver.ReportLoss, PositionFreshnessResolver.Pin, PositionFreshnessResolver.Reset, PositionFreshnessResolver.Dispose; FR-001, FR-002, FR-003, FR-004, FR-005, FR-006, FR-007, FR-008, FR-015, FR-016; research.md D1, D4, D5, D6, D7) · MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3: single task (the view model owns one resolver and applies its outcome)**

- [x] T008 [US1] Drive `ViewModel_FactoryWayfinding` through the Core resolver: an optional third constructor parameter `TimeProvider? timeProvider = null` defaulting to `TimeProvider.System` builds exactly one `PositionFreshnessResolver(timeProvider ?? TimeProvider.System, _options.MaximumGpsAccuracyMetres)` and subscribes to `Changed`; new `AttachDispatcher(DispatcherQueue? dispatcher)` stores the page's queue and applies a timer outcome inline when the queue is null or `HasThreadAccess`, otherwise through `TryEnqueue` with a `_disposed` re-check inside the queued work; `SetPositionAsync` keeps its no-map branch and its null branch (a null sample resets the resolver and shows the no-location wording), validates through `OriginPolicy` first, offers an accepted sample to the resolver, calls `ReportLoss(sample.Source)` for a sample the origin policy rejects while keeping the rejection text, then applies the resolver's outcome; new private `TryApplyCurrentPosition` walks `Current`, re-validates it through `OriginPolicy` against the loaded map, drops a reading the map rejects and stops at the first accepted one, and sets `CurrentPosition`, the endpoint, the prompt, `Source: …` and `StatusText` with today's labels and the "floor is not part of the loaded map" wording; new private `ApplyFreshnessAsync` applies the outcome, notifies selection and then calls `FinishPositionChangeAsync(announceStartPrompt: current is null)` so a loss with a route requested raises `StartPointRequested`; new private `OnFreshnessChanged` is the resolver's handler; `ApplySession` keeps the resolver's readings and pin and replaces its position block with `TryApplyCurrentPosition`; new `EndPositionSession()` resets the resolver and clears the rejection text, the shown position and the source text; `Dispose` unsubscribes and disposes the resolver after `CancelPendingWork`; `ApplyNoMap` resets the resolver; `CancelPendingWork` stays search and route cancellation only; nothing logs, writes or shares a position (data-model.md View model mapping, Wording kept; FR-007, FR-008, FR-009, FR-010, FR-011, FR-012, FR-013, FR-014, FR-016; research.md D2, D7, D8, D9, D10) · MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4: single task (the two page lines)**

- [x] T009 [US1] Hand the page's queue to the view model in the `FactoryWayfindingPage` constructor with `ViewModel.AttachDispatcher(DispatcherQueue)` and call `ViewModel.EndPositionSession()` from `OnPageUnloaded` beside the existing `CancelPendingWork()`, so a timer outcome is applied on the window's own thread and an unloaded page stops the timer; no other code-behind change and no XAML change (data-model.md View model mapping FactoryWayfindingPage row; FR-012; research.md D8, D10) · MTM_WinUI3_Library.Factory_Wayfinding/Views/FactoryWayfindingPage.xaml.cs

**Checkpoint**: the resolver contract holds on a fake clock, the reproduction in T003 is green, an expiry takes effect with no further callback, a loss clears the shown position and the route while the destination and the route request stay and `StartPointRequested` is raised, and the page hands the queue over and ends the session on unload (W02.01).

## Phase 4: User Story 2 (P1): Losing the reading clears the marker and the route but keeps the destination

**Files**: none new; the loss outcomes are produced by the Phase 3 wiring in `ViewModel_FactoryWayfinding.cs`, so this phase owns the proof and the wording checks only

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

### Tests

**Wave 1: single task (expiry with no events and every loss outcome)**

- [x] T010 [US2] W02.02 Assert expiry with no events and the loss outcome on the fake clock in the extended `ViewModel_FactoryWayfindingPositionTests`: with a route active to a selected asset (steps non-empty) and a satellite reading shown, advance the clock to the limit and assert the reading, the route and the steps are still there, then advance one tick further with no `SetPositionAsync` call and assert `CurrentPosition` is null (the bound value that drives both the marker and the accuracy ring), `ActiveRoute` is null, `Steps` is empty, `SelectedAsset` is unchanged, `IsRouteRequested` is true, `RouteMessage` is `Choose a starting point to calculate the route.`, `StatusText` is the no-location wording and `SourceText` is `Source: none`, and `StartPointRequested` was raised once; the same expiry with no route requested raises no `StartPointRequested` and keeps `SelectedAsset` as it was; a manual check-in stays current while the clock advances past both limits; a source loss reported before the limit, by offering a sample for that source that the origin policy rejects, drops that source's reading at once and releases a pin on it with the next fresh reading of any source becoming current in the same evaluation; an accepted satellite, beacon and manual reading keep the labels `Source: Satellite GPS ±5 m`, `Source: Beacon · B-14 approx. Aisle 14` and `Source: Manual · D-01 Receiving dock` and a rejected sample keeps the origin rejection text (data-model.md Rules rows "Offer a manual check-in", "Expiry with no new reading", "Loss reported for a source", Wording kept; FR-008, FR-009, FR-010, FR-014) · MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

**Checkpoint**: expiry with no events clears the bound position that drives the marker and ring, the route and the steps immediately, the destination and the route request stay, check-in is offered, a manual check-in never ages out and the wording matches the data model (W02.02).

## Phase 5: User Story 3 (P2): The boundaries hold across windows, reloads and session end

**Files**: none new; this phase owns the boundary proof only

**Tests**: MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs, MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

### Tests

**Wave 1: single task (limits, no callbacks, forced loss, two windows, reload, session end)**

- [x] T011 [US3] W02.03 Assert the boundaries with fake clocks in the extended `PositionFreshnessResolverTests` and `ViewModel_FactoryWayfindingPositionTests`: at the limit and one tick later for satellite and beacon on the resolver, with `Changed` raised exactly once across the boundary and not at all while the outcome stays the same; zero callbacks after `Reset`, after `Dispose`, after `EndPositionSession`, and after a load that finds no map, however far the clock then advances; a forced source loss through `ReportLoss` dropping the reading before its limit and releasing the pin it held; two windows, two view models each built with its own `FakeTimeProvider`, where advancing one clock past the limit expires exactly that window's reading and leaves the other window's reading current, with no shared reading, pin or timer; a map reload through `ReloadMapAsync` keeping a still-valid reading and a pin, dropping a reading the reloaded map rejects and releasing its pin, keeping the "The selected floor is not part of the loaded map. Choose a starting point." wording for a missing floor, and publishing no route when the loss arrives while a route calculation is in flight; `Dispose` and `EndPositionSession` clearing the shown position and stopping the timer, and `ApplyNoMap` through a load that finds no map leaving nothing shown and raising nothing as the clock advances (data-model.md Rules rows "Clock moves backwards", "Reset, dispose, no map", "Map reload", "Session end"; FR-001, FR-008, FR-011, FR-012, FR-015) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/PositionFreshnessResolverTests.cs, MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/ViewModel_FactoryWayfindingPositionTests.cs

**Checkpoint**: the boundaries hold across two windows, a map reload and every session-end path, and no callback fires afterwards (W02.03).

## Phase 6: Polish

**Files**: docs/factory-wayfinding/README.md, specs/021-position-freshness/mtm-verification.md, specs/021-position-freshness/mtm-mcp.json, MTM_DeepSeek/.run/W02.json, MTM_DeepSeek/tasks/W02.md

**Wave 1: independent (different files)**

- [x] T012 [P] Update the positioning lines of `docs/factory-wayfinding/README.md`: each window owns one freshness resolver driven by a `TimeProvider`, the 15-second satellite and 8-second beacon limits live in `PositionPolicy.MaximumAge` and a manual check-in never ages out, a reading stamped after the clock is never shown, expiry and a reported loss clear the shown position, the route and the steps while the destination and the route request stay and check-in is offered through the starting-point prompt and `StartPointRequested`, a pinned source suppresses the other sources and its loss releases the pin, a map reload keeps a valid reading and re-validates it against the new map, the session ends on page unload, view model dispose or no map, nothing is logged or stored, and the "Choose a source" pane of guide 24 is not built by this card (FR-013, FR-014, FR-016, FR-017; SC-001 to SC-006) · docs/factory-wayfinding/README.md

- [x] T013 [P] Run the build and formatting hygiene pass over the four production files and the three test files (`Positioning.cs`, `PositionFreshness.cs`, `ViewModel_FactoryWayfinding.cs`, `FactoryWayfindingPage.xaml.cs`, `FakeTimeProvider.cs`, `PositionFreshnessResolverTests.cs`, `PositionPolicyTests.cs`, `ViewModel_FactoryWayfindingPositionTests.cs`) plus the WinUI test project file: `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64` reports zero errors and no new warning, `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes --verbosity minimal` exits 0 after any needed format run on those files, no `TODO`, `FIXME`, `HACK` or `XXX` is left in them, and they are checked with the local `sonarqube` server or the recorded fallback; then open the feature verification report with those observed results, the change summary, the file list and the command list, or their limitations (SC-007; constitution VI, VII; MTM_DeepSeek/MCP.md sonarqube row) · specs/021-position-freshness/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2: single task (the live Windows observation, synthetic TestHost only)**

- [x] T014 Observe expiry on a live window against the unchanged synthetic `MTM_WinUI3_Library.Factory_Wayfinding.TestHost` with `winapp` (never against anything else): launch the TestHost on the demo map, identify its process and window, click `TestHarness.ReloadMap` so `BuildLocationChoices` restamps every simulated choice at that moment, select the `Simulated GPS · 5 m accuracy (D-01)` item in `TestHarness.Location` inside the 15-second window, and, if the automation reaches it before the limit, select Rack A-12 and activate Take me there so a route with steps is active; capture the UIA tree text and a screenshot while the marker and accuracy ring are drawn, then wait past the limit (more than 15 seconds after the reload) and capture again: the drawn marker and ring are gone, the route and steps are gone, the source text reads `Source: none`, the route panel shows `Choose a starting point to calculate the route.` and focus is on `TestHarness.Location`. Every choice is stamped when the choices are built, so a second attempt after the limit needs another Reload map, which also resets the selection to `No location`; if the route could not be made active inside the window, record that timing limit and claim only the marker, ring and text actually observed, leaving the route and steps clearing to the fake-clock test T010; close the TestHost process afterwards, and record the actions, the UIA texts, the display scale, the screenshot references and any unobserved part in the report (spec "What needs live Windows verification later"; plan Verification; research.md D12; FR-009, FR-014) · specs/021-position-freshness/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

**Wave 3: single task (the Wayfinding gate runs the new tests and fails without them)**

- [x] T015 Prove the new tests run inside the existing Wayfinding gate: run `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` and record the pass counts of both projects against the counts the previous card's final gate recorded (89 in `MTM_WinUI3_Library.Factory_Wayfinding.Tests`, 50 in `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` unless a later card moved them, in which case record the actual before and after), showing the delta equals the new cases; then break one assertion in `PositionFreshnessResolverTests.cs` and one in `ViewModel_FactoryWayfindingPositionTests.cs` and observe `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` exit non-zero with each failing test named, and observe the same with `dotnet test <project> -c Release -p:Platform=x64` for each project; restore both edits and re-run the gate green, recording every observed line and count in the report (SC-007; FR-015) · specs/021-position-freshness/mtm-verification.md

**⟶ Wait for Wave 3 to finish, then:**

**Wave 4: independent (different files)**

- [x] T016 [P] Extend the feature verification report with the check-to-test map for all three card checks (each check id named once there), the test names and files that cover it, the red-then-green receipts for T003, T005, T010 and T011, the inspection findings for the two drift items no assertion could reach before the seams existed, the cases the fake clock cannot show, and one integration-contract entry for the position-source view of guide 24: the window's view model creates the resolver with the window's options and clock, a host still hands samples to `SetPositionAsync`, a null `CurrentPosition` clears both position layers so `FactoryMapControl` needs no change, the offer of check-in is the existing starting-point prompt and `StartPointRequested`, a source may be pinned through the resolver's `Pin` and reported lost through `ReportLoss` while the pane's own controls are left to a later card, and the resolver is released with the window's session; list the differences from the 24-beacon concept and the observed live result from T014 (FR-017; SC-001 to SC-007) · specs/021-position-freshness/mtm-verification.md

- [x] T017 [P] Record all five MCP dispositions for this feature under `card` `W02` and `servers` `serena`, `microsoft-learn`, `context7`, `winapp` and `sonarqube` with status, tool, target, reason, fallback and result following `MTM_DeepSeek/MCP.md`, keeping every failed or missing check visible and recording `winapp` as used with the T014 observation or unavailable with the fallback that was actually run · specs/021-position-freshness/mtm-mcp.json

**⟶ Wait for Wave 4 to finish, then:**

**Wave 5: independent (different files)**

- [x] T018 [P] Bind the card and write the card run record: `python -B MTM_DeepSeek/tools/flow.py bind W02 specs/021-position-freshness` when it is not yet bound, then one distinct result per check key with the observed expected and actual outcome and its test or inspection path, the `views` entry for `24-beacon` holding the integration contract and the T014 observation, the repository-relative `evidence_files` including the four touched test and production paths and the feature report, and the exact `verification` commands with their counts and exit codes · MTM_DeepSeek/.run/W02.json

- [x] T019 [P] Tick the three card checkboxes in `MTM_DeepSeek/tasks/W02.md` now that each check's test or inspection has passed, keeping the local check ids and the wording unchanged · MTM_DeepSeek/tasks/W02.md

**⟶ Wait for Wave 5 to finish, then:**

**Wave 6: single task (the four local review gates, from actual runs)**

- [x] T020 Run the installed `speckit.verify-tasks`, `speckit.verify.run`, `speckit.review.run` and `speckit.tdd.verify` checks for this feature in the spelling this project registered, and record the four gate lines `verify-tasks: PASS ...`, `verify.run: PASS ...`, `review.run: PASS ...` and `tdd.verify: PASS ...` with their real observations in the report, appending any task they create instead of closing a failed check · specs/021-position-freshness/mtm-verification.md

**⟶ Wait for Wave 6 to finish, then:**

**Wave 7: single task (the closing gate and lint)**

- [x] T021 Validate against Success Criteria: run `pwsh -NoProfile -File eng/verify-ci.ps1` (using `-Library Wayfinding` while iterating, then the full gate) and confirm it exits 0 with both Wayfinding test projects running the new tests, run `python -B MTM_DeepSeek/tools/flow.py lint` and confirm it exits 0, and write the commands, counts and exit codes into the report before the closeout procedure runs `python -B MTM_DeepSeek/tools/flow.py finish W02`; nothing in this card commits or pushes (SC-007; FR-017) · specs/021-position-freshness/mtm-verification.md

**Checkpoint**: the positioning guide states the freshness rule, the live observation and the gate proof are recorded from real runs, the check-to-test map, the integration contract and the five MCP dispositions are written, the run record and the card boxes follow the observed runs, the four review gates pass, and the local gate and the flow lint both exit 0.

## Dependencies & Execution Order

- Phase dependencies: Setup (Phase 1) blocks everything. Foundational (Phase 2) is empty. US1 (Phase 3) runs first and delivers the resolver, the policy limits and the view-model and page wiring. US2 (Phase 4) and US3 (Phase 5) wait for US1 because both drive the wired view model and the resolver. Polish (Phase 6) waits for the last story.

- Waves per phase: Phase 1 has the fake clock (T001), then the link into the WinUI test project (T002). Phase 3 has the failing reproduction (T003), then the policy cases and the W02.01 contract tests in parallel (T004, T005), then the policy limits (T006), then the resolver (T007), then the view model wiring (T008), then the two page lines (T009). Phase 4 is one test task (T010). Phase 5 is one test task (T011). Polish has the guide and the hygiene pass in parallel (T012, T013), then the live observation (T014), then the gate proof (T015), then the report's check-to-test map and the MCP dispositions in parallel (T016, T017), then the run record and the card tick in parallel (T018, T019), then the four review gates (T020), then the closing gate and lint (T021).

- Red then green: T003 is written against the unmodified view model and fails on the stale sample it shows and routes from; T005, T010 and T011 cannot compile before `PositionFreshnessResolver` and `PositionPolicy.MaximumAge` exist, so their red is the missing member, which T006, T007 and T008 supply. T003 turns green at T008 with no further test edit, because the only production change that reaches `SetPositionAsync` is the resolver wiring.

- Card checks: W02.01 on T005, with its implementation in T006, T007, T008 and T009 and its reproduction in T003; W02.02 on T010; W02.03 on T011. Each check id appears on that one task line only.

- Ordering risk, settled by running: the live observation in T014 depends on a real 15-second window measured from the Reload map click, because the TestHost stamps its simulated choices once when it builds them, and a reload also resets the selection to `No location`; the satellite choice gives the longest window, the route must be made active inside it, and a second attempt needs another reload. If the window cannot hold the route, T014 records that limit and T010 keeps the route-clearing claim. The second risk is the WinUI test project: T010 and T011 construct the view model off a UI thread, so the wiring must keep `AttachDispatcher` optional and never call `DispatcherQueue.GetForCurrentThread` in the constructor (research.md D8); if a test needs the queue it passes a fake one or none.
