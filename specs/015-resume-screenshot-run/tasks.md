# Tasks: Resume a Screenshot Run

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order. Each card check C06.01-C06.04 sits on exactly one test task line. The plan changes the Core capture session `Service_WorkflowScreenshotSession.cs`, the Core resume pre-check in `Service_WorkflowScreenshotWorkflowCommands.cs` and the shared WinUI service `Service_WorkflowScreenshots.cs`, and extends the two test classes that pin them, so every task that edits one of those shared files is a single-task wave in the stated order.

## Phase 1: Setup

None: the Core service project, the shared WinUI service, the Screenshots test project, xUnit with FluentAssertions, the shared temporary-folder fixture, the shared test clock and the session write fault hook already exist, and this change adds no package, project file or source file.

## Phase 2: Foundational

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

### Tests

**Wave 1 — test first (fails today: `ValidateResumeAsync` returns success for an owned workflow folder that has no manifest):**

- [x] T001 Add the resume pre-check reproduction under an owned temporary root: an owned screenshot workflow folder with no manifest refuses `ValidateResumeAsync` with `ManifestMissing` and writes nothing, while the existing refusals stay unchanged (invalid name `InvalidName`, active session `SessionActive`, a held output lock file `Busy`, a missing folder `UnownedTarget`, a video manifest `VideoResumeUnsupported`) · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (resume pre-check shared by the shared service and tests):**

- [x] T002 Return `ManifestMissing` from `ValidateResumeAsync` when the owned folder's manifest loads as null, keeping every existing error code and the video refusal after it (data-model.md Model_WorkflowScreenshotSessionStartResult.ErrorCode) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs

**Checkpoint**: the resume pre-check refuses a manifest-less folder with its own code and every existing refusal is unchanged; the T001 test passes.

## Phase 3: US1 (P1) — Reopen a saved screenshot workflow without disturbing what is there

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs

### Tests

**Wave 1 — tests first (written against the new `ResumeAsync` surface and run after T004 adds it):**

- [x] T003 [US1] C06.01 Add the reopen and refusal tests through `Service_WorkflowScreenshotSession.ResumeAsync`: a saved screenshot workflow with two steps resumes onto the same folder with the session active, the same step numbers, file names, capture times, triggers and names, and a SHA-256 inventory of every file other than the manifest and the activity log unchanged; a manifest whose steps skip a number refuses `ResumeDamaged`; a manifest naming a step whose raw file is missing refuses `ResumeDamaged`; a raw PNG the manifest does not list refuses `ResumeDamaged`; a folder with no manifest refuses `ManifestMissing`; a manifest whose text is not valid JSON and one declaring schemaVersion 99 refuse `ManifestUnreadable`; a manifest naming a different workflow refuses `UnownedTarget`; a held output lock file refuses `Busy`; an active session callback refuses `SessionActive` and a session already active refuses `SessionActive`; a video manifest refuses `VideoResumeUnsupported`; every refusal leaves the workflow folder byte-identical and the session inactive · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (capture session):**

- [x] T004 [US1] Add `ResumeAsync(repoRoot, workflowName, outputFolderRelativePath, stepNumberPadding, isSessionActive, cancellationToken)` to `Service_WorkflowScreenshotSession`: refuse an already active session, an unresolved repository root, an invalid workflow name and an active-session callback with `SessionActive`; acquire `Service_WorkflowScreenshotOutputLock.AcquireAsync` for the whole span and map contention to `Busy`; resolve the paths through `_workspace.GetPaths`; refuse a missing folder or manifest as `ManifestMissing`; load the manifest through `_manifestStore.Load` and map a read or parse failure to `ManifestUnreadable`; refuse a manifest whose `workflowName` differs from the folder name as `UnownedTarget` and a `"video"` manifest as `VideoResumeUnsupported`; validate that the saved steps are numbered 1 to N in list order, that every step's raw file exists directly in `raw/`, and that every `.png` directly in `raw/` is listed by a step, refusing any failure as `ResumeDamaged`; then set the session's `Paths` and `Manifest` and return the existing session start result (data-model.md Model_WorkflowScreenshotManifest.WorkflowName, CaptureMode, Steps; Model_WorkflowScreenshotStep.StepNumber, FileName; Model_WorkflowScreenshotSessionStartResult.Success, ErrorCode, Error, Paths, WorkflowName) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs

**Checkpoint**: a sound saved screenshot workflow is active again on its own folder with every saved step and file intact, and a damaged, missing, unreadable, unowned, busy, active or video run is refused with its own code and nothing written; the C06.01 tests pass.

## Phase 4: US2 (P1) — Continue at the next step number with the completion state back to In progress

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs (extended)

### Tests

**Wave 1 — test first (fails after T004 because a resumed completed run still keeps its completed state):**

