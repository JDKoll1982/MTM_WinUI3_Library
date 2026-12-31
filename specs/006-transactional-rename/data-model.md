# Data model: Transactional workflow rename

## New entities

### Model_WorkflowScreenshotRenameJournal

The durable record of one pending rename, stored as `.mtm-rename.journal.json` in the resolved output root.

| Field | Type | Rule |
| --- | --- | --- |
| `schemaVersion` | integer | Current schema version is 1; an unknown version refuses recovery with `RenameRecoveryRequired` and keeps the file. |
| `operationId` | string | 32-character lowercase hexadecimal identifier, unique per operation; also seeds every temporary name. |
| `oldName` | string | Normalized workflow name before the rename. |
| `newName` | string | Normalized workflow name after the rename. |
| `stagingName` | string | Unique sibling folder name in the output root: `.mtm-rename-<operationId>`. |
| `createdAtUtc` | date-time | Recording time from the injected time provider. |
| `entries` | array of `Model_WorkflowScreenshotRenameEntry` | Every file whose name embeds the workflow name, in processing order. |
| `rewrites` | array of `Model_WorkflowScreenshotRenameRewrite` | Every metadata file whose structured fields change, with its original and new text. |

### Model_WorkflowScreenshotRenameEntry

| Field | Type | Rule |
| --- | --- | --- |
| `from` | string | Original path relative to the workflow folder, `/` separators. |
| `to` | string | New path relative to the workflow folder, `/` separators. |
| `temp` | string | Unique temporary path in the same folder as `to`: `.<operationId>.<index>.tmp`. |
| `role` | string | One of `manifest`, `activity`, `controls`, `review`, `annotation`, `video`, `raw`, `rendered`. |

### Model_WorkflowScreenshotRenameRewrite

| Field | Type | Rule |
| --- | --- | --- |
| `from` | string | Original path relative to the workflow folder. |
| `to` | string | New path relative to the workflow folder. |
| `role` | string | One of `manifest`, `activity`, `review`, `annotation`. |
| `originalContent` | string | Exact original file text, used to restore the file during rollback. |
| `newContent` | string | Text written during the rewrite; differs from `originalContent`. |

## Derived operation state

The journal stores intent only. Recovery derives the state from the file system and the journal, which is what makes a second recovery pass safe.

| Where the folder is | Meaning | Recovery action |
| --- | --- | --- |
| Original name, no staging, no new name | Journal written, nothing staged yet | Remove the journal. |
| Staging folder exists | Folder staged; files may be moved or rewritten in part | Undo file moves through the recorded temporary names, restore original metadata text, move staging back to the original name, remove the journal. |
| New name exists, no staging, no original name | Commit move done, journal not yet removed | Move the new-name folder to the staging name, then undo as above. |
| Original and new name both exist, or neither exists and staging is missing | Cannot reconcile safely | Keep the journal and return `RenameRecoveryRequired`. |
| No journal | Nothing pending (either never started, already rolled back or committed) | Report nothing to recover. |

## Existing entities (unchanged shape)

- **Manifest** (`{name}.json`): only `workflowName`, `activityFileName` when it carries the old name, `steps[].fileName` and `video.fileName` when the file name embeds the old name are updated.
- **Activity log** (`{name}.activity.json`): only `workflowName`.
- **Review sidecar** (`{name}.review.json`): only `workflowName`, and `frames[].source` / `frames[].output` when the file name embeds the old name; `sourceSha256` and every editorial field stay as written.
- **Annotation spec** (`{name}.annotations.json`): only `workflow` when it equals the old name, and `images[].source` / `images[].output` when the file name embeds the old name.
- **Controls file** (`{name}.controls.json`): file name only; no structured field embeds the workflow name.
- **Raw images, rendered images, video**: file names only; bytes are hashed before staging and compared after rewriting.

## Embedded-name rule

A file name embeds the workflow name only when it equals the old name or begins with the old name followed by `-` or `.`. A file name that merely shares the prefix is left alone (for workflow `Old Flow`, the file `Old Flowery-001.png` is not renamed). Directory parts of a custom path are preserved; the rule is applied to the file-name component only.

## Validation rules

- Name rules: `Helper_WorkflowScreenshotName.TryNormalize` for both names; equal names (ordinal) refuse with `SameName`.
- Destination: inside the output root, not the source folder itself unless only letter case differs, no direct child of the output root matches the new name case-insensitively, and no file or folder exists at the destination.
- Source tree: no reparse point in the source folder or its subfolders; every mapped destination unique case-insensitively inside its folder.
- Staged inventory: the set of files equals the mapped inventory, no temporary names remain, non-rewritten files hash identically to the original, rewritten files equal their new text.
- References: every reference changed by the rewrite resolves to an existing file in the staged folder whenever the original target existed.

## Result codes

| Code | When |
| --- | --- |
| `InvalidName` | Either name fails normalisation. |
| `SameName` | New name equals the current name exactly. |
| `SessionActive` | A capture or recording session is active before or after taking the lock. |
| `Busy` | Another writer holds the output-root lock. |
| `UnownedTarget` | Source folder is missing, linked, escaping or has no matching manifest. |
| `TargetExists` | Destination collides case-insensitively with another folder or file. |
| `RenameInvalidMap` | Preflight found a linked path, a duplicate destination or unreadable metadata before anything moved. |
| `RenameFailed` | A failure before commit was rolled back, or the operation was interrupted and awaits recovery. |
| `RenameRecoveryRequired` | Rollback or recovery could not finish; the journal is kept. |
