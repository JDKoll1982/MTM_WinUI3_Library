# Data model: Factory Wayfinding options contract

This feature adds no type. It fixes the meaning of one existing type and the order of one existing
decision, so the model below is the contract the guard, the provider and the tests all read from.

## FactoryWayfindingOptions (existing, no new member)

`MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure.FactoryWayfindingOptions`. A blank value is not
set for any of the four source settings; that is the existing `IsNullOrWhiteSpace` rule and it does
not change.

| Setting | Type | Role under the contract |
|---|---|---|
| `ValidatedMap` | `FactoryMap?` | Highest precedence source. In memory, already validated. |
| `MapFilePath` | `string?` | Second source. A local `map.json`; its plan files live in its own folder. |
| `SiteRoot` | `string?` | First half of the third source. Only meaningful with `Site`. |
| `Site` | `string?` | Second half of the third source. Only meaningful with `SiteRoot`. |
| `PlanDirectory` | `string?` | Plan folder for a validated map only. Ignored for a map file or a site pair. |
| `SearchLimit` | `int` | Range checked: greater than zero. |
| `SearchDebounce` | `TimeSpan` | Range checked: not negative. |
| `MaximumGpsAccuracyMetres` | `double` | Range checked: finite and positive. |

## Map source selection (concept)

Derived once at registration from the four source settings. Nothing re-derives it later; the
provider reads the source that won and nothing else.

| `ValidatedMap` | `MapFilePath` | `SiteRoot` + `Site` | Registration outcome | Plan folder at load |
|---|---|---|---|---|
| set | any | any complete or absent | succeeds, validated map wins | `PlanDirectory` when set, otherwise `maps/<ValidatedMap.Site>` when that site is non-blank, otherwise none and the plan check is skipped |
| unset | set | any complete or absent | succeeds, map file wins | the folder holding `MapFilePath` |
| unset | unset | complete | succeeds, site pair wins | `<SiteRoot>/<Site>` |
| unset | unset | absent | throws `ArgumentException`: `Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.` | not reached |
| any | any | `SiteRoot` set, `Site` blank | throws `ArgumentException`: `Factory Wayfinding requires both SiteRoot and Site. Site is missing.` | not reached |
| any | any | `Site` set, `SiteRoot` blank | throws `ArgumentException`: `Factory Wayfinding requires both SiteRoot and Site. SiteRoot is missing.` | not reached |

A value that is only whitespace counts as blank, so a whitespace `SiteRoot` beside a `Site` is the
last row of the table. Two settings holding equal text are still two sources; nothing compares
values. A losing source is never opened, so a missing file, a missing folder or a corrupt map in it
cannot fail the load.

The partial-pair rows are evaluated before the empty-configuration row, and both before the range
checks.

## Registration lifetimes (existing, unchanged)

| Registered type | Lifetime | Condition |
|---|---|---|
| `FactoryWayfindingOptions` | singleton | always |
| `IService_FactoryWayfindingMapProvider` -> `Service_FactoryWayfindingMapProvider` | singleton | always |
| `ViewModel_FactoryWayfinding` | transient | always |
| `FactoryWayfindingPage` | transient | always |
| `FactoryMapControl` | transient | always |
| `FactoryMap` (the validated map instance) | singleton | only when `ValidatedMap` is set |
| `IAssetSearchService` -> `Service_AssetSearch` | singleton | only when `ValidatedMap` is set |
| `IRouteService` -> `Service_Route` | singleton | only when `ValidatedMap` is set |

A registration that throws adds none of these rows, so the caller's service collection is unchanged.
Because the options and the provider are singletons of the root provider, a nested scope resolves
the same two instances; the page, view model and control are resolved per request.

## FactoryWayfindingSession (existing, unchanged shape)

`FactoryWayfindingSession(FactoryMap Map, IAssetSearchService Search, IRouteService Route, long Generation, string? SourcePath, string? PlanDirectory)`.
The contract fixes what `SourcePath` and `PlanDirectory` carry per source: the winning source's
path and the plan folder from the table above. Reloading republishes with the next `Generation` and
the same source choice. A failed reload keeps the previous session as the last known good snapshot,
as today.

## State transitions

None are added. The provider still loads under its gate, publishes an immutable session on success,
and returns a load result carrying issues on failure or cancellation.
