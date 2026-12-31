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
