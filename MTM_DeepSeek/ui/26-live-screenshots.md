# 26 · Live screenshot session

![Live screenshot session](26-live-screenshots.png)

**Owner** — Windows/Window_WorkflowScreenshots_Initialize.xaml. [Card E02](../tasks/E02.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use ActiveVisibility, ActiveSummary and ActivePath. Keep frame count, manual action, Stop and a small progress description. The optional preview must show only the last committed safe training frame.
2. **Wire** — Expose settling state separately from saved frame count. Suppress intermediate writes and preview updates. Capture Now remains immediate.
3. **Verify** — Announce only committed outcomes. Do not take focus on each update. Cancel pending work on Stop and restore idle action focus.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
