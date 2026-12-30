# 05 · Step editor

![Step editor](05-steps.png)

**Owner** — Windows/Window_WorkflowScreenshots_Manage.xaml (proposed detail state). [Card C03](../tasks/C03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use a ListView with typed DataTemplate and Grid columns for number, filename, name, trigger and time. Put editable TextBox, move buttons, delete, cancel and save below.
2. **Wire** — Bind an isolated draft collection. Preserve identity by original filename plus source hash. Commands change the draft order only. Commit through the Core transaction once.
3. **Verify** — Disable up on the first row and down on the last. Re-select moved item and announce new position. Collapse columns to stacked rows on narrow displays. Never decode and re-save pixels.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
