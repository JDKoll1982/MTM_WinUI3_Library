# Feature Specification: Factory Wayfinding options contract — one documented map source rule

**Source**: W12

## What changes

An application that hosts the wayfinding library can now rely on one written rule for the local map it shows: when a host sets more than one of the three ways to name that map, the same source always wins and the others are ignored outright, and a half-written site setting is refused when the application starts instead of being quietly dropped. A host developer meets this in the registration call, its documentation and the host guide, which now agree with each other, so a mistyped site name fails at once with a message naming the missing setting rather than surfacing later as a missing map.

## User Scenarios & Testing

### User Story 1 - One written rule decides which map source wins (Priority: P1)

A hosting application can name its factory map in three ways: an already validated map it holds in memory, the path of a local map file, or a configured site folder made of a site root plus a site name. The registration documentation tells a host to configure one source, but the registration guard accepts several at once and the runtime has always used the first of them in a fixed order. The rule is now written down and matches the runtime: the validated map wins over a map file, a map file wins over a site pair, and the settings that lose are ignored completely — they are not read and they do not decide where the floor plan images come from.

**Why this priority**: this is the reported drift. Two documents say "one source", the guard says "any number", and only a comment on one setting hints at precedence.

**Independent Test**: register once per single source and assert the published session holds that source's map and plan folder. Then register with all three sources pointing at different maps and floor plans, with the losing paths deliberately missing, and assert the winning source's map is published, the plan folder is the winner's, and the load still succeeds.

**Acceptance Scenarios**:

1. **Given** a validated map, a map file path and a complete site pair that name different maps, **When** the host registers and loads, **Then** the validated map is published, neither the map file nor the site folder is opened, and the plan folder is the validated map's plan directory.
2. **Given** a map file path and a complete site pair that name different maps, **When** the host registers and loads, **Then** the map file's map is published and the site pair is ignored.
3. **Given** only a complete site pair, **When** the host registers and loads, **Then** the site's `map.json` is published and the plan images are read from that same site folder.
4. **Given** only a map file path, **When** the host registers and loads, **Then** that file's map is published and the plan images are read from the file's folder.
5. **Given** a validated map with an explicit plan directory and also a complete site pair, **When** the host loads, **Then** the plan images are read from the explicit plan directory and not from the site folder.

### User Story 2 - A half-written site setting is refused at registration (Priority: P1)

A site source is two settings that only work as a pair: a site root and a site name. A host that supplies just one of them has made a configuration mistake. Today that mistake is only reported when no other source exists, and the message does not say which half is missing; when another source is present the stray half is silently ignored. Now a lone site root or a lone site name always stops the registration, whatever else is configured, with a message that names both settings.

**Why this priority**: the card names partial-pair rejection as a required behaviour, and it is the part a host developer hits first.

**Independent Test**: for a lone site root and for a lone site name, alone and alongside each working source, assert the registration throws and the message names both `SiteRoot` and `Site`. Assert that a whitespace-only value counts as not set. Assert a rejected registration leaves the service collection unchanged.

**Acceptance Scenarios**:

1. **Given** a site root and no site name and no other source, **When** the host registers, **Then** the registration throws an argument exception whose message names both settings.
2. **Given** a site name and no site root and no other source, **When** the host registers, **Then** the registration throws the same way.
3. **Given** a site root alone beside a valid map file path, **When** the host registers, **Then** the registration throws instead of ignoring the stray half.
4. **Given** a site name alone beside a validated map, **When** the host registers, **Then** the registration throws.
5. **Given** a site root holding only whitespace and a site name beside a valid map file path, **When** the host registers, **Then** the registration throws, because whitespace counts as not set and the site name is then a lone half.
6. **Given** a rejected registration, **When** the host inspects its service collection, **Then** no service was added by it.

### User Story 3 - Existing hosts keep resolving the same services from the same namespace (Priority: P1)

