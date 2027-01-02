# Feature Specification: Position freshness in active sessions

**Source**: W02
**Part of**: origin-policy

## What changes

The map now lets go of a location and the directions built on it as soon as the reading behind them goes out of date, instead of keeping a stale marker on the floor plan until a better reading happens to arrive. An employee who walks out of beacon range or loses satellite reception keeps their chosen destination on screen and is asked to check in at a nearby checkpoint, and the map tidies itself up without anyone touching it.

## User Scenarios & Testing

### User Story 1 - An out-of-date reading stops being shown on its own (Priority: P1)

A window shows where the employee is. Each reading carries the moment it was taken; once that moment is older than its source allows, the reading is no longer good enough to show, even if nothing else arrives. Each open window keeps its own view of the readings, so one window's clock or pin never changes what another window shows.

**Why this priority**: this is the defect. Today the page accepts a single sample from the host and never ages it out, so a marker and a route can sit on screen long after the reading stopped being true.

**Independent Test**: give the resolver a satellite reading and a beacon reading stamped at a known instant, advance a test clock, and assert which reading is current at each step, with no further samples delivered.

**Acceptance Scenarios**:

1. **Given** a satellite reading taken at time T and an automatic source selection, **When** the clock reads T + 15 seconds, **Then** that reading is still the current one.
2. **Given** the same reading, **When** the clock reads T + 16 seconds with no other reading delivered, **Then** there is no current reading.
3. **Given** a beacon reading taken at time T, **When** the clock reads T + 8 seconds it is current, and at T + 9 seconds there is no current reading.
4. **Given** a reading stamped after the current clock (a future reading), **When** it is offered, **Then** it is not shown and cannot become a starting point.
5. **Given** a fresh beacon reading and an older but still valid satellite reading, **When** a reading is chosen, **Then** the satellite reading wins (higher source first, then the newest reading of that source).
6. **Given** an operator has pinned a source, **When** readings from other sources arrive, **Then** they are held but never shown, even when they are fresher or of higher priority. (W02.01)

### User Story 2 - Losing the reading clears the marker and the route but keeps the destination (Priority: P1)

When the shown reading goes out of date, or its source reports that it has lost the location, the map removes the "you are here" marker and its accuracy or zone ring, and the directions and step list go away. The destination the employee was looking for stays selected, and the page asks them to check in, because a route cannot be shown without a starting point.

**Why this priority**: a stale route is worse than no route. Clearing only the marker would leave directions drawn from a position that is no longer true.

**Independent Test**: with a route active to a selected target, let the shown reading expire, and assert that the shown position, the route and the step list are empty, the target is still selected, and the check-in prompt has been offered.

**Acceptance Scenarios**:

1. **Given** a shown satellite reading and an active route with steps, **When** the reading ages out, **Then** the shown position becomes nothing and the map has no marker and no accuracy ring.
2. **Given** the same case, **When** the route is recalculated, **Then** there is no route and no steps, and the route panel shows that a starting point is required.
3. **Given** the same case, **When** the loss is reported, **Then** the selected destination is unchanged and the route request stays so the prompt remains visible for that destination.
4. **Given** the same case, **When** the loss is reported, **Then** the page offers check-in through the existing starting-point prompt, and a pinned source is released so automatic selection resumes with the next fresh reading.
5. **Given** a source that reports it has lost the location before its reading would age out, **When** that report arrives, **Then** the reading is dropped straight away rather than waiting for the age limit.
6. **Given** a manual check-in, **When** time passes with no new readings, **Then** that starting point stays as it is. (W02.02)

### User Story 3 - The boundaries hold across windows, reloads and session end (Priority: P2)

The same rules hold for two windows open at once, when the map is reloaded, and when a window's session ends. A window that is closed or whose page is unloaded stops listening, so nothing fires afterwards.

**Why this priority**: these are the cases where a timer-driven rule goes wrong in ways a single happy-path test never sees.

**Independent Test**: drive two windows with separate clocks, then reload a map and end a session, asserting isolation, no leftover state and no callbacks after the end.

**Acceptance Scenarios**:

