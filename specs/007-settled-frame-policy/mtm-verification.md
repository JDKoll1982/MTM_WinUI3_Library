# MTM Verification Report: 007-settled-frame-policy (E01)

verify-tasks: PASS 11 of 12 tasks checked (T001-T011) against the tree; T012 stays open because the local CI setup verifier fails; policy, comparer, model and both test classes inspected, no phantom completions.
verify.run: PASS focused settled-frame tests 36/36; check-vectors.py 7 reference timing vectors; full Screenshots suite 216/216; Release x64 build 0 warnings 0 errors; layout contract exit 0; verify-libraries Screenshots exit 0; verify-ci stops at the pre-existing Spec Kit setup verifier failure.
review.run: PASS independent read-only review (approve-with-notes) of the five new files; no blockers, two minor notes and two nits recorded below.
tdd.verify: PASS four red-then-green cycles (comparer compile red, policy compile red, 5 limit failures, 2 generation failures) each closed by the smallest implementation change; 36 settled-frame tests green and the existing 180 stay green.

- Card: E01 (stable-captures), checks E01.01-E01.04
- Feature path: `specs/007-settled-frame-policy`
- Dispatch: `/speckit.companion.auto E01` selected in VS Code Chat; size normal; specify -> plan -> tasks -> implement followed the installed command bodies because the host cannot dispatch nested commands inside one turn.
- Companion state: `implementing`; T001-T010 checked through the task writer; T011 and T012 recorded here.

## Check-to-test map

| Check | Task | Tests driving the public surface (`Service_WorkflowScreenshotSettledFrameComparer`, `Service_WorkflowScreenshotSettledFramePolicy`) |
| --- | --- | --- |
| E01.01 | T002 | `CompareChangedPercent_ShouldReturnZero_WhenFramesAreIdentical`, `CompareChangedPercent_ShouldReturnExactlyTolerance_WhenFiftyOfOneHundredThousandPixelsChanged`, `CompareChangedPercent_ShouldReturnJustAboveTolerance_WhenFiftyOneOfOneHundredThousandPixelsChanged`, `CompareChangedPercent_ShouldScanTheFullFrame_WhenChangeIsInAColumnTheSampledDiffSkips`, `CompareChangedPercent_ShouldReturnNull_WhenDimensionsDiffer`, `CompareChangedPercent_ShouldReturnNull_WhenBytesAreEmptyOrNotAnImage`, `CompareChangedPercent_ShouldMeasureTinyChanges_ThatTheSavedFrameThresholdWouldReject` |
| E01.02 | T004 | `Observe_ShouldSettleOnFifthMatchingFrame_AndNotBefore`, `Observe_ShouldResetTheRunToItsStartOnADifference_AndSettleOnTheSeventhFrame`, `Observe_ShouldResetTheRunToOne_WhenTheWindowResizes`, `Observe_ShouldExposeOnlyTheLatestCandidate_AndNeverSerializeCandidates` |
| E01.03 | T006 | `Observe_ShouldTimeOutAtTwentyAttempts_WhenFramesNeverMatch`, `Observe_ShouldTimeOutAtTheTenSecondLimit_When700msSamplesNeverMatch`, `Observe_ShouldTimeOutAtTheTenSecondLimit_When5000msDelayAllowsOnlyTwoSamples`, `Observe_ShouldSettleWithoutWarning_WhenTheFifthMatchCompletesExactlyAtTheLimit`, `Observe_ShouldReturnTheLastValidCandidate_WhenTimeoutFollowsInvalidFrames`, `Observe_ShouldReportNoCandidate_WhenNoValidFrameWasCaptured`, `Observe_ShouldResetTheRun_WhenAnAttemptIsInvalid`, `Begin_ShouldClampTheSettleDelay_ToTheConfiguredRange` |
| E01.04 | T008 | `Observe_ShouldMatchTheReferenceTimingVectors` (rows `five`, `equality`, `break`, `count`, `deadline`, `long-delay`, `tie`), `Policy_ShouldKeepIndependentRunsPerWindow`, `Restart_ShouldSupersedeTheOlderGeneration_WithoutTouchingTheNewRun`, `Cancel_ShouldSupersedeTheRun_AndLateCallbacksAfterFinishAreSuperseded`, `ForgetAndReset_ShouldDropRuns`, `Policy_ShouldEvaluateSimultaneousLimits_Independently` |

