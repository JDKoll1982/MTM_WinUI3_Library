# workflow-files

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are B01. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [C01 · Define safe workflow discovery and locks](../tasks/C01.md)

- C01.01 Expose list, resume, rename, delete, step edit, details and review operations through the service. Use one shared command layer for menu, manager and programmatic callers.
- C01.02 List folders from the resolved output root sorted by name. Include modes, status, count, last activity, notes, path and sidecars. Handle missing or malformed data as visible diagnostics.
- C01.03 Reject path escape, unexpected linked folders and unowned destructive targets. Lock by output root across writers. Recheck busy state at execution, including armed, paused and finalizing.
- C01.04 Test two callers racing Start and Rename, an inaccessible directory, empty list and a legacy run. No management writes while active.

### [C02 · Implement transactional rename](../tasks/C02.md)

- C02.01 Normalize with TryNormalize. Preflight target collisions and invalid names. Build an old-to-new filename map including the folder, manifest, activity, controls, review, annotation, embedded raw and rendered names and MP4.
- C02.02 Use same-volume staged moves with unique temporary names and an operation journal. Update references in structured fields only. Preserve notes, custom outputs and exact image/video bytes.
- C02.03 Validate all files and references before committing. Roll back after injected failure at every rename boundary and support safe recovery after interruption.
- C02.04 Test case-insensitive collision, locked sidecar, missing optional files, renamed video and duplicate raw hashes. Never substitute text inside unrelated user content.

### [C03 · Edit and renumber screenshot steps](../tasks/C03.md)

- C03.01 List number, file, step name, trigger and timestamp. Edit stepName independently of files. Support move up, move down and confirmed deletion only for screenshots.
- C03.02 Build a stable old-index to new-index mapping. Stage all moves before final paths to avoid collisions. Renumber remaining raw and annotated names contiguously from 001. Preserve existing padding policy where applicable.
- C03.03 Repoint manifest order, numbers, names, review source and output, annotations and active file references. Preserve hash identity for repeated identical images and original pixel bytes.
- C03.04 Test first, last, middle and only-step deletion, move boundaries, custom outputs and rollback on locked annotated file. Confirm untouched input hashes with a before/after inventory.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

C02 design references · [09-rename](../ui/09-rename.md)

C03 design references · [05-steps](../ui/05-steps.md) · [14-delete-step](../ui/14-delete-step.md)
