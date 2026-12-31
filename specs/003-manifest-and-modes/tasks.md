# Tasks: Versioned manifest and capture modes

- [x] T001 B01.01 Add captureMode, notes, video metadata, schemaVersion 2 and video/controls paths
- [x] T002 B01.02 Read v1 manifests as screenshots and reject unsupported future versions clearly
- [x] T003 B01.03 Assert exact JSON names/casing, UTC timestamps, duration units, empty video steps, no PNG folders for video and reject mixed states
- [x] T004 B01.04 Keep Load read-only, upgrade only on Save, and test round-trip/unsupported diagnostics
- [x] T005 Run focused and full Screenshots tests

## B02 - Remove repo naming logic end to end

- [x] T006 B02.01 Trace callers and remove trigger types, services, DI references, signals and interface members as one buildable slice (depends on T001)
- [x] T007 B02.02 Remove per-repo dictionaries/helpers, initialize toggle and match UI, settings map and toolbar green auto state (depends on T006)
- [x] T008 B02.03 Keep root resolution, observer/input/poll/tracker, four capture causes, explicit steps and hotkeys; legacy config receives zero I/O (depends on T007)
- [x] T009 B02.04 Replace detector tests with negative source checks and settings migration test; run check-removal.py . (depends on T008)

## B03 - Persist mode and revise initializer

- [x] T010 B03.01 Add Screenshots/Video mode controls defaulting to Screenshots and persist the last used mode only after successful session start (depends on T007)
- [x] T011 B03.02 Keep explicit naming, collision checks, Start new take, Start Over and hotkeys available in both modes; Cancel does not save preferences (depends on T010)
- [x] T012 B03.03 Retain automatic UI-change settings, explain repeating until stable, and assert 700 ms default plus 100/5000 clamps (depends on T010)
- [x] T013 B03.04 Verify idle toolbar dot stays collapsed, add automation names, and test mode persistence and invalid stored-mode fallback (depends on T011)
- [x] T014 Run Release x64 build, Screenshots tests and removal scan (depends on T012, T013)