## What was implemented

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotSettleDecision.cs`: `Enum_WorkflowScreenshotSettleOutcome` (Continue, Settled, TimedOut, Superseded) and the transient `Model_WorkflowScreenshotSettleDecision` with outcome, candidate, frame count, elapsed, next delay, warning and computed `HasCandidate`; no JSON attributes.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFrameComparer.cs`: `IService_WorkflowScreenshotSettledFrameComparer` and `Service_WorkflowScreenshotSettledFrameComparer` scanning every pixel (strictly greater than 24 on R, G, B or A), returning changed pixels divided by all pixels, and `null` on a size mismatch or undecodable bytes.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs`: constants `TolerancePercent = 0.05`, `RequiredMatchingFrames = 5`, `MaxAttempts = 20`, `TimeLimit = 10 s`, delays clamped to 100 to 5000 ms; per-window runs with monotonic generation tokens under one lock; `Begin`, `Observe`, `Cancel`, `Forget`, `Reset`, `IsRunning`; settle, attempt-limit and deadline outcomes; candidate kept across invalid frames; finished runs removed so late callbacks are superseded.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSettledFrameComparerTests.cs`: 7 tests.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSettledFramePolicyTests.cs`: 29 tests including the 7 vector rows.
- No existing file was modified: the existing image diff, window tracker, capture loop, settings and formats are untouched.

## Recorded verification

| Command | Result |
| --- | --- |
| `dotnet test ... --filter "FullyQualifiedName~Service_WorkflowScreenshotSettledFramePolicyTests\|FullyQualifiedName~Service_WorkflowScreenshotSettledFrameComparerTests" -p:Platform=x64` | Passed, 36 passed, 0 failed |
| `python -B MTM_DeepSeek/tools/check-vectors.py` | 7 reference timing vectors passed, exit 0 |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64` | Passed, 216 passed, 0 failed (180 before this card plus 36 new) |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64` | Build succeeded, 0 warnings, 0 errors |
| `python -B eng/check-layout.py .` | Layout checks passed, exit 0 |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Screenshots` | exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` | exit 1 at the Spec Kit setup verifier, see the blocked gate below |

## TDD evidence

- Red 1: comparer tests failed to compile before the comparator existed (CS0246); the comparator implementation turned them green (7/7).
- Red 2: policy tests failed to compile before the policy existed (CS0246); the run-counting implementation turned them green (12/12 including comparer tests).
- Red 3: after adding the limit tests, 5 of 17 policy tests failed (20-attempt timeout, 700 ms deadline, 5000 ms deadline, last valid candidate, zero candidates); the limit checks in `Observe` turned them green (24/24).
- Red 4: after adding the vector and concurrency tests, 2 failed (restart supersede, late callback after finish); the generation check and removing finished runs turned them green (36/36).
- Determinism: every test advances the existing `TestTimeProvider` by the settle delay per observation and builds synthetic PNG frames with `TestImages.CreatePng`; no sleeps and no real clock.

## Settled-frame policy contract for the capture-integration card (T010)

- Hold one `Service_WorkflowScreenshotSettledFramePolicy` with `TimeProvider.System` and the default comparer.
- On genuine UI activity for window W, call `Begin(W, settings.AutoCaptureSettleDelayMs)` and keep the returned generation token. `Begin` restarts that window's run only; other windows keep their runs.
- Wait `decision.NextDelay` (the clamped settle delay), capture a fresh PNG array for W, and call `Observe(W, generation, png)`. Poll observations of the settling animation must not call `Begin` again, or the deadline would keep resetting.
- `Continue`: wait `decision.NextDelay` and sample again. `decision.Candidate` is the latest valid frame in memory only.
- `Settled`: submit `decision.Candidate` to the existing minimum-change comparison (`Service_WorkflowScreenshotWindowTracker.RequiresSave`) and save only when it passes; intermediate frames were never exposed.
- `TimedOut`: log the timeout warning in the interaction log, then submit `decision.Candidate` to the same filter only when `decision.HasCandidate`; with no candidate (zero valid frames) save nothing.
- `Superseded`: drop the callback; it belongs to a restarted, cancelled or finished run.
- `Cancel(W)` on Stop or mode change, `Forget(W)` when a window closes (handle reuse), `Reset()` when the session ends or stops.
- Pass a fresh array per capture and never mutate a frame array after handing it to `Observe`; the policy keeps it by reference for the next comparison and as the candidate.
- The comparator runs under the policy lock; a full-frame comparison of a large window serialises other windows for its duration (acceptable for consistency; recorded as a review note).

## Independent review (review.run)

Fresh read-only reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and the five new files. Verdict: approve-with-notes, no blockers or majors.

- Minor: candidate and previous frame are held by reference (caller buffer aliasing if a loop reuses one array); the contract is now documented on `Observe` and stated in the integration contract above.
- Minor: the full-frame comparison runs while the policy lock is held; a large frame delays other windows during the comparison.
- Nit: invalid frames consume the attempt budget (matches the spec assumption that an invalid frame is an attempt).
- Nit: the per-channel predicate is strictly greater than 24, consistent with the existing diff.

## Requirements check (fresh worker)

A fresh read-only worker received only the ten Functional Requirements and the five new file paths. Verdict: FR-001 through FR-010 all `met`; `FOUND: 0`. It noted that FR-010 has no dedicated test; the additive claim is supported by the unchanged-file inventory (only five new files) and the existing 180 tests still passing inside the 216-test suite.

## Blocked local CI gate (T012 open; card stays open)

`pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` fails before the library step, exactly as on the previous card:

1. Repository layout contract: `python -B eng/check-layout.py .` passes.
2. Spec Kit setup verification: `specify` is on PATH, so `tools/spec-kit/verify-setup.ps1` runs and stops at line 214 because `.github/prompts` does not exist (retired in commit `9ace67e`).
3. `eng/verify-libraries.ps1 -Library Screenshots` run directly passes (exit 0).

Per `MTM_DeepSeek/SPEC-KIT.md` the failure is recorded and the card stays open; no selector is recreated and no check is disabled. Recovery: reconcile `tools/spec-kit/verify-setup.ps1` with the intended installation in separate maintenance work, then rerun `python -B MTM_DeepSeek/tools/flow.py finish E01`.

## MCP usage

Dispositions for serena, microsoft-learn, context7, winapp and sonarqube are recorded in `mtm-mcp.json` beside this report. Microsoft Learn documented `TimeProvider` and `FakeTimeProvider` (separate package, not added; existing `TestTimeProvider` used); Context7 confirmed xUnit `Theory`/`InlineData`/`MemberData` for the vector port against pinned xUnit 2.9.3; Serena's C# symbol lookup returned nothing (no language server) and repository search plus local build/tests were used; SonarQube has no project for this repository; WinApp is out of scope for this Core-only card (no views).

## Unresolved concerns

- Local CI gate blocked by the stale prompt-selector check in `tools/spec-kit/verify-setup.ps1`; card not marked verified.
- Reviewer minor notes: candidate held by reference (contract now documented); comparator runs under the policy lock.
- Companion doctor template warning: tasks.md phase headings use numbered phases with inline `[US#]` tags instead of User Story headings.
- AC11 remains PARTIAL (unrelated to this card and not advanced).
