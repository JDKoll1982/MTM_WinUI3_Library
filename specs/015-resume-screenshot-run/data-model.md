# Data Model: Resume a Screenshot Run

This feature introduces no new stored entity and no new public type. It reuses the workflow manifest, the workflow step, the activity log and the controls file as they exist, adds a resume read path that accepts both stored schema versions, and reuses the existing session-start result record for the outcome of a resume.

## Model_WorkflowScreenshotManifest (existing, reshaped by resume)

The manifest JSON file inside the workflow folder. Resume reads it under the output-root writer lock, validates the saved run, changes only the fields below, and saves it through `Service_WorkflowScreenshotManifestStore` (which writes atomically and upgrades a version 1 manifest to the current schema version).

| Field | JSON name | Type | Rule for a resume |
| --- | --- | --- | --- |
| Completion | `completion` | `InProgress`, `Completed`, `Incomplete` | Set to `"InProgress"` for a completed and an incomplete run alike. |
| End date | `endedAtUtc` | DateTimeOffset, optional | Cleared to empty. |
| Completion date | `workflowCompletedAtUtc` | DateTimeOffset, optional | Cleared to empty. |
| Steps | `steps` | array | Kept exactly; new steps are appended after the saved ones. |
| Started date | `startedAtUtc` | DateTimeOffset | Kept; resume does not restart the workflow's clock. |
| Capture mode | `captureMode` | `"screenshots"` or `"video"` | A `"video"` manifest is refused as `VideoResumeUnsupported` and the file is never rewritten. |
| Schema version | `schemaVersion` | 1 (legacy) or 2 (current) | Read at 1 or 2; written at 2. A version above 2 or below 1 is refused as unreadable. |
| Notes | `notes` | string, optional | Kept unchanged. |
| Workflow name, app name, repository root, output folder, activity file name | `workflowName`, `appName`, `repoRoot`, `outputFolderRelativePath`, `activityFileName` | string | Kept unchanged. The manifest's `workflowName` must equal the folder name; a mismatch is refused as an unowned target. |

Validation on save is unchanged: `Service_WorkflowScreenshotManifestStore.Validate` still refuses a video manifest with steps, a screenshot manifest with video metadata and invalid video metadata.

## Resume validation of the saved run

Checked read-only before any write. A failure writes nothing and leaves the explicit Edit steps action as the repair.

| Check | Passes when | Refusal code |
| --- | --- | --- |
| Manifest exists | The workflow folder holds its own manifest file. | `ManifestMissing` |
| Manifest readable | The manifest text is valid JSON at schema version 1 or 2 and passes the store's validation. | `ManifestUnreadable` |
| Screenshot workflow | `captureMode` is `"screenshots"`. | `VideoResumeUnsupported` |
| Contiguous steps | The saved steps are numbered 1 to N in list order with no gap, and N equals the saved step count. | `ResumeDamaged` |
| Raw files present | Every saved step's `fileName` exists directly in `raw/`. | `ResumeDamaged` |
| No unknown raw files | Every `.png` directly in `raw/` is listed by a saved step. Subfolders such as `raw/unmatched` are not examined, and annotated images stay optional per step. | `ResumeDamaged` |
| Next file name free | The file name for step N+1 does not already exist in `raw/` or in `annotated/`. | `ResumeConflict` |

The checks run in the order of the table, so a raw image sitting at the next step's file name reports `ResumeConflict` rather than an unlisted raw image: the operator frees the name, and any other unlisted raw image is reported as damage.

## Model_WorkflowScreenshotStep (existing)

One saved screenshot entry. Resume keeps every saved step untouched and continues numbering after the last one.

| Field | JSON name | Type | Rule for a resume |
| --- | --- | --- | --- |
| Step number | `stepNumber` | int | Saved steps stay as they are and form the sequence 1 to N. The first capture after a resume takes N+1. |
| File name | `fileName` | string | Unchanged for saved steps. Its digit width is what the next step's file name uses, so a later padding setting does not change the folder's naming shape. |
| Capture time, trigger, step name, window title | `capturedAtUtc`, `trigger`, `stepName`, `windowTitle` | mixed | Unchanged for every saved step. |

## Model_WorkflowScreenshotActivityLog (existing, version-aware read)

The chronological interaction file beside the manifest. Resume reads it through a version-aware path: schema version 1 and 2 are accepted, legacy entries are preserved in order, and the log is rewritten at the current version 2. A missing log starts a fresh current-version log.

