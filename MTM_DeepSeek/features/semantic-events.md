# semantic-events

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are B01 B02. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [D01 · Version semantic events and controls](../tasks/D01.md)

- D01.01 Retain the activity filename with schemaVersion 2. Include sequence, UTC, elapsed milliseconds, category, action and approved lifecycle and sanitized forwarded host events. Never replace RecordAppLogEvent with a no-op.
- D01.02 Create a separate controls.json with short stable IDs, deduplicated descriptors and short keys. Include type, safe name, automation ID, class, screen rectangle and safe window label. Maintain identity across resume.
- D01.03 Write controls atomically before referencing them. Serialize activity flushes by generation. Surface activity-only write failure separately from manifest failure. Avoid dangling references after interruption.
- D01.04 Test old sessions, repeated IDs, duplicate titles, missing controls, late callbacks and simultaneous stop. Check sanitized diagnostic outputs and compare fixtures.

### [D02 · Capture semantic tutorial actions](../tasks/D02.md)

- D02.01 Limit events to operator-visible tutorial sessions inside the host. Record mouse actions with intended control, button, double-click and wheel delta. Resolve pointer target vs focused control appropriately.
- D02.02 Represent Tab, Enter and four arrow navigation actions once as click equivalents. Preserve semantic action labels and modifier context for approved commands. No unrestricted typing stream.
- D02.03 Record a commit event at focus loss, Enter, Tab or unrelated UI change. Coalesce repeated notifications. Do not emit on edits inside the same field. Restrict example values to declared synthetic test data. Redact free text, passwords, secrets and derivative metadata.
- D02.04 Test both modes with a private marker, also inspect labels, descriptors and forwarded exceptions. No confidential value or typing sequence may appear. Mark the literal every-key and arbitrary content requirements as deviations.

### [D03 · Serialize final writes and bound work](../tasks/D03.md)

- D03.01 Use one ordered writer per generation and coalesce redundant snapshots. Bound queue memory without silently losing required semantic events.
- D03.02 Complete final control publication before terminal activity. Prevent old writes from superseding later completion. Surface delayed or failed I/O without recursive logging.
- D03.03 Delay a write across Stop, reopen and resume. Confirm monotonic sequences, final completion and no leakage into another session.
- D03.04 Measure a synthetic 30-minute run. Record peak queue, bytes written, UI responsiveness and Stop latency with baseline comparison.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

D02 design references · [08-test-host](../ui/08-test-host.md)
