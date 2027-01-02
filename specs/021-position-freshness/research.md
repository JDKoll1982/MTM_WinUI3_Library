# Research: Position freshness in active sessions

## Current implementation located

- `PositionPolicy.Resolve` (`MTM_WinUI3_Library.Factory_Wayfinding.Core/Positioning.cs:24-35`) filters a future timestamp (`s.Timestamp <= now`), non-finite coordinates and a blank floor; satellite needs `AcceptFix` within `now - Timestamp <= 15 s`; beacon needs `BeaconId` within `<= 8 s`; manual needs `CheckpointId` and has no age limit; `pinned` suppresses every other source; results are ordered source descending (Satellite, Beacon, Manual) then newest first. The two limits are literals inside that method and nowhere else.
- Its only callers are `PositionPolicyTests.cs:29-33` (checked with `serena` `find_referencing_symbols` on `PositionPolicy/Resolve`, 2027-01-02). No production caller.
- `ViewModel_FactoryWayfinding.SetPositionAsync` (`ViewModels/ViewModel_FactoryWayfinding.cs:359-415`) validates only through `OriginPolicy.Resolve` and never looks at `Timestamp`; a null sample clears the position, endpoint, prompt, source and status, then recalculates the route (`:378-388`); a rejection clears the same state and shows the rejection text (`:404-410`). Callers are `SetPosition` (`:417`) and the TestHost `MainPage.ApplyLocation` (`TestHost/MainPage.xaml.cs:320`) (`serena` `find_referencing_symbols` on `SetPositionAsync`).
- `ApplySession` (`:603-704`) validates a surviving `_currentPosition` against the new map, keeps the distinct "floor is not part of the loaded map" wording (`:640-648`), clears the route and steps and recalculates when a route was requested (`:700-703`). `ApplyNoMap` (`:706-760`) clears every position field. `Dispose` (`:592-601`) sets `_disposed` and cancels work.
- `CancelPendingWork` (`:575-579`) is called by `Back` (`:476`), `Clear` (`:520`), `Unwind` (`:558`), `Dispose` (`:600`), `ApplySession` (`:605`), `ApplyNoMap` (`:708`) and the page's `OnPageUnloaded` (`Views/FactoryWayfindingPage.xaml.cs:79`). It cannot carry the position reset because navigation also calls it.
- `RecalculateRouteAsync` (`:1161-1268`) cancels in-flight work through `CancelRouteWork` (`:1284-1291`), checks `IsRouteCurrent` (`:1270-1276`) before publishing, and raises `StartPointRequested` only when `announceStartPrompt` is true and the result is `NeedsStart` (`:1260-1263`). `FinishPositionChangeAsync` (`:1148-1156`) recalculates without announcing.
- `FactoryMapControl.UpdatePositionLayers` (`Controls/FactoryMapControl.xaml.cs:673-761`) clears both position layers and refreshes graphics when the bound `CurrentPosition` is null (`:680-690`), so no control change is needed.
- The view model is transient (`Infrastructure/ServiceCollectionExtensions.cs:94`), one instance per window. `ServiceCollectionExtensionsTests.cs:170-210` pins `FactoryWayfindingOptions` to exactly eight properties and the Infrastructure namespace to exactly `FactoryWayfindingOptions` and `ServiceCollectionExtensions`, so the clock seam must not add an option or a type there.
- Core is `net10.0` with no package references (`MTM_WinUI3_Library.Factory_Wayfinding.Core.csproj`), and `eng/check-layout.py` rejects `Microsoft.WindowsAppSDK` or `Mapsui.WinUI` in Core.
- TestHost `BuildLocationChoices` (`TestHost/MainPage.xaml.cs:205-286`) stamps every simulated sample with `DateTimeOffset.Now` once, at choice build. `InitializeHostMapState` (`:84-98`) calls it on first load and on `OnReloadMapClicked` (`:191-203`), so a map reload restamps the choices.
- NuGet.config lists only the CommunityToolkit-Labs feed, so `Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`) cannot be restored; the test clock is written by hand.

## Platform facts used

