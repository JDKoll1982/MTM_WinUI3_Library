# Feature Specification: Transactional workflow rename

## What changes

Renaming a saved workflow becomes all or nothing: either every file, folder and embedded reference carries the new name, or the workflow is left exactly as it was before the attempt. This protects the operator when a sidecar file is locked, when a destination collides only by letter case, or when the application stops halfway through, because a half-renamed workflow can no longer be opened.

## User Scenarios & Testing

### User Story 1 - Rename a complete workflow in one step (Priority: P1)

An operator renames a saved workflow from the management window. The workflow folder, its manifest, activity log, controls file, review sidecar, annotation spec, raw step images, rendered images and video all move to the new name, and the references stored inside those metadata files follow them.

**Why this priority**: the complete, consistent rename is the purpose of this card; the later stories only protect it.

**Independent Test**: build a synthetic workflow that has every optional sidecar, a video, raw and rendered images, rename it, and compare the resulting inventory with the expected old-to-new map.

**Acceptance Scenarios**:

1. **Given** a workflow with steps and the full optional sidecar set, **When** the operator renames it to a valid unused name, **Then** the folder, manifest, activity log, controls file, review sidecar, annotation spec, raw images, rendered images and video all appear under the new name and nothing remains under the old name.
2. **Given** a manifest with notes, step names and window titles, **When** the workflow is renamed, **Then** the manifest workflow name, activity file name and step file names follow the new name while notes, step names and window titles stay exactly as written.
3. **Given** a review sidecar whose output path is a custom location that does not embed the workflow name, **When** the workflow is renamed, **Then** that custom output path is preserved and every image and video byte is unchanged.

### User Story 2 - Invalid or colliding renames are refused before anything moves (Priority: P1)

An operator types a name that is invalid or already belongs to another workflow, including a name that differs only by letter case. The rename is refused with a reason and the output folder is untouched.

**Why this priority**: it stops a rename from overwriting or guessing another workflow's folder.

**Independent Test**: attempt invalid, escaping, colliding, case-insensitively colliding, linked and unowned-destination renames and compare the complete inventory before and after each attempt.

**Acceptance Scenarios**:

1. **Given** workflows "Source Flow" and "Target Flow", **When** Source Flow is renamed to Target Flow, **Then** the rename is refused as a target collision and both workflows are untouched.
2. **Given** a workflow "Flow" and another folder whose name matches the requested new name only by letter case, **When** Flow is renamed to that name, **Then** the rename is refused as a collision.
3. **Given** a workflow "Flow", **When** the operator requests only a change of letter case on Windows (for example "FLOW"), **Then** the rename succeeds and the folder carries the requested casing.
4. **Given** a name with path separators, reserved device names, a trailing dot or space, or a target outside the output folder, **When** the rename is requested, **Then** it is refused as an invalid name and nothing moves.
5. **Given** a destination folder that exists without a workflow manifest, or a linked path inside the workflow, **When** the rename is requested, **Then** it is refused as unowned or linked and nothing moves.

### User Story 3 - A failed rename leaves the original workflow intact (Priority: P2)

A rename fails halfway through, for example because another program holds a sidecar file open. The workflow returns to its original folder with its original names and contents.

**Why this priority**: a partial rename is the unsafe behaviour this card removes.

**Independent Test**: inject a deterministic failure after each move and each metadata rewrite in turn, then compare the output folder inventory with the inventory captured before the attempt.

**Acceptance Scenarios**:

1. **Given** a workflow whose review sidecar is locked by another handle, **When** the operator renames it, **Then** the rename fails with a failure result, every file is back under its original name and no staging path is left behind.
2. **Given** a deterministic injected failure after any single staging move or metadata rewrite, **When** the rename is attempted, **Then** the original inventory (relative paths and byte hashes) is restored exactly.
3. **Given** a rename that rolled back, **When** the lock is released and the operator renames again, **Then** the rename succeeds with the expected old-to-new map.

