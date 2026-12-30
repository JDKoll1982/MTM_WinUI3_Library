# 12 · Start Over confirmation

![Start Over confirmation](12-overwrite.png)

**Owner** — Windows/Window_WorkflowScreenshots_Initialize.xaml.cs. [Card C04](../tasks/C04.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Reuse the existing confirmation dialog. Bind a wrapped workflow name and path, consequence text and Delete and start over. Keep Start new take accessible before opening.
2. **Wire** — Resolve the selected destination once. Route confirmation through a recoverable replacement service. Disable re-entry while processing.
3. **Verify** — Focus Cancel. A failed replacement must restore the previous run. Test a locked destination and an unrelated sibling folder.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
