# 07 · Recording transport

![Recording transport](07-transport.png)

**Owner** — Controls/WorkflowScreenshotTitleBarButton.xaml. [Card F04](../tasks/F04.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Switch camera and transport via VisualStateManager. Use a horizontal Grid containing visible state and duration, Play, Pause and Stop AppBarButtons. Define drag exclusions for the host title bar as needed.
2. **Wire** — Bind recording state and active elapsed duration. Reuse one stop command for all finalization paths. Do not allow Play to skip the waiting state.
3. **Verify** — Expose Play recording, Pause recording and Stop recording. Collapse text before removing actions. Keep focus in the host. Restore camera and focus only after finalization.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
