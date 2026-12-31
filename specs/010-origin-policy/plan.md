# Implementation Plan: Origin policy — reject unbound origins

## Summary

Add a Core `OriginPolicy.Resolve(map, sample, maximumGpsAccuracyMetres)` returning `OriginResolution` that validates one position sample against the loaded map: the general guard rejects a null map, blank or non-finite values and any point outside the floor's width/height extents; manual samples must name a Checkpoint asset on the sample's floor, take their resolved coordinates from that checkpoint and are rejected when the supplied coordinates disagree; beacon samples must name an existing asset of type Beacon on the same floor, with a non-empty-UUID advertisement binding in `map.Beacons`, a `ZoneId` present in the floor zones, and an estimate within the 12-unit zone tolerance of the beacon position, after which the beacon's authored `Node` becomes the endpoint; satellite samples keep `PositionPolicy.AcceptFix` and the nearest-node behaviour while inheriting the extents guard. The WinUI `ViewModel_FactoryWayfinding.ValidateAndResolvePosition` delegates to the policy, stores the resolved position, and its existing rejection path clears the endpoint and recalculates so no active route or steps remain.

## Project Structure

```text
MTM_WinUI3_Library.Factory_Wayfinding.Core/
  OriginPolicy.cs                                                   # new: OriginResolution and map-aware resolver
MTM_WinUI3_Library.Factory_Wayfinding/
  ViewModels/ViewModel_FactoryWayfinding.cs                         # changed: delegate validation to OriginPolicy
MTM_WinUI3_Library.Factory_Wayfinding.Tests/
  OriginPolicyTests.cs                                              # new: demo map and synthetic variant cases
specs/010-origin-policy/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: one new Core file next to `Positioning.cs` and one delegated call in the existing view model; the Wayfinding Tests project already references Core and copies `maps/demo/map.json` as `demo.json`, so all checks are testable in Core without changing project references.

## Call paths

```calls resolve one position sample against the loaded map
  ValidateAndResolvePosition() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:1154
+   OriginPolicy **new** @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
+     Resolve() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
+       ResolveManual() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
+       ResolveBeacon() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
+       ResolveSatellite() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
+       IsInsideFloor() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
```
note: `SetPositionAsync` and `ApplySession` consume the returned position, endpoint, label, prompt and rejection; the text fields they set stay unchanged.

```calls reuse the existing policy, validator rule and route service
  Resolve() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs
    AcceptFix() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs:18
    ValidateBeacons() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Validation/FactoryMapValidator.cs:777
    FindRouteToAsset() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Services/Service_Route.cs:35
```
note: the satellite branch keeps `AcceptFix`; the binding rule mirrors the validator's `MISSING_BINDING` rule; the route service proves a rejected origin leaves no route through `FindRouteToAsset(null, ...)`.

## Code pins

```csharp MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:1166-1171 hl=1168
        if (_map is null ||
            string.IsNullOrWhiteSpace(sample.FloorId) ||
            !double.IsFinite(sample.X) ||
            !double.IsFinite(sample.Y) ||
            !(_map.Floors?.Any(floor => floor is not null &&
                string.Equals(floor.Id, sample.FloorId, StringComparison.Ordinal)) ?? false))
```
pin 1168 `IsFinite`: the general guard proves finiteness only and omits floor extents, which `OriginPolicy` adds.

```csharp sketch MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs hl=1
if (binding is null || binding.Uuid == Guid.Empty)
{
    return OriginResolution.Reject("Beacon reading rejected: no advertisement binding...");
}
```
pin 1 `binding`: an advertisement binding entry with a non-empty UUID is required, the same rule the validator reports as MISSING_BINDING; the estimate must also sit inside the assigned zone.

## States

This change adds no state or lifecycle: `OriginPolicy.Resolve` is a pure function over the loaded map and one sample, and the view model keeps its existing fields.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the policy lives in Wayfinding Core on net10.0 and references only map models, `PositionPolicy` and the geometry helper; no WinUI or sensor type is used. |
| II. Naming and Namespace Discipline | PASS — `OriginPolicy` and `OriginResolution` follow the Core root policy naming next to `PositionPolicy`/`PositionSample`; tests are named `OriginPolicyTests`. |
| III. WinUI 3 View Purity | PASS — no XAML or view change; the view model only delegates validation and keeps its existing text and state handling. |
| IV. Offline, Local-Only and Privacy Safe | PASS — validation is pure in-memory over the loaded local map; no network, no new position source and no persistent employee state. |
| V. Test-Backed Behaviour | PASS — the demo map and synthetic variants pin every rejection case, the demo B-14 acceptance, the derived manual coordinates and the no-endpoint route outcome. |
| VI. Small, Complete, Documented Surfaces | PASS — one additive Core policy and one delegating call; map schema, validator, route, search and TestHost stay unchanged; research, data model and report recorded. |
| VII. Build and Platform Constraints | PASS — Core stays net10.0, x64 mappings preserved, no new package, zero new warnings. |

MTM-CONSTITUTION: PASS
