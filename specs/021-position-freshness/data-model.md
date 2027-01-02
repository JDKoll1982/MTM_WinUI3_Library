# Data model: Position freshness in active sessions

## PositionFreshnessResolver (new, Core)

One instance per window. It holds the latest offered reading per source, the pinned source, the injected clock, one timer and the last reported outcome.

| Member | Meaning |
| --- | --- |
| `PositionFreshnessResolver(TimeProvider clock, double maximumGpsAccuracyMetres = 50d)` | Takes the clock and the accuracy ceiling the origin policy already uses. Throws for a null clock or a non-finite or non-positive ceiling. |
| `Source? PinnedSource` | The source that suppresses every other source, or null for automatic selection. |
| `PositionSample? Current` | The reading the window should show now, or null when none is valid. Always equals `PositionPolicy.Resolve` over the held readings at the clock's current instant. |
| `event EventHandler? Changed` | Raised when a timer evaluation changes `Current`. Runs on the clock's timer thread, outside the state lock; the owner marshals it. |
| `PositionSample? Offer(PositionSample sample)` | Stores the sample as its source's held reading, replacing any earlier held reading for that source, re-evaluates, reschedules and returns `Current`. Raises no event. |
| `PositionSample? ReportLoss(Source source)` | Drops that source's reading at once, clears the pin when it is the pinned source, re-evaluates, reschedules and returns `Current`. Raises no event. |
| `PositionSample? Pin(Source? source)` | Pins a source, or clears the pin with null, then re-evaluates, reschedules and returns `Current`. Raises no event. |
| `void Reset()` | Drops every reading and the pin and stops the timer. Raises no event. |
| `void Dispose()` | Resets, unsubscribes nothing (there is one handler), disposes the timer and refuses further work. |

Invariants:

- `Current` is always `PositionPolicy.Resolve(held.Values, clock.GetUtcNow(), PinnedSource, maximum)`; nothing else decides what is current.
- Mutations report their result through the return value; only the timer raises `Changed`. The view model therefore applies each change once.
- `Changed` is raised only when `Current` differs from the previous outcome, so an early, late or duplicate timer callback announces nothing new.
- Every public member takes one private lock; the event is invoked after it is released. A callback for a disposed resolver returns at once.
- No reading, pin or outcome leaves the instance: nothing is logged, written or shared with another window.

## PositionPolicy.MaximumAge (new member of an existing Core policy)

| `Source` | Returned limit |
| --- | --- |
| `Satellite` | `TimeSpan.FromSeconds(15)` |
| `Beacon` | `TimeSpan.FromSeconds(8)` |
| `Manual` | `null`, no age limit |
| any other value | `null`, and `Resolve` keeps rejecting the source |

`PositionPolicy.Resolve` calls it for the satellite and beacon branches, so the two limits live in one place. The existing boundary is unchanged: a reading whose age equals the limit is fresh (`now - Timestamp <= limit`), one tick later it is expired, and `s.Timestamp <= now` still rejects a future stamp.

## Held readings

`Dictionary<Source, PositionSample>`, at most one reading per approved source. An offer replaces the same source's reading, even when the new one is older or stamped in the future, because the newest word from a source is what that source reported. `ReportLoss` and `Reset` remove entries. Expired readings stay held and are ignored by the selection until a new reading replaces them; they contribute no timer.

## Timer schedule

| Held reading | Due moment |
| --- | --- |
| A source with a limit, stamped at or before now, whose boundary is still ahead | `Timestamp + limit + 1 tick` |
| A source with a limit, stamped after now | `Timestamp`, the moment the future filter lets it through |
| `Manual`, or a source with no limit | No timer |
| A boundary already passed | No timer |

The earliest due moment over the held readings drives the window's single timer; when none exists, `ITimer.Change` is called with `Timeout.InfiniteTimeSpan`. The callback re-reads `Clock.GetUtcNow()`, re-evaluates and reschedules.

## Rules

