# 27 · Paused transport

![Paused transport](27-paused.png)

**Owner** — Controls/WorkflowScreenshotTitleBarButton.xaml. [Card F04](../tasks/F04.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Reuse recording transport. Keep duration frozen, show Paused in text, enable Resume and Stop, disable Pause.
2. **Wire** — Drive all controls from a single state property. Resume continues active time and does not create a new take.
3. **Verify** — Verify keyboard resume, double pause and Stop while paused. No background frame collection during pause.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
