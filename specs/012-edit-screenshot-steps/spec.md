# Feature Specification: Edit and renumber screenshot steps

## What changes

An operator can review the numbered screenshots of a saved screenshot workflow, rename a step, move a step up or down, and delete a step after confirming the removal. Reordering and deletion keep the remaining image files and every saved reference consistently renumbered from 001, and a failed change leaves the workflow exactly as it was.

## User Scenarios & Testing

### User Story 1 - List the steps and rename one step (Priority: P1)

An operator opens the steps of a saved screenshot workflow and sees each step's number, file name, step name, capture trigger and capture time. They type a new step name and save; only the name changes and the image files stay where they are.

**Why this priority**: listing the steps and editing the name is the smallest useful step-editing action and proves the read and write path end to end.

**Independent Test**: build a synthetic workflow with three screenshot steps, list its steps, rename the middle step, and compare the resulting inventory and metadata with the original.

**Acceptance Scenarios**:

1. **Given** a screenshot workflow with three steps, **When** the steps are listed, **Then** three rows appear in manifest order carrying each step's number, file name, step name, trigger and capture time.
2. **Given** a listed step, **When** the operator saves a new step name, **Then** only that step's stored name changes and every file name, step number, order and review or annotation reference is unchanged.
3. **Given** a listed step with a name, **When** the operator saves an empty name, **Then** the stored name is cleared.
4. **Given** a video workflow, **When** the steps are listed or edited, **Then** the request is refused as unsupported for video workflows.

### User Story 2 - Move a step up or down or delete a confirmed step (Priority: P1)

An operator reorders steps with move up and move down, and removes a step only after a confirmation that names it and explains the renumbering. A move past the first or last row, and any move on a workflow with a single step, is refused without changing anything.

**Why this priority**: reordering and deletion are the operations that change the step list and trigger renumbering.

**Independent Test**: move a middle step up and down, attempt the boundary moves, delete the first, last, middle and only step in separate workflows, and verify the resulting order, numbers and files.

**Acceptance Scenarios**:

1. **Given** steps 001, 002, 003, **When** step 002 is moved up, **Then** the order becomes the old steps 002, 001, 003, numbered 001, 002, 003.
2. **Given** steps 001, 002, 003, **When** step 002 is moved down, **Then** the order becomes the old steps 001, 003, 002, numbered 001, 002, 003.
3. **Given** the first step, the last step, or the only step, **When** a move that would leave the list is requested, **Then** the request is refused as a boundary and nothing changes.
4. **Given** a step, **When** deletion is requested without confirmation, **Then** the request is refused and nothing changes; with confirmation the step and its raw and annotated files are removed and the remaining steps are renumbered contiguously from 001.
5. **Given** a single-step workflow, **When** its only step is deleted with confirmation, **Then** the workflow is left with an empty step list and no step files.

### User Story 3 - Renumber files and repoint every saved reference (Priority: P1)

After a reorder or deletion, the remaining raw and annotated image names are contiguous from 001 using the workflow's existing zero-padding width, and every saved reference to a moved or renamed image follows it: manifest order, numbers and file names, review frame source and output names, and annotation source and output paths. Repeated identical images keep their own identity and every pixel byte is unchanged.

**Why this priority**: a renamed file with a stale reference makes the workflow unusable for review and annotation.

**Independent Test**: build a workflow with review frames, annotation entries, a custom output path and two identical images, reorder or delete a step, and verify the renumber map, every reference and the before/after hash inventory.

**Acceptance Scenarios**:

1. **Given** step files `Flow-001.png` to `Flow-004.png` in `raw/` and `annotated/`, **When** step 002 is deleted, **Then** the remaining files are named `Flow-001.png`, `Flow-002.png`, `Flow-003.png` in both folders and the manifest steps are numbered 1, 2, 3 with those names.
2. **Given** an existing padding width of four digits (`Flow-0001.png`), **When** steps are renumbered, **Then** the new names keep four digits (`Flow-0001.png` to `Flow-000N.png`).
3. **Given** a review frame whose source is `Flow-003.png` and whose output is `out/Flow-003.png`, **When** old step 003 becomes new step 002, **Then** both references become `Flow-002.png` and `out/Flow-002.png` and the frame's source hash is unchanged.
4. **Given** a review frame or annotation entry whose output is a custom path that does not embed the old step file name, **When** the steps are renumbered, **Then** that custom output path is preserved and its file is not renamed.
5. **Given** two raw images with identical bytes, **When** the steps are reordered, **Then** each step's references follow its old file name and both images still carry the same bytes and hash identity.
6. **Given** a step with no annotated file, **When** the steps are renumbered, **Then** the operation succeeds and the missing annotated file is simply absent afterwards.
7. **Given** a deleted step, **When** the operation completes, **Then** its review frame and annotation entry are removed while other user text in those files is preserved.