- `System.TimeProvider` ships in the framework from .NET 8, so `net10.0` needs no package; `TimeProvider.System` uses `DateTimeOffset.UtcNow` and an internal `ITimer` (microsoft-learn "What is TimeProvider?").
- `TimeProvider.CreateTimer(TimerCallback, object?, TimeSpan dueTime, TimeSpan period)` returns an `ITimer`; the callback is documented as reentrant and may be invoked on two threads at once, so the resolver guards its state with a lock (microsoft-learn "TimeProvider.CreateTimer").
- `ITimer.Change(dueTime, period)` accepts `Timeout.InfiniteTimeSpan` to stop the timer (microsoft-learn "ITimer.Change").
- The container resolves a constructor parameter that is not registered when it has a default value (microsoft-learn ".NET dependency injection": "Constructors can accept arguments that aren't provided by dependency injection, but the arguments must assign default values").
- WinUI 3 desktop apps marshal with `DispatcherQueue`, not `CoreDispatcher` or a UI `SynchronizationContext`; the queue is reached through a window's `DispatcherQueue` property or `DispatcherQueue.GetForCurrentThread()` (microsoft-learn "Keep the UI thread responsive"). `DispatcherQueue.HasThreadAccess` and `TryEnqueue` decide whether to run inline or enqueue.

## Decisions

### D1. One resolver per window, in Core, next to the policy

**Decision:** a new Core file `PositionFreshness.cs` holds `PositionFreshnessResolver`, one instance per `ViewModel_FactoryWayfinding`. It keeps the newest reading per `Source`, the pinned source, the clock and one timer, and it selects through the existing `PositionPolicy.Resolve`, whose signature and behaviour stay untouched.

**Rationale:** the view model is transient, so one view model means one window (FR-001). Core stays platform-neutral and the whole contract is testable with a fake clock (FR-015). Reusing `PositionPolicy.Resolve` keeps one implementation of priority, the limits and the future filter (FR-005).

**Alternatives considered:** a static policy with a static timer or cache, rejected because it would share state between windows; putting the resolver in the WinUI project, rejected because the tests that matter run in the `net10.0` test project; changing `OriginPolicy` to carry freshness, rejected because FR-013 and the non-goals keep origin validation as W01 left it.

### D2. Clock through the view model constructor, no registration and no option

**Decision:** `ViewModel_FactoryWayfinding` gains an optional third constructor parameter `TimeProvider? timeProvider = null`, defaulting to `TimeProvider.System`. The resolver takes the clock and `_options.MaximumGpsAccuracyMetres`. No DI registration and no `FactoryWayfindingOptions` property are added.

**Rationale:** the container fills an unregistered parameter only when it has a default value, so existing hosts and DI resolution keep working; `ServiceCollectionExtensionsTests` pins the options list and the Infrastructure namespace, so adding either would break a documented contract for no gain.

**Alternatives considered:** registering `TimeProvider` in `AddFactoryWayfinding`, rejected because it changes the registration list that tests pin and forces a clock choice on hosts; an option property, rejected by the same pinned test; a settable property on the view model, rejected because a clock is a construction dependency.

### D3. The age limits move to one place

**Decision:** add `PositionPolicy.MaximumAge(Source)` returning `TimeSpan.FromSeconds(15)` for satellite, `TimeSpan.FromSeconds(8)` for beacon and `null` for manual or any other source, and make `PositionPolicy.Resolve` call it. The resolver schedules from the same method.

**Rationale:** FR-003 and the rules keep the limits in one place; the current literals live inside `Resolve` and the resolver needs them for the timer. `Resolve` keeps its signature and its inclusive boundary (`now - Timestamp <= limit`), so the existing tests keep passing.

**Alternatives considered:** constants duplicated in the resolver, rejected because the two copies could drift.

### D4. Timer scheduled from the clock, one tick past the boundary

**Decision:** the resolver owns one `ITimer` created lazily from `Clock.CreateTimer` and rescheduled after every evaluation for the earliest moment the outcome can change:

- a held reading whose source has a limit and whose timestamp is not after now: `Timestamp + limit + 1 tick`, skipped when that moment has passed;
- a held future reading: its own `Timestamp`, the moment it stops being rejected.

The callback re-reads `Clock.GetUtcNow()`, re-evaluates through `PositionPolicy.Resolve`, reschedules, and raises `Changed` only when the outcome differs from the previous one. It returns at once when the resolver is disposed.

