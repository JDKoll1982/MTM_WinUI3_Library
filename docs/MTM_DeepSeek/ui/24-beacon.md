# 24 · Position source and fallback

![Position source and fallback](24-beacon.png)

**Owner** — Views/FactoryWayfindingPage.xaml (new source pane). [Card W02](../tasks/W02.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use a compact persistent status button and a pane with automatic, manual, available sensor overrides and forget. Add labels for approximate beacon and absent GNSS.
2. **Wire** — Route selection through the per-window resolver. On pinned-source expiry remove the origin, preserve target and offer return to automatic. Never log the position.
3. **Verify** — Use polite status announcements on meaningful transitions only. Screen readers must distinguish an estimated zone from a confirmed checkpoint.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