| Event | Result |
| --- | --- |
| Offer a fresh satellite or beacon reading within its limit | Becomes `Current` when no pinned source hides it and no higher-precedence reading is valid. |
| Offer a reading stamped after the clock | Held but never current; becomes eligible at its own timestamp. |
| Offer a reading whose age is past its limit | Held but never current; it neither wins nor blocks a lower-precedence fresh reading. |
| Offer a manual check-in | No age limit; stays current until replaced, dropped, reset or a higher-precedence reading is valid. |
| Expiry with no new reading | The timer evaluation reports the fallback reading if one is fresh, otherwise null. |
| Loss reported for a source | Its reading is gone immediately; a pin on it is released; the next fresh reading of any source is current. |
| Pin a source | Only its own fresh reading can be current; no other source is shown and no loss is reported for the pinned source's absence. |
| Clock moves backwards | A previously fresh reading looks like a future stamp, so it stops being current until the clock reaches it again. |
| Reset, dispose, no map | Timer stopped, readings and pin dropped, nothing raised afterwards. |
| Map reload | Readings and pin survive; the view model re-validates `Current` through `OriginPolicy` against the new map and drops a reading the map rejects (which also releases its pin). |
| Session end (page unload, view model dispose, no map) | Reset, so no timer callback runs afterwards. |

## View model mapping (WinUI, changed)

| Member | Change |
| --- | --- |
| `ViewModel_FactoryWayfinding(provider, options, timeProvider = null)` | Builds the one resolver from `timeProvider ?? TimeProvider.System` and `options.MaximumGpsAccuracyMetres`; subscribes to `Changed`. |
| `AttachDispatcher(DispatcherQueue? dispatcher)` | Stores the page's queue. Timer-driven outcomes apply inline when it is null or `HasThreadAccess`, otherwise through `TryEnqueue` with a `_disposed` re-check. |
| `SetPositionAsync(sample)` | No map: reset and clear as today. Null sample: reset the resolver, show the no-location wording and recalculate. Otherwise `OriginPolicy` first: accepted readings are offered to the resolver; a rejected sample drops that source through `ReportLoss` and keeps the rejection text. Then the resolver's outcome is applied. |
| `TryApplyCurrentPosition()` | New private: walks `Current`, validates it through `OriginPolicy`, drops a reading the new map rejects and stops at the first accepted reading; sets `CurrentPosition`, endpoint, prompt, `Source: …` and `StatusText`, keeping today's labels, rejection text and the "floor is not part of the loaded map" wording. |
| `ApplyFreshnessAsync()` | New private: `TryApplyCurrentPosition`, selection notifications, then `FinishPositionChangeAsync(announceStartPrompt: current is null)`. |
| `OnFreshnessChanged` | New private: marshals `ApplyFreshnessAsync` onto the UI thread. |
| `ApplySession` | Keeps the resolver's readings and pin; replaces the position block with `TryApplyCurrentPosition`; still clears the route and recalculates when requested. No longer calls `CancelPendingWork`, so a reload does not cancel the freshness state. |
| `CancelPendingWork` | Unchanged: search and route cancellation only. |
| `EndPositionSession()` | New: resets the resolver, clears the rejection text and the shown position, and shows the no-location wording; the page calls it on unload. |
| `Dispose` | Unsubscribes `Changed` and disposes the resolver after cancelling work. |
| `ApplyNoMap` | Resets the resolver. |
| `FactoryWayfindingPage` | Constructor hands `DispatcherQueue` to the view model; `OnPageUnloaded` calls `EndPositionSession`. |

## Wording kept

| Situation | Text |
| --- | --- |
| Accepted satellite, beacon, manual | `Source: Satellite GPS ±5 m`, `Source: Beacon · B-14 approx. Aisle 14`, `Source: Manual · D-01 Receiving dock` and the existing status forms. |
| No current reading | `Source: none` and `No location selected — search and map still work. Choose a starting point to route.` |
| Rejected sample | The `OriginPolicy` rejection text, unchanged. |
| Loss with a route requested | `Choose a starting point to calculate the route.` in the route panel, with `StartPointRequested` raised. |
| Floor missing after a reload | `The selected floor is not part of the loaded map. Choose a starting point.` |

## Integration contract for the position-source view

The position-source view (guide 24) codes against this, and this card builds none of its controls:

- The resolver is created by the window's view model with the window's options and clock; a host hands samples to `SetPositionAsync` exactly as it does today.
- The view model subscribes to the resolver's outcome and applies it on the window's own path; a null `CurrentPosition` clears both position layers, so `FactoryMapControl` needs no change.
- Offering check-in is the existing starting-point prompt and `StartPointRequested`.
- The resolver, its readings and its pin live and die with the window's session; nothing is persisted, logged or shared between windows.
- A source may be pinned through the resolver's `Pin`, and a source's loss is reported through `ReportLoss`; the pane's controls for both are left to the later card.
