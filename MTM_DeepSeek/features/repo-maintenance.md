# repo-maintenance

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are baseline. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [A02 · Prepare shared maintenance files](../tasks/A02.md)

- A02.01 Preview tools/stage.py . and --check-patches from the solution root. Compare existing .github items before writing.
- A02.02 Run tools/stage.py . --apply or merge conflicting payloads manually. Check all 16 staged files against actual repo paths. Keep the root solution and all existing project references. Keep .specify, generated speckit-* wrappers, agents, prompts, hooks, VS Code settings and existing user work intact. Adapt staging for differently cased Skills folders.
- A02.03 Check then apply patches 06 and 07 individually or port their changes. Remove obsolete host recommendations to generate workflow detection configuration. Verify both library skills describe the installed API.
- A02.04 Make eng/wayfinding/guard.py the active CI path. Run eng/check-layout.py . and record any migration adjustments.

### [R02 · Give screenshots independent CI](../tasks/R02.md)

- R02.01 Stage the screenshot workflow and verification script. Use read-only checkout, local synthetic fixtures and no real consumer push. Add combined build for shared infrastructure changes.
- R02.02 Add shared path CI coverage and verify setup on wiring changes. Exclude scratch captures. Record remote CI as pending if no authorized push. Verify locally with the staged scripts.
- R02.03 Validate the two workflow definitions and local commands. Record CI separately if available. No push to trigger CI.

### [R04 · Consolidate demo map](../tasks/R04.md)

- R04.01 Apply 05, verify clean output contains demo.json from maps/demo/map.json. Remove duplicate only after inspecting references and proving parity.
- R04.02 Review patch 05. Preserve the output name demo.json and verify both consuming projects resolve the intended fixture.
- R04.03 Clean test build loads map and floor. Temporary mutation in a disposable checkout reaches both hosts. Restore fixture afterwards.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.
