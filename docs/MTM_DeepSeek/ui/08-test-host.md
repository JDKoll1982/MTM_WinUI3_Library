# 08 · Screenshot test host

![Screenshot test host](08-test-host.png)

**Owner** — Workflow_Screenshots.TestHost/MainPage.xaml (new). [Card A03](../tasks/A03.md). Paths without project names are relative to the relevant WinUI adapter. New symbols are design suggestions.

1. **Construct** — Mount the real title-bar button in an actual window. Add a synthetic form, protected control, popup buttons, preview launch and test-only failure switches. Use a status pane for counters.
2. **Wire** — Resolve the real service via DI. Inject temporary storage and test-controlled failures. Use static test labels only and clear private fixtures after each test.
3. **Verify** — Exercise secondary and internal windows separately. The host is intentionally capturable. Never include test-only actions in the production adapter.
4. **Prove** — Follow [the shared WinUI recipe](BUILD.md). Compare with the concept at normal and narrow widths. Document control names, automation focus order, differences and observed behavior under this view ID in the feature report. Never substitute the mockup for runtime evidence.
