# Factory Wayfinding • host guide

The offline preview includes local JSON, validation, calibration, search, walkway routing, a CLI, a read-only WinUI page and a separate TestHost. A caller-supplied position is different from an installed sensor provider. The controller does not supply a finished employee check-in workflow or editor in this revision.

## Integrate

Use the x64 WinUI project with net10.0-windows10.0.22621.0 and its declared minimum 19041. Copy maps/demo/map.json and floor.svg under the output maps/demo folder. Substitute an approved, validated local map before deployment. Keep writable drafts separate.

```csharp
using MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure;
services.AddFactoryWayfinding(o =>
    o.MapFilePath = Path.Combine(AppContext.BaseDirectory, "maps", "demo", "map.json"));
```

The map source follows one precedence, enforced at registration and applied at every load: `ValidatedMap` wins over `MapFilePath`, and `MapFilePath` wins over a complete `SiteRoot` plus `Site` pair. Setting several sources is allowed; a source that loses precedence is never read, opened or validated and never chooses the plan image folder. Plan images are read from `PlanDirectory` when set for a validated map, otherwise from `maps/<site>` under the application base directory; from the map file's own folder for `MapFilePath`; and from `<SiteRoot>/<Site>` for a site pair. `PlanDirectory` is a validated-map setting and is ignored for a map file or a site pair. A blank value counts as not set, a lone `SiteRoot` or lone `Site` is rejected at registration with a message naming the missing half (`Site is missing.` or `SiteRoot is missing.`), and a configuration with no source is rejected with a message listing all three ways to configure one. Only the snapshot overload and a configured `ValidatedMap` additionally register `FactoryMap`, `IAssetSearchService` and `IRouteService`. File-backed registration exposes a map provider and the page uses the loaded session. Resolve FactoryWayfindingPage from DI for each window. The view model is transient. The map provider is shared within the container. Never put a user position on that shared provider.

Connect page.ViewModel.StartPointRequested before enabling route actions. A host can offer a local checkpoint picker and await SetPositionAsync with a validated sample. Pass null to clear. Unsubscribe on navigation and release the page scope at window close. Do not cache the page across employees. Verify the file path and plan directory on packaged and unpackaged hosts.

## Operator workflow

Search by code, type, location, keyword or ERP ID. Choose Rack A-12 and use Show on map. Take me there needs an origin. The sample Receiving dock route is 100 walking metres. A direct distance measures the pin, while the path ends at a walkable approach. Without an origin, use the host's check-in interface. If it is unavailable, report the missing host hookup. Different floors do not have walking routes in v1.

## Check

From repository root run `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding` (CI runs locally only) or `eng/verify-libraries.ps1 -Library Wayfinding` directly. That gate runs the options contract checks (W12.01 to W12.03) with `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -c Release -p:Platform=x64` beside the Core and CLI tests. On an interactive Windows desktop add -InteractiveHost to exercise projection and the real page with synthetic data. Use -Benchmark separately for machine-specific results. No hardware or minimum OS claim follows from these checks. Inspect the [schema](../../maps/schema.json) and [demo](../../maps/demo/map.json) for the current data format.
