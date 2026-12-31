# Implementation Plan: Resume a Screenshot Run

## Summary

Resuming a saved screenshot workflow reopens the workflow in its own folder and returns it to In progress: the manifest's completion becomes `"InProgress"`, `endedAtUtc` and `workflowCompletedAtUtc` are cleared, and every saved step, image and earlier activity entry is kept byte for byte. The platform-neutral `Service_WorkflowScreenshotSession` gains a `ResumeAsync` operation that validates the saved run read-only (steps numbered 1 to N, each raw file present, no unknown raw image, and the next step's file name free), takes the output-root writer lock for the validate-and-write span, saves the manifest through the existing manifest store, and writes the activity log through a version-aware read that keeps legacy version 1 entries and appends one `sessionStarted` marker at the next global sequence. A damaged run, a taken next file name, a video workflow, a busy output folder or an active session refuses with its own code and writes nothing; a failure part-way restores the manifest's original bytes and can be retried. The shared WinUI service's Resume capture method calls the session in place of today's not-available refusal, and the management window that shows it belongs to the management UI card, so the `04-manager` view is recorded here as the Core integration contract.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Services/
    Service_WorkflowScreenshotSession.cs              # changed: new ResumeAsync reads the saved manifest and activity log, validates contiguity and the next file name, resets completion, appends the session marker
    Service_WorkflowScreenshotWorkflowCommands.cs     # changed: ValidateResumeAsync refuses a folder with no manifest as ManifestMissing
MTM_WinUI3_Library.Workflow_Screenshots/
  Services/
    Service_WorkflowScreenshots.cs                    # changed: ResumeWorkflowAsync calls the session Resume and maps its result to the management result
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotSessionTests.cs         # changed: C06.01-C06.04 resume tests, hash inventory, legacy artifacts, interrupted resume and the conflicting next file name
    Service_WorkflowScreenshotWorkflowCommandsTests.cs # changed: resume pre-check refusals including ManifestMissing
Workflow_Screenshots_Spec.md                          # changed: the Resume capture bullet records the resume guarantees
specs/015-resume-screenshot-run/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: no new source file and no new public type. The resume lands in the existing Core capture session that already owns the manifest, paths, activity log, control registry and step numbering, and the existing shared WinUI service forwards to it; the focused tests join the test classes named after the types they pin.

## Call paths

```calls resume a screenshot workflow
  ResumeWorkflowAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:177
    ValidateResumeAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:635
      ValidateReadOperationAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:675
      Load() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:62
+   ResumeAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:342
+     AcquireAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotOutputLock.cs:33
+     Load() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:62
~     Save() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:25
+     WriteFileAtomically() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:726
+     Load() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotControlsStore.cs:23
```
note: the session already owns the manifest, paths, activity log and control registry, so resume lives there; the shared service keeps its existing validation call and maps the session result to the management result.

```calls first capture after a resume
  SaveCapture() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:356
    GetStepFileName() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotName.cs:137
    WriteFileAtomically() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:726
    SaveManifest() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:757
    AddActivityEvent() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:430
    SaveActivityLog() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:477
```
note: SaveCapture already numbers the next step from the saved step count, so a resumed session appends after the saved steps with no change to it.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:25-31 hl=30
    public void Save(string filePath, Model_WorkflowScreenshotManifest manifest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(manifest);

        EnsureWritableSchemaVersion(manifest);
        Validate(manifest);
```
pin 30: `EnsureWritableSchemaVersion(manifest);` writes an accepted version 1 manifest back at the current version, so a resumed legacy manifest is upgraded by the store.

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:368-372 hl=368
        var stepNumber = Manifest.Steps.Count + 1;
        var fileName = Helper_WorkflowScreenshotName.GetStepFileName(
            Manifest.WorkflowName,
            stepNumber,
            _stepPadding);
```
pin 368 `Manifest.Steps.Count + 1`: the next step already follows the saved count; resume only has to set `_stepPadding` from the saved step file names.

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotSession.cs:446-450 hl=448
            var activityEvent = new Model_WorkflowScreenshotActivityEvent
            {
                Sequence = _activityLog.Events.Count + 1,
                TimestampUtc = timestamp,
                ElapsedMs = Math.Max(0, (timestamp - _activityLog.StartedAtUtc).TotalMilliseconds),
```
pin 448 `_activityLog.Events.Count + 1`: a resumed or legacy log can have a last sequence that is not its entry count, so resume sets the marker's sequence from the last existing entry plus one.

## States

```states screenshot workflow capture lifecycle
InProgress: Being captured or ready to capture, with no end date and no completion date. (start)
Completed: Marked completed, with an end date and a completion date.
Incomplete: Stopped without completion, with an end date and no completion date.
Resumed: A saved workflow reopened for capture, In progress again with both dates cleared and its steps kept. (proposed)
InProgress -> Incomplete: stop without marking completed
InProgress -> Completed: mark completed
Incomplete -> Resumed: resume capture (proposed)
Completed -> Resumed: resume capture (proposed)
Resumed -> Incomplete: stop the resumed session
Resumed -> Completed: mark completed in the resumed session
grid:
InProgress | Completed | Incomplete | Resumed
.          | .         | .          | .
.          | .         | .          | .
```
note: a refused or failed resume leaves the workflow in the state it was in, and the saved state stays In progress while a resumed session is active.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS - the resume validation, the In progress reset, the version-aware activity read and the controller registry continuation stay in the platform-neutral Core session; the WinUI service only forwards to it and maps the result, and no WinUI or windowing type enters Core. |
| II. Naming and Namespace Discipline | PASS - no new type or file; the new member is `Service_WorkflowScreenshotSession.ResumeAsync`, the change keeps file-scoped namespaces matching their folder, and the resume tests join the classes named after the session and the workflow commands they pin. |
| III. WinUI 3 View Purity | PASS - no XAML, view model or code-behind changes; the `04-manager` management window belongs to the management UI card and this card records only its Core integration contract. |
| IV. Offline, Local-Only and Privacy Safe | PASS - local filesystem only; resume keeps raw captures immutable, changes no saved step or image byte, and the tests use synthetic workflows under an owned temporary root with no real data. |
| V. Test-Backed Behaviour | PASS - focused xUnit with FluentAssertions covers completed and incomplete runs, multiple resumes, version 1 manifest and activity artifacts, an interrupted resume through the existing write fault hook, a conflicting next file name, damaged runs, a busy folder and a video refusal, all under an owned temporary root. |
| VI. Small, Complete, Documented Surfaces | PASS - existing public signatures, error codes and the manifest, activity log and controls schema versions are unchanged; the resume operation is additive, no package is added, and the narrative `Workflow_Screenshots_Spec.md` Resume capture bullet is updated. |
| VII. Build and Platform Constraints | PASS - .NET 10, Windows App SDK 2.7.0, x64; no new warning; verification stays local through `eng/verify-ci.ps1`. |

MTM-CONSTITUTION: PASS
