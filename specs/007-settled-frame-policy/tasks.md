# Tasks: Settled-frame capture policy in Core

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Core service project, the Screenshots test project with xUnit, FluentAssertions and SkiaSharp, and the local CI script already exist.

## Phase 2: Foundational

- [x] T001 [P] Add the transient settle outcome enum and decision model with XML docs and no serialization attributes (data-model.md Model_WorkflowScreenshotSettleDecision.outcome, candidate, frameCount, elapsed, nextDelay, warning, hasCandidate; Enum_WorkflowScreenshotSettleOutcome Continue, Settled, TimedOut, Superseded) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotSettleDecision.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T002 [US1] Add the full-frame comparator tests for E01.01: identical frames return 0; 50 changed pixels out of 100000 return exactly 0.05 and match; 51 changed pixels out of 100000 return 0.051 and do not match; a change confined to columns the sampled diff skips is still measured; a resize and undecodable bytes return null (no comparison); the stability tolerance is unrelated to the saved-frame minimum-change setting · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSettledFrameComparerTests.cs

**⟶ Wait for Wave 2 to finish, then:**

- [x] T003 [US1] Implement the full-frame comparer scanning every pixel with the existing per-channel predicate (strictly greater than 24 on R, G, B or A), dividing changed pixels by all pixels, returning null on a size mismatch or undecodable bytes (data-model.md Comparison result, channel delta threshold) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFrameComparer.cs

**Checkpoint**: the stability metric and its 0.05 percent inclusive tolerance are proven by the comparer tests (E01.01).

## Phase 3: US2 (P1) — Five consecutive frames settle the run

- [x] T004 [US2] Add the run-counting tests for E01.02 with fake time and synthetic frames: the first valid frame counts as one; four matching frames are not settled; the fifth settles; a changed frame resets the run to one and settles on the seventh; a resize resets the run to one; only the latest candidate frame is exposed and nothing is written to disk · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSettledFramePolicyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T005 [US2] Implement the policy run counting: per-window run state holding generation, startedAt, delay clamped to 100 to 5000 ms, frameCount, streak, previous and the single candidate; Begin returns the generation and Observe counts the first frame as one, adds one per match at or below 0.05 percent, resets on difference, resize or invalid frame, and settles at five (data-model.md Internal settling run state generation, startedAt, delay, frameCount, streak, previous, candidate; Policy constants TolerancePercent, RequiredMatchingFrames, MinimumDelayMs, MaximumDelayMs) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs

**Checkpoint**: five frames settle, difference and resize reset; the Phase 3 tests pass.

## Phase 4: US3 (P1) — Runs stop on the first limit and keep a valid candidate

- [x] T006 [US3] Add the limit tests for E01.03 at delays 100, 700 and 5000 ms: never-matching frames stop at 20 attempts and 2000 ms with a warning; the 700 ms run times out at 14 frames and 10000 ms; the 5000 ms run times out at 2 frames and 10000 ms; a fifth match exactly at 10000 ms settles without a warning; timeout returns the last valid candidate; zero valid candidates returns no candidate explicitly · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSettledFramePolicyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T007 [US3] Implement the limits in the policy: stop at 20 attempts or when the next sample would pass the 10-second limit measured from the activity start; a fifth match at the limit wins; report TimeLimit for a deadline timeout and the clock time for an attempt-limit timeout; keep the last valid candidate across invalid frames and report a missing candidate explicitly; invalid frames count as attempts and reset the run without replacing the candidate (data-model.md Policy constants MaxAttempts, TimeLimit; Model_WorkflowScreenshotSettleDecision.warning, elapsed) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs

**Checkpoint**: all three limits, the tie and zero valid candidates behave as specified; the Phase 4 tests pass (E01.03).

## Phase 5: US4 (P2) — Independent windows, cancellation, late callbacks and reference vectors

- [x] T008 [US4] Add the reference vector and concurrency tests for E01.04: port rows five, equality, break, count, deadline, long-delay and tie from the settling fixture through fake time and synthetic frames; two independent windows keep separate runs; restart and cancel supersede the older generation; late callbacks after a finished run are superseded; two windows reaching a limit at the same instant report independent timeouts · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSettledFramePolicyTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T009 [US4] Implement independent per-window runs with monotonic generation tokens and a lock: Begin replaces a run for the same window, Cancel and Forget drop it and Reset clears all; Observe answers Superseded for an unknown window, an older generation or a finished run without changing state; removing a run on Settled or TimedOut makes later callbacks superseded (data-model.md Internal settling run state generation; State transitions) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs

**Checkpoint**: all seven reference vectors pass in xUnit and window, cancellation and late-callback tests pass (E01.04).

## Phase 6: Polish

- [x] T010 Document the settled-frame policy contract for the capture-integration card (Begin, Observe, Cancel, generation handling, candidate and warning handling) in the feature report · specs/007-settled-frame-policy/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

- [x] T011 Run verify-tasks, verify.run, review.run and tdd.verify locally for this feature and record their PASS lines with observations in the report · specs/007-settled-frame-policy/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T012 Validate against Success Criteria: focused settled-frame tests, `python -B MTM_DeepSeek/tools/check-vectors.py`, full Screenshots test project, Release x64 build with zero warnings and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record counts and the five MCP dispositions in mtm-verification.md and mtm-mcp.json · specs/007-settled-frame-policy/mtm-verification.md

## Dependencies & Execution Order

- Foundational (T001) → US1 (T002 test then T003 comparer) → US2 (T004 test then T005 policy run counting) → US3 (T006 limit tests then T007 limits) → US4 (T008 vector and concurrency tests then T009 generations) → Polish (T010 → T011 → T012).
- Inside each story the test task runs first and fails against the current code; the implementation wave is a single task because each edits one file. T004, T006 and T008 share the policy test file, so they run after the previous story's implementation.
