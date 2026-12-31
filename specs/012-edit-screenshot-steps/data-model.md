# Data Model: Edit and renumber screenshot steps

## Model_WorkflowScreenshotStepListRow (new)

Read row for one screenshot step.

| Field | Type | Rule |
| --- | --- | --- |
| `stepNumber` | int | Manifest step number as stored. |
| `fileName` | string | Manifest step file name. |
| `stepName` | string? | Stored step name or null. |
| `trigger` | `Enum_WorkflowScreenshotCaptureTrigger` | SessionStart, WorkflowStep, UiChange or Manual. |
| `capturedAtUtc` | DateTimeOffset | Capture timestamp. |

## Model_WorkflowScreenshotStepListResult (new)

Result of listing steps.

| Field | Type | Rule |
| --- | --- | --- |
| `success` | bool | True when the list was read. |
| `errorCode` | string | Empty on success; otherwise a management error code. |
| `errorMessage` | string | Empty on success; otherwise a readable reason. |
| `workflowName` | string? | Normalized workflow name on success. |
| `steps` | IReadOnlyList<Model_WorkflowScreenshotStepListRow> | Manifest order on success; empty otherwise. |

Factories: `Ok(string? workflowName, IReadOnlyList<Model_WorkflowScreenshotStepListRow> steps)` and `Fail(string errorCode, string errorMessage)`.

## Model_WorkflowScreenshotStepEditRequest (existing, extended)

| Field | Type | Rule |
| --- | --- | --- |
| `StepIndex` | int | Required. 0-based position in manifest order. Negative or `>= steps.Count` returns `StepIndexInvalid`. |
| `Operation` | string | Required, matched case-insensitively: `Rename`, `MoveUp`, `MoveDown`, `Delete`; anything else returns `StepOperationUnknown`. |
| `NewStepName` | string? | Optional; trimmed. Blank or whitespace clears `stepName` on `Rename`; ignored by other operations. |
| `Confirmed` | bool | New, defaults to false. `Delete` without it returns `ConfirmationRequired`. |

Named constants on the record: `RenameOperation`, `MoveUpOperation`, `MoveDownOperation`, `DeleteOperation`.

## Renumber map (plan-only, not persisted)

| Field | Rule |
| --- | --- |
| Old index | 0-based index in the original manifest step list; stable identity. |
| Old file name | `manifest.Steps[oldIndex].FileName`; must be a leaf name and unique case-insensitively. |
| New index | Position in the final order; 0-based. |
| New number | New index + 1. |
| New file name | `Helper_WorkflowScreenshotName.GetStepFileName(workflowName, newNumber, padding)`. |
| Padding | Most frequent digit count of existing manifest file names matching `<workflowName>-<digits>.png`, ties to the narrower width, clamped 1..6; default 3. |
| Deleted | Original steps absent from the final order. |

`Rename` produces no map change: every old index keeps its index, number, file name and order.

## Model_WorkflowScreenshotStepEditJournal (new)

Durable record written to `<outputRoot>/.mtm-step-edit.journal.json`. Schema version 1.

| Field | Type | Rule |
| --- | --- | --- |
| `schemaVersion` | int | Must equal 1. |
| `operationId` | string | GUID `N`; also prefixes every temporary name. |
| `workflowName` | string | Normalized workflow folder name under the output root. |
| `operation` | string | `Rename`, `MoveUp`, `MoveDown` or `Delete`. |
| `phase` | string | `Planned` before every entry sits at its temporary name; `Staged` once the staged moves completed. Recovery uses the phase to decide whether final names can still exist. |
| `createdAtUtc` | DateTimeOffset | Time provider's UTC now at journal write. |
| `entries` | List<Model_WorkflowScreenshotStepEditEntry> | File moves and removals. |
| `rewrites` | List<Model_WorkflowScreenshotStepEditRewrite> | Metadata files rewritten with original and new text. |

## Model_WorkflowScreenshotStepEditEntry (new)

