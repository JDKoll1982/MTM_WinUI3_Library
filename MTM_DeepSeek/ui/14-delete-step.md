# 14 · Remove a step

![Remove a step](14-delete-step.png)

**Owner** — Step editor confirmation ContentDialog (new). [Card C03](../tasks/C03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Show original step number and name, plus a clear explanation of renumbering. Default to Cancel.
2. **Wire** — Stage removal by stable source ID. Keep metadata updates in the same save operation. If an original is missing, prevent destructive commit.
3. **Verify** — Test moving then deleting a duplicate image. Focus the nearest remaining row. Cancel retains unsaved edits.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
