# Feature Specification: Origin policy — reject unbound origins

## What changes

Core gains a single `OriginPolicy.Resolve(map, sample, maximumGpsAccuracyMetres)` that validates every incoming position sample against the loaded map before it can become a starting point. The general coordinate guard now checks the floor extents, manual samples derive their coordinates from the approved checkpoint and reject supplied values that disagree, and beacon samples must resolve to a real Beacon asset that is bound to an advertisement entry on the same floor with an assigned zone, with the BLE estimate inside that zone before the beacon's authored approach node is used. The WinUI `ViewModel_FactoryWayfinding` delegates its validation to this Core policy instead of keeping its own copy.

## User Scenarios & Testing

### User Story 1 - Validate bounds, binding, type and floor, then derive coordinates and the approach (Priority: P1)

A position sample only names a floor and coordinates. The policy checks that the floor exists, that the point lies inside the floor extents, and for beacons that the ID names an asset of type Beacon on that floor that has an advertisement binding and an assigned zone on that floor. Manual samples take their coordinates from the selected checkpoint. A beacon estimate is validated against the beacon's assigned zone and, when valid, the beacon's authored approach node becomes the routing endpoint.

**Why this priority**: this is the defect fix; the previous view model accepted any non-empty beacon ID and never checked floor extents.

**Independent Test**: build maps from the demo fixture and synthetic variants and call `OriginPolicy.Resolve` with manual, beacon and satellite samples, asserting the endpoint, rejection and derived coordinates.

**Acceptance Scenarios**:

1. **Given** a beacon sample naming a bound Beacon asset on the same floor with its estimate inside the beacon's assigned zone, **When** it is resolved, **Then** it is accepted with the beacon's authored approach node as the endpoint.
2. **Given** a manual sample naming the approved checkpoint with matching coordinates, **When** it is resolved, **Then** it is accepted and the resolved position takes the checkpoint's coordinates from the map, not the supplied ones.
3. **Given** a manual sample that names the checkpoint but supplies coordinates that differ from the checkpoint, **When** it is resolved, **Then** it is rejected so supplied manual coordinates can never disagree with the approved checkpoint.
4. **Given** a sample with a point outside the floor width or height, **When** it is resolved, **Then** it is rejected by the general coordinate guard even though the coordinates are finite.
5. **Given** a satellite fix with accepted accuracy, **When** it is resolved, **Then** the existing nearest-node behaviour and accuracy limit are preserved and floor extents are enforced.

### User Story 2 - Invalid IDs and unbound beacons are rejected (Priority: P1)

A beacon reading is rejected when its ID does not exist in the map, when the ID belongs to an asset of another type such as a rack, when the beacon belongs to another floor, when the beacon has no advertisement binding, when the beacon has no assigned zone on the floor, or when the estimate lies outside the beacon's assigned zone. The correct demo B-14 sample still works.

**Why this priority**: the original finding is that an unknown non-empty beacon ID was accepted through the fallback label.

**Independent Test**: resolve one sample per rejection case against the demo map and synthetic map variants and assert the rejection text, null endpoint and that the demo B-14 sample still yields its approach node.

**Acceptance Scenarios**:

1. **Given** a beacon sample with an ID that is not in the map, **When** it is resolved, **Then** it is rejected as not existing.
2. **Given** a beacon sample whose ID is a rack asset, **When** it is resolved, **Then** it is rejected because the asset is not of type Beacon.
3. **Given** a beacon sample for a Beacon asset that belongs to another floor than the sample, **When** it is resolved, **Then** it is rejected as the wrong floor.
4. **Given** a Beacon asset with no entry in the map's beacons binding array, **When** its sample is resolved, **Then** it is rejected as missing an advertisement binding.
5. **Given** a bound Beacon asset whose zone is missing from the floor zones, **When** its sample is resolved, **Then** it is rejected as having no assigned zone.
6. **Given** a bound beacon sample whose estimate is farther from the beacon position than the zone tolerance, **When** it is resolved, **Then** it is rejected as outside the assigned zone.
7. **Given** the demo map and the demo B-14 beacon sample at (74, 30), **When** it is resolved, **Then** it is accepted with the label `Beacon · B-14 approx. Aisle 14` and the approach node `mid`.