| Field | Type | Rule |
| --- | --- | --- |
| `from` | string | Workflow-relative path (`raw/...` or `annotated/...`). |
| `to` | string | Final workflow-relative path; empty string means the file is removed (deleted step). |
| `temp` | string | Unique temporary path in the same folder: `<folder>/.mtm-step-<operationId>-<index>.tmp`. |
| `role` | `Enum_WorkflowScreenshotRenameRole` | `Raw` or `Rendered`. |

## Model_WorkflowScreenshotStepEditRewrite (new)

| Field | Type | Rule |
| --- | --- | --- |
| `path` | string | Workflow-relative metadata path: `<name>.json`, `<name>.review.json` or `<name>.annotations.json`. |
| `originalContent` | string | Exact original text for rollback. |
| `newContent` | string | Exact text written during the rewrite phase. |

## Metadata rewrite rules

- **Manifest**: `steps` becomes a JSON array in the final order. Each object keeps its fields and receives `stepNumber` and `fileName`; `Rename` sets `stepName` to the trimmed name or removes the property when blank. Other manifest fields are untouched.
- **Review sidecar**: for each frame whose `source` leaf equals an old step file name, a deleted step removes the frame, and a remaining step rewrites `source` to the new file name and rewrites `output` only when its leaf equals the old file name (prefix preserved). `sourceSha256`, decisions, visible state, instruction, alt text, privacy note, issue and blocking flag are untouched. Frames whose source matches no step are untouched.
- **Annotation spec**: for each image whose `source` leaf equals an old step file name, a deleted step removes the image entry, and a remaining step rewrites `source` to the new raw file name and `output` only when its leaf equals the old file name (prefix preserved). Custom outputs and all drawing content are untouched. Images whose source matches no step are untouched.

## Transaction states

- **Planned**: journal written, no file changed.
- **Staged**: every entry moved from `from` to `temp`.
- **Renamed**: non-deleted entries moved from `temp` to `to`; deleted entries remain at `temp`.
- **Rewritten**: metadata files carry `newContent`.
- **Validated**: inventory set, hashes, rewritten text, manifest shape and changed references match the plan.
- **Committed**: journal removed; deleted-step temporary files cleaned; orphan `.mtm-step-*.tmp` swept.
- **RolledBack**: rewrites restored to original text, `to` files returned to `temp`, every `temp` returned to `from`, journal removed.
- **RollbackFailed**: rollback could not finish; journal kept and `StepEditRecoveryRequired` returned.

Transitions: Planned → Staged → Renamed → Rewritten → Validated → Committed; any state before Committed → RolledBack on failure; Staged/Renamed/Rewritten/Validated → RollbackFailed when rollback throws; RollbackFailed → RolledBack by a later recovery pass. Recovery from a journal restores the rewrite text, then for a `Staged` journal moves every final name back to its temporary name, then moves every temporary name back to its original name and removes the journal. A `Planned` journal skips the final-name pass because no file reached a final name yet.

## Error codes

| Code | When |
| --- | --- |
| `InvalidOutputRoot` | Repository root or output folder cannot be resolved. |
| `InvalidName` | Workflow name fails `Helper_WorkflowScreenshotName.TryNormalize`. |
| `SessionActive` | Active capture or recording session before or after the writer lock. |
| `Busy` | Output-root writer lock is held. |
| `UnownedTarget` | Missing, escaping, linked or foreign-manifest workflow folder. |
| `ManifestMissing` | No manifest in the workflow folder. |
| `ManifestUnreadable` | Manifest cannot be read or parsed. |
| `VideoStepsUnsupported` | Manifest capture mode is video. |
| `StepIndexInvalid` | Step index is outside the manifest step list. |
| `StepBoundary` | Move up on the first row, move down on the last row, or move on a single step. |
| `StepOperationUnknown` | Operation is not one of the four names. |
| `ConfirmationRequired` | Delete without `Confirmed = true`. |
| `StepEditInvalidMap` | Linked path, invalid or duplicate step file name, missing original raw file, collision with an unrelated file, or unreadable review or annotation metadata. |
| `StepEditFailed` | Failure before commit, rolled back successfully. |
| `StepEditRecoveryRequired` | Rollback or journal recovery could not finish; journal kept. |
