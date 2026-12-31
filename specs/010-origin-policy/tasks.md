# Tasks: Origin policy — reject unbound origins

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Wayfinding Core, WinUI, Cli and Tests projects exist and the test project already references Core and copies the demo map as `demo.json`.

## Phase 2: US1 (P1) — Bounds, binding, type and floor checks, derived manual coordinates and the beacon approach

- [x] T001 [US1] Add the origin policy tests for W01.01 against the demo map (maps/demo/map.json copied as demo.json): the demo B-14 beacon sample at (74, 30) resolves to the authored approach node `mid` with label `Beacon · B-14 approx. Aisle 14`; a manual sample for D-01 resolves with the checkpoint coordinates derived from the map; a satellite sample at the dock keeps the accuracy rule and nearest-node endpoint; a finite point outside the 100 x 60 floor extents is rejected by the general guard; a beacon estimate just inside and just outside the 12-unit zone tolerance is accepted and rejected (data-model.md Resolution rules; OriginResolution) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/OriginPolicyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T002 [US1] Add Core OriginPolicy.cs with OriginResolution and Resolve plus ResolveManual, ResolveBeacon, ResolveSatellite and IsInsideFloor: general guard rejects null map, blank floor, non-finite values and points outside the floor extents; manual takes coordinates and zone from the checkpoint; beacon checks existence, type Beacon, floor, advertisement binding with non-empty UUID, floor zone and 12-unit estimate tolerance then uses the beacon Node; satellite reuses PositionPolicy.AcceptFix and the nearest-node rules (data-model.md OriginPolicy; OriginResolution) · MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs

**Checkpoint**: bounds, binding, type and floor are checked and derived manual coordinates and the beacon approach are proven (W01.01).

## Phase 3: US2 (P1) — Supplied manual coordinates cannot disagree with the approved checkpoint

- [x] T003 [US2] Add the manual disagreement and invalid-case tests for W01.02 after the rejection tests: a manual sample naming D-01 with coordinates more than 0.5 floor units from the checkpoint is rejected and yields no position or endpoint; coordinates within tolerance are accepted and the resolved position is the checkpoint's own coordinates and zone; a checkpoint whose stored coordinates are outside the floor is rejected; a manual sample for an unknown checkpoint, for another asset type or for another floor is rejected (data-model.md Rejection catalogue) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/OriginPolicyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T004 [US2] Enforce the manual rules in ResolveManual: resolve the resolved position strictly from the approved checkpoint, reject supplied coordinates differing by more than 0.5 floor units with the disagreement message, reject unusable checkpoint coordinates and keep the existing prompt when the checkpoint has no walkable approach node (data-model.md Resolution rules Manual row) · MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs

**Checkpoint**: supplied manual coordinates can never disagree with the approved checkpoint (W01.02).

## Phase 4: US3 (P1) — Reject nonexistent, rack, other-floor, unbound and out-of-bounds samples; demo B-14 still works

- [x] T005 [US3] Add the invalid origin matrix tests for W01.03: nonexistent beacon id, rack asset id, beacon on another floor, beacon without an advertisement binding entry, binding with empty UUID, missing assigned zone, estimate outside the zone and out-of-bounds manual and satellite points are each rejected with the documented message and no endpoint; the demo B-14 sample still resolves; Service_Route.FindRouteToAsset(null, ...) returns NeedsStart with no route so a rejected origin leaves no directions (data-model.md Rejection catalogue) · MTM_WinUI3_Library.Factory_Wayfinding.Tests/OriginPolicyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T006 [US3] Delegate ViewModel_FactoryWayfinding.ValidateAndResolvePosition and its SetPositionAsync and ApplySession callers to OriginPolicy.Resolve, store the resolved position, endpoint, label, prompt and rejection, delete the duplicated branch and FindNodesWithin code, and confirm the rejection path clears the current position and endpoint and recalculates so no active route or steps remain (data-model.md View model mapping) · MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs

**Checkpoint**: every invalid origin is rejected, demo B-14 still works and no directions stay active after a rejection (W01.03).

## Phase 5: Polish

- [x] T007 Document the origin policy contract, the rejection catalogue, the demo values and what the view model delegates in the feature report · specs/010-origin-policy/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

- [x] T008 Run verify-tasks, verify.run, review.run and tdd.verify locally and record their PASS lines with observations in the report · specs/010-origin-policy/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T009 Validate against Success Criteria: focused origin policy tests, full Wayfinding test project, solution Release build with zero warnings and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding`; record counts and the five MCP dispositions in mtm-verification.md and mtm-mcp.json · specs/010-origin-policy/mtm-verification.md, specs/010-origin-policy/mtm-mcp.json

## Dependencies & Execution Order

- US1 (T001 tests then T002 OriginPolicy core) → US2 (T003 manual tests then T004 manual rules) → US3 (T005 invalid matrix then T006 view model delegation) → Polish (T007 → T008 → T009).
- T001, T003 and T005 share OriginPolicyTests.cs so each runs after the previous story's implementation lands; T006 depends on the policy existing in Core.
