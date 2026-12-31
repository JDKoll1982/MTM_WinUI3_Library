# Implementation Plan: Settled-frame capture policy in Core

## Summary

Add a deterministic, platform-neutral Core policy that decides when a window's frame run has settled: consecutive frames are compared over every pixel of the full frame, a change of at most 0.05 percent counts as a match, five consecutive matching frames settle the run, and the first of 20 attempts or 10 seconds from the activity ends it. Timing comes from an injected time provider and one policy object holds independent runs keyed by window handle, so the capture loop can start, restart and observe per window. The existing sampled image diff, window tracker and automatic capture loop are untouched; wiring the policy into capture is the next card.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Models/
    Model_WorkflowScreenshotSettleDecision.cs             # new: settle outcome enum and transient decision
  Services/
    Service_WorkflowScreenshotSettledFrameComparer.cs     # new: full-frame changed percent over every pixel
    Service_WorkflowScreenshotSettledFramePolicy.cs       # new: per-window settling runs, limits and outcomes
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotSettledFrameComparerTests.cs  # new: tolerance boundary, full-frame metric, resize
    Service_WorkflowScreenshotSettledFramePolicyTests.cs    # new: run counting, limits, vectors, windows, cancellation
specs/007-settled-frame-policy/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: two new Core services and one transient model file, with two matching test classes. The comparator is an injected dependency so the policy can also be driven with synthetic comparison values, and the policy is a single object keyed by window handle so the next card can hold one instance.

## Call paths

```calls decide whether a window has settled
+ Service_WorkflowScreenshotSettledFramePolicy **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs
+   Begin() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs
+     Observe() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs
+       Cancel() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs
+   Service_WorkflowScreenshotSettledFrameComparer **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFrameComparer.cs
+     CompareChangedPercent() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFrameComparer.cs
```
note: `Begin` returns the generation token every `Observe` must carry; stale tokens are answered as superseded.

```calls keep existing capture and thresholds unchanged
  RunDebouncedAutoCaptureAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:1173
    RequiresSave() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWindowTracker.cs:55
    ComputeChangedPercent() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotImageDiff.cs:18
```
note: the sampled diff (stride 4, stale sentinel 100) and the saved-frame threshold stay exactly as they are; only the new comparator scans every pixel.

```calls drive the policy from a test with fake time
  Begin() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFramePolicy.cs
    TimeProvider @ MTM_WinUI3_Library.Workflow_Screenshots.Tests/TestSupport/TestSupport.cs:41
    CreatePng() @ MTM_WinUI3_Library.Workflow_Screenshots.Tests/TestSupport/TestSupport.cs:52
```
note: the existing `TestTimeProvider` advanced by the settle delay per frame and `TestImages.CreatePng` frames drive every run in the tests.

## Code pins

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSettledFrameComparer.cs hl=3
public double? CompareChangedPercent(byte[] previousPng, byte[] currentPng)
{
    return changed * 100.0 / total;
}
```
pin 3 `changed * 100.0 / total`: divides changed pixels by every pixel of the full frame; the method returns null instead when the frames differ in size or cannot be decoded.

## States

```states settling run
Running: Run begun for a window; frames are observed at the settle delay. (start)
Settled: Five consecutive frames matched; the last frame is the settled candidate. (final)
TimedOut: Twenty attempts or the ten second limit ended the run; the last valid candidate and a warning are returned. (final)
Superseded: A callback from a restarted or cancelled run, or after the run finished, was ignored. (final)
Running -> Settled: fifth consecutive match
Running -> TimedOut: 20 attempts or the next sample would pass 10 seconds
Running -> Superseded: restart, cancel or forget the window
Running -> Running: difference, resize or invalid frame resets the run
grid:
Running | Settled | TimedOut | Superseded
```
note: restarting a window begins a fresh Running run with a new generation; the old generation's next callback is Superseded.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the policy and comparator are platform-neutral Core services; only window handle values are used as dictionary keys and no WinUI or windowing type is referenced. |
| II. Naming and Namespace Discipline | PASS — `Service_WorkflowScreenshotSettledFramePolicy`, `Service_WorkflowScreenshotSettledFrameComparer`, `IService_WorkflowScreenshotSettledFrameComparer`, `Model_WorkflowScreenshotSettleDecision` and `Enum_WorkflowScreenshotSettleOutcome` follow the prefixes; namespaces match folders; test classes are named after the services they pin. |
| III. WinUI 3 View Purity | PASS — no view, XAML or code-behind change in this card. |
| IV. Offline, Local-Only and Privacy Safe | PASS — the policy performs no I/O and writes nothing; candidate frames stay in memory and are never serialized; tests use synthetic frames only. |
| V. Test-Backed Behaviour | PASS — deterministic xUnit + FluentAssertions tests with fake time and synthetic frames cover the tolerance boundary, run counting, all three limits, zero valid candidates, per-window independence, cancellation and late callbacks, and port all seven reference vectors. |
| VI. Small, Complete, Documented Surfaces | PASS — additive public API with XML docs and pinned constants; no stored format or settings change; research, data model and the feature report are recorded. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, no new package, zero new warnings. |

MTM-CONSTITUTION: PASS