**Rationale:** FR-007 requires expiry with no new reading, and FR-015 forbids real timers in tests, so the due time comes from the injected clock. The boundary is inclusive in `Resolve` (age equal to the limit is fresh), so the first expired instant is one tick later; with a real clock that tick arrives immediately, with a fake clock it is the step that turns the outcome over. Re-reading the clock in the callback makes an early or late fire harmless: still fresh means reschedule, already expired means report once. Raising only on a real change keeps announcements to meaningful transitions (guide 24).

**Alternatives considered:** a periodic polling timer, rejected because it wakes with nothing to do and makes tests depend on the interval; a `Task.Delay` chain on the clock, rejected because `TimeProvider` exposes timers, not delays, and a fake delay needs the same shim; scheduling exactly at the boundary, rejected because that instant is still fresh and the callback would reschedule itself forever.

### D5. A future timestamp is rejected now and usable when the clock reaches it

**Decision:** a reading stamped after the clock is stored as its source's newest reading but is never current, because `PositionPolicy.Resolve` filters `Timestamp <= now`; the timer is set for that timestamp, so the reading becomes eligible when the clock reaches it. A clock that moves backwards makes a fresh reading look like a future one and it stops being shown.

**Rationale:** FR-004 rejects a future reading, and the spec's edge case says it "would only become usable once the clock reaches its timestamp", which a discarded sample could never be. Storing it and letting the existing filter decide keeps one rule for "is this reading from the future".

**Alternatives considered:** discarding a future sample, rejected because it contradicts the edge case; clearing the window when a future sample arrives, rejected because FR-004 says the reading is rejected, not that the window loses a good reading.

### D6. Loss falls back to another fresh reading; a lost pin is released

**Decision:** `Current` is whatever `PositionPolicy.Resolve` picks among the held readings at the current instant. When the top reading expires or is dropped and a lower-precedence reading is still fresh, that reading becomes current at the same evaluation; the window is empty only when no reading is valid. `ReportLoss(Source)` drops that source's reading at once and, when it is the pinned source, clears the pin before re-evaluating, so automatic selection resumes with the next fresh reading.

**Rationale:** the spec's edge cases require a stale satellite reading not to win over a fresh beacon reading and the lower one to take over with no new callback; FR-008 releases the pin on the same loss. Making "loss" mean "not current" instead of "never again" keeps the resolver a pure function of clock and held readings.

**Alternatives considered:** treating expiry as absolute loss until a new sample arrives, rejected by those two edge cases and by FR-005; dropping the whole window when the pinned source is lost, rejected by FR-008's "releases its pin" wording.

### D7. Forced loss is a source-level report; a rejected sample reports it

**Decision:** `ReportLoss(Source source)` is the resolver's forced-loss entry point. The view model calls it when `OriginPolicy` rejects an offered sample for that source and when a reloaded map rejects the current reading, and `SetPositionAsync(null)` stays the host's whole-window clear. No public view model member is added for a single-source loss in this card.

**Rationale:** FR-008 needs loss to arrive before the age limit. The host's only channel today is `SetPositionAsync`, so an invalid sample for a source is exactly the host saying that source has nothing usable; a real provider's loss event belongs to the provider card. `SetPositionAsync(null)` already means "clear".

**Alternatives considered:** adding a public `ReportPositionLoss` on the view model, rejected as surface with no caller in this card; treating a rejected sample as a no-op, rejected because it would leave a stale reading from that source on screen.

### D8. Timer callbacks reach the UI through the page's dispatcher

**Decision:** the resolver takes a private lock for every mutation and raises `Changed` outside it. The view model holds a `DispatcherQueue?` handed over by the page (`ViewModel.AttachDispatcher(DispatcherQueue)` in the `FactoryWayfindingPage` constructor). On `Changed` it applies inline when the dispatcher is null or `HasThreadAccess` is true, otherwise it calls `TryEnqueue` and re-checks `_disposed` inside the queued work.

**Rationale:** a timer callback runs on a thread pool thread, and the view model mutates `Steps` and raises `PropertyChanged` that XAML binds to, so the result must be applied on the UI thread (FR-007, edge case "the freshness result is applied on the window's own path"). Handing the dispatcher over from the page keeps the view model's constructor free of a WinRT call, so DI and the WinUI test project can still construct it off a UI thread; with no dispatcher the outcome is applied inline, which is what a fake clock on a test thread needs.

