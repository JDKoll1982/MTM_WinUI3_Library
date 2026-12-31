# Data Model: Edit Details and Completion Timestamps

This feature introduces no new stored entity and no new public type. It reshapes the fields an edit may write on the existing workflow manifest and pins the existing Edit details draft as the `10-details` integration contract for the management UI card.

## Model_WorkflowScreenshotManifest (existing, reshaped edit surface)

The manifest JSON file inside the workflow folder. The details edit reads it, changes only the fields below, and saves it through `Service_WorkflowScreenshotManifestStore`. The schema version stays 2; a version 1 manifest still upgrades on write as before.

| Field | JSON name | Type | Rule for this edit |
| --- | --- | --- | --- |
| Notes | `notes` | string, optional | Trimmed when the supplied text has content. Set to null when the supplied value is missing, empty or whitespace only (spaces and line breaks count as empty). Null omits the property under the shared serializer. |
| Completion | `completion` | `InProgress`, `Completed`, `Incomplete` | Written only when a completion status is supplied. Stored as the exact strings `"InProgress"`, `"Completed"` and `"Incomplete"`. A null value leaves the current status untouched. |
| End date | `endedAtUtc` | DateTimeOffset, optional | Written only by a supplied completion status: cleared for In progress, kept when already recorded or set from the injected clock when missing for Completed and Incomplete. |
| Completion date | `workflowCompletedAtUtc` | DateTimeOffset, optional | Written only by a supplied completion status: cleared for In progress and Incomplete, kept when already recorded or set from the injected clock when missing for Completed. |
| Workflow name | `workflowName` | string | Not written by the metadata edit. A changed display name follows the transactional rename engine, which rewrites the manifest name, file names and structured references as it already does. |
| Capture mode | `captureMode` | `"screenshots"` or `"video"` | Read-only through the details edit. No input changes it; a video workflow keeps `"video"`. |
| Video details | `video` | object, optional | Untouched. A video workflow keeps its file name, start and end UTC, width, height, frame rate and duration. |
| Steps | `steps` | array | Untouched. The step list, numbers, names and timestamps stay as they were. |

Fields read but not edited: `schemaVersion`, `appName`, `startedAtUtc`, `repoRoot`, `outputFolderRelativePath`, `activityFileName`.

Validation on save is unchanged: `Service_WorkflowScreenshotManifestStore.Validate` still refuses a video manifest with steps, a screenshot manifest with video metadata, and invalid video metadata. Schema versions below 1 or above 2 are refused.

## Completion transitions and recorded dates

Every date value comes from the command service's injected UTC time source. The table is the complete rule for a supplied completion status; each row also covers saving the same status again, because missing values are only filled and recorded values are kept.

| Status supplied | `endedAtUtc` | `workflowCompletedAtUtc` | `completion` |
| --- | --- | --- | --- |
| In progress | Cleared | Cleared | `"InProgress"` |
| Completed | Set from the clock when missing, otherwise kept | Set from the clock when missing, otherwise kept | `"Completed"` |
| Incomplete | Set from the clock when missing, otherwise kept | Cleared | `"Incomplete"` |
| None supplied | Unchanged | Unchanged | Unchanged |

Edge outcomes taken directly from the requirements: a Completed workflow with an earlier end date keeps that end date and records the completion date; an Incomplete workflow with an end date keeps it and clears the completion date; a notes-only save leaves the status and both dates exactly as they were; a workflow already Completed with both dates keeps both when saved as Completed again.

## Capture mode and read-only fields

The edit has no capture-mode input. The mode is shown as static text in the dialog, `Mode Screenshots · Read-only`, and the manifest store never rewrites `captureMode`, `video` or `steps` on this path. The captured evidence stays untouched: raw and annotated images, the video file, the review file, the annotation file, the controls file and the activity log must keep their exact bytes. Automated tests compare the SHA-256 hash inventory of the workflow folder, excluding the manifest, before and after.

## Model_WorkflowScreenshotManagementResult (existing)

The edit returns the existing result with `Success`, `ErrorCode`, `ErrorMessage` and `WorkflowName`. The error codes a details edit can return, keeping the exact identifiers:

| Error code | When |
| --- | --- |
| `InvalidOutputRoot` | The repository root or output path cannot be resolved. |
| `InvalidName` | The workflow name or the requested new name cannot be normalized. |
| `SessionActive` | A capture or recording session is active, checked before and under the output-root writer lock. |
| `Busy` | Another management action holds the output-root writer lock. |
| `UnownedTarget` | The workflow folder is missing, is a file, is not a direct child of the output root, or contains a linked path. |
| `ManifestUnreadable` | The manifest cannot be read (locked, access denied) or its text is not valid JSON. Checked before any rename. |
| `ManifestMissing` | A legacy folder has no manifest. Checked before any rename. |
| `TargetExists` | The requested display name belongs to another workflow, exactly or differing only by letter case. |
| `RenameInvalidMap` | The rename engine rejects the name map (escaping destination, linked path, unreadable rename metadata). |
| `RenameFailed` | The rename engine failed and rolled back; for example a locked file. Nothing is applied. |
| `RenameRecoveryRequired` | The rename failed and its automatic rollback could not finish; the journal is kept for recovery. |
| `SaveFailed` | The manifest can be read but cannot be replaced, or the save otherwise fails. The folder stays identical and no temporary file is left. |

`SameName` belongs to the standalone rename command; the details edit treats a display name identical to the current name as no rename and saves the other fields.

## Edit details draft (existing UI concept, not stored)

The values the operator typed in the Edit details dialog owned by the management UI card (card C08). The Core contract the dialog calls is the existing `IService_WorkflowScreenshotService.EditWorkflowDetailsAsync(string workflowName, string? newName, string? notes, Enum_WorkflowScreenshotWorkflowCompletion? completion)`; no signature changes in this card.

| Field | Rule |
| --- | --- |
| Display name | Optional new name for the workflow. Empty or unchanged keeps the current name; case-only changes are allowed; a duplicate target is refused with `TargetExists`. |
| Notes | Optional multiline text. Blank or whitespace clears the notes. |
| Completion status | In progress, Completed or Incomplete; the dialog offers the status only and the service applies the date rules above. |
| Capture mode | Read-only text; never an input. |

Dialog copy for the `10-details` view, kept exactly: title `Edit workflow details`; labels `Display name`, `Notes`, `Completion status`; read-only mode text `Mode Screenshots · Read-only`; buttons `Cancel` and `Save changes`. After any refusal the dialog keeps the operator's draft so the same values can be saved again, shows the error inline, and disables Save while the operation runs. At the service level the same behaviour is proven by repeating identical values after the cause is removed.

## Files the edit never changes

- Workflow folder and manifest file name: unchanged unless the display name changes, in which case the transactional rename engine moves and rewrites them as it already does.
- Raw images, annotated images, video file, review file, annotation file, controls file, activity log: byte-identical.
- A temporary manifest file beside the manifest: never left behind after a failed save.