- [x] T005 [US2] C06.02 Add the completion and numbering tests: a completed run with an end date and a completion date resumes to `"InProgress"` with `endedAtUtc` and `workflowCompletedAtUtc` empty and its steps and files kept; an incomplete run with an end date resumes to the same state; the first capture after a resume is step N+1 with a file name no existing file uses and no pre-existing raw or annotated file changes; a file already at the next step's file name in the annotated folder refuses `ResumeConflict` with nothing changed; a workflow started with no saved steps resumes and its first capture is step 1; and a resume, stop, resume sequence continues numbering after the first resumed capture with no number reused · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (capture session, extended):**

- [x] T006 [US2] In `ResumeAsync`, resolve the step file-name width from the saved step file names, refuse with `ResumeConflict` when the next step's file name already exists in `raw/` or `annotated/`, set `Manifest.Completion` to In progress with `EndedAtUtc` and `WorkflowCompletedAtUtc` cleared, keep the saved steps with their capture times, triggers, names and window titles, and save the manifest through `_manifestStore.Save` before the session becomes active; set `_stepPadding` to the resolved width (data-model.md Model_WorkflowScreenshotManifest.Completion, EndedAtUtc, WorkflowCompletedAtUtc, StartedAtUtc, Notes; Model_WorkflowScreenshotStep.CapturedAtUtc, Trigger, StepName, WindowTitle) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs

**Checkpoint**: a resumed completed or incomplete run reads In progress with both dates cleared, the next capture is step N+1 with a fresh file name, and a taken next file name refuses; the C06.02 tests pass.

## Phase 5: US3 (P1) — The activity log keeps its history across resumed sessions

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs (extended)

### Tests

**Wave 1 — test first (fails after T006 because a resume appends no session marker and rewrites no legacy log):**

- [x] T007 [US3] C06.03 Add the activity, control and legacy tests: a workflow whose activity log holds one earlier session keeps every earlier entry unchanged and gains one `sessionStarted` event after them with sequence last plus one and no repeat or gap, with the log's completion `"InProgress"` and `endedAtUtc` empty; a workflow whose controls file publishes identifiers keeps each identifier for an existing control and appends a new descriptor after them; a legacy schemaVersion 1 activity log is accepted with every legacy entry preserved in order and rewritten at schemaVersion 2 with a marker appended; a legacy schemaVersion 1 manifest resumes with its steps kept and is rewritten at schemaVersion 2; two resumes in a row append two markers in the order they happened; a video manifest refuses `VideoResumeUnsupported` with nothing written · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (capture session, extended):**

- [x] T008 [US3] In `ResumeAsync`, read the workflow's activity log through a version-aware path that accepts schemaVersion 1 and 2, preserves every entry in order, rewrites the log at the current version and refuses any other version as `ResumeFailed`; set the log's completion to In progress and its end date empty; append one app-category `sessionStarted` event whose sequence is the last existing entry's sequence plus one and whose elapsed time is measured from the log's kept start date; write the log atomically after the manifest; load the controls file through `Service_WorkflowScreenshotControlsStore` into `Service_WorkflowScreenshotControlRegistry` (missing file starts empty, unsupported version refuses `ResumeFailed`) and set the active activity log, control registry, activity log generation and activity writer (data-model.md Model_WorkflowScreenshotActivityLog.SchemaVersion, Completion, EndedAtUtc, StartedAtUtc, Events; Model_WorkflowScreenshotActivityEvent.Sequence, TimestampUtc, ElapsedMs, Category, Action; Model_WorkflowScreenshotControlsFile.SchemaVersion) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs

**Checkpoint**: each resume appends one session marker while keeping every earlier entry, legacy version 1 logs and manifests resume and are rewritten at the current version, published control identifiers stay stable, and a video workflow stays refused; the C06.03 tests pass.

## Phase 6: US4 (P1) — Every resume case is pinned by a test, and an interrupted resume keeps the run intact

**Files**: MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs (extended)

**Tests**: MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs (extended)

### Tests

**Wave 1 — test first (fails after T008 because a failed activity write leaves the resumed manifest on disk):**

- [x] T009 [US4] C06.04 Add the cross-case regression set with a manifest fingerprint and a hash inventory that compares every pre-existing file before and after: a completed run and an incomplete run both resume with identical step metadata and identical image and sidecar hashes; multiple resumes keep the steps, markers and control identifiers in order; a version 1 manifest and a version 1 activity log resume and are rewritten at the current version; an interruption injected on the activity log write through the session write fault hook returns `ResumeFailed`, keeps the manifest's old completion, dates and steps, keeps the activity log's exact earlier entries and leaves no temporary file, and the same resume retried without the fault succeeds; an injection on the manifest save through the failing manifest store returns `ResumeFailed` with nothing written; and a file already at the next step's file name refuses `ResumeConflict` with both files and the manifest unchanged · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSessionTests.cs