Hosts already compile against one registration entry point with two overloads: one that takes a validated map and one that takes an options callback. Both must keep working from the same namespace, both must apply the same rule, and resolving the page or its view model from a nested service scope must give the same options and the same map provider as the root, so a scope can never pick a different map source. Direct registrations of the map, the search service and the route service stay tied to the validated-map source only.

**Why this priority**: the change tightens a published host contract, so compatibility of the surface and of scoped resolution is part of the card.

**Independent Test**: build a container for each overload and each source, resolve the options, provider, page and view model from the root and from a nested scope, and assert shared instances for the options and provider and fresh instances for the page and view model. Assert the map, search and route registrations exist only for the validated-map source.

**Acceptance Scenarios**:

1. **Given** the validated-map overload, **When** the container is built, **Then** the map, the search service, the route service, the options, the map provider, the page, the view model and the control all resolve, and the behaviour equals the options-callback overload configured the same way.
2. **Given** a map file path or a complete site pair, **When** the container is built, **Then** the map, the search service and the route service do not resolve, while the options, the map provider, the page, the view model and the control do.
3. **Given** a root provider and a nested scope created from it, **When** the page and its view model are resolved inside the scope, **Then** they hold the same options instance and the same map provider as the root, and a session published through either is visible to the other.
4. **Given** a host that imports `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure` and calls `AddFactoryWayfinding`, **When** the library is rebuilt, **Then** both overloads and every option name still resolve with no rename, no removal and no new required setting.

### User Story 4 - An empty configuration fails with a message that lists the ways to configure (Priority: P1)

A registration with no map source at all cannot work. It must stop immediately with a message that lists the three ways to name a source, so a host developer can fix it without reading the library source.

**Why this priority**: the card asks for asserted behaviour for zero, one, multiple and incomplete sources alike.

**Independent Test**: register with every source setting unset, and again with every source setting blank or whitespace, and assert the registration throws with a message naming the validated map, the map file path and the site pair.

**Acceptance Scenarios**:

1. **Given** no source setting at all, **When** the host registers, **Then** the registration throws an argument exception that names `ValidatedMap`, `MapFilePath` and both `SiteRoot` and `Site`.
2. **Given** every source setting empty or whitespace, **When** the host registers, **Then** the registration throws the same way.
3. **Given** a registration that fails its existing range checks, **When** the host sets a search limit below one, a negative search debounce or a non-finite maximum GPS accuracy, **Then** the registration throws as it does today.

## Edge Cases

- A whitespace-only option value counts as not set, for every source setting, so it cannot form half a pair or count as a source.
- A losing source is ignored even when it is broken: a missing map file, a missing site folder or a corrupt map in a source that lost precedence must not fail the load.
- A validated map whose site name is empty and that has no explicit plan directory still skips the plan file check at load, as today; a validated map with a site name falls back to the application's local maps folder for that site.
- A complete site pair beside a validated map no longer decides the plan folder; the plan folder comes from the explicit plan directory or the validated map's own site.
- Reloading the provider keeps using the same effective source and publishes a new session generation.
- Cancelling a load still throws the cancellation exception unchanged.
- An unsafe or empty site name supplied to a site pair still fails at load time as a reported map load issue, not as a registration exception.
- Setting two source settings to values that happen to be equal is still two sources; precedence decides, and no duplicate check compares values.
- A registration that throws leaves the caller's service collection exactly as it was, with no partial registrations.

## Requirements › Functional Requirements

