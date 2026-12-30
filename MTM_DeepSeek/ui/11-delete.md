# 11 · Delete workflow

![Delete workflow](11-delete.png)

**Owner** — Manager confirmation ContentDialog (new). [Card C04](../tasks/C04.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Display exact name, wrapped absolute destination and consequences. Provide Cancel and explicitly destructive Delete workflow buttons.
2. **Wire** — Capture a stable workflow ID. Recheck root ownership, session lock and expected identity before delete. Remove list entry only after success.
3. **Verify** — Cancel is the safe default. Escape cannot delete. A failed delete returns to the intact selection with an InfoBar.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
