# Research: Transactional workflow rename

## Decision: same-volume staged moves through unique temporary names

**Rationale**: A same-volume rename is a single directory-entry change per item and never rewrites bytes, which keeps raw images, rendered images and video immutable. Microsoft Learn documents that `File.Move` throws `IOException` when the destination exists with `overwrite: false` and "when copying the file across disk volumes", and `Directory.Move` fails when the destination exists. The workflow folder is therefore moved to a unique sibling staging name inside the output root, each mapped file is moved through its own unique temporary name inside the staged folder, and the staged folder is finally moved to the new workflow name. Case-only name changes use the same temporary-name route because Windows path checks cannot tell two casings of one path apart.

**Alternatives considered**: copy to a temporary folder and delete the source (doubles I/O, rewrites pixel bytes, can fail half way with two copies); `File.Replace` (needs an existing destination, creates a backup file, does not move a folder and is not defined across volumes); `File.Move(source, destination, overwrite: true)` (would overwrite an existing file instead of refusing the collision).

## Decision: durable journal as a hidden fixed file in the output root

**Rationale**: Rollback needs the original text of every metadata file the rename rewrites in place, because rewriting destroys the old reference names. The journal records the operation id, old and new names, the staging name, every planned file move with its old, temporary and new relative path, and the original and new text of each rewrite. It is written atomically and flushed before the first path changes. A fixed name (`.mtm-rename.journal.json`) plus the per-output-root writer lock means at most one pending operation exists; the file is not a folder, so the read-only workflow listing does not show it.

**Alternatives considered**: one journal per operation (recovery has to discover several); backup copies beside each file (leaves stray artifacts in the workflow folder); storing only hashes (cannot restore original content).

## Decision: recovery always rolls back to the original inventory and derives progress from the file system

**Rationale**: The journal records intent; the file system records progress. Recovery inspects the staging folder and the exact on-disk casing of each file to undo renames, restores original metadata text from the journal, moves the staged folder back to the original name and removes the journal. Every step checks before acting, so a second recovery pass is a no-op. An interruption after journal cleanup leaves the committed rename and nothing to recover.

**Alternatives considered**: roll forward on recovery (the interrupted result was never validated as an accepted outcome); per-step progress flags written into the journal (extra writes, and a crash between the flag write and the move still needs file-system inspection).

## Decision: structured reference edits through JSON node surgery

**Rationale**: The rename changes only structured name and path fields in the manifest, activity log, review sidecar and annotation spec. Editing a parsed JSON tree preserves every other property, including notes, step names, window titles, review instructions, visible states, alt text, privacy dispositions, captions, callouts and unknown future fields. An embedded file name is renamed only when it is the old workflow name followed by `-` or `.`, which leaves a file that merely starts with the same letters alone.

**Alternatives considered**: typed deserialize and reserialize (drops unknown properties and normalises formatting); whole-text replacement of the old name (corrupts user notes and visible text); the current prefix-only helper (renames `Old Flowery-001.png` by mistaking the prefix).

## Decision: failure injection through an internal boundary hook

**Rationale**: The Core assembly already grants `InternalsVisibleTo` to its test project. An internal hook on the rename engine is invoked before and after the journal write, folder staging, each file move, each rewrite, validation, commit and cleanup. An ordinary exception injected by the hook exercises rollback and returns `RenameFailed`; a distinct internal interruption exception exercises process death and skips rollback so recovery can be tested.

**Alternatives considered**: holding files open to force failures (cannot hit every boundary deterministically); a public injection surface (pollutes the library contract).

## Decision: two new result codes on the existing result shape

**Rationale**: The management result is a code plus message. `RenameRecoveryRequired` tells the dialog that a journal was kept because rollback could not finish and recovery must be retried; `RenameInvalidMap` tells it that preflight found a linked path, a duplicate destination or unreadable metadata before anything moved. Both reuse `Model_WorkflowScreenshotManagementResult` unchanged.

**Alternatives considered**: reusing `RenameFailed` for both (the UI cannot tell a retryable lock from an invalid map); throwing exceptions (breaks the existing result pattern and the command layer's contract).

## Decision: recovery entry point on the shared command layer

**Rationale**: `RecoverPendingRenameAsync` takes the same per-output-root writer lock, rechecks the active session and returns the restored workflow name, or a success with no name when nothing was pending. `RenameAsync` also runs recovery under the lock before it resolves the source folder, so a workflow left in staging is recovered before a new attempt.

**Alternatives considered**: recovering from the read-only listing (the listing must stay read-only); a background watcher (out of scope for this card).

## Decision: preflight refuses unreadable metadata before moving anything

**Rationale**: The old code silently left an unreadable activity log, review sidecar or annotation spec untouched, which would leave old references under the new name. Preflight now reads each existing metadata file before the journal is written: malformed JSON or an unreadable file refuses the rename with `RenameInvalidMap` and nothing moves; a locked file is caught during staging or rewriting and rolled back.

**Alternatives considered**: skipping unreadable metadata (leaves inconsistent references, contradicts the card); deleting unreadable metadata (loses user annotations).
