# 10 · Edit details

![Edit details](10-details.png)

**Owner** — Manage window ContentDialog (new). [Card C08](../tasks/C08.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use display name, multiline notes, status ComboBox and read-only mode. Scroll within the dialog on short windows.
2. **Wire** — Bind draft fields and a single commit command. Delegate rename and timestamp updates to the transaction service. Disable Save during the operation.
3. **Verify** — Test incomplete to complete and back to in progress. Show failed fields inline. Return focus to Edit details.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
