# Product decisions and compatibility

## Reconcile previous suggestions

- Retire the former patch 01. The requested v2 timeline keeps lifecycle and sanitized host log events. Preserve public RecordAppLogEvent. The previous proposal to make it a no-op conflicts with the new requirement. Maintain legacy readers locally.
- Remove repo-based workflow naming, including public detection members. This is a breaking change for hosts using those APIs. Preserve root resolution, explicit step calls, input-driven activity signals, per-window tracking, ordinary hotkeys and automatic UI-change capture. Do not even inspect user trigger configuration files. Old settings ignore the retired field and omit it on next save.
- Treat the original spec files in spec/ as reference snapshots. The checkout's setup document describes installed tools. Technical constraints come from the live constitution. Keep actual design and migration artifacts under specs/ rather than overwriting the narrative baseline. Update published documentation only to reflect behavior confirmed at the current revision.
- Keep raw image bytes immutable. Reordering and renaming may move files only through explicit, validated management commands. Read-only review never mutates or repairs source files. A confirmed deletion is an explicit management operation. Any conflict with the constitution needs resolution in the feature plan before implementation.

## AC11 privacy exception

The attached source requests unrestricted recording of key presses and textbox contents. This kit does not direct the implementation of a keystroke or free-text recorder. Use explicit visible tutorial interactions within the consenting host, user-invoked actions, approved navigation equivalents, redacted commit events and synthetic training values. Never store passwords, input sequences, arbitrary field contents, sensitive titles, data-bearing UI names, host exception bodies or secrets. Allow only reviewed event labels and properties. Keep input hooks needed for capture activity distinct from persisted telemetry. Keep all media local. A redacted event cannot sanitize screen pixels. Exclude or obscure private surfaces in the test host and use synthetic data only. Do not promise that video is safe to share.

Report AC11 as partial even if the proposed privacy-preserving interaction contract passes all its tests. Do not present the original acceptance clause as implemented. If a product decision is required to accept the narrower contract, record it separately. Do not use an agent to reconstruct withheld behavior.

## Explicit interpretations to verify during specification

1. Five consecutive matching frames means the first sample plus four successful adjacent comparisons. A changed or resized frame starts a new run of one. The 0.05% tolerance is inclusive. Compare the full frame for settling. The existing minimum-change filter is a separate final decision. At 700 ms the earliest stable save is 3500 ms. The 10 s clock starts with the activity. A completed fifth match exactly at the limit wins. Otherwise use the last available frame and record a timeout, even if the minimum-change rule suppresses the write. These tie and warning details are proposed.
2. Video uses a fixed even canvas and aspect-preserving fit for window changes. Establish dimensions on the first valid frame. If stopped before that, end incomplete without claiming a playable file. Recover partial media only if the encoder can finalize it. The spec does not guarantee recovery from every corruption.
3. Activity and controls examples are proposed formats for v2. Controls use t for type, n for safe name, id for automation ID, c for class, r for screen bounds and w for safe window label. Keep IDs stable across resume. Use a new session marker and preserve global sequence. Never let the log reference a control that has not been published.
4. Windows location APIs can have system-level behavior outside the library. Keep the provider off on unknown or absent GNSS hardware. Never accept a non-satellite fix. Keep Wayfinding usable without wireless adapters. Use an approved OS configuration for any strict deployment.
