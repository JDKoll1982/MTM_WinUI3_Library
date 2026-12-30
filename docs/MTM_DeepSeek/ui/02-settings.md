# 02 · Per-user settings

![Per-user settings](02-settings.png)

**Owner** — Views/View_WorkflowScreenshots_Settings.xaml. [Card B03](../tasks/B03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — ScrollViewer with a grid of hotkey and automatic-capture cards. Each hotkey row pairs modifiers and key ComboBoxes. Use ToggleSwitch and two NumberBoxes. Keep Save and Reset reachable.
2. **Wire** — Bind current hotkey pairs, repo override and output folder. Validate 100–5000 ms, default 700, and percentage 0–100. Preserve registration feedback.
3. **Verify** — Explain the five-frame rule. Report hotkey conflicts by the correct row. Move the second card below the first on small screens. Test an old settings file.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
