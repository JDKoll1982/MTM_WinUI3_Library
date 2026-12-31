# Card closeout

Work from the solution root in the actual feature worktree. Replace the example directory below with the relative specs directory returned by Companion. Preserve the tracked .run files. Never clear the directory or edit status, timestamps, gate code or expected keys to make a run pass.

## Before implementation

1. Confirm every check has its own line such as `- [ ] T004 C02.01 Preflight all paths`. Use separate tasks for additional work. No other card belongs in this feature. Verify the real Constitution Check and include the standalone line `MTM-CONSTITUTION: PASS` in plan.md only following a pass.
2. Run `python -B MTM_DeepSeek/tools/flow.py bind C02 specs/NNN-actual-slug`. Use the current ID. Binding checks the folder, task map, unattended flag and specify completion. If the worktree lacks the open form, run next there first.
3. For each check record the observed expected vs actual result, test or symbol and path under results in .run/C02.json. Keep entries distinct and at least 18 characters. Enter a separate views result for every listed UI guide. Document the integration contract for Core. For a native UI or hardware gate supply device_result with OS, hardware, scale, actions and actual outcome. A design review cannot stand in for a live test.
4. Set evidence_files to existing repository-relative files outside this kit including tests and the feature report. Set verification to the exact commands, exit results, counts and environment. Never include private data. For H03 explicitly record AC11 partial.

## Local verification

Run the installed verify-tasks, verify.run, review.run and tdd.verify checks for this feature. Record actual dispatch, feature path, check-to-test map, observations and unresolved concerns in mtm-verification.md beside tasks.md. Use the following line prefixes only when the check genuinely passed. Replace each bracketed description with substantive output. Leave failures visible.

```text
verify-tasks: PASS [checked count and task-to-code inspection]
verify.run: PASS [commands, test counts and exit values]
review.run: PASS [scope, risks and review disposition]
tdd.verify: PASS [failing reproduction, fix and regression evidence]
```

After Companion records completed and all tasks are checked, run the following with the active ID.

```powershell
python -B MTM_DeepSeek/tools/flow.py finish C02
python -B MTM_DeepSeek/tools/flow.py status
python -B MTM_DeepSeek/tools/flow.py next
```

Finish calls `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` for shots, Wayfinding for way, Both otherwise. The local driver checks layout, setup when specify is available and the library script. Record any skipped setup truthfully and resolve missing required tooling before closeout. No hosted CI is expected. Never trigger Actions. If a command fails, stop closeout and preserve the open receipt. For a persistent blocker use `flow.py block C02 "specific cause and recovery action"` with the same Python path. Inspect dependencies before using reopen because it reopens dependents. Run audit after all 51 cards. It rechecks evidence and runs Both locally. Manual review remains required.

## MCP evidence for new cards

Follow [MCP.md](MCP.md). Save mtm-mcp.json next to mtm-verification.md before finish. The runner checks all five dispositions on finish and audit. Preserve historical receipts. Review each fallback against the actual acceptance criteria and leave failed or missing checks open.
