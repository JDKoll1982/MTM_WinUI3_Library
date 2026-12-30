# origin-policy

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are A02. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [W01 · Reject unbound origins](../tasks/W01.md)

- W01.01 Patch 02 checks bounds, binding, type and floor. Next derive manual coordinates from the selected checkpoint, validate BLE estimate against the assigned zone and use the authored approach when valid.
- W01.02 Use patch 02 after invalid-ID tests. Ensure supplied manual coordinates cannot disagree with the approved checkpoint.
- W01.03 Reject nonexistent ID, rack ID, other floor, missing binding and out-of-bounds points. Correct demo B-14 still works. Invalid samples cannot leave directions active.

### [W02 · Wire freshness into active sessions](../tasks/W02.md)

- W02.01 Inject TimeProvider and implement one resolver per window. Use the existing 15 s satellite and 8 s beacon limits. Reject future timestamps. On loss clear marker and route, retain target and offer check-in. Suppress other sources while pinned.
- W02.02 Test expiry with no events and assert a stale route and accuracy ring disappear immediately.
- W02.03 Fake-clock tests at the limit and one tick later, no new callbacks, forced source loss, concurrent windows, map reload and logout.

### [W03 · Finish manual and QR check-in](../tasks/W03.md)

- W03.01 Implement a library pane or composable host control for checkpoint list, exact local token and scanner text. Pin explicit choices and offer Forget and Automatic. Preserve selected destination.
- W03.02 Use a local text scanner adapter with exact token matching. Invalid input never opens a URL. Preserve selection on cancel.
- W03.03 No receiver or Bluetooth. Search Rack A-12, select Receiving dock, get 100 m. Reject malformed and wrong-site codes. Escape restores focus and shows no old route.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

W02 design references · [24-beacon](../ui/24-beacon.md)

W03 design references · [18-directory](../ui/18-directory.md) · [19-details](../ui/19-details.md) · [20-checkpoint](../ui/20-checkpoint.md) · [21-route](../ui/21-route.md)
