# release-guides

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are F04 F05 R02 R04 S07 S09 W07 W11. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [Z01 · Synchronize release material](../tasks/Z01.md)

- Z01.01 Merge reference/README-fragment.md and both operator guides. Document v2 formats, upgrade from v1, controls references, removal of public detection API and migration of host calls. Preserve explicit step API. Remove obsolete trigger instructions.
- Z01.02 Maintain a dated status table separating implemented, verified, pending and deferred. Document physical and privacy limitations. Keep local task receipts out of user-facing docs.
- Z01.03 Update live skills and distributable annotation and review payload together. Review historical dependencies and managed hashes before any archival. No external publish.
- Z01.04 Verify setup, both suites and layout. Report old packages or consumers requiring follow-up. Do not delete the only copies of historical material.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.
