# 20 · Checkpoint selection

![Checkpoint selection](20-checkpoint.png)

**Owner** — Views/FactoryWayfindingPage.xaml (new pane). [Card W03](../tasks/W03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Add an embedded starting-point pane with checkpoint ListView, typed code entry and optional scan command. Keep source status and cancellation visible.
2. **Wire** — Subscribe once to StartPointRequested. Validate token by site and floor, derive coordinates from the checkpoint and await SetPositionAsync. Retain a selected destination.
3. **Verify** — Use only explicit selection to confirm. Invalid code keeps prior confirmed state. Escape returns to the invoking control. Exercise keyboard-only without hardware.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
