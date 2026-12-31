# Implementation Plan: Edit and renumber screenshot steps

## Summary

Step editing for screenshot workflows becomes a journaled Core transaction owned by a new platform-neutral service, `Service_WorkflowScreenshotWorkflowStepEditor`. The shared command layer keeps its guards, active-session check and per-output-root writer lock, adds `ListStepsAsync` and `EditStepsAsync`, and lets a pending step edit journal be recovered by the next step edit or rename. The engine lists steps from the manifest, validates the request and the renumber map, writes a durable journal, stages every affected raw and annotated file through a unique temporary name in its own folder, writes final names, rewrites only the structured manifest, review and annotation fields, validates the staged inventory and bytes, then removes the journal as the commit point and cleans up deleted-step temporary files. Any failure before commit rolls back and returns `StepEditFailed`; an interrupted operation is recovered idempotently. The WinUI service delegates to the command layer and exposes the step list; the `05-steps` and `14-delete-step` dialogs are recorded as a contract for the management UI card because no step editor window exists yet.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Models/
    Model_WorkflowScreenshotStepEditJournal.cs          # new: list row and result, step edit journal, entry and rewrite models
    Model_WorkflowScreenshotWorkflowManagement.cs       # changed: request gains Confirmed and operation constants
  Services/
    Service_WorkflowScreenshotWorkflowStepEditor.cs     # new: list, map preflight, journal, staged moves, rewrites, validation, rollback, recovery
    Service_WorkflowScreenshotWorkflowCommands.cs       # changed: ListStepsAsync, EditStepsAsync, pending step edit recovery
MTM_WinUI3_Library.Workflow_Screenshots/
  Services/
    IService_WorkflowScreenshotService.cs               # changed: ListWorkflowStepsAsync added
    Service_WorkflowScreenshots.cs                      # changed: EditWorkflowStepsAsync delegates; ListWorkflowStepsAsync added
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotWorkflowCommandsTests.cs  # changed: C03 listing, rename, move, delete, padding, custom output, hash, rollback and recovery tests
Workflow_Screenshots_Spec.md                            # changed: Edit steps bullet records the confirmed journaled transaction
specs/012-edit-screenshot-steps/
  spec.md research.md data-model.md plan.md tasks.md mtm-verification.md mtm-mcp.json
```

**Structure Decision**: one new Core service and one new model file; the command layer keeps every existing guard and the writer lock, and the WinUI service only delegates. No WinUI window is built in this card; the `05-steps` and `14-delete-step` contracts are recorded in the feature report.

## Call paths

```calls edit steps through the shared command layer
  EditWorkflowStepsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:222
    EditStepsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs
      TryResolveOwnedTarget() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:457
      Edit() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       Service_WorkflowScreenshotWorkflowStepEditor **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       TryBuildPlan() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       WriteJournal() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       StageMoves() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       RewriteMetadata() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       ValidateStaged() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
+       Commit() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
```
note: the guards, session check and output-root lock stay in EditStepsAsync; every move goes to a unique temporary name first, then to its final name, so swaps cannot collide.

```calls list steps through the shared command layer
  ListWorkflows() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:163
    ListStepsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs
      ValidateReadOperationAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs:386
      List() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
```
note: listing is read-only, reuses the owned-target validation, and returns the manifest rows in manifest order.

```calls roll back or recover an interrupted edit
  EditStepsAsync() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs
    Recover() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
      Rollback() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
    Edit() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
      Recover() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowStepEditor.cs
```
note: journal removal is the commit point; RenameAsync also calls the same Recover under its existing lock before resolving the workflow folder.

## Code pins

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotWorkflowManagement.cs:79-82 hl=82
public sealed record Model_WorkflowScreenshotStepEditRequest(
    int StepIndex,
    string Operation,
    string? NewStepName = null);
```
pin 82 `string? NewStepName = null);`: the request carries index, operation and optional name; the confirmed flag is added after this parameter so existing callers keep compiling.

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotName.cs:137-143 hl=142
    public static string GetStepFileName(string workflowName, int stepNumber, int padding = 3)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowName);
        ArgumentOutOfRangeException.ThrowIfLessThan(stepNumber, 1);
        padding = Math.Clamp(padding, 1, 6);
        return $"{workflowName}-{stepNumber.ToString($"D{padding}", CultureInfo.InvariantCulture)}.png";
    }
```
pin 142 `$"D{padding}"`: renumbering reuses this formatter so the padding width derived from the existing names produces the contiguous names.

```csharp MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs:717-728 hl=722
    {
        var temp = FindFileExact(stagingDirectory, entry.Temp);
        var from = FindFileExact(stagingDirectory, entry.From);
        var to = FindFileExact(stagingDirectory, entry.To);

        if (temp is not null)
        {
            if (from is not null)
            {
                throw new IOException($"Both the original and the temporary file exist for \"{entry.From}\".");
            }

```
pin 722 `if (temp is not null)`: this per-entry undo assumes no name cycles; the step editor returns every final file to its temporary name before restoring originals.

```csharp MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshots.cs:222-225 hl=222
    public async Task<Model_WorkflowScreenshotManagementResult> EditWorkflowStepsAsync(
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request)
    {
```
pin 222 `EditWorkflowStepsAsync(`: the current stub checks video mode then returns NotAvailable; the implementation replaces the body with a command-layer delegation.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the step edit engine, journal, staged moves, rewrites, validation, rollback and recovery live in the platform-neutral Core service; the WinUI service only delegates through the existing command layer and no WinUI type enters Core. |
| II. Naming and Namespace Discipline | PASS — `Model_WorkflowScreenshotStepEditJournal`, `Model_WorkflowScreenshotStepListResult`, `Service_WorkflowScreenshotWorkflowStepEditor` follow the repository prefixes; file-scoped namespaces match folders; async entry points end in `Async`; the test class is named after the type it pins. |
| III. WinUI 3 View Purity | PASS — no view or XAML change in this card; the `05-steps` and `14-delete-step` contracts are recorded for the management UI card. |
| IV. Offline, Local-Only and Privacy Safe | PASS — local file system only; raw and annotated image bytes are moved and hash-checked, never rewritten; ordinary user text and custom outputs are preserved. |
| V. Test-Backed Behaviour | PASS — focused xUnit + FluentAssertions tests cover listing, name editing, moves, deletions, padding, custom outputs, duplicate hashes, locked-file rollback and boundary-injected failures. |
| VI. Small, Complete, Documented Surfaces | PASS — additive public surface (list result, journal model, request confirmation flag, two command methods and one service method); the journal is schema-versioned; the existing result shape and error codes are kept; spec, research, data model and report are updated. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, no new package, zero new warnings. |

MTM-CONSTITUTION: PASS