### User Story 4 - An interrupted rename recovers safely (Priority: P2)

The process stops in the middle of a rename. A later management call on the same output folder finds the durable journal of the interrupted operation and restores the workflow.

**Why this priority**: a crash mid-move must not strand a workflow under a temporary name.

**Independent Test**: stop the rename at every boundary (before and after each move, rewrite, validation and cleanup), run recovery twice, and compare the inventory after each pass.

**Acceptance Scenarios**:

1. **Given** the rename is interrupted after any move, rewrite, validation or cleanup boundary, **When** recovery runs, **Then** it restores the original workflow inventory and removes every staging path.
2. **Given** recovery has already restored the workflow, **When** recovery runs a second time, **Then** it reports nothing to recover and changes no files.
3. **Given** the journal cannot complete its rollback (for example a file is locked), **When** recovery runs, **Then** the journal is preserved and the result reports that recovery is still needed.

### User Story 5 - Rename details survive the edge cases (Priority: P3)

Workflows with duplicate raw image bytes, missing optional sidecars, a video or user text that mentions the old workflow name are renamed without corruption or unintended edits.

**Why this priority**: it pins the structured update against text substitution.

**Independent Test**: build a workflow covering each edge case, rename it, and assert structured references and untouched user content.

**Acceptance Scenarios**:

1. **Given** two raw images with identical bytes and review frames that reference each by file name, **When** the workflow is renamed, **Then** each frame's source follows its own file name and neither image is mis-mapped by hash.
2. **Given** a workflow without controls, review, annotation or video files, **When** it is renamed, **Then** the rename succeeds and the missing optional files are simply absent afterwards.
3. **Given** a video workflow, **When** it is renamed, **Then** the video file and the manifest video metadata carry the new name and the video bytes are unchanged.
4. **Given** notes, review instructions, visible states, captions or labels that mention the old workflow name as ordinary text, **When** the workflow is renamed, **Then** that text is unchanged.

## Edge Cases

