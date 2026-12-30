# review-performance

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are F05. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [S05 · Index saved review decisions](../tasks/S05.md)

- S05.01 Apply patch 03 in isolation. Keep SHA and filename identity, ordered duplicate consumption and rename fallback. Avoid promising linear behavior for one identical-image bucket.
- S05.02 Use patch 03 only if the review implementation still matches. Compare existing hash and filename decisions using a frozen sidecar.
- S05.03 Compare exact choices for renamed, deleted, duplicate, new and altered frames. Benchmark 50, 500 and 2000 frames.

### [S06 · Make review opening cancellable](../tasks/S06.md)

- S06.01 Initialize asynchronously after the window appears. Build Core state on a worker, cancel on close, publish on the dispatcher by generation and disable save while loading. Bound preview decode to viewport except actual size.
- S06.02 Keep cancellation tied to the review window and never modify source files from the preview path.
- S06.03 Open a large run, change selection rapidly, close during load and reopen. No stale preview or raw fallback. Measure time to first usable frame.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

S06 design references · [13-unsaved](../ui/13-unsaved.md) · [06-review](../ui/06-review.md)
