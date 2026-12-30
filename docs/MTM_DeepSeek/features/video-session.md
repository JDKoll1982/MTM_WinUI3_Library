# video-session

## Spec Kit feature input

Scope only the following cards. Use a single feature under specs/ with the next repository-assigned number. Respect existing approved work. External card prerequisites are B03 C03 D01. Keep branches based on the integrated dependencies. Read the relevant root spec sections from each card. If oversized, split into smaller numbered features along card boundaries and bind each subset separately. Keep the normal constitution, plan and tasks gates.

### [F01 · Define video state and session output](../tasks/F01.md)

- F01.01 Implement Idle, Armed, WaitingForHostAction, Recording, Paused and Finalizing with explicit transitions and a terminal incomplete path. Use an injectable encoder and monotonic clock.
- F01.02 Arm only on a valid named Video session. Capture Now or its hotkey enters waiting. Start only on the first later eligible host UI Automation action. Exclude initiating toolbar events, internal windows and delayed prior generations.
- F01.03 One MP4 named for the workflow at the workflow root. No raw or annotated folders and no steps. Keep Start new take and Start Over. Disable resume of finalized video.
- F01.04 Test repeated button presses, stop before first frame, simultaneous stop and completion and no eligible event. Document how an empty take is represented without fabricating a valid file.

### [F05 · Keep review and annotation screenshot-only](../tasks/F05.md)

- F05.01 Identify video from manifest before touching image directories. Reject review, edit steps, append and annotation commands for video in both UI and programmatic paths.
- F05.02 Verify video listing, rename including MP4 name and metadata, edit notes, folder access and confirmed deletion remain available.
- F05.03 Teach both publisher payloads to read semantic activity and resolve control IDs, accept legacy evidence and honor redaction. Never infer success from telemetry.
- F05.04 Add CLI no-write tests and run local payload tests. Do not publish to consumer repositories.

## Handoff

Use actual Spec Kit T-numbers. Include each local check ID as plain text on its own task line, for example `- [ ] T001 A02.01 Inspect staging prerequisites` with the ID for this feature. Record explicit T dependencies and execution waves. Add the test and review steps independently. Use the seven constitution principles and verified host contracts. Do not check off pending hardware or unresolved exceptions.

F01 design references · [16-armed](../ui/16-armed.md)
