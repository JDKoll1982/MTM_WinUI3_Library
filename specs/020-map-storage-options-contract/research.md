# Research: Factory Wayfinding options contract

Phase 0 of `plan`. Each entry is a choice the code does not already settle, with the alternative
that was not taken. Nothing here is a `NEEDS CLARIFICATION`: the spec resolved the card's one open
question in favour of documented precedence, and the remaining choices follow from the repository's
own contracts.

## D1. Where the W12 checks run

**Decision**: add a Windows-targeted xUnit project `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests`
(`net10.0-windows10.0.22621.0`, `Platforms=x64`, `WindowsPackageType=None`, Windows App SDK 2.7.0),
referencing `MTM_WinUI3_Library.Factory_Wayfinding` and its Core, and wire it into the solution,
the Wayfinding branch of `eng/verify-libraries.ps1` and `eng/check-layout.py`.

**Rationale**: the Wayfinding gate runs
`dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/... -c Release -p:Platform=x64`, so the new
checks have to live in a project that gate executes. The existing test project targets `net10.0`
and `eng/check-layout.py` pins that: `.Tests` is in its `core` suffix set, which requires
`TargetFramework` exactly `net10.0`. A `net10.0` project cannot reference the
`net10.0-windows10.0.22621.0` adapter, so the registration and the provider are unreachable from
it. The repository already solved this for the sibling library: `MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests`
references the WinUI project from a Windows-targeted test project, and `eng/verify-ci.ps1`'s own
comment names "the Windows-targeted WinUI facade tests" as part of the gate.

**Alternatives considered**:
- *Retarget the existing `Factory_Wayfinding.Tests` to the Windows TFM*: `eng/check-layout.py`
  rejects it ("Framework changed"), and the project deliberately covers the neutral Core, CLI and
  map-store surface that does not need Windows.
- *Add an internal seam and test a Core helper*: FR-013 requires assertions through the public
  registration and load surface, and both live in the adapter.
- *Move the options and registration into Core*: the registration names `FactoryWayfindingPage`,
  `FactoryMapControl` and `ViewModel_FactoryWayfinding`, so Core would gain WinUI types and break
  principle I.
- *Drive it through the TestHost*: `MainPage` constructs `Service_FactoryWayfindingMapProvider`
  directly with `new` and never calls `AddFactoryWayfinding`, so it exercises neither the guard
  nor registration. It also is not part of the xUnit gate.

**Open risk, settled by running**: the new project loads the WinUI adapter assembly in a plain
xUnit process. The implement step runs `dotnet test` on the new project first, before any
production edit, to prove that building a container and resolving the options, provider and view
model works there, and that `FactoryWayfindingPage` and `FactoryMapControl` can be named in
`typeof` through the service descriptors. If that load fails, the card stops and the fallback is
an internal seam in the adapter that exposes the registration plan as data for the neutral test
project; that fallback is not planned here because FR-013 wants the public surface.

## D2. How lifetimes are asserted without a XAML thread

**Decision**: build a real `ServiceProvider` with `Microsoft.Extensions.DependencyInjection`, resolve
`FactoryWayfindingOptions`, `IService_FactoryWayfindingMapProvider` and `ViewModel_FactoryWayfinding`
from the root provider and from a nested `CreateScope()`, and assert reference equality for the
first two and fresh instances for the view model. Assert `FactoryWayfindingPage` and
`FactoryMapControl` lifetime and implementation type from the registered `ServiceDescriptor`.

**Rationale**: `ViewModel_FactoryWayfinding` takes the provider and the options and builds no XAML
(observed at `ViewModels/ViewModel_FactoryWayfinding.cs:60`), so it resolves anywhere.
`FactoryWayfindingPage` calls `InitializeComponent()` inside its constructor
(`Views/FactoryWayfindingPage.xaml.cs:31`), so constructing it needs the XAML runtime; that is a
property of a XAML page, not of the registration being pinned.

**Alternatives considered**: resolving every type (needs a XAML application and a dispatcher, and
would make the test brittle); asserting only descriptors (weaker than the spec's requirement that
a nested scope sees the same options and provider instance as the root).

## D3. Container package for the new test project

**Decision**: `Microsoft.Extensions.DependencyInjection` at `10.0.9`, in the new test project only.

**Rationale**: the adapter references `Microsoft.Extensions.DependencyInjection.Abstractions` only,
which carries `AddSingleton`/`AddTransient` but not `BuildServiceProvider`/`CreateScope`. Version
`10.0.9` is already pinned in `MTM_WinUI3_Library.Workflow_Screenshots.TestHost`, so the package
and its transitive set are already restored in this repository, and no production project gains a
dependency.

**Alternatives considered**: descriptor-only assertions with no package (weaker, see D2); adding
the package to the adapter (a production dependency with no production use).

## D4. Where the source rule is enforced

**Decision**: the registration rejects the partial site pair and the empty configuration and adds
nothing before those checks pass. The provider picks the plan folder from the branch that already
won. `ResolvePlanDirectory(FactoryMap map, string? mapFilePath)` is deleted and replaced by
`ResolveValidatedMapPlanDirectory(FactoryMap map)`, which returns the explicit `PlanDirectory` when
set and otherwise `maps/<map.Site>` when `map.Site` is non-blank; the map-file branch publishes the
map file's own directory, and the site branch publishes `<SiteRoot>/<Site>`, both of which the
branch already computes.

