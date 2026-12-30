# Delivery checklist

Each box requires evidence from the target implementation. The starter examples do not complete a milestone. Use one reviewable change per numbered group.

## 0 • Establish the build

- [ ] 0.1 Record git revision, SDKs, solution projects and passing baseline tests. Confirm x64 and current package sources.
- [ ] 0.2 Run checks, dry run, stage and inspect changes. Reconcile framework and assertion-library choices. Register all four projects. Confirm old projects still build.
- [ ] 0.3 Launch a scratch WinUI host with only a local plan and a known pin. Verify native Skia resources, minimum OS, packaged and unpackaged startup. Record transitive package versions and any warning.
- [ ] 0.4 Add continuous Core tests, source scan and Windows build. Keep secrets, real maps and location data out of fixtures.

## 1 • Offline engine

- [ ] 1.1 Implement versioned models and store. Negative tests precede validation, full round-trip, backup and stale-write protection.
- [ ] 1.2 Index supported fields and verify rank, case, ties, filters and distance.
- [ ] 1.3 Implement approach-based graph, cancellation, distinct failures, merged directions, closures and multi-floor rejection.
- [ ] 1.4 Add calibration controls, residual checks, projection and independent points. Port validator/import and route inspection to .NET CLI.
- [ ] 1.5 Benchmark with reproducible generated data and run acceptance M1–M4, S1, R1–R3.

## 2 • First usable employee workflow

- [ ] 2.1 Bind read-only map and layers. Exercise hit testing, zoom, search, result focus, card and back stack.
- [ ] 2.2 Implement manual list, typed token and local QR adapter with invalid-code recovery. Show active source and forget action.
- [ ] 2.3 Draw route to approach, list turns and handle unknown start, closures, lost source and wrong floor. Verify without sensors or network.
- [ ] 2.4 Validate keyboard-only usage, UI Automation, theme, DPI and a host navigation cycle.

## 3 • Sensor integration

- [ ] 3.1 Test deterministic clocks, expiry, overrides and event ordering in Core. Map all Windows status values at the boundary.
- [ ] 3.2 Implement BLE parser and watcher with synthetic frames first. Walk-test equipment and tune against actual aisle boundaries.
- [ ] 3.3 Implement gated satellite mode. Test MTMFG-161 with zero location calls, then approved GNSS hardware with consent, poor accuracy, no fix and revocation.
- [ ] 3.4 Verify shutdown, diagnostics, no stale markers, no stored location and no remote map traffic.

## 4 • Authoring and rollout

- [ ] 4.1 Deliver import, scale, geometry, bindings, validation, revision preview and safe save. Add form alternatives for every drag action.
- [ ] 4.2 Run field reviews and performance suite. Record tested route coverage and limitations. Obtain site review for each published route.
- [ ] 4.3 Update README and host example. Move retained guidance under docs/factory-wayfinding, move durable scripts and fixtures to repository tooling and repair skill links. Remove only redundant starter copies after verifying no consumers reference them.
- [ ] 4.4 Rehearse rollback to last valid map and disable sensor providers by host setting. Rebuild and run old and new tests from a clean checkout.

## Traceability

| ID | Acceptance evidence | Owner |
|---|---|---|
| M1 | Missing version, duplicate IDs, external plan, invalid floor and non-finite measurements each return a field-level issue | Core |
| M2 | Raster and sanitized SVG corners match pins at all zoom levels, no network | WinUI |
| M3 | Scale, rotation and survey anchors round-trip with independent residual report | Core |
| M4 | A failed save leaves previous revision readable and unchanged | Store |
| S1 | Name/code/type/location/keyword/ERP matches, exact before prefix before substring, same-floor distance only | Search |
| R1 | D-01 to a12 totals 100 m, 60 east then 40 north. Direct distance to pin is about 70.4 m | Routing |
| R2 | Closing bend–mid yields 140 m. Also close gate–bend and no path remains | Routing |
| R3 | No start prompts check-in, same node arrives immediately, different floors show destination only | Page |
| P1 | MTMFG-161 shows Disabled (not installed), no prompt, no crash, zero Windows location calls | GPS |
| P2 | Only fresh calibrated Satellite ≤ configured maximum produces a GPS marker and ring. All other enum values rejected | GPS |
| P3 | Beacon filter and expiry pass replay plus mapped aisle walk tests | BLE |
| P4 | Manual selection or QR routes with both radios unavailable. Overrides and expiry cannot leak old position | Session |
| U1 | Search, route and exit usable by keyboard at 200% text and with Narrator | UI |
| E1 | Import → scale → place → link → assign → validate → save → reopen preserves supported fields | Editor |
| N1 | App functions with no adapter, no map keys and no outbound dependency. Source and dependency review attached | Host |
| N2 | Logs and files contain no employee position, query history or device addresses | Host |
| N3 | Floor load <1 s, 10k search <100 ms, 1k-node route <50 ms | Performance |

Out of scope for v1 are cross-floor routes, online services, network location, UWB, RFID, AR, shelf lights, employee monitoring, ERP synchronization and maintenance workflows.