- **FR-001**: The effective map source MUST be chosen once at registration in the order validated map, then map file path, then complete site pair; when several are set the highest one wins, and the losing settings MUST NOT be read, opened, validated or used in any decision.
- **FR-002**: A source that loses precedence MUST NOT choose the plan image folder; for a validated map the plan folder MUST be the explicit plan directory when set, otherwise the application's local maps folder for that map's own site name.
- **FR-003**: For a map file path the plan folder MUST be the map file's own folder, and for a complete site pair it MUST be `<SiteRoot>/<Site>`; the explicit plan directory MUST be ignored for both.
- **FR-004**: A partial site pair — a non-blank `SiteRoot` with a blank `Site`, or a non-blank `Site` with a blank `SiteRoot` — MUST be rejected at registration with an `ArgumentException` whose message names both `SiteRoot` and `Site`, for every combination of the other source settings, and MUST NOT depend on whether another source exists.
- **FR-005**: A registration with no map source MUST throw an `ArgumentException` whose message names the three ways to configure a source: `ValidatedMap`, `MapFilePath`, and `SiteRoot` with `Site`.
- **FR-006**: The registration MUST validate the options and the source combination before adding any service, so a rejected configuration leaves the service collection unchanged.
- **FR-007**: The existing range checks MUST stay: `SearchLimit` greater than zero, `SearchDebounce` not negative, and `MaximumGpsAccuracyMetres` finite and positive; a blank value anywhere counts as not set.
- **FR-008**: Public naming MUST NOT change: the namespace `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure`, the type `ServiceCollectionExtensions`, both `AddFactoryWayfinding` overloads (a validated map, and an options callback), `FactoryWayfindingOptions` and all of its existing option names; no public member is renamed or removed.
- **FR-009**: No new public option, enum or strict mode is required; the precedence order IS the public default and MUST be identical for both overloads and for any resolution from a nested service scope.
- **FR-010**: The direct Core registrations — the validated map itself, the asset search service and the route service — MUST exist only when the effective configuration supplies a validated map, and MUST NOT exist for a map file path or a site pair.
- **FR-011**: Lifetimes MUST stay as documented: the options and the map provider are shared for the whole container, including across nested scopes, and the page, the view model and the control are created per resolution; a nested scope MUST observe the same source choice, options and provider as the root.
- **FR-012**: The host guide and the XML documentation on the options and on both overloads MUST state the precedence order, the partial-pair rejection and which registrations follow a validated map, so that documentation and runtime behaviour agree.
- **FR-013**: Each check `W12.01`, `W12.02` and `W12.03` MUST own one distinct task with automated assertions through the public registration and load surface, and those assertions MUST run inside the local Wayfinding verification gate.

## Key Entities

- **FactoryWayfindingOptions** *(existing)*: the configuration object handed to the registration callback; this change fixes the meaning of its four source settings and their order, and adds no member.
- **Map source selection** *(concept)*: the single effective source chosen at registration from the validated map, the map file path and the site pair; it also determines the plan image folder.
- **FactoryWayfindingSession** *(existing)*: the immutable snapshot published by the map provider, carrying the map, its search and route services, the source path and the plan folder.
- **Direct Core registrations** *(existing)*: the validated map, the asset search service and the route service, registered only when a validated map is supplied.

## Success Criteria › Measurable Outcomes

- **SC-001**: Across every combination of the four source settings, each registration either succeeds or throws a named argument exception, and every documented sentence about sources matches the observed runtime outcome in 100% of those combinations.
- **SC-002**: For every combination that sets two or three sources at once, the published session comes from the highest-precedence source in 100% of cases, and the plan folder is the winner's, with no losing path opened.
- **SC-003**: A partial site pair is rejected in every combination that contains one, with a message naming both `SiteRoot` and `Site`.
- **SC-004**: Resolving from a nested scope yields the same options and provider instances as the root in every tested registration, and a fresh page and view model instance per resolution.
- **SC-005**: The map, the search service and the route service resolve only for a registration that supplies a validated map, and never for a map file path or a site pair registration.
- **SC-006**: The Wayfinding verification gate `eng/verify-ci.ps1 -Library Wayfinding` exits 0 with the new checks included, and the solution builds with no new warnings.

## Non-goals

- Adding a strict mode that rejects multiple sources, a new option to switch behaviour, or a migration step for hosts that set several sources.
- Changing what a map file or a site folder contains, how maps are validated, or how validation issues are reported.
- Changing the CLI, the TestHost, the view model's user interface, positioning or routing behaviour.
- Changing which map provider, page or controls are registered, or their lifetimes.

