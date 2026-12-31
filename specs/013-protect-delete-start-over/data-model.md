# Data Model: Protect Delete and Start Over

## Model_WorkflowScreenshotDestructiveRequest (new)

The confirmed identity of one destructive target, built by the dialog that showed it and enforced again in Core.

| Field | Type | Rule |
| --- | --- | --- |
| `Action` | string | `Delete` or `StartOver`, matched case-insensitively; anything else returns `ConfirmationMismatch`. Named constants on the record: `DeleteAction` and `StartOverAction`. |
| `WorkflowName` | string | The exact workflow name the operator saw. Normalized with `Helper_WorkflowScreenshotName.TryNormalize`; must equal the folder name resolved under the lock, compared case-insensitively, or the result is `ConfirmationMismatch`. |
| `ExpectedFolderPath` | string | The exact full folder path the operator saw. Compared as `Path.GetFullPath` with trailing separators trimmed, `OrdinalIgnoreCase`, against the folder resolved now; a mismatch returns `ConfirmationMismatch`. |
| `Confirmed` | bool | Defaults to false. A null request or `Confirmed = false` returns `ConfirmationRequired` with nothing changed. |

A Start Over request is only needed when the workflow folder already exists; starting over a name with no folder starts a new take without staging or a confirmation.

## Model_WorkflowScreenshotDeletionJournal (new)

Durable record written to `<outputRoot>/.mtm-delete.journal.json` before the first filesystem change. Schema version 1.

| Field | Type | Rule |
| --- | --- | --- |
| `SchemaVersion` | int | Must equal 1. |
| `OperationId` | string | GUID `N`; also names the holding child `<outputRoot>/.mtm-staging/<operationId>`. |
| `Action` | string | `Delete` or `StartOver`. |
| `WorkflowName` | string | Normalized workflow folder name. |
| `OriginalFolderPath` | string | Full path the workflow folder occupied. Recovery requires it to be a direct child of the journal's own output root. |
| `HoldingPath` | string | Full path of the held copy; recovery requires it to sit inside `<outputRoot>/.mtm-staging`. |
| `Phase` | string | `Planned`, `Held` or `ReplacementPrepared`. Constants `PlannedPhase`, `HeldPhase`, `ReplacementPreparedPhase`. |
| `ReplacementPrepared` | bool | False until Start Over has written and validated the new take at the workflow folder. |
| `CreatedAtUtc` | DateTimeOffset | The time provider's UTC now at journal write. |

## Model_WorkflowScreenshotDeletionStage (new)

In-memory handle returned by `Stage` and passed back to `CommitReplacement` and `Restore`.

| Field | Type | Rule |
| --- | --- | --- |
| `OutputRoot` | string | Full resolved output root. |
| `WorkflowName` | string | Normalized workflow name. |
| `OperationId` | string | Journal operation id. |
| `OriginalFolderPath` | string | Full path the previous take came from and returns to. |
| `HoldingPath` | string | Full path of the held copy. |
| `JournalPath` | string | Full path of the journal file. |

## Model_WorkflowScreenshotDeletionResult (new)

Outcome of one primitive call, mapped by the command layer and the session services into their own result types.

| Field | Type | Rule |
| --- | --- | --- |
| `Success` | bool | True when the call completed its step. |
| `ErrorCode` | string | Empty on success; otherwise one of the error codes below. |
| `ErrorMessage` | string | Empty on success; otherwise a readable reason. |
| `CleanupNotice` | string | Empty unless removing the held copy failed; names the failure plainly. |
| `LeftoverPath` | string | Empty unless held data remains on disk; then the held copy's path. |
| `Stage` | `Model_WorkflowScreenshotDeletionStage?` | Set by `Stage` on success only. |

Factories: `Ok(stage?)`, `Failed(errorCode, errorMessage)`, `Cleanup(notice, leftoverPath)` and combinations for the commit path.

## Extended result models

