# 21 · Route and map layers

![Route and map layers](21-route.png)

**Owner** — Controls/FactoryMapControl.xaml and Views/FactoryWayfindingPage.xaml. [Card W03](../tasks/W03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Retain plan, footprint, route, accuracy, origin, selection and asset layers. Put route summary above StepsList and provide a clear end action.
2. **Wire** — Use the existing route result and camera events. Clear old polyline on loss of position. Keep GPS ring in metres and never infer an aisle solely from a broad radius.
3. **Verify** — Compare D-01 to a12 steps with 60 m east and 40 m north. Test closed path, wrong floor, zero distance and text-only reading.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
