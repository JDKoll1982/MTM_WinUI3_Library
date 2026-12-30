# ble-provider

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are W03. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [W05 · Add physical BLE adapter](../tasks/W05.md)

- W05.01 Implement passive mapped advertisements, bounded recent samples, median, threshold, hysteresis and silence expiry. Never retain unrelated identifiers. Stop and detach on navigation. Keep threshold configurable.
- W05.02 Test fake radio streams first. Defer physical walk confirmation to H04. Never infer range from signal alone.
- W05.03 Replay noisy and unmapped frames, radio-off and late callbacks. Prepare an approved synthetic walk-test script for H04.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

W05 design references · [24-beacon](../ui/24-beacon.md)