- Case-only rename of a workflow on a case-insensitive drive must not collide with the workflow's own folder or files.
- A destination whose name matches an existing folder or file only by letter case is a collision.
- Missing optional sidecars (controls, review, annotation, activity, video) are not errors.
- Two raw images with the same bytes produce the same hash; mapping must follow file names and roles, never hashes.
- A custom output path in the review sidecar or annotation spec that does not embed the workflow name is preserved.
- A file whose name merely starts with the old workflow name (without the separator that makes it this workflow's file) is left alone.
- A locked sidecar fails the rename and triggers rollback; the lock is released before a retry.
- Interruption before the journal exists changes nothing; interruption after the journal exists is recoverable.
- A second recovery pass after a completed recovery is a safe no-op.

## Requirements › Functional Requirements

- **FR-001**: The rename MUST normalize the current and requested names with the existing workflow-name rules and refuse empty, over-long, illegal-character, reserved-device, trailing dot or space, dot-segment and identical names before touching files.
- **FR-002**: Before any change the rename MUST build a complete old-to-new map covering the workflow folder, manifest, activity log, controls file, review sidecar, annotation spec, raw step images, rendered images and video, and MUST validate it: destinations stay inside the output folder, are not linked paths, do not collide case-insensitively with another item (and a case-only change of the workflow's own items is allowed), and are not unowned existing destinations.
- **FR-003**: The rename MUST refuse while a capture or recording session is active, both before and after taking the writer lock, and MUST run under the same per-output-root writer lock as every other management writer; a held lock yields a busy result.
- **FR-004**: The rename MUST write a durable, schema-versioned operation journal before changing any path, recording the operation, the old and new names, the planned moves and the original bytes of every metadata file it will rewrite.
- **FR-005**: The rename MUST perform same-volume staged moves with unique temporary names and MUST update only structured name and path fields: manifest workflow name, activity file name, step file names, video file name; activity log workflow name; review workflow name and frame source and output when their file name embeds the workflow name; annotation workflow and image source and output when their file name embeds the workflow name.
- **FR-006**: The rename MUST preserve notes, step names, window titles, review instructions, visible states, alt text, privacy dispositions, annotation captions, callouts, labels and any custom path that does not embed the workflow name, and MUST NOT rewrite the bytes of images or video.
- **FR-007**: After staging and before committing, the rename MUST validate that every mapped file exists at its new path with unchanged bytes, that every structured reference resolves under the new names, and that no unmapped file was lost; commit moves the staged folder to the final name and removes the journal and every staging path.
- **FR-008**: On any failure before commit the rename MUST roll back every move and restore every rewritten metadata file to its original bytes, leave no staging path, and return a failure result; if rollback itself fails it MUST keep the journal and report that recovery is needed.
- **FR-009**: A later rename or recovery call on the same output folder MUST detect a leftover journal and roll the interrupted operation back to the original inventory; a second recovery call MUST be a safe no-op.
- **FR-010**: The rename MUST handle duplicate raw image hashes by file name, missing optional files, a renamed video, and ordinary user text that mentions the old workflow name.

## Key Entities

- **Rename map** (new): the old-to-new relative path for every folder, file and metadata reference of one workflow.
- **Rename journal** (new): the durable, schema-versioned record of one operation: operation id, old and new names, planned moves with their state, and the original bytes of rewritten metadata; kept on disk when rollback cannot finish.
- **Workflow folder, manifest, activity log, controls file, review sidecar, annotation spec, raw images, rendered images and video** (existing): not reshaped; only their names and structured name and path fields change.

## Success Criteria › Measurable Outcomes

- **SC-001**: Every successful rename matches the expected old-to-new map with zero files left under the old names and zero staging paths left behind.
- **SC-002**: A failure injected at each move and each rewrite boundary restores a byte-identical original inventory.
- **SC-003**: An interruption at every move, rewrite, validation and cleanup boundary is recovered by one recovery pass, and a second pass changes nothing.
- **SC-004**: Invalid, escaping, case-insensitively colliding, linked and unowned-destination rename attempts change zero files.
- **SC-005**: All new rename tests pass, the full Screenshots test suite stays green, and the Release x64 build reports zero warnings.

## Non-goals

- Building the rename dialog window itself; this card records the dialog contract for the management UI card.
- Step renumbering, delete and resume lifecycle changes.
- Renaming across volumes or rewriting raw image and video bytes.
- Changing any stored schema version or adding a third-party dependency.

## Rules for this change

- No new package; keep the stack (xUnit with FluentAssertions for this library's tests).
- Additive public surface only; keep the existing management result shape and error codes.
- Core stays platform-neutral (no WinUI or windowing types).
- Keep the existing successful-rename behaviour and existing tests passing.
- CI stays local through the repository verification script; no commit or push.

## Verification plan

1. Run the focused workflow command tests that cover the four card checks.
2. Run the full Screenshots test project.
3. Build the Screenshots solution in Release x64 and raise no new warnings.
4. Run the local verification script through the card closeout.

## Assumptions

- Staging and the workflow folder live on the same volume under the resolved output root.
- Name comparison for collisions follows the repository's existing case-insensitive path comparison.
- The journal is a hidden file in the output root so the read-only listing of workflow folders is unchanged.
- A case-only rename is a valid rename and is staged through a temporary name.
- Recovery runs at the start of a rename for the same output folder and through a dedicated recovery entry point on the shared command layer.

## Exact values to keep

- Check IDs `C02.01`, `C02.02`, `C02.03`, `C02.04`
- Error codes `InvalidName`, `SameName`, `TargetExists`, `SessionActive`, `Busy`, `UnownedTarget`, `RenameFailed`
- New error codes `RenameRecoveryRequired` and `RenameInvalidMap`
- UI guide `09-rename`
- Gate line `MTM-CONSTITUTION: PASS`
