# MTM · DeepSeek and Spec Kit implementation pack

**Attach [00-START-HERE.md](00-START-HERE.md) to the agent.** Extract the single MTM_DeepSeek directory inside the local MTM_WinUI3_Library root. Leave its payload nested. The kit is an implementation plan and starter change set. It is not the implemented library.

[Visual gallery](ui/index.html) · [51 work cards and 24 feature inputs](INDEX.md) · [180-check matrix](reference/checks.csv) · [13 acceptance clauses](reference/ACCEPTANCE.md) · [Spec Kit route](SPEC-KIT.md) · [Command inventory](reference/COMMANDS.md) · [Recovery](EVIDENCE.md)

The 28 mockups each have a same-name Markdown construction sheet. They cover existing and proposed windows, dialog states, test hosts and embedded pages. Use the construction notes with the live XAML and [shared build recipe](ui/BUILD.md). The mockups are original interface concepts with synthetic content. They are not captures from the running Windows app.

## Reviewed baseline

The GitHub review used main at 5284b5400dbcec44cf884892ec2b8786ee971b6d. The root screenshot spec matched the supplied file after normalizing line endings. The registry and integration manifest together expose 76 command selectors. Companion is configured as the default with Copilot. Generated wrappers may require explicit invocation. Your local availability, approvals and active worktree must be checked when the workflow begins.

## Change set

- Seven new maintenance skills, three scoped instruction files, two live documentation drafts, one CI workflow and three engineering tools under payload. All 16 are additive. Merge collisions manually.
- Patch 02 addresses origin validity, 03 indexes review decisions, 04 limits ranked search, 05 links the demo fixture, 06 updates shared host guidance and 07 updates four Wayfinding skills plus the CI guard path. Numbers follow the previous review. Patch 01 is intentionally retired because it disabled required logging.
- Original S, W and R findings are integrated into the new task cards. The agent should use the new kit only. The prior static dashboard is replaced by the resumable workflow and the detailed CSV.
- Reference fixtures illustrate proposed contracts. The timing vectors specify inclusive tolerance and a tie rule. See [decisions](reference/DECISIONS.md) for assumptions, privacy limits and scope. Unrestricted key and free-text collection is excluded. AC11 must remain marked partial.

## Verification scope

Run python -B MTM_DeepSeek/tools/test_flow.py and python -B MTM_DeepSeek/tools/check-vectors.py from the root. The tests use disposable fake feature evidence to test the runner. They do not verify implementation. The native Windows builds, PowerShell setup check, actual Companion execution, Media Foundation encoding, hardware and UI verification remain tasks for the local environment. No push, automated issue creation or host publication is included.