**Rationale**: the shared helper is the defect. It checks `PlanDirectory` first for every source
and then falls through to `SiteRoot` + `Site`, which is how a losing site pair became the plan
folder for a validated map (`IService_FactoryWayfindingMapProvider.cs:144`). Removing the fall
through makes FR-002 and FR-003 structural instead of a chain of conditions, and no branch consults
another source's settings.

**Alternatives considered**: one helper with a source-kind parameter (more machinery for the same
outcome); keeping the helper and adding guards inside it (leaves in place the shape that produced
the drift).

## D5. Order of the guards

**Decision**: partial site pair first, then the zero-source guard, then the existing range checks,
all before the first `AddSingleton`.

**Rationale**: today the source check already precedes the range checks
(`ServiceCollectionExtensions.cs:39` and `:46`), so a configuration that is both incomplete and out
of range reports the source problem, which is the one a host has to fix first. FR-006 holds because
every throw still happens before any registration.

**Alternatives considered**: running the range checks first (no requirement asks for it, and it
changes which message a host sees for configurations that already failed).

## D6. Messages

**Decision**: the zero-source message stays byte-for-byte as it is today
(`Factory Wayfinding requires ValidatedMap, MapFilePath, or both SiteRoot and Site.`), because FR-005
and the spec's exact-values list pin it and it already names all three ways in. The partial pair
gets one new message: `Factory Wayfinding requires both SiteRoot and Site. Site is missing.` or
`... SiteRoot is missing.`

**Rationale**: FR-004 wants both setting names, and the card asks the message to name the missing
half. Reusing the existing text keeps the published string intact.

**Alternatives considered**: one new combined message naming every source (loses the pinned
string); a neutral "both SiteRoot and Site are required" (does not name the half that is missing).

## D7. The view model's own plan-directory fallback stays

**Decision**: leave `ViewModel_FactoryWayfinding.ResolvePlanDirectory` untouched.

**Rationale**: it returns `session.PlanDirectory` first, and the provider publishes a non-null
`PlanDirectory` for every branch that can produce a session, except a validated map that has
neither an explicit plan directory nor a site name, where the option is unset anyway. Its remaining
fallbacks are therefore unreachable through `IService_FactoryWayfindingMapProvider`. The view model
is also outside this card's non-goals list, and its resolution order never reads `SiteRoot` or
`Site`.

**Alternatives considered**: collapsing it to `session.PlanDirectory` alone (cosmetic, and it edits
a view-model file the card leaves alone).

## D8. Moving the registration file into `Infrastructure/`

**Decision**: move `MTM_WinUI3_Library.Factory_Wayfinding/ServiceCollectionExtensions.cs` to
`MTM_WinUI3_Library.Factory_Wayfinding/Infrastructure/ServiceCollectionExtensions.cs` in the same
change, keeping namespace, type and both overloads identical.

**Rationale**: constitution II requires the folder path to match the namespace, and the file
already declares `...Factory_Wayfinding.Infrastructure`. A host imports the namespace, not the path,
so nothing observable changes. The spec's rules explicitly allow the move.

**Alternatives considered**: leaving it at the project root (keeps a known deviation in a file this
change rewrites).

## D9. The narrative spec is not edited

**Decision**: `Factory_Wayfinding_Spec.md` stays byte-identical to the `MTM_DeepSeek/spec` copy.

**Rationale**: narrative specs describe the shipped baseline and this repository keeps feature
changes under `specs/`; the card's cited lines 145-172 land on Library Structure and Public API
Surface, so the card's finding text is the operative requirement, as the spec records.

**Alternatives considered**: adding an options-contract paragraph to the base spec (breaks the
snapshot comparison and the repository's split between baseline and feature).

## D10. Updating the layout contract for the new project

**Decision**: add `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` to the required project list in
`eng/check-layout.py`, reusing the `.WinUI.Tests` suffix the Screenshots family already checks.

**Rationale**: the file's own docstring says deliberate layout changes require updating the
contract. Today it checks required projects and their frameworks; an unregistered extra project
would have its TFM and its solution membership unguarded, and the gate would not notice it being
dropped again.

**Alternatives considered**: leaving `check-layout.py` untouched (extras are allowed, so the new
project's framework would drift unnoticed).

## MCP tools used in this step

- **serena** (`serena-serena_repl`, session `714e484a`): `find_symbol` for `AddFactoryWayfinding`
  resolved both overloads in `ServiceCollectionExtensions.cs` (lines 16-20 and 26-77);
  `find_referencing_symbols` showed the only caller is the `FactoryMap` overload delegating to the
  options callback, and that `FactoryWayfindingOptions` is referenced by the provider, the view
  model, the registration and the TestHost's `MainPage`. `find_symbol("Options")` confirmed Core
  holds no options type: the only match is `FactoryMapJson.Options`. That is why the options type
  stays in the adapter and the tests need the adapter reference.
- **microsoft-learn**: consulted in the specify step for `Service lifetimes`, recorded there; not
  needed again for a plan that changes no registration lifetime.
- **context7**, **winapp**, **sonarqube**: not used in this step. No third-party API question arises
  (Mapsui and SkiaSharp are untouched) and the card changes no screen.
