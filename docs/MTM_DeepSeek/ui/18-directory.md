# 18 · Asset directory

![Asset directory](18-directory.png)

**Owner** — Views/FactoryWayfindingPage.xaml. [Card W03](../tasks/W03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use BackButton, SearchBox and Clear above ContentGrid. Place FactoryMapControl beside virtualized ResultsList with a typed item template. Preserve the 960 epx switch to a lower pane.
2. **Wire** — Use the current debounced query and results pipeline. Bind same-floor direct distance only for a known origin. Keep list and pin selection synchronized.
3. **Verify** — Ctrl+F focuses search. Down and Enter select. Preserve empty-query behavior and restore scroll on Back. Offer clear recovery on no matches.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
