# map-storage

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are A02. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [W04 · Protect concurrent edits and backup](../tasks/W04.md)

- W04.01 Coordinate writers per canonical site across processes. Re-read revision under exclusive ownership at commit. Keep a unique rollback copy until successful replacement. Clean only owned temp files.
- W04.02 Use only isolated temp roots. Test with a competing process as well as two tasks in the same process.
- W04.03 Synchronize two writers on the same revision. Exactly one succeeds. The loser gets a typed conflict. Inject replacement failure and verify prior map and valid backup survive.

### [W12 · Resolve options contract drift](../tasks/W12.md)

- W12.01 Choose documented precedence for backward compatibility or introduce strict mode with migration. Reject partial SiteRoot or Site pairs. Exercise file, site and validated snapshot paths.
- W12.02 Keep current namespace compatibility. Check both overloads and nested scopes before assigning a new public default.
- W12.03 Assert documented behavior for zero, one, multiple and incomplete sources. Check direct Core DI registrations only with ValidatedMap.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.
