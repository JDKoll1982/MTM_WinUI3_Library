# Data model: Origin policy — reject unbound origins

## OriginResolution (new, Core)

`OriginResolution(bool Accepted, PositionSample? Position, Endpoint? Endpoint, string SourceLabel, string? Prompt, string? Rejection)`.

| Field | Meaning |
| --- | --- |
| `Accepted` | The sample is a valid origin for the loaded map. |
| `Position` | The resolved position: manual samples carry the checkpoint coordinates and zone; beacon samples carry the beacon zone; satellite samples pass through. Null when rejected. |
| `Endpoint` | The routing endpoint `(FloorId, Node)` when the resolved origin maps to a walkable approach; null when accepted with a prompt or rejected. |
| `SourceLabel` | Text for `Source: …`: `Manual · D-01 Receiving dock`, `Beacon · B-14 approx. Aisle 14`, `Satellite GPS ±5 m`. |
| `Prompt` | Accepted but not routable yet (no walkable approach). |
| `Rejection` | Rejection text; `Accepted` is false and the other fields are empty. |

## OriginPolicy (new, Core, static)

- `const double BeaconZoneTolerance = 12` — floor units between the BLE estimate and the beacon's authored position.
- `const double ManualCoordinateTolerance = 0.5` — floor units of allowed difference between supplied manual coordinates and the checkpoint.
- `Resolve(FactoryMap? map, PositionSample sample, double maximumGpsAccuracyMetres = 50)` → `OriginResolution`.
- `IsInsideFloor(Floor floor, double x, double y)` → finite, positive width/height and `0 ≤ x ≤ Width`, `0 ≤ y ≤ Height`.

## Resolution rules

| Sample source | Checks in order | Result on success |
| --- | --- | --- |
| any | map present; floor id present; X and Y finite; floor exists; point inside floor extents | continues to the source branch |
| Manual | checkpoint id present; Checkpoint asset with that id on the sample floor; checkpoint coordinates finite and inside floor extents; supplied X/Y within 0.5 of checkpoint X/Y | position = checkpoint X/Y and zone; endpoint = `(floor, checkpoint.Node)` when node non-empty, else prompt |
| Beacon | beacon id present; Beacon asset with that id exists; type is Beacon; asset floor equals sample floor; `map.Beacons` binding for the asset with non-empty UUID; `ZoneId` present in floor zones; beacon X/Y usable; distance(sample, beacon position) ≤ 12 | position = sample with zone = beacon ZoneId; label `Beacon · {Code} approx. {Location or ZoneId}`; endpoint = `(floor, beacon.Node)` when the node exists in floor nodes, else prompt |
| Satellite | `PositionPolicy.AcceptFix(true, accuracy, maximum)` | position = sample; nearest nodes within `max(accuracy, 1)`; one → endpoint, several → prompt, none → prompt |

## Rejection catalogue

| Case | Rejection starts with |
| --- | --- |
| null map, blank floor, non-finite point, unknown floor | `Location rejected: it is not on a floor in the loaded map.` |
| point outside floor extents | `Location rejected: point (...) is outside the extents of floor` |
| manual id missing | `Manual location rejected: checkpoint identifier is missing.` |
| manual id nonexistent, other type or other floor | `Manual location rejected: checkpoint '...' was not found on this floor.` |
| manual checkpoint coordinates unusable | `Manual location rejected: checkpoint '...' has no usable position on this floor.` |
| manual supplied coordinates disagree | `Manual location rejected: supplied coordinates disagree with checkpoint '...'.` |
| beacon id missing | `Beacon reading rejected: beacon identifier is missing.` |
| beacon id nonexistent | `Beacon reading rejected: beacon '...' does not exist in the loaded map.` |
| beacon asset of another type | `Beacon reading rejected: asset '...' is a {Type}, not a beacon.` |
| beacon on another floor | `Beacon reading rejected: beacon '...' belongs to floor '...', not '...'.` |
| missing advertisement binding | `Beacon reading rejected: beacon '...' has no advertisement binding in the loaded map.` |
| missing assigned zone | `Beacon reading rejected: beacon '...' has no assigned zone on this floor.` |
| estimate outside the zone | `Beacon reading rejected: the estimate is ... m from beacon '...', outside its assigned zone '...' (... m).` |
| satellite accuracy rejected / NaN | existing messages (`Satellite GPS fix rejected: accuracy ...`) |

## View model mapping (WinUI, changed)

- `ValidateAndResolvePosition(sample, out resolution)` → `OriginPolicy.Resolve(_map, sample, _options.MaximumGpsAccuracyMetres)`.
- `SetPositionAsync` stores `resolution.Position`, `resolution.Endpoint`, `resolution.SourceLabel`, `resolution.Prompt`, `resolution.Rejection`; on rejection `_currentPosition` and `_currentEndpoint` are cleared, `Source: none` and the rejection text shown, and `FinishPositionChangeAsync` recalculates the route so `RecalculateRouteAsync` clears `_activeRoute` and the steps for a null endpoint.
- `ApplySession` revalidates the current position through the same policy and clears `_activeRoute` and steps.
