# Implementation Plan: Edit Details and Completion Timestamps

## Summary

Editing a saved workflow's display name, notes or completion status now keeps every recorded date correct: In progress clears the end and completion dates, Completed records both from the service clock when missing and keeps any value already recorded, and Incomplete records the end date when missing and clears the completion date. The edit resolves and loads the manifest before any rename, runs a changed display name through the existing transactional rename engine under one output-root writer lock, and saves notes and completion through the manifest store, which now removes its temporary file when the replace fails so a locked manifest leaves the folder unchanged. Nothing outside the manifest changes: captured images, video, review, annotation, controls and activity files keep their exact bytes, and the capture mode stays read-only because the edit has no input for it. The workflow management window and the Edit details dialog belong to the management UI card, so the `10-details` view is recorded here as the Core integration contract.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Services/
    Service_WorkflowScreenshotWorkflowCommands.cs          # changed: EditDetailsAsync validates the manifest before the rename, checks the session under the writer lock, and records both dates for Completed
    Service_WorkflowScreenshotManifestStore.cs             # changed: Save deletes its temporary file when the write or replace fails
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotWorkflowCommandsTests.cs     # changed: C05.01-C05.04 edit-details tests for screenshot and video with the injected clock, hash inventory, locked files and duplicate target
    Service_WorkflowScreenshotManifestTests.cs             # changed: Save leaves no temporary file when the manifest cannot be replaced
Workflow_Screenshots_Spec.md                               # changed: the Edit details bullet records the completion date rules and the locked-manifest save guarantee
specs/014-edit-details-timestamps/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: no new source file or public type; the fix lands in the existing Core command service and manifest store, and the focused tests join the services they pin. The WinUI host service and its interface keep their current signature because the management window is not built in this card.

## Call paths

```calls edit workflow details
  EditWorkflowDetailsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:212
~   EditDetailsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:492
      TryResolveOwnedTarget() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:733
      Load() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:45
      Rename() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs:50
~     Save() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:25
```
note: the manifest is resolved and loaded before the rename engine runs, so a locked, malformed or missing manifest is refused with its own error code and the notes and completion stay unapplied.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:589-599 hl=590
                    case Enum_WorkflowScreenshotWorkflowCompletion.Completed:
                        manifest.WorkflowCompletedAtUtc ??= now;
                        break;
                    case Enum_WorkflowScreenshotWorkflowCompletion.InProgress:
                        manifest.WorkflowCompletedAtUtc = null;
                        manifest.EndedAtUtc = null;
                        break;
                    case Enum_WorkflowScreenshotWorkflowCompletion.Incomplete:
                        manifest.WorkflowCompletedAtUtc = null;
                        manifest.EndedAtUtc ??= now;
                        break;
```
pin 590 `manifest.WorkflowCompletedAtUtc ??= now;`: the Completed case records only the completion date today; it gains `manifest.EndedAtUtc ??= now;` so Completed records both dates and keeps any value already recorded.

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotManifestStore.cs:40-42 hl=42
        var tempPath = filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, filePath, overwrite: true);
```
pin 42 `File.Move(tempPath, filePath, overwrite: true);`: a failed replace leaves the temporary file beside the manifest; Save gains a cleanup that deletes `tempPath` on failure before rethrowing.

## States

```states workflow completion dates
InProgress: No end date and no completion date; the status reads In progress. (start)
Completed: Workflow completed with an end date and a completion date, each recorded when first missing.
Incomplete: Workflow incomplete with an end date and no completion date.
InProgress -> Completed: save Completed, recording missing dates from the clock
Completed -> Incomplete: save Incomplete, keeping the recorded end date and clearing completion
Incomplete -> Completed: save Completed, keeping the recorded end date and recording completion
Completed -> InProgress: save InProgress, clearing both dates
Incomplete -> InProgress: save InProgress, clearing both dates
InProgress -> Incomplete: save Incomplete, recording the end date and clearing completion
grid:
InProgress | Completed | Incomplete
.          | .         | .
.          | .         | .
```
note: saving the same status again keeps every already recorded date, and a save with no completion status leaves the status and both dates untouched.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS - the edit, the date transition rules, the manifest preflight and the temporary-file cleanup stay in the platform-neutral Core services; the WinUI host service only forwards the existing call and no WinUI type enters Core. |
| II. Naming and Namespace Discipline | PASS - no new type or file; the edited members are `Service_WorkflowScreenshotWorkflowCommands.EditDetailsAsync` and `Service_WorkflowScreenshotManifestStore.Save`; namespaces are file-scoped and match the folder; the added tests join the classes named after the services they pin. |
| III. WinUI 3 View Purity | PASS - no XAML, view model or code-behind changes; the `10-details` Edit details dialog belongs to the management UI card and this card records only its Core integration contract. |
| IV. Offline, Local-Only and Privacy Safe | PASS - local filesystem only; the edit writes only the manifest's notes, completion and dates (and the rename engine's own name references); captured, annotated, video, review, annotation, controls and activity bytes stay untouched and tests use synthetic fixtures under an owned temporary root. |
| V. Test-Backed Behaviour | PASS - focused xUnit with FluentAssertions covers every completion transition with the injected clock, notes clearing, screenshot and video evidence hashes, locked manifests with retry, duplicate target refusal and combined rename refusal, all under an owned temporary root. |
| VI. Small, Complete, Documented Surfaces | PASS - public method signatures, error codes and the manifest schema version are unchanged; no package is added; the narrative `Workflow_Screenshots_Spec.md` Edit details bullet is updated and the `10-details` contract identifiers are kept exactly. |
| VII. Build and Platform Constraints | PASS - .NET 10, Windows App SDK 2.7.0, x64; no new warning; verification stays local through `eng/verify-ci.ps1`. |

MTM-CONSTITUTION: PASS
