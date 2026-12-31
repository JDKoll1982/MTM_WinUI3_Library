# Research: Origin policy — reject unbound origins

## Current implementation located

`MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs`:

- `SetPositionAsync` (line 359) calls the private `ValidateAndResolvePosition` (line 1154); on acceptance it stores `_currentPosition = sample`, the endpoint and label; on rejection it sets `_currentPosition = null`, `_currentEndpoint = null`, the prompt text and `Source: none`, then `FinishPositionChangeAsync` recalculates the route when one is requested. `RecalculateRouteAsync` with a null endpoint calls `FindRouteToAsset(null, ...)` and on NeedsStart clears `_activeRoute` and the steps list.
- `ApplySession` (line 602) revalidates the current position with the same method on map reload.
- The general guard (lines 1164-1172) checks only that the map is present, the floor id is present, `X`/`Y` are finite and the floor exists. It never checks the floor's `Width`/`Height` extents.
- The beacon branch accepts any non-blank `BeaconId`: it looks up an asset by id, and when no asset matches it still builds the label `Beacon · {sample.BeaconId} approx. {sample.Zone ?? "approximate zone"}`, accepts the sample and finds nodes within 12 units of the supplied coordinates. An unknown id, a rack asset id, an asset on another floor, a beacon without an advertisement binding or an estimate far outside the beacon zone are all accepted.
- The manual branch looks up a `Checkpoint` asset by id on the sample's floor but then keeps the caller-supplied `X`/`Y` as the resolved position, so supplied manual coordinates can disagree with the checkpoint.
- The satellite branch uses `PositionPolicy.AcceptFix(true, accuracy, _options.MaximumGpsAccuracyMetres)` and `FindNodesWithin(floor, x, y, max(accuracy, 1))`.

## What the map provides

- `FactoryMap(SchemaVersion, Revision, Site, Buildings, Floors, Assets, Beacons, Checkpoints)`; `Floor(Id, BuildingId, Name, Plan, Width, Height, Origin, ClockwiseDegrees, Zones, Aisles, Nodes, Edges, ControlPoints)`; the validator accepts only origin `NW`, so floor extents are 0 ≤ x ≤ Width and 0 ≤ y ≤ Height.
- `Asset(Id, Type, Name, Code, Location, FloorId, Node, X, Y, Keywords, ZoneId, ErpId, AisleId, Notes, Polygon)`.
- `Beacon(AssetId, Uuid, Major, Minor)` is the advertisement binding; `FactoryMapValidator.ValidateBeacons` reports `MISSING_BINDING` when a Beacon asset has no entry and `INVALID_BINDING` when an entry references an unknown or non-Beacon asset or has an empty UUID.
- Demo map: one floor `F1` 100 × 60 with zones `W` (West cell) and `E` (Tooling), nodes including `dock(10,50)`, `gate(90,50)`, `mid(70,30)`; beacon asset `b` `B-14` at `(74,30)` on `F1`, zone `E`, node `mid`, location `Aisle 14`, bound by `{ assetId: b, uuid: 00112233-4455-4677-8899-aabbccddeeff, major 1, minor 14 }`; checkpoints `d` `D-01` at `(10,50)` node `dock` and `g` `G-02` at `(90,50)` node `gate`; rack `a12` `Rack A-12` on `F1`.
- TestHost simulation (`MainPage.xaml.cs` BuildLocationChoices) sends manual samples with the checkpoint's own `X`/`Y`, satellite samples at the dock, and the beacon sample with `BeaconId: b`, `Zone: "Aisle 14"` (the asset Location label) at `(74,30)`; therefore the supplied `Zone` string is informational and must not be compared with `ZoneId`.

## Decisions

- The policy goes to a new Core file `OriginPolicy.cs` because the Wayfinding Tests project references only Core and Cli; testing the WinUI view model directly is impossible and duplicating the rules would fork them.
- Floor extents use inclusive bounds with finite, positive width and height.
- Manual samples derive coordinates from the checkpoint (X/Y) and reject supplied coordinates differing by more than 0.5 floor units; accepted positions carry the checkpoint coordinates and zone.
- Beacon checks in order: id present → asset exists → asset type Beacon → asset floor equals sample floor → advertisement binding with non-empty UUID → zone id present in floor zones → beacon position usable → estimate within 12 units → anchor node exists in floor nodes for the endpoint (otherwise an accepted prompt).
- `PositionPolicy.Resolve` (source priority and expiry) is not changed; W02 owns freshness.