| Model | New fields | Rule |
| --- | --- | --- |
| `Model_WorkflowScreenshotManagementResult` | `CleanupNotice`, `LeftoverPath` (init, default empty) | Set on a failed delete when cleanup failed and the original was restored, and on `DeleteRecoveryRequired`. |
| `Model_WorkflowScreenshotSessionStartResult` | `ErrorCode`, `CleanupNotice`, `LeftoverPath` (init, default empty) | `ErrorCode` carries `ConfirmationRequired`, `ConfirmationMismatch`, `TargetMissing`, `DeleteFailed`, `DeleteRecoveryRequired` or `CleanupFailed`; on a ready Start Over whose held copy could not be removed the start succeeds with `CleanupNotice` and `LeftoverPath` set. |
| `Model_WorkflowScreenshotVideoArmResult` | `ErrorCode`, `CleanupNotice`, `LeftoverPath` (init, default empty) | Same meaning as the session start result for a video take. |

Existing factories keep their signatures; the new fields default to empty strings.

## Phases and recovery

| Phase | Meaning on disk | Recovery when the journal is found |
| --- | --- | --- |
| `Planned` | Journal written; nothing moved or the move did not complete. | If the original folder exists and the holding path does not, delete the journal. If holding exists and the original does not, move holding back, then delete the journal. |
| `Held` | Previous take is in holding; the workflow folder is absent. | Move holding back to the original folder and delete the journal (prepare and commit never completed). |
| `ReplacementPrepared` | New take is at the workflow folder and the previous take is still held. | Remove the held copy, remove the holding root when empty, delete the journal. |

Recovery is driven by both the phase and the filesystem so a crash between a move and a journal update still resolves. When neither the original nor the holding folder exists, the journal is stale and is deleted without touching anything else. A journal whose schema version, workflow name, original folder or holding path is not valid for its output root returns `DeleteRecoveryRequired` and is kept. A second recovery pass finds no journal and changes nothing.

## Operation phases

- **Delete**: `Planned` journal → move to holding (`Held`) → remove the held copy → delete the journal. A failed move deletes the journal and returns `DeleteFailed`. A failed removal moves the held copy back and returns `CleanupFailed`; a failed restore keeps the journal and returns `DeleteRecoveryRequired`.
- **Start Over**: `Planned` journal → move to holding (`Held`) → create folders, manifest, controls file and activity log → `ReplacementPrepared` journal → remove the held copy → delete the journal. A preparation failure removes the partial replacement, moves the held copy back, deletes the journal and returns the preparation failure. A failed removal after a ready replacement keeps the new take visible and returns success with `CleanupNotice` and `LeftoverPath`.

## Dialog field mapping

Both dialogs build the same `Model_WorkflowScreenshotDestructiveRequest`; this card implements the Start Over dialog in the initialize window and records the Delete dialog for the management UI card.

| Dialog | Action | Name shown | Path shown | Confirmed on | Failure display |
| --- | --- | --- | --- | --- | --- |
| Delete workflow (management window, `11-delete`, documented contract) | `Delete` | Exact workflow name | Wrapped absolute destination folder | `Delete workflow` button | Returns to the intact selection with an InfoBar |
| Start Over (initialize window, `12-overwrite`, built here) | `StartOver` | Exact workflow name | Wrapped absolute folder path | `Delete and start over` button | The window's existing name error message |

Both dialogs default to `Cancel`, keep Escape on Cancel, and resolve the name and folder once before opening.

## Error codes

| Code | When |
| --- | --- |
| `InvalidOutputRoot` | Repository root or output folder cannot be resolved. |
| `InvalidName` | Workflow name fails `Helper_WorkflowScreenshotName.TryNormalize`. |
| `ConfirmationRequired` | No request, or `Confirmed = false`. |
| `ConfirmationMismatch` | Expected name, folder path or action does not match the target resolved under the lock, including a changed output folder setting. |
| `TargetMissing` | The workflow folder disappeared between opening the dialog and confirming; nothing changed. |
| `SessionActive` | Live session state reports a capture or recording session, before or after the writer lock. |
| `Busy` | Output-root writer lock is held by another operation. |
| `UnownedTarget` | Path escapes the output root, is not a direct child, contains a linked path, has no manifest or has a foreign manifest. |
| `DeleteFailed` | The move to the holding location failed; nothing moved and the journal was cleared. |
| `CleanupFailed` | The held copy could not be removed; delete restored the original workflow, or Start Over kept the ready new take and reports the leftover location. |
| `DeleteRecoveryRequired` | Restore or recovery could not finish; the journal was kept and the leftover location is reported. |
