# Implementation Plan: Position freshness in active sessions

## Summary

A window stops showing a position once the reading behind it is out of date, and it stops on its own without waiting for another sample. A new Core `PositionFreshnessResolver` holds one window's newest reading per source, picks the current one through the existing `PositionPolicy.Resolve` with its 15-second satellite and 8-second beacon limits, future-timestamp filter and pinned source, and re-evaluates on a timer built from an injected `TimeProvider`. `ViewModel_FactoryWayfinding` owns exactly one resolver, offers it every sample `OriginPolicy` accepts, drops a source the host reports as unusable, and applies the outcome to the existing position, endpoint, route, steps, status and source state: on a loss the marker and route clear while the destination and the route request stay, and the existing starting-point prompt and `StartPointRequested` offer check-in. `FactoryMapControl` needs no change because a null `CurrentPosition` already clears the marker and the accuracy or zone ring.

## Project Structure

```text
MTM_WinUI3_Library.Factory_Wayfinding.Core/
  PositionFreshness.cs                                          # new: per-window freshness resolver
  Positioning.cs                                                # changed: PositionPolicy.MaximumAge, Resolve uses it
MTM_WinUI3_Library.Factory_Wayfinding/
  ViewModels/ViewModel_FactoryWayfinding.cs                     # changed: own the resolver, offer samples, apply outcomes
  Views/FactoryWayfindingPage.xaml.cs                           # changed: hand over the dispatcher, end the session on unload
MTM_WinUI3_Library.Factory_Wayfinding.Tests/
  FakeTimeProvider.cs                                           # new: hand-written test clock and timer
  PositionFreshnessResolverTests.cs                             # new: fake-clock Core cases
  PositionPolicyTests.cs                                        # changed: MaximumAge cases
MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/
  ViewModel_FactoryWayfindingPositionTests.cs                   # new: loss, reload and session-end outcomes
  MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj      # changed: link the shared fake clock
docs/factory-wayfinding/
  README.md                                                     # changed: the freshness rule in the positioning lines
specs/021-position-freshness/
  spec.md plan.md research.md data-model.md
```

**Structure Decision**: the resolver is a new Core file beside `Positioning.cs` and `OriginPolicy.cs`, and the WinUI work is the view model plus one line each in the page's constructor and unload handler. No DI registration, option, XAML, map control or TestHost change; the existing test projects already reference Core and the WinUI library, and the `net10.0` Wayfinding Tests project carries the fake-clock cases. `Microsoft.Extensions.TimeProvider.Testing` is not restorable from this repository's single package source, so the fake clock is written by hand.

## Call paths

```calls a host sample becomes the shown position
  SetPositionAsync() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:359
    Resolve() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/OriginPolicy.cs:34
+   Offer() **new** @ MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs
      Resolve() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs:24
+       MaximumAge() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs:21
+     Schedule() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs
+   ApplyFreshnessAsync() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:416
+     FinishPositionChangeAsync() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:1152
```
note: every existing origin wording and label stays; the resolver only chooses which held reading is current.

```calls a timer expiry clears the shown position
+ OnTimer() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs
    Resolve() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs:24
+   OnFreshnessChanged() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:416
+     ApplyFreshnessAsync() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:416
+       TryApplyCurrentPosition() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:416
+         ReportLoss() @ MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs
+       RecalculateRouteAsync() @ MTM_WinUI3_Library.Factory_Wayfinding/ViewModels/ViewModel_FactoryWayfinding.cs:1161
```
note: the timer runs on the clock's thread; the page's `DispatcherQueue` carries the result back to the window.

## Code pins

```csharp sketch MTM_WinUI3_Library.Factory_Wayfinding.Core/PositionFreshness.cs hl=2
private static DateTimeOffset ExpiryOf(PositionSample reading, TimeSpan limit) =>
    reading.Timestamp + limit + TimeSpan.FromTicks(1);
```
pin 2 `TimeSpan.FromTicks(1)`: `Resolve` counts a reading whose age equals its limit as fresh, so the first expired instant is one tick past that boundary.

## States

```states one window's position freshness
Empty: No reading is current; the window shows no marker and no ring. (start)
Current: A held reading is shown and bound to the marker. shows position
Ended: The session ended; the timer is stopped and no reading is held. (final)
Empty -> Current: a fresh reading arrives or the clock reaches a held one
Current -> Empty: expiry with no fresh fallback, a reported loss or a rejected reading
Current -> Ended: page unload, dispose or no map
Empty -> Ended: page unload, dispose or no map
grid:
Empty | Current
Ended | .
```
note: a pin, and a future reading waiting on the clock, are resolver state that lives inside `Empty` and `Current` and never outlives `Ended`.

