# Factory Wayfinding • host guide

The offline preview includes local JSON, validation, calibration, search, walkway routing, a CLI, a read-only WinUI page and a separate TestHost. A caller-supplied position is different from an installed sensor provider. The controller does not supply a finished employee check-in workflow or editor in this revision.

## Integrate

Use the x64 WinUI project with net10.0-windows10.0.22621.0 and its declared minimum 19041. Copy maps/demo/map.json and floor.svg under the output maps/demo folder. Substitute an approved, validated local map before deployment. Keep writable drafts separate.

```csharp
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
services.AddFactoryWayfinding(o =>
    o.MapFilePath = Path.Combine(AppContext.BaseDirectory, "maps", "demo", "map.json"));
```

Configure one source. Other options are SiteRoot plus Site, or ValidatedMap with PlanDirectory. The snapshot overload additionally registers direct IAssetSearchService and IRouteService. File-backed registration exposes a map provider and the page uses the loaded session. Resolve FactoryWayfindingPage from DI for each window. The view model is transient. The map provider is shared within the container. Never put a user position on that shared provider.

Connect page.ViewModel.StartPointRequested before enabling route actions. A host can offer a local checkpoint picker and await SetPositionAsync with a validated sample. Pass null to clear. Unsubscribe on navigation and release the page scope at window close. Do not cache the page across employees. Verify the file path and plan directory on packaged and unpackaged hosts.

## Operator workflow

Search by code, type, location, keyword or ERP ID. Choose Rack A-12 and use Show on map. Take me there needs an origin. The sample Receiving dock route is 100 walking metres. A direct distance measures the pin, while the path ends at a walkable approach. Without an origin, use the host's check-in interface. If it is unavailable, report the missing host hookup. Different floors do not have walking routes in v1.

## Check

From repository root run `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding` (CI runs locally only) or `eng/verify-libraries.ps1 -Library Wayfinding` directly. On an interactive Windows desktop add -InteractiveHost to exercise projection and the real page with synthetic data. Use -Benchmark separately for machine-specific results. No hardware or minimum OS claim follows from these checks. Inspect the [schema](../../maps/schema.json) and [demo](../../maps/demo/map.json) for the current data format.
