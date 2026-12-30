# workflow-lifecycle

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are C02 C03 D01 D03. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [C04 · Protect Delete and Start Over](../tasks/C04.md)

- C04.01 Require confirmation with exact workflow and folder for both destructive actions. Cancel is side-effect free. Reject active operations even if UI state is stale.
- C04.02 Use the same scoped deletion primitive. Move owned data to a private recoverable staging location first. Prepare the replacement before retiring the previous take.
- C04.03 Test failed move, failed manifest creation, delete failure and cleanup recovery. Report cleanup failures honestly and keep a coherent visible state.
- C04.04 Only test under an owned temporary root. Prove sibling workflows and unowned folders are unchanged.

### [C05 · Edit details and completion timestamps](../tasks/C05.md)

- C05.01 Edit display name through the transactional rename command and optional notes as metadata. Show mode read-only.
- C05.02 Define transitions with injected UTC clock. In progress clears end and completion times. Completed records both. Incomplete records end and clears completion. Preserve unchanged timestamps on notes-only edits.
- C05.03 Keep manual completion distinct from visual release evidence. Exercise all transitions for screenshot and video, including an empty notes field.
- C05.04 Test locked files with no lost draft and duplicate target refusal.

### [C06 · Resume a screenshot run](../tasks/C06.md)

- C06.01 Reopen screenshot metadata, validate contiguous existing files, acquire a writer and preserve all original steps and image bytes. Refuse a damaged run pending explicit repair.
- C06.02 Return to inProgress and clear endedAtUtc and workflowCompletedAtUtc. Append from the next number without overwriting prior files.
- C06.03 Append a new session marker, maintain global ordering, control IDs and prior entries. Preserve legacy activity in a version-aware read path. No video resume.
- C06.04 Test completed and incomplete runs, multiple resumes, v1 artifacts, interruption during resume and a conflicting next filename. Compare old hashes and metadata.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

C04 design references · [11-delete](../ui/11-delete.md) · [12-overwrite](../ui/12-overwrite.md)

C05 design references · [10-details](../ui/10-details.md)

C06 design references · [04-manager](../ui/04-manager.md)
