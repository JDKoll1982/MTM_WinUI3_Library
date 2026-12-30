# gnss-provider

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are W03. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [W06 · Gate satellite positioning](../tasks/W06.md)

- W06.01 Default absent or unverified hardware to no Windows location calls. On approved devices request foreground access and compare native Satellite before coordinate extraction. Reject all other sources, including future values. Validate surveyed projection and floor. Respect the system-location limitation in the guide.
- W06.02 Implement deterministic fake native enum coverage. Keep GNSS off when OS isolation cannot be established. H04 owns real receiver evidence.
- W06.03 Simulate absent hardware, consent denial, no fix, services off and ambiguity. Reject even accurate non-satellite fixes. H04 covers physical receivers.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

W06 design references · [23-wayfinding-host](../ui/23-wayfinding-host.md) · [24-beacon](../ui/24-beacon.md)
