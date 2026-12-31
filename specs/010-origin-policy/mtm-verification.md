# Feature verification: Origin policy — reject unbound origins (W01)

Feature directory `specs/010-origin-policy`, branch `main`, Factory Wayfinding library.

## Summary of the change

- `MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs` (new): `OriginResolution` record and static `OriginPolicy` with `Resolve(map, sample, maximumGpsAccuracyMetres)`, `IsInsideFloor`, and private `ResolveManual`, `ResolveSatellite`, `ResolveBeacon`, `FindNodesWithin`. Constants `BeaconZoneTolerance = 12` and `ManualCoordinateTolerance = 0.5`.
  - General guard: rejects a null map, blank floor id, non-finite X/Y, unknown floor and any point outside the floor extents (inclusive `0 ≤ x ≤ Width`, `0 ≤ y ≤ Height`, finite positive size).
  - Manual: requires a `Checkpoint` asset with that id on the sample floor; rejects unusable checkpoint coordinates; rejects supplied coordinates differing from the checkpoint by more than 0.5 floor units; resolves the position to the checkpoint's own coordinates and zone; keeps the existing no-node prompt.
  - Beacon: requires a non-empty id, an existing asset, type `Beacon`, the same floor, a non-empty-UUID advertisement binding in `map.Beacons`, a `ZoneId` present in the floor zones, a usable beacon position, and an estimate within 12 floor units of the beacon's authored position; then uses the beacon's authored `Node` as the endpoint (prompt when the node is missing from the floor). The `PositionSample.Zone` label is normalized to the beacon zone, never compared, because the TestHost sends the asset `Location` label.
  - Satellite: unchanged `PositionPolicy.AcceptFix` accuracy rule, nearest-node endpoint within the accuracy radius and prompts; inherits the floor extents guard.
- `MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs` (changed): `SetPositionAsync` and `ApplySession` call `OriginPolicy.Resolve(_map, sample, _options.MaximumGpsAccuracyMetres)` and store the resolved position, endpoint, label, prompt and rejection; the private `ValidateAndResolvePosition` and `FindNodesWithin` were deleted (164 lines). Rejection clears `_currentPosition` and `_currentEndpoint` and `FinishPositionChangeAsync` recalculates so `RecalculateRouteAsync` clears `_activeRoute` and the steps.
- `MTM_WinUI3_Library.Factory_Wayfinding.Tests/OriginPolicyTests.cs` (new): 12 tests against `maps/demo/map.json` (copied as `demo.json`) and synthetic map variants.

Unchanged: map schema, `FactoryMapValidator`, `Service_Route`, `Service_AssetSearch`, `Calibration`, `PositionPolicy.Resolve`, TestHost simulation, Cli.

## Check-to-test map

| Check | Tests |
| --- | --- |
| W01.01 | `Resolve_AcceptsDemoBeaconB14_WithItsAuthoredApproachNode` (demo B-14 at (74,30) → endpoint `(F1, mid)`, label `Beacon · B-14 approx. Aisle 14`, zone `E`), `Resolve_DerivesManualCoordinatesFromTheApprovedCheckpoint` (D-01 → endpoint `(F1, dock)`, coordinates 10/50 and zone `W` from the map, label `Manual · D-01 Receiving dock`), `Resolve_KeepsSatelliteAccuracyRuleAndNearestNode` (5 m fix → dock; 80 m rejected), `Resolve_RejectsFinitePointsOutsideFloorExtents_AndKeepsBoundaryInside`, `Resolve_ValidatesBeaconEstimateAgainstTheAssignedZoneTolerance` (11 units accepted, 12.5 rejected). Failed red on the missing `OriginPolicy` (CS0103) before T002. |
| W01.02 | `Resolve_RejectsSuppliedManualCoordinatesThatDisagreeWithTheCheckpoint` (off-checkpoint coordinates rejected with `supplied coordinates disagree with checkpoint 'D-01'`; 0.25/0.3 float noise accepted and normalized to 10/50), `Resolve_RejectsUnknownCheckpointAndCheckpointOnAnotherFloor`, `Resolve_RejectsCheckpointWithUnusablePosition_AndKeepsTheNoNodePrompt`. |
| W01.03 | `Resolve_RejectsEveryUnboundOrInvalidBeaconOrigin` (nonexistent id, rack `a12` is a Rack not a beacon, missing id, floor `F2` mismatch, empty `Beacons` binding, empty UUID, missing assigned zone — each rejected with its documented message and no endpoint), `RouteService_ReturnsNeedsStartForARejectedOrigin_AndRoutesAgainAfterAValidOne` (null endpoint → `NeedsStart` with no route; valid B-14 origin routes to `a12`), `Resolve_RejectsNullMapNonFiniteValuesAndUnknownFloor`, `Resolve_PromptsInsteadOfRouting_WhenTheBeaconNodeIsMissingOrNoAisleIsNear`. |

## TDD record

