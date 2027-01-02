# Continue MTM with Companion Auto

This is the entry point for both libraries. The current checkpoint is [C02](tasks/C02.md) at the reviewed revision. Live state wins. Each new Auto run owns **one card**. Do not load the whole kit, reinstall it or issue a nested Auto command.

## MCP tools at every stage

Read [MCP.md](MCP.md) before specify and on resume. After next identifies the card, run `python -B MTM_DeepSeek/tools/flow.py mcp C02` with its actual ID. Confirm the host exposes each tool. Use the applicable tools during discovery, planning, implementation, review and native testing. Carry this requirement into every Companion dispatch and worktree. Include mtm-mcp.json as a verification deliverable. Never launch another Auto to gather evidence. Every winapp live pass follows [WINAPP-SPEED.md](WINAPP-SPEED.md): script-first, one launch, snapshot once per screen, condition waits, budgeted and metered.

## Before specify

1. Confirm the user selected `/speckit.companion.auto` or its registered Auto equivalent in the IDE. If the host treated it as plain chat, stop and return the exact selector from [SPEC-KIT.md](SPEC-KIT.md). Never simulate the pipeline.
2. At the solution root read SpecKit_Setup.md, .specify/memory/constitution.md, [the routing rules](SPEC-KIT.md), [evidence rules](EVIDENCE.md) and [privacy decisions](reference/DECISIONS.md). Check git status, worktrees, active Companion status and SPECIFY_FEATURE_DIRECTORY for a stale target. Preserve all user changes and receipts.
3. Run these commands. They inspect the queue and create a missing open form only.

```powershell
python -B MTM_DeepSeek/tools/flow.py lint
python -B MTM_DeepSeek/tools/flow.py status
python -B MTM_DeepSeek/tools/flow.py next
```

4. Match the requested ID to the OPEN card. If different, return the printed instruction without starting the wrong feature. For RESUME or VERIFY use the existing directory. Inspect other worktrees and any partially created feature even if its card IDs are absent. Never run specify again on an existing feature. For a fresh card already dispatched to Auto, proceed directly inside this invocation.
5. Read only the active card, relevant live product spec sections, matching source and tests, linked UI guides and PNGs. Feature group files are historical indexes. Their multi-card scope is retired. No staging, old patches, hosted workflows, publish, issue creation, commit or push.

## Inside Auto

- Preserve the card ID and every check ID. Describe expected behavior and failure paths in the spec. Require a genuine Constitution Check in the plan. Map each check to a separate T-number. Add focused test and documentation tasks. Bind once the artifacts exist in the active worktree.
- Follow Companion's actual route. Record a failing reproduction, smallest fix, regression result and review for each behavior. Use the real task writer for each verified wave. Keep CI local with eng/verify-ci.ps1. Do not collect arbitrary keystrokes or private text. Keep AC11 partial.
- Complete the evidence procedure after Companion closes. If a decision, tool failure, native test or review blocks completion, report the exact recovery step. Never promote a failed check. Preserve .run and Companion state across sessions.
- End with ID, actual directory, changed paths, test counts, blockers and the next printed command. Stop at this card boundary. A new feature requires explicit Auto selection. If Auto requires a final skipped-route line, preserve it verbatim at the end.
