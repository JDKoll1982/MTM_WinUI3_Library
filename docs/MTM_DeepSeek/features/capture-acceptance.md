# capture-acceptance

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are A03 C08 D03 E02 E03 F04 F05 S09. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [H01 · Check management and settled screenshots on Windows](../tasks/H01.md)

- H01.01 Run every workflow command from both the flyout and manager. Compare names, contiguous files, timestamps, resume markers and original pixel hashes. Exercise active lock, keyboard, scaling and inline errors.
- H01.02 Inspect a saved popup against the actual window in both themes. Repeat with multiple monitors and 100 to 200 percent DPI. Record pixel results for margin and dark body.
- H01.03 Prove legacy settings round-trip, absent trigger config I/O, five-frame selection, restart and timeout warning. Test a second window independently.

### [H02 · Verify real MP4 output](../tasks/H02.md)

- H02.01 Inspect actual local stream count, H.264 format, timestamps, dimensions, one MP4, silent 30 fps and zero steps. Compare measured throughput with nominal rate. Report stalls and dropped frames.
- H02.02 Exercise Capture Now and hotkey before the first eligible host action. Verify all stop paths, nested window switching and invalid target recovery. No internal UI captured.
- H02.03 Record for a timed interval including pause. Compare elapsed media time to active time, confirm toolbar restoration, incomplete failure and video command restrictions.

### [H03 · Check semantic evidence in both modes](../tasks/H03.md)

- H03.01 Compare both timelines with synthetic visible actions. Resolve every control ID, validate stable deduplication and monotonic session markers.
- H03.02 Check private synthetic marker absence in labels, logs and nested host properties. Verify no active typing snapshots. Test approved navigation equivalents and commit signals.
- H03.03 Record AC11 as partial. Do not claim full literal coverage of arbitrary key and text collection. Review consumers must tolerate legacy and unavailable evidence.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

H01 design references · [01-initialize](../ui/01-initialize.md) · [02-settings](../ui/02-settings.md) · [03-toolbar-menu](../ui/03-toolbar-menu.md) · [04-manager](../ui/04-manager.md) · [05-steps](../ui/05-steps.md) · [06-review](../ui/06-review.md) · [08-test-host](../ui/08-test-host.md) · [09-rename](../ui/09-rename.md) · [10-details](../ui/10-details.md) · [11-delete](../ui/11-delete.md) · [12-overwrite](../ui/12-overwrite.md) · [13-unsaved](../ui/13-unsaved.md) · [14-delete-step](../ui/14-delete-step.md) · [17-retry](../ui/17-retry.md) · [26-live-screenshots](../ui/26-live-screenshots.md) · [28-popup](../ui/28-popup.md)

H02 design references · [07-transport](../ui/07-transport.md) · [15-error](../ui/15-error.md) · [16-armed](../ui/16-armed.md) · [27-paused](../ui/27-paused.md)

H03 design references · [08-test-host](../ui/08-test-host.md)
