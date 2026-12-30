# 04 · Manage workflows

![Manage workflows](04-manager.png)

**Owner** — Windows/Window_WorkflowScreenshots_Manage.xaml (new). [Card C08](../tasks/C08.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Use Grid with search and virtualized ListView on the left, scrollable detail pane on the right, InfoBar row above commands. Use NavigationView-style drill-in on narrow windows without adding another shell.
2. **Wire** — Propose ViewModel_WorkflowScreenshots_Manage, SelectedWorkflow, DraftNotes, SelectedStep, IsBusy and shared commands. Display mode, completion, count, last activity, full folder and exact filenames in an expandable section.
3. **Verify** — Register as internal before activation. Restore selected row and scroll after saving. Show errors without losing edits. Disable Resume, steps and review for video. Keyboard users can reach all commands.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
