# Boundaries and implementation contracts

## Dependency direction

WinUI → Core ← Cli. Tests → Core and Cli. Put Windows-specific verification in a separate host harness. No WebView, cloud API, geocoder, tile server, ERP lookup, Wi-Fi discovery or network fallback. Supply floor content by a local directory. In Core keep contracts, models, algorithms and all time-dependent decisions independent of native types.

1. Resolve a configured local site root. Validate a staged snapshot and build search and adjacency indexes on a worker. Publish a single immutable revision to readers. Reject partially loaded data.
2. The page owns a session tied to its window. Capture DispatcherQueue after creation. Resolve per-window state through a scope or a factory. Use cancellation on navigation. Cancel pending work and discard callbacks carrying an older session ID or map revision.
3. The view model accepts query, selection, floor, checkpoint and source events. Capture the request sequence before background search or route work. Publish only if revision, request and selection still match. A source change invalidates distance and directions. Preserve target and prompt when origin is lost.
4. The control receives world coordinates, camera requests and selected IDs. Publish hit-tested IDs through a command. Keep worker calculation separate from UI-thread layer mutations. Dispose native images, subscriptions and provider watchers on exit. Keep immutable map data separate from transient employee state.

## Target API and gaps

| Surface | Required behavior |
|---|---|
| FactoryMap / Floor / Asset / Beacon / Checkpoint / AisleNode / AisleEdge / LocationText | Replace demo projection with full schema types including buildings, zones, aisles, rotation, calibration and polygons. Preserve all supported fields across round trips. |
| IFactoryMapStore | LoadAsync(site, ct), Validate(candidate), SaveAsync(candidate, expectedRevision, ct). Return typed issues with code, JSON path, record ID and corrective action. Detect stale revision conflicts before replacing a file. |
| IAssetSearchService.Search(query, options) | Match fields independently using ordinal ignore case. Exact → prefix → contains, tie by code then ID. Floor filter, limit, cancel stale work. Derive readable floor name, direct distance and type for results. |
| IRouteService.FindRoute(from, to) | Return typed success with polyline, steps and metres, or NeedsStart, WrongFloor, Unreachable, InvalidTarget. Starter returns null for failures. Replace before UI binding. |
| IPositionProvider | Availability, Current, PositionChanged, StartAsync, StopAsync, async disposal. Add availability changes even without samples. Inject TimeProvider, map context and fake sensor streams. |
| GpsPositionProvider / BleBeaconPositionProvider / ManualPositionProvider | Keep all Windows events at adapter boundary. Expose IsGpsAvailable, GpsStatus, LastPosition and PositionChanged. LastPosition becomes null after rejection or invalidation. |
| CompositePositionProvider | Pure selection policy in Core. Windows owns orchestration, override commands, expiry timer and UI delivery. Store only within window session. |
| FactoryMapControl / FactoryWayfindingPage / FactoryMapEditorPage | Controls, Views and ViewModels folders. Add FactoryWayfindingOptions and AddFactoryWayfinding(Action<...>) for configurable providers and paths. Keep the validated-map overload for demos. |

## Path semantics

Use metres in a single floor. Checkpoint → authored node. Asset → walkable approach, never its rectangle center. Beacon → approved zone approach only when unambiguous. GPS → match a single surveyed walkable segment within a tested tolerance, preserving barriers and floor membership. If multiple aisles fall within uncertainty, show the ring and ask for a checkpoint. Never snap through a press or draw a straight fallback.

Use an adjacency list of open edges. Validate positive finite lengths and endpoints. Queue cumulative distance, ignore stale pops and reconstruct from predecessors. Persist no route history. A* may later use Euclidean distance when all edge costs dominate their geometry. With a partial edge start, split lengths proportionally in a transient graph and preserve the original snapshot.

To form steps calculate atan2(dx, -dy) in degrees clockwise from plan up. Add surveyed orientation for true headings. Normalize differences to (-180,180]. Merge near-collinear legs within 15°, turn right for positive changes, left for negatives and call out reversals above 165°. Sum authored lengths before rounding. Use aisle names and end at the designated approach. Same node yields an arrival message and zero walking length. Label direct distance separately using hypot on the actual coordinates. Suppress inter-floor distance and routing. Recheck open edges before showing an updated route.

## Performance plan

Cache normalized fields, node indexes, geometry bounds and decoded plan per revision. Batch pin updates, cull off-screen geometry, and update only dynamic overlays on motion. Avoid per-advertisement redraw. The starter deliberately uses a linear ranking pass and builds adjacency per request. Profile those paths before optimizing. Measure independently of UI debounce and report end-to-end latency separately.
