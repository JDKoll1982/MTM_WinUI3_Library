# MTM Verification Report: 004-semantic-events (D01)

verify-tasks: PASS 5/5 tasks (T001-T005) implemented and checked; Core activity v2/controls/sanitizer/session changes and 13 semantic tests exist, no phantom completions.
verify.run: PASS D01.01-D01.04 covered by Service_WorkflowScreenshotSemanticLogTests; full Screenshots suite 141/141 passed and Release x64 solution build succeeded with 0 warnings/0 errors.
review.run: PASS reviewed activity model, controls registry/store, sanitizer, session ordering and test code; platform-neutral Core, no new packages, no findings.
tdd.verify: PASS focused tests added for schemaVersion 2 fixture comparison, controls short-key fixture, resume identity, missing-control rejection, ordered writes on failure, manifest/activity separate diagnostics, v1 activity compatibility and concurrent stop.

## AC11 note
AC11 remains PARTIAL: this card adds sanitized forwarded host events and redacted descriptors only; live semantic capture (D02), final serialization bounds (D03) and Windows acceptance (H03) remain open.

## D02 - Capture semantic tutorial actions

- Added `Service_WorkflowScreenshotSemanticCapture` (Core) and `Model_WorkflowScreenshotControlObservation`; wired `Service_WorkflowScreenshots` input hooks through the semantic capture instead of raw mouse/keyboard telemetry (mouse down/double-click/wheel translated; only navigation keys forwarded; raw coordinates and every-key sequence no longer persisted).
- Mouse: left/right/middle clicks and double-clicks become Interaction `invoke` events with button, doubleClick flag, window label and intended control; wheel becomes `wheel` with delta. Pointer target wins over focused control; focused is the fallback.
- Navigation: Tab, Enter, Left, Right, Up, Down (including ArrowLeft/Right forms) become exactly one click-equivalent `invoke` event carrying canonical key name, sanitized modifiers and focused control; printable/other keys are ignored (no typing stream).
- Text commits: drafts are held in memory only and never written while typing; commits fire on focus loss, Enter, Tab or unrelated UI change (not inside the active textbox); repeated notifications are coalesced. Value is written only for fields declared synthetic and non-sensitive; PasswordBox/secret fields and all undeclared free text emit `redacted: true` with no value or derivative metadata.
- Tests (8 executed cases incl. both modes): mouse target/focus resolution, navigation single-event mapping and ignored keys, commit triggers/coalescing, private marker absent from activity and controls in Screenshots and Video modes, automatic PasswordBox sensitivity, forwarded exception/property sanitization, inactive/late callbacks. Full Screenshots suite 149/149 passed; Release x64 build 0 warnings/0 errors; check-removal scan passed.
- Deviations recorded for AC11: literal "every key press" logging and arbitrary TextBox contents are intentionally NOT implemented; AC11 remains PARTIAL.

## View 08-test-host (D02 integration contract)

The capture lab already mounts the fictional rack TextBox (synthetic host field), protected PasswordBox (sensitive) and popup/preview controls. D02 Core contract requires the host adapter to pass `Model_WorkflowScreenshotControlObservation` with Descriptor (t/n/id/c/r/w), `IsTextInput`, `IsSensitive` (true for PasswordBox) and `IsDeclaredSyntheticData` (true only for the fictional rack); the lab's static fictional values satisfy this. No visual change was needed for the Core slice; live UIA observation wiring and manual verification remain Windows acceptance work (H03).

## D03 - Serialize final writes and bound work

- Added internal `Service_WorkflowScreenshotActivityWriter`: one dedicated ordered writer thread per session generation; one in-flight snapshot plus one pending slot (peak queue <= 2); newer cumulative snapshots replace the pending slot (coalescing), completing older waiters when the newer snapshot lands so no semantic event is lost; stale generations and any enqueue after a terminal snapshot are rejected; controls are written before the activity snapshot in every batch; failures set LastError/LastErrorStage and fail that batch's waiters without recursive logging while later snapshots continue.
- `Service_WorkflowScreenshotSession` now creates a writer per started session, routes `SaveActivityLog` through it (blocking until that generation lands to preserve existing synchronous contract), sends `Stop` as a terminal snapshot and disposes the writer after the final write. Start rollback/Reset also disposes.
- Tests in Service_WorkflowScreenshotActivityWriterTests (5 passed): coalescing/bounded queue; stale and post-terminal rejection; controls-before-activity with fault injection and recovery; delayed write across Stop followed by a new session (monotonic sequences, single sessionStopped terminal event, no leakage); synthetic 30-minute measurement.
- Measured synthetic 30-minute run (1801 events, one per simulated second): enqueue loop 6.7 ms, max single enqueue 0.25 ms, peak queue 2, coalesced 1798, snapshots written 2, bytes written 379,345, Stop latency 59.9 ms. Baseline synchronous rewrite comparison: 180 sequential full-snapshot writes took 441.2 ms and wrote 3,404,502 bytes (per-180-event sample); projected synchronous full run would write ~1800 growing snapshots instead of 2 coalesced snapshots.
- Full Screenshots suite 154/154 passed; Release x64 solution build 0 warnings/0 errors.
