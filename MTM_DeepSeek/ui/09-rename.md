# 09 · Rename workflow

![Rename workflow](09-rename.png)

**Owner** — Manage window ContentDialog (new). [Card C08](../tasks/C08.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Attach XamlRoot to the active owner. Use a workflow name TextBox, inline InfoBar and Cancel and Rename commands.
2. **Wire** — Bind a separate draft to TryNormalize validation. Keep dialog open on collision or failed rename. Refresh after service success only.
3. **Verify** — Select the old name initially. Enter submits a valid change. Escape cancels. Active state changes invalidate submission.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