### User Story 4 - A failed or interrupted step edit leaves the workflow intact (Priority: P2)

If a file is locked or another failure happens partway through a reorder or deletion, the workflow returns to its original names, metadata and bytes with no temporary file or journal left behind. An interrupted operation is recovered from its journal on the next management call.

**Why this priority**: a half-renumbered workflow loses files or leaves dangling references, which is the unsafe behaviour this feature must prevent.

**Independent Test**: hold an annotated file open without sharing, attempt a renumber or deletion, compare the inventory before and after, then release the file and retry; inject a failure at every staging and rewrite boundary.

**Acceptance Scenarios**:

1. **Given** an annotated file is locked by another handle, **When** a reorder or deletion needs to move or remove it, **Then** the operation fails, every moved file and rewritten metadata file is restored byte for byte, and no temporary file or journal remains.
2. **Given** the lock is released, **When** the same operation is retried, **Then** it succeeds with the expected map.
3. **Given** a failure injected at any staging move, final rename or metadata rewrite, **When** the operation is attempted, **Then** the original inventory is restored exactly.
4. **Given** the operation is interrupted at any boundary before commit, **When** recovery runs, **Then** the original inventory is restored and a second recovery pass changes nothing.

## Edge Cases

- First, last, middle and only-step deletion must all leave contiguous numbering; deleting the only step leaves zero steps.
- Move up on the first row, move down on the last row and both moves on a single-step workflow are boundary refusals.
- A manifest whose existing step numbers are not contiguous (for example 1, 3, 5) is renumbered to 1, 2, 3 after a reorder or deletion; a step-name edit alone does not renumber anything.
- Existing file names with a padding width other than three digits keep that width; names without the numbered pattern fall back to three digits.
- A step whose original raw file is missing blocks a destructive reorder or deletion before anything moves.
- A destination name that collides with an unrelated file already in `raw/` or `annotated/` is refused.
- A workflow containing a linked path, an unreadable manifest, review or annotation file is refused with nothing changed.
- A review frame or annotation entry whose output is a custom path that does not embed the old step file name keeps that path.
- Two images with identical bytes map by old file name, never by hash.
- A locked annotated file fails the operation and triggers rollback; a lock on a raw file behaves the same way.
- A session active before or during the operation refuses the edit, both before and after the writer lock is taken.
- A video workflow has no steps and is refused for listing and editing.
- An unknown operation or an out-of-range step index is refused before any change.

## Requirements › Functional Requirements

- **FR-001**: For a screenshot workflow, the service MUST list every step in manifest order with its step number, file name, step name, capture trigger and capture timestamp; it MUST refuse video workflows and folders without a readable manifest with a clear error code.
- **FR-002**: The operator MUST be able to rename a step by editing its stored step name alone; file names, step numbers, order, top-level metadata and review or annotation references MUST stay unchanged, and a blank name clears the stored name.
- **FR-003**: The operator MUST be able to move a step up or down within the list; a move that would leave the list (first up, last down, or any move on a single-step workflow) MUST be refused as a boundary with nothing changed.
- **FR-004**: Deleting a step MUST require an explicit confirmation flag on the request; an unconfirmed delete MUST be refused with nothing changed, and editing or deletion is only available for screenshot workflows.
- **FR-005**: Every reorder or deletion MUST build a stable mapping from each original manifest index to its new index, renumber the remaining steps contiguously from 001 in list order, and use the zero-padding width observed in the workflow's existing numbered step file names (default three digits, between one and six).
- **FR-006**: The renumber MUST stage every affected file under a unique temporary name in its own folder before writing any final path so swaps and cycles cannot collide, rename both raw and annotated step files for remaining steps, remove the raw and annotated files of a deleted step, and leave custom-named annotated outputs untouched.
- **FR-007**: The renumber MUST repoint the manifest step order, step numbers and file names while keeping each step's other fields with that step; it MUST repoint review sidecar frame source and output names that embed the old step file name and remove frames for deleted steps; it MUST repoint annotation source and output paths that embed the old step file name and remove annotation entries for deleted steps; custom output paths that do not embed the old step file name MUST be preserved.
- **FR-008**: Source hashes and pixel bytes MUST be preserved: repeated identical images MUST be mapped by old file name, never by hash, and every untouched input file MUST be byte-identical before and after the operation.
- **FR-009**: The operation MUST run under the same per-output-root writer lock and active-session guard as the other management writers, and MUST refuse a linked path, a missing original step file, unreadable metadata, an unknown operation or an out-of-range step index before changing anything.
- **FR-010**: Any failure before commit, including a locked annotated file, MUST roll the workflow back to its original inventory, metadata text and bytes, return a failure result and leave no temporary file or journal; the same operation MUST succeed on retry once the cause is cleared. An interrupted operation MUST be recoverable from a durable journal by the next management call for the same output root, and a second recovery pass MUST be a no-op.

