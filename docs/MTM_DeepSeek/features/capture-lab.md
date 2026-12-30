# capture-lab

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are A02. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [A03 · Establish isolated capture testing](../tasks/A03.md)

- A03.01 Create a disposable synthetic x64 host separate from production projects. Register it in the solution and keep original projects reachable.
- A03.02 Provide a main window, secondary preview, popup, dummy non-sensitive form, protected control, manual step and simulated write failure. Route all files into a private temporary root.
- A03.03 Use reference/gitignore.fragment selectively. Verify fictional output is ignored with git check-ignore. Never remove already tracked user files.
- A03.04 Build the host and provide reproducible launch instructions. Include controllable fake clock, frame source, media sink and temporary filesystem fixtures for Core tests.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

A03 design references · [08-test-host](../ui/08-test-host.md)
