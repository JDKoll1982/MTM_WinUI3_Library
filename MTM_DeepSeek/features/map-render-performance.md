# map-render-performance

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are W08 W09 W12. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [W10 · Bound plan cache and rendering work](../tasks/W10.md)

- W10.01 Set a measured byte budget, evict stale plans, include revision in invalidation, prepare immutable raster bytes off UI thread, batch layer refreshes and drop obsolete work.
- W10.02 Profile plan rasterization off the UI dispatcher independently of live layer publication. Avoid source generation or layout that breaks DPI.
- W10.03 Open 25 plans, overwrite a same-size plan, alternate floors quickly, then close. Track retained bytes, UI stalls and correct final plan.

### [W11 · Report honest load metrics](../tasks/W11.md)

- W11.01 Retain the store benchmark, label its scope, measure process allocations in an isolated run and capture first usable frame separately. Include cold and warm runs.
- W11.02 Use reference/measurement.csv. Isolate the cold load from the warm map store. Use Release x64 without debugger.
- W11.03 Publish workload, build, machine, p50, p95, maximum and allocation scope. Never claim page load based on store timing alone.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

W10 design references · [21-route](../ui/21-route.md)
