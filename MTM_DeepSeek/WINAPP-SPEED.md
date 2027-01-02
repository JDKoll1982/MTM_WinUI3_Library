# WinApp Speed Protocol

Binding rules for any AI agent using the **winapp** MCP server (Windows UI Automation) in this repository. Applies to every repo and every test host. The goal: live UI verification that is fast, quiet, and does not hold the user's desktop hostage.

## Principle

**WinApp is a slow, expensive channel. Script it; don't converse with it.**
Every winapp call costs a full model round-trip plus a UI Automation payload. A live pass is a pre-written script executed against the app — not an exploration, not a conversation of one click at a time.

## Rules

1. **Script before you touch the app.** Before the first winapp call, write the complete live script into the task plan: ordered steps, the AutomationId for every target, the expected state after each step, and which requirement/check each step proves. No exploratory clicking. No "launch it and see."
2. **One launch per work session.** Build once, launch the test host once, run *all* live checks in that single session, close once at the end. Reset between checks with the app's own reload/reset controls or fixture restore — never by restarting the process.
3. **Snapshot once per screen, then act by AutomationId.** Take one `get_snapshot` when a new screen or dialog appears; extract every needed AutomationId from it; then drive with `click_element` / `invoke_element` / `select_option` / `set_value`. Re-snapshot only when the UI state genuinely changed (navigation, dialog opened, async work completed) — never "to check" after each action.
4. **Assert with probes, not snapshots.** `element_exists`, `read_element`, and `get_focused_element` are the assertion tools. A full snapshot is for discovering unknown structure, once per screen — not for verifying a known state.
5. **Batch by state, not by check number.** Order the live script by UI state: at each stable state, verify *every* check that applies to that state before moving on. Never navigate back to a state for a later check.
6. **Wait on conditions, never on clocks.** Poll the expected element/state with a tight loop and a hard cap (check every 1-2 seconds, give up at a stated limit and report). Fixed sleeps are allowed only when the behavior under test is itself time-based (e.g. an expiry), and then exactly one wait of the required duration plus a small margin.
7. **Screenshots are evidence, not eyes.** Take a screenshot only where a check requires pixel/visual proof (theme, popup rendering, DPI, layout). Read all text and state from UI Automation. Before the first screenshot, confirm the target window is in the foreground (`restore_window` if needed) — a wrong-window screenshot wastes a round-trip and an image payload.
8. **Pre-stage everything before launch.** Fixtures, data files, theme, contrast, display scale, and window size are set before launch or in one grouped pass immediately after. If the session changes system settings, record the originals once and restore them once, at the very end.
9. **One recovery, then move on.** Known failure modes (stale element reference, unsupported window listing, wrong foreground window, element not yet present) each get exactly one defined recovery: re-snapshot once, restore the window once, or condition-wait once. If the same step fails twice, record that check as blocked with the observed error and continue the script. Never loop retries inside a live session.
10. **Timebox and meter the live phase.** Default budget: ≤15 winapp calls and ≤10 minutes of live phase for a standard card/task; ≤30 calls / ≤20 minutes for acceptance sweeps. Record the actual winapp call count and live-phase elapsed time in the verification report. Over budget: finish what can be finished via automated tests or inspection (where the requirements allow) and report the overrun explicitly.
11. **Logic in tests, liveness once.** Anything assertable in a unit or view-model test must be asserted there. WinApp proves only the live wiring: one end-to-end pass per work item. If a live step duplicates a test assertion, shrink it to the single state that proves the wiring.
12. **Keep the context lean during live work.** Run the live phase in one focused stretch. Do not interleave large file reads or full-tree dumps between winapp calls; use `find_elements` with a specific AutomationId instead of a full snapshot when only one element is in question.

## Non-negotiables (unchanged by this protocol)

- UI Automation tools only: no PowerShell input helpers, no blind coordinate input, no desktop-wide captures.
- Synthetic content in the test host only; never exercise destructive actions on real user data.
- A mockup, a simulated device, or a design review never closes a native/live gate.
- If an essential live observation cannot be made, the work item stays open — record the blocker and the recovery step.

## Reporting (every work item that used winapp)

Add one line to the verification report:

```text
winapp: <call count> calls, live phase <elapsed>, launches <n>, screenshots <n>, blocked steps <none | list>
```
