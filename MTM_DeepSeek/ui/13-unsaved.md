# 13 · Save or discard review

![Save or discard review](13-unsaved.png)

**Owner** — Windows/Window_WorkflowScreenshots_Review.xaml.cs. [Card S06](../tasks/S06.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use the existing three-way close dialog. Primary saves, secondary discards draft changes, close keeps editing. Use the current XamlRoot.
2. **Wire** — Guard against re-entrant AppWindow closing. Await save and close only on success. Preserve the dirty flag on failure.
3. **Verify** — Escape keeps editing. Return to the previous field. Verify title-bar close and keyboard close follow the same route.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