1. **Given** two windows each showing a reading taken at the same instant, **When** one window's clock advances past the limit and the other's does not, **Then** only the first window loses its reading.
2. **Given** a window with a shown reading, **When** the map is reloaded, **Then** the reading is checked again for age against the new map, and one that is already out of date is dropped.
3. **Given** the same window, **When** the map is reloaded, **Then** no expiry scheduled for the previous map fires afterwards.
4. **Given** a window whose page has been unloaded or whose view model has been disposed, **When** the clock advances past every limit, **Then** no callback runs and nothing is shown.
5. **Given** a forced loss reported at the same moment a route calculation is in flight, **When** the calculation finishes, **Then** its result is not published.
6. **Given** no map is loaded, **When** the clock advances, **Then** the window does nothing and raises nothing. (W02.03)

## Edge Cases

- A reading stamped exactly at its limit (15 seconds for satellite, 8 seconds for beacon) is still usable; one second later it is not.
- A reading stamped one second in the future is rejected, and would only become usable once the clock reaches its timestamp.
- A future reading from a pinned source is rejected like any other; the pin suppresses other sources, it does not make a bad reading valid.
- Manual check-in has no age limit and stays until it is replaced, cleared, the map is reloaded without its floor, or the session ends.
- A higher-priority reading that is out of date must not win over a lower-priority reading that is still valid; it must also not block a route.
- When the higher-priority reading ages out and a lower-priority reading is still fresh, the lower one becomes current without a new callback.
- A pinned source that never delivers a reading, or delivers an empty one, counts as a loss immediately rather than after the age limit.
- A reading on a floor that is not in the reloaded map is dropped, as it is today.
- A clock that moves backwards makes a previously fresh reading look like it is from the future; it must be rejected, not shown.
- A loss while no route was requested must not raise the starting-point prompt.
- A window with no destination selected: loss clears the marker and says no location is selected, with no prompt for a target.
- Two windows open on the same host: each has its own samples, pin, timer and clock.
- Windows in a different process or thread must not be touched from a timer callback that does not own the window; the freshness result is applied on the window's own path.

## Requirements › Functional Requirements

- **FR-001**: Each window that displays positions MUST own exactly one freshness resolver, bound to that window: samples, pin, scheduled expiry and loss state MUST NOT be shared between windows. (W02.01, W02.03)
- **FR-002**: The resolver MUST read the current time through an injectable clock (`TimeProvider`), so that advancing a test clock changes every age decision without a real delay and without new samples. (W02.01, W02.03)
- **FR-003**: Age limits MUST be the existing ones from one place: a satellite reading is usable while its age is at most 15 seconds, a beacon reading while its age is at most 8 seconds, and a manual check-in has no age limit. (W02.01, W02.03)
- **FR-004**: A reading whose timestamp is later than the clock MUST be rejected: it MUST NOT be shown, chosen or used as a starting point. (W02.01)
- **FR-005**: Automatic selection MUST keep the existing order: a valid satellite reading first, then a valid beacon reading, then a manual check-in, newest first within a source. (W02.01)
- **FR-006**: While a source is pinned, readings from other sources MUST NOT become the shown position and MUST NOT raise a loss for the pinned source's absence; the pin MUST suppress the other sources only. (W02.01)
- **FR-007**: The resolver MUST re-evaluate itself on a timer scheduled from the clock, as well as on each incoming reading, so an expiry takes effect with no further callbacks: the first evaluation after the limit MUST report no current reading. (W02.01, W02.02, W02.03)
- **FR-008**: A source that reports loss of its location MUST drop its reading immediately, without waiting for the age limit; a source pinned at that moment releases its pin on the same loss. (W02.01, W02.03)
- **FR-009**: On loss, the page MUST clear the shown position so the map shows neither the marker nor the accuracy or zone ring, and MUST clear the active route and the step list while retaining the selected destination and the route request. (W02.01, W02.02)
- **FR-010**: On loss with a route active, the page MUST offer check-in through the existing starting-point prompt and starting-point request, and MUST keep the destination selected so the prompt applies to that destination. (W02.01, W02.02)
- **FR-011**: On a map reload, the resolver MUST be rebound to the new map: a surviving position MUST be re-checked against the new map and its age, and no expiry scheduled for the previous map may fire afterwards. (W02.03)
- **FR-012**: When a window's session ends (page unloaded, view model disposed, or no map loaded), the resolver MUST stop its timer and drop its state so that no callback runs afterwards. (W02.03)
- **FR-013**: The WinUI view model MUST drive the shown position through the Core freshness resolver instead of accepting a host sample indefinitely; it MUST keep existing validation, wording, source label and invalid-sample clearing from the origin policy. (W02.01, W02.02)
- **FR-014**: The status and source text MUST state the loss in plain words (no location, check in) and MUST keep the existing labels for an accepted satellite, beacon and manual reading. (W02.02)
- **FR-015**: The Core contract MUST be testable with a fake clock alone, covering at the limit and one second later, no new callbacks, forced source loss, two concurrent windows, map reload and session end, one test per behaviour. (W02.03)
- **FR-016**: Positions MUST NOT be written to any log, manifest or file; freshness state stays in memory for the life of the window. (W02.01)
- **FR-017**: The change stays in Core positioning plus the WinUI view model wiring, its tests and the positioning documentation; map schema, map validator, origin policy, route service, search, calibration, CLI and TestHost stay unchanged.

