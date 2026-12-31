# Installed Companion Auto contract

Checked against [the repository Auto command](../.github/agents/speckit.companion.auto.agent.md), [skill wrapper](../.github/skills/speckit-companion-auto/SKILL.md), [resume command](../.github/agents/speckit.companion.resume.agent.md) and [Companion scripts](../.specify/extensions/companion/scripts/). Read the installed definitions again after upgrades. Use the root setup guide as an inventory. [VS Code invocation controls](https://code.visualstudio.com/docs/copilot/customization/agent-skills) explain explicit selection.

## Select once in VS Code Chat

Use the offered `/speckit.companion.auto` command. If absent, select `/speckit-companion-auto` from the skill list with the same request, or select the speckit.companion.auto custom agent and send the request body. Confirm the actual selected command. The skill disables model invocation. Attaching an MD file by itself cannot launch it. These are IDE actions. Never paste slash commands into PowerShell.

At the reviewed commit the dotted prompt selector was removed while the agent and skill remained. tools/spec-kit/verify-setup.ps1 still checks selector files and counts. Record any real failure, including missing managed files. Keep the card open if the gate fails. Diagnose using the installed doctor and compare the live installation to SpecKit_Setup.md. Reconcile the setup verifier with the intended installation in separate maintenance work. Never recreate retired selectors or disable checks to force a pass.

## Follow the conductor

1. Let Companion specify allocate the branch, number, folder and worktree per project settings. Pass the exact user request and carry `unattended: true` on its own line to each dispatched step. Never pre-create a feature or rely on the previous .specify/feature.json.
2. Move to the returned worktree for every later operation. Use the exact returned absolute feature directory. Auto records the unattended flag with write-context.py and asks workflow-state.py for the route. These are Auto's own operations. Do not run a second copy or backfill missing provenance.

```powershell
python .specify/extensions/companion/scripts/write-context.py --feature-dir "$FeatureDir" --set unattended=true
python .specify/extensions/companion/scripts/workflow-state.py route --feature-dir "$FeatureDir"
```

3. Relay size and dispatch only the remaining steps in order. Do not regenerate folded plan or tasks. Require spec.md, plan.md and tasks.md before implementation. Retain project hooks, dependency waves, checks and design artifacts as applicable. Record ordinary unattended checkpoints and continue. Stop for an actual Decide request, unavailable mandatory tool, conflicting instruction or external action outside the user's scope. Never create fictitious approvals.
4. Use Companion implement and its documented --close-task procedure for each wave. Never hand-edit task completion or .spec-context.json. If the host lacks nested dispatch, follow only the fallback authorized by its installed Auto body and report the limitation accurately. Never improvise command output.
5. When implement completes cleanly, skip converge. When awaiting a person, report what must be checked. Otherwise use stock speckit.converge with the installed start hook and findings guide. Build only appended work once in this session and converge once more. If still open, record the remaining concern and stop. No third pass or mark-complete.
6. On interruption, inspect Companion status in the original worktree. Use /speckit.companion.resume against the exact active feature if unfinished. Verify which step it dispatches and retain unattended provenance. If already completed, perform only outstanding MTM verification. Never dispatch Auto again to repair missing receipts. If history is absent or inconsistent, preserve evidence and report the mismatch.

The Python runner checks observable artifacts. It cannot prove which UI action launched the command. Include the actual selector and host in the verification report.

## Tool routing

Use [MCP.md](MCP.md) within each routed step, including folded work. Verify the active Serena project after switching worktrees. Carry forward the tool findings and evidence path when resuming. Keep the initial request intact. MCP calls do not replace Companion steps or local CI.
