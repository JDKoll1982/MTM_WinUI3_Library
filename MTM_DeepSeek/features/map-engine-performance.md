# map-engine-performance

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are W04 W12. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [W08 · Limit high-hit sort work](../tasks/W08.md)

- W08.01 Patch 04 preorders stable ties once per snapshot and caps each rank bucket. Compare constructor cost and query allocation before adopting. Keep ordinal ties and cancellation.
- W08.02 Review patch 04 independently. Report implementation cost and allocation differences before adopting the optimization.
- W08.03 Compare results against a full sort for 10k assets, narrow, broad and empty queries, mixed case, ties, floor filters and limits 1, 2, 50 and 10000.

### [W09 · Reuse graph indexes](../tasks/W09.md)

- W09.01 Create immutable per-floor indexes once per validated revision. Keep queue, distances and predecessors request-local. Replace indexes on closure, reset or new map. Do not cache mutable array identities.
- W09.02 Check whether existing route tests mutate edge arrays on an existing service. Preserve closure behavior through explicit snapshot invalidation and rerun those tests.
- W09.03 Compare polyline, costs, tie order and directions before and after closure. Run parallel queries and reload while a prior request is pending.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.