| Field | JSON name | Type | Rule for a resume |
| --- | --- | --- | --- |
| Schema version | `schemaVersion` | 1 (legacy) or 2 (current) | A legacy version 1 log is accepted and rewritten at version 2 with its entries intact. A version above 2 or below 1 is refused as `ResumeFailed`. |
| Completion | `completion` | `InProgress`, `Completed`, `Incomplete` | Set to `"InProgress"` in step with the manifest. |
| End date | `endedAtUtc` | DateTimeOffset, optional | Cleared to empty in step with the manifest. |
| Started date | `startedAtUtc` | DateTimeOffset | Kept as the workflow's first start, so a new event's elapsed time is measured from the same base as every earlier entry. |
| Events | `events` | array | Every earlier entry is kept exactly; one new entry is appended after the last. |

## Model_WorkflowScreenshotActivityEvent (existing)

The appended session marker is one app-category event of this type.

| Field | JSON name | Value |
| --- | --- | --- |
| Sequence | `sequence` | The last existing entry's sequence plus one; the global order continues without a repeat or a gap. |
| TimestampUtc | `timestampUtc` | The session clock at the moment of the resume. |
| ElapsedMs | `elapsedMs` | The resume time minus the log's started date, never below zero, matching the existing event rule. |
| Category | `category` | `App`, the same category the first session's marker uses. |
| Action | `action` | `sessionStarted` |

## Model_WorkflowScreenshotControlsFile (existing)

The companion file of deduplicated control descriptors referenced by short identifiers from the activity log.

| Rule | Behaviour |
| --- | --- |
| Existing identifiers | Every published identifier and its descriptor is kept; an existing control keeps its identifier when a new interaction references it. |
| New descriptors | Continue after the existing ones, through the existing `Service_WorkflowScreenshotControlRegistry`. |
| Schema version | Only the current version 2 exists for this file; an unsupported version is refused as `ResumeFailed`. |
| Missing file | A workflow with no controls file starts with an empty registry. |
| Writes | Resume does not rewrite the controls file; it is written again only when a later capture or session stop saves the activity snapshot. |

## Model_WorkflowScreenshotSessionStartResult (existing result, reused)

Resume returns the existing result record with `Success`, `Error`, `ErrorCode`, `Paths` and `WorkflowName`; the shared WinUI service maps it to the existing `Model_WorkflowScreenshotManagementResult` the management UI reads. Refusal codes, keeping the exact identifiers:

| Error code | When |
| --- | --- |
| `InvalidOutputRoot` | The repository root or output folder path cannot be resolved. |
| `InvalidName` | The workflow name cannot be normalized. |
| `SessionActive` | A capture or recording session is already running, checked before and under the writer lock. |
| `Busy` | Another operation or another process holds the output-root writer lock. |
| `UnownedTarget` | The workflow folder is not an owned workflow inside the output root, or its manifest names a different workflow. |
| `ManifestMissing` | An owned workflow folder has no manifest. |
| `ManifestUnreadable` | The manifest cannot be read or its text is not valid JSON at a supported schema version. |
| `VideoResumeUnsupported` | The workflow is a video workflow. |
| `ResumeDamaged` | The saved run fails the contiguity or raw-file checks; the explicit Edit steps action is the repair. |
| `ResumeConflict` | A file already sits at the file name the next step would take. |
| `ResumeFailed` | A read or write failed part-way through the resume; the folder is left as it was and the resume can be retried. |

## Capture session (existing)

`Service_WorkflowScreenshotSession` gains a `Resume` operation beside `Start`. Both open a session; `Start` creates a new workflow and `Resume` reopens an existing one. `Stop` closes either.

| Transition | Trigger | State after |
| --- | --- | --- |
| Inactive to active (new workflow) | `Start` | Active on a new workflow folder, first step number 1. |
| Inactive to active (existing workflow) | `Resume` | Active on the reopened workflow folder, next step number N+1, completion In progress. |
| Active to inactive | `Stop` | Inactive; the session writes its final end time and completion as it does today. |
| Active to active (second resume) | `Resume` | Refused as `SessionActive`; the running session is untouched. |
| Any to unchanged | A refused resume | Nothing is written and the session stays inactive. |

The output-root writer lock is held only for the resume's validate-and-write span and released when the resume returns, matching how `Start` behaves.

## Files the resume never changes

- Workflow folder and file names, including the manifest, activity log and controls file names.
- Raw images, annotated images, annotation file and review sidecar: byte-identical, proven by a SHA-256 inventory before and after.
- A temporary file beside the manifest or the activity log: never left behind after a failed resume.
