# Tasks: Semantic interaction log foundation

- [x] T001 D01.01 Keep activity filename with schemaVersion 2 lifecycle events, sequence/UTC/elapsed/category/action and sanitized RecordAppLogEvent
- [x] T002 D01.02 Add controls companion with short stable IDs, deduplicated short-key descriptors and identity across resume
- [x] T003 D01.03 Write controls atomically before referencing them, serialize flushes by generation and separate activity/manifest failures
- [x] T004 D01.04 Test v1 sessions, repeated IDs, duplicate titles, missing controls, late callbacks, simultaneous stop and fixture comparison
- [x] T005 Run Release x64 build, Screenshots tests and removal scan

## D02 - Capture semantic tutorial actions

- [x] T006 D02.01 Limit semantic events to the active session; record mouse clicks/double-clicks/wheel with intended target control preferring pointer target over focus (depends on T002)
- [x] T007 D02.02 Record Tab/Enter/four arrows once as click-equivalent invoke events with modifiers and focused control, and ignore other typing keys (depends on T006)
- [x] T008 D02.03 Coalesce text commits at focus loss, Enter, Tab or unrelated UI change; never emit while typing; record only declared synthetic values and redact free text/passwords/secrets (depends on T007)
- [x] T009 D02.04 Test both capture modes with a private marker, descriptors, labels, forwarded exceptions and deviations; run build/tests/removal scan (depends on T008)

## D03 - Serialize final writes and bound work

- [x] T010 D03.01 Use one ordered writer per session generation with bounded pending coalescing and no lost semantic events (depends on T009)
- [x] T011 D03.02 Publish final controls before terminal activity, reject stale writes after completion and surface failures without recursive logging (depends on T010)
- [x] T012 D03.03 Verify delayed writes across Stop and a following session keep monotonic sequences, final completion and no leakage (depends on T011)
- [x] T013 D03.04 Measure a synthetic 30-minute run with peak queue, bytes written, enqueue responsiveness, Stop latency and synchronous baseline (depends on T012)
