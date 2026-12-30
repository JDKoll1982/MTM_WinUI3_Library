# 06 · Review screenshots

![Review screenshots](06-review.png)

**Owner** — Windows/Window_WorkflowScreenshots_Review.xaml. [Card S09](../tasks/S09.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Retain PreviewCard, FrameList and DetailCard. Show Annotated, Original, Fit and Actual size above an Image in a ScrollViewer. Keep check summary, selection, fields, issue editor and footer.
2. **Wire** — Bind Frames, SelectedFrame, PreviewImage, PreviewNotice, SelectedFrameAltText, SelectedFramePrivacyDisposition and SelectedFrameIssue. Add a next-issue command. Load preview by selection generation.
3. **Verify** — Default to Annotated. Preserve Original warning and an explicit missing-output state. Show the full issue TextBox when expanded. Keep save draft distinct from export. Test rapid navigation and close.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