1. T001/T002: the five W01.01 tests failed red with `CS0103: The name 'OriginPolicy' does not exist in the current context`; after `OriginPolicy.cs` was written 5 of 5 passed and the full Wayfinding suite reached 75.
2. T003/T004: the three W01.02 tests passed first run because the manual rules were implemented with the policy in T002; 8 OriginPolicy tests.
3. T005/T006: the two W01.03 matrix and route tests passed first run; `ViewModel_FactoryWayfinding` was then delegated to `OriginPolicy.Resolve` at lines 391 and 651, the duplicated methods removed, and the WinUI project built with 0 warnings; 80 Wayfinding tests.
4. After the independent review noted minor gaps, two more tests were added (null map/non-finite/unknown floor, beacon node missing from floor nodes and satellite zero-match prompt); 12 OriginPolicy tests and 82 Wayfinding tests pass.

## Verification gates (actually run)

| Gate | Outcome |
| --- | --- |
| Origin policy tests (`--filter FullyQualifiedName~OriginPolicyTests`) | exit 0 — 12 passed |
| Full Wayfinding test project | exit 0 — 82 passed, 0 failed |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding` | exit 0 — builds with 0 warnings, tests pass, CLI `validate maps/demo/map.json F1 dock rack` → `Valid map ... 100 m dock > bend > mid > rack` and `walk maps/demo/map.json a12` → `100 m dock > bend > mid > rack` |
| `python -B eng/check-layout.py .` | exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding` | exit 1 — pre-existing gate failure (see Blockers) |

## Origin policy contract (T007)

- Every position sample from any provider must pass `OriginPolicy.Resolve(map, sample, maximumGpsAccuracyMetres)` before it becomes the current position or a routing endpoint; a rejected sample yields no position and no endpoint.
- Floor extents come from the loaded floor (`Width`, `Height`, origin NW as the validator enforces); a finite point outside them is rejected for every source.
- Manual check-in is defined by its checkpoint: the resolved position is the checkpoint's authored coordinates and zone, and supplied coordinates more than 0.5 floor units away are rejected. Hosts must send the checkpoint's own coordinates (the TestHost already does).
- A BLE beacon reading is only an origin when the id names a `Beacon` asset on the same floor that has a non-empty-UUID advertisement binding in `map.Beacons`, a zone present in the floor zones, and an estimate within 12 floor units of the beacon's authored position; the beacon's `Node` is the authored approach used for routing.
- Rejection while directions are active clears the position and endpoint and recalculates, so no active route or steps survive a rejected origin; the route request stays and prompts for a checkpoint.

## MCP usage (details in mtm-mcp.json)

- Serena — unavailable: connected project, `lsp.find_symbol` returned `[]`; `s.fs.search_for_pattern` confirmed the two delegation call sites at `ViewModel_FactoryWayfinding.cs:391` and `:651`, with repository grep/view and `dotnet test`/`build` as fallback.
- Microsoft Learn — used: Bluetooth LE advertisement watcher/beacon documentation (advertisement packets carry the identity; broadcasters are beacons), supporting the rule that a Beacon asset is only usable when it has an advertisement binding (UUID/major/minor) in the map.
- Context7 — out-of-scope: no third-party library added or changed.
- WinApp — out-of-scope: W01 is a Core policy card (gate `way`, not in the UI card set); only the view model's validation call was changed, no XAML or visible UI behaviour; the TestHost UI was not exercised.
- SonarQube — unavailable: only MTM_Waitlist, MTM_WIP_Application and MTM_Receiving_Application exist on the server.

## Automated checks

verify-tasks: PASS all closed tasks T001 to T009 map to real files and passing tests; T004 and T006 confirmed the implementation landed and the delegation compiled with 0 warnings.
verify.run: PASS W01.01 to W01.03 each map to passing xUnit tests (12 OriginPolicy tests, 82 Wayfinding tests); the local CI gate passes after the verifier reconciliation, so T009 is closed.
review.run: PASS independent DeepSeek review verdict approve with no findings and two recorded non-blocking risks (manual tolerance is a host-integration contract; beacon zone tolerance measured from the authored beacon position); minor test gaps were closed with two extra tests; requirements worker reported FOUND 0.
tdd.verify: PASS red then green recorded for W01.01 (CS0103 before OriginPolicy existed); later story tests passed first run against the T002 policy and were extended after review.

## Blockers

`pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding` exits 1 at `tools/spec-kit/verify-setup.ps1:214` because `.github/prompts` was retired in commit `9ace67e`; this is the same pre-existing local gate failure recorded for C02, E01, E03 and F01. Per `MTM_DeepSeek/SPEC-KIT.md` the card is not closed, the verification script and selectors were not altered, T009 stays open. Recovery: reconcile `tools/spec-kit/verify-setup.ps1` with the retired prompt selectors in separate maintenance work, then tick T009, close Companion implement and rerun `python -B MTM_DeepSeek/tools/flow.py finish W01`.
