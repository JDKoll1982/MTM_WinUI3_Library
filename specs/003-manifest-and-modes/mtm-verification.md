# MTM Verification Report: 003-manifest-and-modes (B01)

verify-tasks: PASS 5/5 tasks (T001-T005) implemented and checked; Core model/store/workspace/helper changes and manifest tests exist, no phantom completions.
verify.run: PASS B01.01-B01.04 acceptance covered by Service_WorkflowScreenshotManifestTests; focused 6/6 passed and full Screenshots suite 146/146 passed.
review.run: PASS reviewed manifest v2 model, validation and paths changes; additive APIs, platform-neutral Core only, no findings.
tdd.verify: PASS failing-case-first unit coverage for v2 screenshot/video round-trip, exact casing, UTC offsets, durationMs units, empty video steps, v1 read-only migration, future-version rejection and mixed-state rejection (6 tests).

## B02 - Remove repo naming logic end to end

- Traced callers with repository-wide search and deleted Model_WorkflowScreenshotTriggers.cs and the TriggerConfigStore, TriggerDetector and TriggerSignalHistory services; removed the interface members/event and service implementation plus obsolete detector tests.
- Removed AutoDetectWorkflowsByRepo and its helpers/Normalize map/Clone copy; removed the initialize toggle, read-only name state, match explanation/capture details, wildcard match, and toolbar AutoActiveDot/green auto state. Settings VM no longer copies the legacy map.
- Kept .git root resolution, RepoRootOverride, UI observer, input hooks, poll loop, window tracker, SessionStart/WorkflowStep/UiChange/Manual triggers, NotifyWorkflowStepAsync, CaptureNowAsync and hotkeys.
- Legacy settings JSON containing autoDetectWorkflowsByRepo loads without error, ignores the key, preserves custom hotkeys/numeric settings and omits the key on Save (Service_WorkflowScreenshotSettingsStoreTests).
- WorkflowScreenshotRemovalTests provides negative source checks and required-symbol checks; `python -B MTM_DeepSeek/tools/check-removal.py .` printed "Source scan passed"; solution build 0 warnings/0 errors; Screenshots tests 122/122 passed.

## B03 - Persist mode and revise initializer

- Added LastCaptureMode to Model_WorkflowScreenshotSettings (default Screenshots), tolerant settings load that replaces invalid/non-string stored mode with screenshots while preserving other settings, and Normalize fallback for undefined enum values.
- Initialize view model exposes SelectedModeIndex/SelectedCaptureMode/ModeDescription, loads stored mode when idle, and persists LastCaptureMode only after a successful Start or Start Over; selection changes and Cancel never save.
- Initialize XAML adds a Capture mode RadioButtons group (Screenshots/Video) with AutomationIds Initialize.CaptureMode, Initialize.CaptureMode.Screenshots and Initialize.CaptureMode.Video plus AutomationIds on the workflow name; existing naming, collision, Start new take, Start Over, hotkeys and pending-final-step retry/finish-incomplete controls remain.
- Settings XAML keeps automatic UI-change toggle, settle delay and minimum-change NumberBoxes with AutomationIds and explains the five-matching-frame repeat rule bounded by 10 seconds or 20 captures; explicit captures stay immediate.
- Tests: mode default, mode persistence across a new store instance, invalid stored mode ("hologram", 7, null) fallback preserving hotkeys/numeric settings, and settle delay default 700 with clamps 100/5000. Release x64 build 0 warnings/0 errors; Screenshots tests 128/128 passed; check-removal scan passed.
