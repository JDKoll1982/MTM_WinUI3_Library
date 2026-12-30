# 16 · Armed video

![Armed video](16-armed.png)

**Owner** — Initialize window video state (new). [Card F01](../tasks/F01.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use the same initializer with read-only workflow summary, video mode description, state text, Capture Now and Stop. Avoid creating another recording window.
2. **Wire** — Capture Now transitions from Armed to WaitingForHostAction. Update text to Waiting for your next action and disable repeated arming. First eligible UI action starts media.
3. **Verify** — Test hotkey parity and ignored clicks in internal windows. Do not create phantom duration if stopped before recording.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