## Screens

```screen position Position status and marker
title: Factory Wayfinding
row:
  chip: Source text (changed) (1)
  text: Status line (changed) (2)
row:
  text: Position marker and accuracy or zone ring on the floor plan (changed) (3)
  field: Route message (4)
  list: Destination stays selected | Route request stays active
```
1: **Source text.** Shows the accepted source label while a reading is fresh and `Source: none` once none is current.
2: **Status line.** Keeps the accepted label, the no-location wording on a loss and the origin rejection text on a refused sample.
3: **Marker and ring.** Both layers clear when the bound position is null; the map control itself is unchanged.
4: **Route message.** A loss with a route requested shows the starting point prompt and raises the start point request.

## Verification

The Core contract is proved with a fake clock in `MTM_WinUI3_Library.Factory_Wayfinding.Tests`, which `eng/verify-libraries.ps1 -Library Wayfinding` runs together with the WinUI test project, the TestHost build, `eng/wayfinding/guard.py` and the CLI smoke checks. `eng/verify-ci.ps1` adds Release x64, `eng/check-layout.py`, `dotnet format --verify-no-changes` and the Spec Kit setup check, so the new files must be formatted and Core must stay `net10.0` with no package reference.

| Check | Where the proof lives | Cases |
| --- | --- | --- |
| W02.01 | `PositionFreshnessResolverTests` and `ViewModel_FactoryWayfindingPositionTests` | one resolver per window with an injected clock, 15 s satellite and 8 s beacon limits, future timestamp refused, pin suppressing other sources, loss clearing the marker and route while the destination stays and the prompt is raised. |
| W02.02 | `PositionFreshnessResolverTests` and `ViewModel_FactoryWayfindingPositionTests` | expiry with no further sample: the fake clock alone turns `Current` to null, raises once, and the view model's position, route and steps are empty while the destination and route request stay; the ring follows the null bound position. |
| W02.03 | `PositionFreshnessResolverTests` and `ViewModel_FactoryWayfindingPositionTests` | at the limit and one second later for both sources, no callback after `Reset` or `Dispose`, forced source loss, two windows with separate clocks, map reload, and session end through unload, dispose and no map. |

Commands, in order:

1. `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.Tests/MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj -p:Platform=x64`
2. `dotnet test MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests/MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests.csproj -p:Platform=x64`
3. `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Wayfinding`
4. `pwsh -NoProfile -File eng/verify-ci.ps1` and `python -B MTM_DeepSeek/tools/flow.py lint`, the card's final gate.

What the fake clock cannot show, and is not claimed here: that the drawn marker and ring clear on the settled frame and that the status and source text read correctly to a screen reader. Those need a live window. The TestHost stays unchanged, so a live observation uses the existing synthetic choices: click `TestHarness.ReloadMap` (a reload restamps the choices through `BuildLocationChoices`), pick the simulated GPS choice in `TestHarness.Location` within 15 seconds, and watch the marker and route clear once the limit passes. Record the `winapp` result or its documented fallback in the verification report.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS: the resolver lives in Wayfinding Core on `net10.0` and uses only `System.TimeProvider`, `PositionPolicy` and the existing position model; no WinUI type reaches Core, and no registration or public Infrastructure type is added. |
| II. Naming and Namespace Discipline | PASS: `PositionFreshnessResolver` joins the Core policy family (`PositionPolicy`, `OriginPolicy`, `OriginResolution`) in the root namespace of its project; file-scoped namespaces match their folders; the test class is named after the type it pins. |
| III. WinUI 3 View Purity | PASS: no XAML change; the view model applies the resolver outcome through bindings and a `DispatcherQueue` the page hands it, and keeps all positioning logic out of code-behind. |
| IV. Offline, Local-Only and Privacy Safe | PASS: no network, no new source, and readings, pin and outcome stay in memory for the life of the window and are never logged, written or shared between windows. |
| V. Test-Backed Behaviour | PASS: fake-clock xUnit `Assert` tests in `MTM_WinUI3_Library.Factory_Wayfinding.Tests` cover the Core contract and view-model tests in the WinUI test project cover the outcomes; all deterministic, with no sleep and no real timer. |
| VI. Small, Complete, Documented Surfaces | PASS: one additive Core type with XML docs, `PositionPolicy.Resolve` keeps its signature and behaviour, existing DI and options tests stay untouched, and `docs/factory-wayfinding/README.md` records the freshness rule. |
| VII. Build and Platform Constraints | PASS: `TimeProvider` is in the framework so no package is added, Core stays `net10.0`, x64 mappings are untouched and the change adds no warning. |

MTM-CONSTITUTION: PASS