## Key Entities

- **PositionSample** (existing): one reading — source, floor, floor coordinates, timestamp, optional accuracy, zone, checkpoint, beacon and signal fields. Its timestamp is the only freshness input.
- **Source** (existing): the three approved sources — manual, beacon, satellite.
- **PositionPolicy** (existing, Core): holds the current timestamp filter with the 15-second satellite and 8-second beacon limits; today its resolver is called only by tests, not by the page.
- **OriginResolution / OriginPolicy** (existing, Core): validates a reading against the loaded map; stays as it is.
- **Freshness resolver** (new, Core): one per window. Holds the readings offered to that window, the pinned source, the clock and the scheduled expiry; reports the current reading or its loss.
- **ViewModel_FactoryWayfinding** (existing, WinUI, one per window): owns the resolver, applies its outcomes to the shown position, endpoint, route, steps, status and source text, and raises the starting-point request.
- **FactoryMapControl** (existing, WinUI): draws the marker and the accuracy or zone ring from the bound position; a null position clears both.
- **FactoryMap, Floor, Route, Endpoint** (existing): the loaded map and the route built from an endpoint.

## Success Criteria › Measurable Outcomes

- **SC-001**: With a fake clock, a satellite reading is current at 15 seconds and not current at 16 seconds; a beacon reading is current at 8 seconds and not current at 9 seconds; no new sample is delivered in either case.
- **SC-002**: No reading stamped in the future is ever shown or used as a starting point, across every source.
- **SC-003**: On expiry or loss, the shown position is nothing, the map layers have no marker and no ring features, the route and steps are empty, the destination stays selected, and the check-in prompt is offered — every case passes.
- **SC-004**: While a source is pinned, zero readings from other sources are shown; after the pinned source is lost, the next fresh reading from any source is shown.
- **SC-005**: Two windows with separate clocks: advancing one past the limit expires exactly that window's reading and leaves the other window's reading current.
- **SC-006**: After a map reload, a still-valid reading is kept and re-validated (a reading the new map rejects or that has expired is dropped), and no expiry callback from before the reload acts on stale state; after a session end, zero callbacks fire and zero readings from before remain.
- **SC-007**: The full Factory Wayfinding test projects pass with the new tests, the solution builds with zero warnings, and the local verification script exits 0.

## Non-goals

- No source-picker pane, pin control or "forget location" control: the concept's "Choose a source" layout is not built by this card.
- No change to origin validation — floor bounds, beacon binding, zone tolerance and checkpoint coordinates stay as W01 left them.
- No change to beacon sampling windows, RSSI smoothing, or to any real GNSS or Bluetooth provider contract.
- No new position source; no Wi-Fi, network-derived or remote lookup of any kind.
- No change to the map schema, map store, route service, asset search, calibration, CLI or the TestHost's simulated location choices.
- No persistence of positions, freshness state or source pins.

## Rules for this change