### User Story 3 - Invalid samples cannot leave directions active (Priority: P1)

When an invalid sample is rejected while directions are requested, the view model drops the current position and endpoint and recalculates, so no active route or steps remain; the route request itself stays so the operator is prompted for a starting point.

**Why this priority**: a rejected sample must never keep stale directions displayed as if they belonged to the invalid origin.

**Independent Test**: assert for every invalid sample that the policy yields no endpoint and that the Core route service returns no route for a null starting endpoint, and verify the view model's rejection path clears the active route.

**Acceptance Scenarios**:

1. **Given** a rejected sample, **When** the resolution is inspected, **Then** it carries no endpoint and no position.
2. **Given** a route requested with no endpoint, **When** the Core route service is asked, **Then** it returns NeedsStart with no route, so the view model's recalculation clears the active route and steps.
3. **Given** a valid origin after a rejected sample, **When** it is resolved, **Then** routing succeeds again with no poisoned state from the rejection.

## Edge Cases

- A null map, empty floor ID, non-finite X or Y, or a floor not present in the map is rejected by the general guard.
- A floor with a non-finite or non-positive width or height rejects every sample.
- A point exactly on the floor boundary (x = width or y = height) is inside; a point beyond it is outside.
- A checkpoint ID that names another asset type or another floor is rejected as not found on this floor.
- A checkpoint whose stored coordinates are outside the floor extents is rejected.
- A checkpoint without a node is accepted with a prompt that it has no walkable approach point (existing behaviour preserved).
- A beacon bound with an empty GUID is treated as unbound, matching the map validator's invalid binding rule.
- A valid beacon whose node is missing from the floor nodes is accepted with a prompt instead of an endpoint.
- The zone tolerance is 12 floor units, the same tolerance the previous beacon branch used for nearest nodes.

## Requirements › Functional Requirements

- **FR-001**: `OriginPolicy.Resolve` MUST reject a null map, a blank or non-finite sample and an unknown floor, and MUST reject any sample whose coordinates fall outside the floor extents (width and height from the map, inclusive bounds).
- **FR-002**: Manual samples MUST require a checkpoint asset of type Checkpoint on the sample's floor; resolved manual coordinates MUST be taken from that checkpoint, and supplied coordinates differing from the checkpoint by more than 0.5 floor units MUST be rejected.
- **FR-003**: Beacon samples MUST require a non-empty ID that names an existing asset of type Beacon on the sample's floor; a missing asset, a non-Beacon asset such as a rack, or a beacon on another floor MUST each be rejected with a distinct message.
- **FR-004**: Beacon samples MUST require an advertisement binding entry for the asset in the map's beacons array with a non-empty UUID, and MUST require the beacon's zone to exist in the floor's zones; otherwise the sample is rejected.
- **FR-005**: A bound beacon sample MUST be rejected when its estimate is farther from the beacon's authored position than the 12-unit zone tolerance, and when accepted MUST use the beacon's authored approach node as the routing endpoint (or a prompt when the node is missing from the floor).
- **FR-006**: Satellite resolution MUST keep the existing `PositionPolicy.AcceptFix` accuracy rule, nearest-node endpoint within the accuracy radius and prompts, while inheriting the floor extents guard.
- **FR-007**: The WinUI view model MUST delegate sample validation to `OriginPolicy.Resolve`, store the resolved position, and on rejection clear the current position and endpoint and recalculate so no active route or steps remain.
- **FR-008**: The demo map's B-14 beacon sample at (74, 30) MUST still resolve with the label `Beacon · B-14 approx. Aisle 14` and the approach node `mid`.
- **FR-009**: Tests MUST cover every rejection case (nonexistent ID, rack ID, other floor, missing binding, missing zone, out-of-bounds estimate, out-of-bounds general point, disagreeing manual coordinates) and the accepted demo beacon and manual checkpoint cases.
- **FR-010**: The change MUST stay in the Wayfinding Core policy plus the view model delegation and its tests; map schema, validator, route service, search, calibration and the TestHost stay unchanged.

