# Research: Edit and renumber screenshot steps

## Decision: an in-place journaled transaction with per-folder temporary staging

**Decision**: A new platform-neutral Core service, `Service_WorkflowScreenshotWorkflowStepEditor`, owns the step edit transaction. Under the output-root writer lock it builds a complete plan, writes a durable journal (`.mtm-step-edit.journal.json` in the output root), moves every affected raw and annotated file to a unique temporary name in its own folder before any final name is written, applies the final names, rewrites the manifest, review sidecar and annotation spec, validates the result, then removes the journal as the commit point and cleans up the temporary files of deleted steps.

**Rationale**: A reorder swaps file names, so a direct `File.Move` from old to new paths collides. Staging every move to a unique temporary name first makes swaps and longer cycles safe. Keeping the journal until after validation gives the same rollback and crash-recovery guarantees the C02 rename engine already provides, without moving the workflow folder.

**Alternatives considered**: Moving directly to the final names with a two-phase rename per file fails on swaps unless a separate visited-cycle algorithm exists; copying files to a staging folder doubles disk use and risks stale copies; a non-durable in-memory plan cannot recover from a process stop.

## Decision: map by original manifest index and old file name, never by hash

**Decision**: The renumber map is keyed by the original manifest index and the old file name. Review frames and annotation entries are matched by the leaf of their source or output path against the old step file name.

**Rationale**: Repeated identical images share a SHA-256 hash, so a hash-keyed map assigns two steps to the same target. Review source hashes stay untouched because pixel content does not change.

**Alternatives considered**: Matching by `SourceSha256` breaks on duplicate images; matching by captured timestamp is not stable when two steps share a timestamp.

## Decision: derive the padding width from existing step file names

**Decision**: Parse the numeric suffix of each manifest step file name of the form `<workflowName>-<digits>.png`. Use the most frequent digit width (ties resolved to the narrower width), clamped to one through six digits; when no name matches, use three digits.

**Rationale**: The manifest does not store a padding setting and the settings file can change after a capture, while the existing files record the padding the workflow was actually written with.

**Alternatives considered**: Reading `Model_WorkflowScreenshotSettings.StepNumberPadding` from the settings store couples Core commands to a setting the workflow does not own; always using three digits breaks a four-digit workflow's numbering.

## Decision: require an explicit confirmation flag for deletion

**Decision**: Extend `Model_WorkflowScreenshotStepEditRequest` with `bool Confirmed = false`; a `Delete` request without it returns `ConfirmationRequired` and changes nothing.

**Rationale**: The card and the `14-delete-step` guide require confirmed deletion naming the step. Enforcing it in Core makes the dialog contract testable without a window.

**Alternatives considered**: Only checking confirmation in the WinUI dialog leaves the Core command callable destructively; a separate `DeleteStepAsync` method duplicates the guard and lock path.

## Decision: custom outputs are preserved, deleted steps lose their review and annotation entries

**Decision**: A review frame output or annotation output is repointed only when its leaf file name equals the old step file name. Other outputs are custom and stay untouched, together with their files. Review frames and annotation entries whose source belongs to a deleted step are removed.

**Rationale**: Custom output paths do not embed the step number, so rewriting them would guess. Leaving an entry for a deleted raw file would create dangling references and review warnings.

**Alternatives considered**: Rewriting any output that contains the workflow name would corrupt custom names; keeping deleted entries leaves review and annotation preflight unsatisfied.

## Decision: commit point is journal removal; hash moved files after staging, not in preflight

**Decision**: Preflight hashes only files that are not part of the move or delete set. Files in the move set are hashed after their staged move to a temporary name, before the final rename. The operation commits when the journal is deleted; cleanup of deleted-step temporary files happens after that, and orphan `.mtm-step-*.tmp` files are swept by recovery or the next edit.

**Rationale**: Hashing a locked annotated file during preflight would fail before any move, hiding the rollback path the card asks to test. Hashing the temporary copy keeps the byte-identity validation without opening files the operation is about to move. Deleting originals only after the commit point means a crash before commit is always recoverable.

**Alternatives considered**: Hashing every file during preflight fails early on a locked annotated file; deleting originals before journal removal loses rollback data.

## Decision: Core-only delivery with the UI contract recorded

**Decision**: Implement the Core engine, the shared command layer and the WinUI service delegation, and record the `05-steps` and `14-delete-step` contracts for the management UI card. No new WinUI window or dialog is built in this card.

**Rationale**: The card is a `shots` workflow-files card whose checks are Core behaviours; the guide says a Core card documents the integration contract. Existing WinUI layers already have no step editor window to extend.

**Alternatives considered**: Adding a new management window is a separate UI card's scope and would duplicate its design.

## Decision: error code taxonomy

**Decision**: Keep existing management codes and add `StepIndexInvalid`, `StepBoundary`, `StepOperationUnknown`, `ConfirmationRequired`, `StepEditInvalidMap`, `StepEditFailed`, `StepEditRecoveryRequired`; keep `VideoStepsUnsupported` and `ManifestMissing` / `ManifestUnreadable` from the existing code.

**Rationale**: Mirrors the C02 rename naming (`RenameInvalidMap`, `RenameFailed`, `RenameRecoveryRequired`) so callers can distinguish preflight refusal, rolled-back failure and recovery-required states.

**Alternatives considered**: Returning one generic `StepEditFailed` hides whether a retry is safe and what the UI should show inline.