## Key Entities

- **Step** *(existing)*: one manifest entry with step number, file name, step name, capture trigger, capture timestamp and window title; stored in manifest order.
- **Step list row** (new): the read model for listing: step number, file name, step name, trigger and timestamp.
- **Step edit request** (existing, extended): the 0-based step index, the operation name and an optional new step name, extended with a confirmation flag for deletion.
- **Renumber map** (new): the stable mapping from each original step index and old file name to its new index and new file name.
- **Step edit journal** (new): the durable, schema-versioned record of one step edit: operation, workflow name, planned moves with temporary names, original and new metadata text, kept only while an operation is unfinished.
- **Workflow manifest, review sidecar and annotation spec** *(existing)*: not reshaped; only their step order, numbers, names and structured file references change.

## Success Criteria › Measurable Outcomes

- **SC-001**: Listing a three-step workflow returns all three rows in manifest order with all five fields.
- **SC-002**: A step-name edit changes only the stored step name, proven by an identical before/after inventory of every other file and field.
- **SC-003**: After any reorder or deletion, the remaining raw and annotated names are contiguous from 001, every repointed reference resolves to an existing file, and every untouched file hash is unchanged.
- **SC-004**: Every injected failure boundary and a locked annotated file restore a byte-identical original inventory, and a retry after unlocking succeeds.
- **SC-005**: All new step-edit tests pass, the full Screenshots test suite stays green, the Release x64 build reports zero warnings, and the local verification gate passes.

## Non-goals

- Building the step editor window or the delete confirmation dialog; this card records their contract for the management UI card.
- Editing or rewriting image pixels, video files or video workflows.
- Rewriting activity-log history or ordinary user text.
- Changing any stored schema version or adding a third-party dependency.

## Rules for this change

- No new package; keep the stack (xUnit with FluentAssertions for this library's tests).
- Additive public surface only; keep the existing management result shape and error codes.
- Core stays platform-neutral (no WinUI or windowing types).
- Keep the existing workflow list, rename, delete, details and capture behaviour and their tests passing.
- CI stays local through the repository verification script; no commit or push.

## Verification plan

1. Run the focused workflow command tests that cover the four card checks.
2. Run the full Screenshots test project.
3. Build the Screenshots solution in Release x64 and raise no new warnings.
4. Run the local verification script through the card closeout.

## Assumptions

- The step index in a request is the 0-based position in the manifest order that the list returns.
- The operation names are matched case-insensitively and are `Rename`, `MoveUp`, `MoveDown` and `Delete`.
- The padding width is derived from the existing numbered step file names in the manifest; when none match, three digits are used.
- A review or annotation output is custom when its file name does not equal the old step file name; such paths are never rewritten.
- The activity log is a historical record and is not repointed by a step edit.
- The durable step-edit journal lives in the output root as `.mtm-step-edit.journal.json`; the next step edit, rename or explicit recovery call for the same output root recovers it.

## Exact values to keep

- Check IDs `C03.01`, `C03.02`, `C03.03`, `C03.04`
- Operation names `Rename`, `MoveUp`, `MoveDown`, `Delete`
- Error codes `InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestMissing`, `ManifestUnreadable`, `VideoStepsUnsupported`, `StepIndexInvalid`, `StepBoundary`, `StepOperationUnknown`, `ConfirmationRequired`, `StepEditInvalidMap`, `StepEditFailed`, `StepEditRecoveryRequired`
- Journal file name `.mtm-step-edit.journal.json`
- UI guides `05-steps`, `14-delete-step`
- Gate line `MTM-CONSTITUTION: PASS`