## Key Entities

- **OriginResolution** (new): accepted flag, resolved position, endpoint, source label, prompt and rejection.
- **OriginPolicy** (new, Core): the map-aware resolver for manual, beacon and satellite samples plus the floor extents guard.
- **PositionSample / PositionPolicy** (existing): the sample record and the source-priority/expiry policy stay unchanged.
- **FactoryMap, Floor, Asset, Beacon, Zone** (existing): the loaded map supplies floors, extents, assets, beacon bindings and node ids.
- **ViewModel_FactoryWayfinding** (existing, WinUI): delegates validation and applies the resolved position, endpoint and rejection text.

## Success Criteria › Measurable Outcomes

- **SC-001**: Every invalid sample (nonexistent beacon, rack id, wrong floor, missing binding, missing zone, estimate outside the zone, point outside the floor, manual coordinates disagreeing with the checkpoint) is rejected with no endpoint.
- **SC-002**: The demo B-14 beacon sample resolves to the `mid` approach node with the `Beacon · B-14 approx. Aisle 14` label, and the demo manual checkpoints resolve to their authored node and coordinates.
- **SC-003**: A rejected sample leaves no endpoint, and the route service returns NeedsStart for a null endpoint so the view model clears the active route and steps.
- **SC-004**: The Wayfinding test suite passes with the new tests and the solution builds with zero warnings.

## Non-goals

- Changing freshness, expiry, source priority or `PositionPolicy.Resolve` (card W02).
- Changing manual/QR check-in UI, checkpoint lists or the scanner (card W03).
- Changing the map validator, the map schema, the route service or the TestHost simulation.
- Any Wi-Fi, network or hardware position source; only the existing sources are validated.

## Rules for this change

- Core stays net10.0 and platform-neutral; the WinUI view model only delegates.
- Preserve existing public contracts and x64 mappings; additive Core surface (`OriginPolicy`, `OriginResolution`).
- Reuse the existing geometry formatting helper for readable rejection text.
- No new third-party package; tests use xUnit against the existing demo map fixture (`maps/demo/map.json` copied as `demo.json`).
- CI stays local through the repository verification script; no commit or push.

## Verification plan

1. Run the new origin policy tests against the demo map and synthetic variants.
2. Run the full Wayfinding test project and the solution build.
3. Run the local verification script through the card closeout.
4. Record the evidence form results (no UI views for this card).

## Assumptions

- Floor origin is NW as the validator enforces, so floor extents are 0 ≤ x ≤ width and 0 ≤ y ≤ height in floor units.
- A beacon's authored position is the Beacon asset's own X/Y; its assigned zone is its ZoneId that must exist in the floor's zones list; its approach is its Node.
- The manual coordinate tolerance of 0.5 floor units accepts float noise from UI conversion while rejecting a mismatched point.
- `PositionSample.Zone` supplied by the provider is informational and is normalized to the beacon zone or checkpoint zone on acceptance.

## Exact values to keep

- Zone tolerance `12` floor units; manual coordinate tolerance `0.5` floor units
- Floor `F1` `100` × `60`; demo beacon `B-14` asset `b` at `(74, 30)` zone `E` node `mid` binding uuid `00112233-4455-4677-8899-aabbccddeeff`
- Demo checkpoint `D-01` asset `d` at `(10, 50)` node `dock`; `G-02` asset `g` at `90, 50` node `gate`; rack `Rack A-12` asset `a12`
- Rejection wording for demo beacon: `Beacon · B-14 approx. Aisle 14`
- Check IDs `W01.01`, `W01.02`, `W01.03`
- Gate line `MTM-CONSTITUTION: PASS`