## Rules for this change

- Keep both overloads and the namespace `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure`; the registration file may move under the folder its namespace names, which does not change what a host imports.
- No new package; Core stays `net10.0` and platform-neutral, so the change stays in the WinUI adapter, its options and documentation, and the tests.
- Documentation changes land with the behaviour, in the host guide and the XML documentation of the options and overloads.
- Tests use only isolated temporary folders and the synthetic demo map; no production captures.
- Local verification only through the repository scripts; no commit, push or hosted workflow.

## Verification plan

1. Reproduce the two behaviours that fail today before changing anything: a partial site pair beside a valid source is accepted, and a complete site pair beside a validated map becomes the plan folder. Both must fail before the change and pass after it.
2. Assert the remaining behaviour through the public registration and load surface, one distinct task per check: `W12.01` precedence order, partial-pair rejection and the three source paths with their plan folders; `W12.02` namespace, both overloads, nested scopes and the absence of a new public default that behaves differently; `W12.03` zero, one, multiple and incomplete sources plus the direct Core registrations that follow a validated map only.
3. Run the Wayfinding tests and the local gates `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Wayfinding` and `python -B MTM_DeepSeek/tools/flow.py lint`, both exiting 0.
4. Read the host guide and the XML documentation against the same table of combinations and record any sentence that still disagrees.
5. Record the actual results in the card's evidence form; this card has no user-interface views.

## Assumptions

- The card leaves a choice between documenting precedence for backward compatibility and adding a strict mode with a migration; this unattended run chose documented precedence, because hosts that already set more than one source keep working and the runtime already resolved them in a fixed order. The concern is recorded for review.
- The precedence order is validated map, then map file path, then site pair: the option already states that a validated map takes precedence over file paths, and the map provider already tests them in that order.
- A source that loses precedence is ignored completely, including its part in choosing the plan folder; a host that wants a custom plan folder for a validated map uses the explicit plan directory, which the host guide already documents.
- Whitespace-only option text counts as not set, matching today's checks.
- The existing range validation and the reported load failure for an unreadable map stay as they are.
- The registration and the map provider live in the Windows-targeted adapter project, which the current `net10.0` Wayfinding test project cannot reference; the plan decides where the new automated checks run and makes sure the local Wayfinding gate executes them.
- Shared and per-resolution lifetimes follow Microsoft's documented dependency injection semantics, confirmed against Microsoft Learn "Service lifetimes"; the tests assert the observable behaviour rather than the container's internals.
- No user-interface views apply to this card: nothing changes on screen, so no TestHost run or native UI check is required.

## Exact values to keep

- Namespace `MTM_WinUI3_Library.Factory_Wayfinding.Infrastructure`; type `ServiceCollectionExtensions`; overloads `AddFactoryWayfinding(FactoryMap)` and `AddFactoryWayfinding(Action<FactoryWayfindingOptions>)`; rejected registrations throw `ArgumentException`
- Option names `ValidatedMap`, `MapFilePath`, `SiteRoot`, `Site`, `PlanDirectory`, `SearchLimit`, `SearchDebounce`, `MaximumGpsAccuracyMetres`
- Site map file name `map.json`; site plan folder `<SiteRoot>/<Site>`; application maps folder `maps/<site>`
- Registered types `FactoryWayfindingOptions`, `IService_FactoryWayfindingMapProvider`, `Service_FactoryWayfindingMapProvider`, `ViewModel_FactoryWayfinding`, `FactoryWayfindingPage`, `FactoryMapControl`, `FactoryMap`, `IAssetSearchService`, `Service_AssetSearch`, `IRouteService`, `Service_Route`
- Current zero-source message `Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.`; current unconfigured load message `No local map source is configured. Set ValidatedMap, MapFilePath, or SiteRoot with Site.`
- Host guide `docs/factory-wayfinding/README.md`
- Check IDs `W12.01`, `W12.02`, `W12.03`
- Gate line `MTM-CONSTITUTION: PASS`