**Alternatives considered:** calling `DispatcherQueue.GetForCurrentThread()` in the view model constructor, rejected because the WinUI test project resolves the view model on a test thread with no dispatcher and the runtime call would throw there; capturing `SynchronizationContext.Current`, rejected because WinUI 3 marshals through `DispatcherQueue` and the construction thread's context is not the documented mechanism; an `async` poll loop inside the view model, rejected because FR-007 puts the timer in the Core resolver.

### D9. A map reload rebinds the reading, it does not reset it

**Decision:** `ApplySession` keeps the resolver's readings and pin and re-validates the current reading through `OriginPolicy` against the new map, dropping a reading the map rejects (which also releases a pin on that source) and keeping the existing "floor is not part of the loaded map" wording for a missing floor. The resolver has one timer for the window, so no schedule belongs to the old map; a callback already queued evaluates the current state and raises nothing when the outcome is unchanged.

**Rationale:** FR-011 asks for a re-check that keeps a surviving reading and for no leftover schedule; because the timer is a single rescheduled instance guarded by `_disposed` and deduplicated by outcome, there is nothing per map to leak.

**Alternatives considered:** disposing and recreating the resolver on every reload, rejected because it would drop a reading the spec says must survive when it is still valid; keeping `OriginPolicy`'s generic rejection text for a missing floor, rejected because FR-013 keeps existing wording.

### D10. Session end has one call and one place per boundary

**Decision:** `ViewModel.EndPositionSession()` resets the resolver (timer stopped, readings, pin and rejection text dropped) and clears the shown position state; the page calls it from `OnPageUnloaded`. `Dispose` unsubscribes and disposes the resolver after `CancelPendingWork`. `ApplyNoMap` resets the resolver. `CancelPendingWork` keeps only search and route cancellation, because navigation through `Back`, `Clear` and `Unwind` calls it.

**Rationale:** FR-012 names page unload, view model disposal and no map, and US3 requires no callback afterwards. Putting the reset in `CancelPendingWork` would clear the position whenever the user navigates back, and putting `EndPositionSession` in `ApplySession` would break the reload rule.

**Alternatives considered:** relying on the host to dispose the view model on page unload, rejected because the page already treats unload as the end of its subscriptions; disposing the resolver on reload, rejected as D9.

### D11. A hand-written fake clock, one copy for both test projects

**Decision:** a small `FakeTimeProvider : TimeProvider` is added to `MTM_WinUI3_Library.Factory_Wayfinding.Tests` and linked into `MTM_WinUI3_Library.Factory_Wayfinding.WinUI.Tests` with a `Compile Include` and `Link`. It overrides `GetUtcNow`, `CreateTimer` and exposes `Advance(TimeSpan)` and `SetUtcNow(DateTimeOffset)`. `Advance` moves the clock in order to each due timer, invokes that callback with `GetUtcNow()` equal to the due moment, then moves to the target; a one-shot timer fires once and `Change` reschedules it.

**Rationale:** the repository restores only the CommunityToolkit-Labs feed, so the Microsoft fake cannot be added. Stepping to each due moment is what makes "at the limit" and "one tick later" deterministic without sleeping.

**Alternatives considered:** a real `TimeProvider.System` and `Task.Delay`, rejected by the Wayfinding test rules and FR-015; two independent copies, rejected as duplication a reviewer would flag.

### D12. TestHost stays as it is; live observation is optional and uses a reload

**Decision:** no TestHost change. A live observation, if the later verification takes it, uses the existing synthetic choices: click Reload map so the choices are restamped, select the simulated GPS choice within 15 seconds, then watch the marker and route clear once the limit passes. Core and view-model tests carry the card's proof.

**Rationale:** FR-017 and the non-goals say the TestHost's simulated location choices stay unchanged, and the request only permits a change if one is needed. `InitializeHostMapState` runs `BuildLocationChoices` on reload, so the stamps refresh without touching the harness. The observable claims that need a live window (the drawn marker and ring clearing on the settled frame, the status text read to a screen reader) are already listed in the spec as deferred, not claimed here.

**Alternatives considered:** stamping `DateTimeOffset.UtcNow` on selection or adding an age control to the TestHost, rejected by FR-017 and the non-goal, and unnecessary because a reload restamps.
