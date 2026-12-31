# Feature Specification: Semantic interaction log foundation

## Overview
Version the capture activity log to schemaVersion 2 and add the companion `{WorkflowName}.controls.json` file with short stable control IDs, sanitized host log events, ordered atomic writes and separate activity/manifest diagnostics. Capture of live semantic interactions is delivered by D02 and final write serialization by D03.

## Requirements (D01)
- **D01.01**: Retain the `{WorkflowName}.activity.json` filename with schemaVersion 2; include sequence, UTC timestamp, elapsed milliseconds, category, action, approved lifecycle events and sanitized forwarded host events. `RecordAppLogEvent` stays active and is not a no-op.
- **D01.02**: Create a separate `{WorkflowName}.controls.json` with short stable IDs, deduplicated descriptors and short keys (`t`, `n`, `id`, `c`, `r`, `w`); include type, safe name, automation ID, class, screen rectangle and safe window label; keep identity across resume.
- **D01.03**: Write controls atomically before referencing them; serialize activity flushes by generation; surface activity-only write failure separately from manifest failure; avoid dangling references after interruption.
- **D01.04**: Test old v1 sessions, repeated IDs, duplicate titles, missing controls, late callbacks and simultaneous stop; check sanitized diagnostic outputs and compare against the v2 fixtures.

## Success Criteria
- Start writes schemaVersion 2 activity + empty controls companion and retains the activity filename.
- Interaction events reference only registered control IDs; controls fixture serializes with exact short keys.
- Faulted controls/activity/manifest writes report distinct diagnostics and leave no in-progress manifest.
- Screenshots tests pass, build is warning-free, AC11 remains PARTIAL.
