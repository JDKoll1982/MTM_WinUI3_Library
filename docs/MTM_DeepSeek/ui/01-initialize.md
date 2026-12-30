# 01 · New workflow

![New workflow](01-initialize.png)

**Owner** — Windows/Window_WorkflowScreenshots_Initialize.xaml. [Card B03](../tasks/B03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Grid with two adaptive cards. Left uses workflow TextBox, RadioButtons for mode, output text, settling notice and action row. Right lists hotkeys and collision actions.
2. **Wire** — Keep WorkflowName two-way and editable. Preserve CanStart, CanUseNewTake and CanStartOver. Add SelectedCaptureMode and persist only on successful start.
3. **Verify** — Initial focus on workflow name. Show existing-run actions only on a collision. Hide review for video. Stack cards on narrow widths and retain validation messages.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