**⟶ Wait for Wave 1 to finish, then:**

### Implementation

**Wave 2 — single task (capture session, extended):**

- [x] T010 [US4] Handle resume write failures in `ResumeAsync`: read the manifest's original bytes first, map a manifest save failure to `ResumeFailed` with the session left inactive and nothing else written, and when the activity log write fails after the manifest was saved, write the original manifest bytes back, leave the session inactive and return `ResumeFailed` so the same resume can be retried (data-model.md Model_WorkflowScreenshotManifest.SchemaVersion, StartedAtUtc; Model_WorkflowScreenshotSessionStartResult.ErrorCode) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs

**Checkpoint**: an interrupted resume leaves the workflow as it was with no temporary file and a retry succeeds; every named resume case is covered by a test that compares old hashes and metadata; the C06.04 tests pass.

## Phase 7: Polish

**Files**: MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs, Workflow_Screenshots_Spec.md, specs/015-resume-screenshot-run/mtm-verification.md, specs/015-resume-screenshot-run/mtm-mcp.json

**Wave 1 — independent (different files):**

- [x] T011 [P] Replace the `NotAvailable` refusal in `Service_WorkflowScreenshots.ResumeWorkflowAsync` with the session resume: after the existing validation call, call `_session.ResumeAsync(repoRoot, workflowName, _settings.OutputFolderRelativePath, _settings.StepNumberPadding, () => IsManagementBusy)`, map a failure to `Model_WorkflowScreenshotManagementResult.Fail` with the returned error code and message, and on success reset the window tracker, create the semantic capture, start the input hooks, clear the pending capture state without an initial automatic capture and raise `StateChanged` · MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs

- [x] T012 [P] Update the narrative specification's **Resume capture** bullet to record the resume guarantees: a damaged run and a file already at the next step name refuse and change nothing, a legacy activity log keeps its entries through the version-aware read, and a video workflow stays refused · Workflow_Screenshots_Spec.md

- [x] T013 [P] Validate against Success Criteria: run the focused C06 resume tests, the full `MTM_WinUI3_Library.Workflow_Screenshots.Tests` project, the Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` reporting zero warnings and zero errors, `python -B eng/check-layout.py .` and `pwsh -NoProfile -File eng/verify-ci.ps1`; record the commands, test counts and exit codes · specs/015-resume-screenshot-run/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

**Wave 2 — single task:**

- [x] T014 Complete the feature report and MCP evidence: the check-to-test map for the four card checks, a distinct recorded result for the `04-manager` integration contract (the Resume capture action calls the unchanged `IService_WorkflowScreenshotService.ResumeWorkflowAsync(string workflowName)`, shows the refusal codes `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestMissing`, `ManifestUnreadable`, `VideoResumeUnsupported`, `ResumeDamaged`, `ResumeConflict` and `ResumeFailed`, and keeps Resume disabled for video workflows), the four gate lines with real receipts, and one disposition for each of serena, microsoft-learn, context7, winapp and sonarqube · specs/015-resume-screenshot-run/mtm-verification.md, specs/015-resume-screenshot-run/mtm-mcp.json

## Dependencies & Execution Order

- Foundational (T001 tests, T002 resume pre-check) then US1 (T003 tests, T004 resume foundation) then US2 (T005 tests, T006 completion reset and next step name) then US3 (T007 tests, T008 activity log, controls and legacy read) then US4 (T009 tests, T010 write-failure handling) then Polish (T011 shared service, T012 narrative spec and T013 validation in parallel, then T014 report and MCP dispositions). Every phase waits for the phase before it.
- Waves per phase: Phase 2: the reproduction (T001), then the pre-check fix (T002). US1: tests (T003), then the session foundation (T004). US2: tests (T005), then the reset and conflict check (T006). US3: tests (T007), then the activity and controls path (T008). US4: tests (T009), then the failure handling (T010). Polish: shared service, narrative spec and validation in parallel (T011, T012, T013), then the report and MCP dispositions (T014).
- Inside each story the test task runs first. The two shared files are the capture session `Service_WorkflowScreenshotSession.cs` (T004, T006, T008, T010) and the session test class `Service_WorkflowScreenshotSessionTests.cs` (T003, T005, T007, T009); each of those tasks is a single-task wave in the stated order, so the phases run strictly one after another. Every other path named above has exactly one owner task: `Service_WorkflowScreenshotWorkflowCommands.cs` and `Service_WorkflowScreenshotWorkflowCommandsTests.cs` in Phase 2, `Service_WorkflowScreenshots.cs` in T011, `Workflow_Screenshots_Spec.md` in T012, and the feature evidence files in T013 and T014.
- Card checks: C06.01 is proven by T003, C06.02 by T005, C06.03 by T007 and C06.04 by T009; each check ID appears on that one task line only.