- Core stays on `net10.0` and platform-neutral; the clock type comes from the base library, no new package (the repository's restore source list has no public feed).
- Keep the existing `PositionPolicy.Resolve` signature and behaviour so its current tests keep passing; the new surface is additive.
- Keep the 15-second and 8-second limits in one place; do not copy them into the view model.
- Wayfinding tests use xUnit `Assert`, are deterministic, and never sleep or use real timers.
- New public Core types carry XML documentation; no new warnings; touched files leave the Problems panel clean.
- `docs/factory-wayfinding/README.md` stays in step with the positioning behaviour.
- Local verification only through `eng/verify-ci.ps1`; no commit and no push in this card.
- Never log or store a position.

## Verification plan

1. Add fake-clock Core tests: current at the limit and one second later for satellite and beacon, future timestamp rejected, priority order, pin suppression, expiry with no new callbacks, forced source loss, two independent windows, map reload, session end.
2. Add the view-model cases that show the loss outcome: marker data cleared, route and steps cleared, destination retained, check-in prompt raised, route result in flight discarded.
3. Run `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -p:Platform=x64` and the WinUI test project, then `pwsh -NoProfile -File eng/verify-ci.ps1`.
4. Record results for W02.01, W02.02 and W02.03, and one integration-contract entry for the position source view.

**What this card can prove with a fake clock**: the 15-second and 8-second limits at the boundary, rejection of future timestamps, one resolver per window with no shared state, expiry taking effect with no further callbacks, forced source loss, two concurrent windows, map reload, session end, and the view model's reaction (position, route, steps, retained target, prompt).

**What needs live Windows verification later, and is not claimed here**: that the real `FactoryMapControl` clears the drawn marker and accuracy ring on the settled frame, that the status and source text read correctly to a screen reader on a live page, and anything about the "Choose a source" pane from the position-source view. Those are observed against the TestHost with a live window, with synthetic content only.

**Integration contract for the position-source view (Core evidence)**: the resolver is created by the window's view model with the window's options and clock; the host hands samples to the view model as it does today; the view model subscribes to the resolver's outcome and applies it on the window's own path; the map control needs no change because a null bound position already clears both position layers; the offer of check-in is the existing starting-point prompt and starting-point request; the resolver is released with the window's session.

## Assumptions

- "One resolver per window" means one resolver owned by each `ViewModel_FactoryWayfinding`, because the view model is registered per resolution, so each window has its own instance.
- The freshness resolver lives in Core and reads `TimeProvider`, so the whole contract is testable with a fake clock; the view model owns it and applies the result.
- A manual check-in never ages out, matching the timestamp rule the Core filter already applies to manual readings.
- "Logout" maps to the end of a window's session in this library: page unload, view model disposal, or a map that no longer loads.
- "Offer check-in" is the existing prompt text plus the existing starting-point request, so a host focuses its starting-point control; no new dialog is introduced.
- "Retain target" means the selected destination and the route request survive the loss, so the route panel shows the prompt for that destination.
- The timer is scheduled for the earliest expiry moment of the live readings and is re-evaluated on each incoming reading; tests advance the clock rather than waiting.
- The provider or host timestamp stays the reading's own time; the injected clock is the only source of "now".
- The "Choose a source" pane in the position-source guide is not built by this card: this card delivers the freshness contract and the view model integration, records the integration contract for the position-source view, and leaves the pane to a later card.
- Offering check-in reuses the existing prompt and starting-point request rather than introducing a new dialog.

## Exact values to keep

- Satellite age limit `15` seconds; beacon age limit `8` seconds; manual check-in has no age limit
- Sources `Source.Satellite`, `Source.Beacon`, `Source.Manual`
- Core filter `PositionPolicy.Resolve`; map-aware validator `OriginPolicy.Resolve`; reading `PositionSample`; provider `IPositionProvider`
- Clock type `TimeProvider`
- View model members `ViewModel_FactoryWayfinding.SetPositionAsync`, `CurrentPosition`, `ActiveRoute`, `Steps`, `SelectedAsset`, `IsRouteRequested`, `ReloadMapAsync`, `StartPointRequested`, `Dispose`
- Option `MaximumGpsAccuracyMetres`
- Existing wording on loss: `No location selected — search and map still work. Choose a starting point to route.` and the starting-point prompt `Choose a starting point to calculate the route.`
- Check IDs `W02.01`, `W02.02`, `W02.03`
- Gate line `MTM-CONSTITUTION: PASS`
