# 17 · Retry final screenshot

![Retry final screenshot](17-retry.png)

**Owner** — Windows/Window_WorkflowScreenshots_Initialize.xaml. [Card B03](../tasks/B03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Show a non-modal failure panel in the existing window. Keep Retry final step and Finish incomplete as separate named buttons.
2. **Wire** — Retain PendingCompletionVisibility and PendingCompletionMessage. Keep retry tied to its original session generation. Prevent duplicate final frames.
3. **Verify** — Simulate disk failure followed by recovery. Ensure stale retries do not close a later workflow. This panel is screenshot-only.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
