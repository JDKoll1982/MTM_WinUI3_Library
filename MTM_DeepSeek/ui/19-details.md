# 19 · Asset details

![Asset details](19-details.png)

**Owner** — Views/FactoryWayfindingPage.xaml. [Card W03](../tasks/W03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use the same SidePane with a type label, code, human location, ERP field, Show on map and Take me there buttons. Keep the map visible.
2. **Wire** — Reuse selected asset and focus requests. Compute direct distance to pin, walking distance to approach. Show on map must not start routing.
3. **Verify** — Center within available space. Keep selection on missing origin and show a check-in prompt. Suppress wrong-floor distances.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
