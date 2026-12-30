# field-acceptance

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are W03 W05 W06 W07 W11. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [H04 · Check physical positioning](../tasks/H04.md)

- H04.01 On the known desktop verify zero GNSS calls, Disabled (not installed) and working manual routing. Verify BLE loss and override.
- H04.02 On an approved GNSS device verify actual Satellite fix, calibration, uncertainty ring and no non-satellite position. Separate access denial from services off.
- H04.03 Walk mapped BLE zones with consent and site approval. Record aggregate correct zone and loss behavior without identifiers or coordinates. Leave blocked if hardware or authorization is unavailable.

### [H05 · Check Wayfinding experience](../tasks/H05.md)

- H05.01 Execute interactive verification and distinguish projection tests from real page interactions. Check keyboard, focus, dark, light, contrast, 959 and 960 epx, DPI and two windows.
- H05.02 Verify D-01 to a12 at 100 m, detour 140 m and no remaining path after second closure. Confirm wrong-floor prompt, offline operation and draft recovery.
- H05.03 Record machine, cold and warm p95, maximum and memory. Keep minimum OS and signed installer claims pending without separate test evidence.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

H05 design references · [23-wayfinding-host](../ui/23-wayfinding-host.md) · [18-directory](../ui/18-directory.md) · [19-details](../ui/19-details.md) · [20-checkpoint](../ui/20-checkpoint.md) · [21-route](../ui/21-route.md) · [22-editor](../ui/22-editor.md) · [24-beacon](../ui/24-beacon.md) · [25-author](../ui/25-author.md)
