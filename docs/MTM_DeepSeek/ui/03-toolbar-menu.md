# 03 · Toolbar context menu

![Toolbar context menu](03-toolbar-menu.png)

**Owner** — Controls/WorkflowScreenshotTitleBarButton.xaml. [Card C07](../tasks/C07.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Keep CaptureButton and its existing automation ID. Assign a standard ContextFlyout with MenuFlyoutSubItem for Existing workflows, one submenu per sorted folder, and a separate Manage command.
2. **Wire** — Build a lightweight item projection on open. Pass stable workflow identity to the same commands as the manager. Remove AutoActiveDot. Recheck service state before dispatch.
3. **Verify** — Left click opens initialize. Shift+F10 and context key open the flyout. Let WinUI manage submenu placement. Escape restores focus. Disable all management during a session.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
