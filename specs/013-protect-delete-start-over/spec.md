# Feature Specification: Protect Delete and Start Over

## What changes

Deleting a workflow and starting a workflow over now ask the operator to confirm the exact workflow and folder, and they keep the previous take safe in a private recoverable holding area until the replacement is ready or the removal has genuinely succeeded. A failed move, a failed manifest write or a failed cleanup is reported plainly and leaves a visible state the operator can trust, while other workflows and folders beside the target are never touched.

## User Scenarios & Testing

### User Story 1 - Confirm each destructive action with the exact workflow and folder (Priority: P1)

Before a workflow is deleted, or before a workflow is started over, the operator sees the exact workflow name and the exact folder that will be replaced, with a plain explanation of what happens. The safe choice is the default and cancelling changes nothing. If the workflows or the folder changed since the dialog opened, or a capture or recording session is actually running even though the window shows nothing is running, the action is refused instead of destroying the wrong data.

**Why this priority**: the destructive actions are irreversible without a confirmation that proves what the operator saw is what will be affected.

**Independent Test**: request a delete and a start over without confirmation, with a mismatched name or folder, and while a session is active, and verify each is refused with an identical before and after inventory, then confirm with the exact identity and verify only that workflow changes.

**Acceptance Scenarios**:

1. **Given** a saved workflow, **When** Delete workflow or Start Over is invoked, **Then** the confirmation shows the exact workflow name and full folder path and explains the consequence, with Cancel as the default button.
2. **Given** an open confirmation, **When** the operator cancels or closes it, **Then** no file or folder is moved or removed, no session starts and no recovery record is written.
3. **Given** a confirmed request that names a workflow or folder that no longer matches the folder resolved now, **When** it is submitted, **Then** it is refused with a clear error and nothing changes.
4. **Given** a capture or recording session is actually active, **When** Delete workflow or Start Over is requested from a window that wrongly shows it as available, **Then** the request is refused and the session and workflow are untouched.

### User Story 2 - Start Over keeps the previous take until the new take is ready (Priority: P1)

When the operator starts a workflow over, the previous take is moved aside into a private holding area, the new take's folders and manifest are created and checked, and only then is the previous take removed. If the move or the new take cannot be prepared, the previous take returns to its original folder exactly as it was.

**Why this priority**: the current behaviour removes the previous take before the new folders and manifest exist, so one failure leaves the operator with nothing.

**Independent Test**: start over an existing workflow, inject a failure at the move to staging, at folder creation and at manifest creation in turn, and verify the previous take is restored byte for byte; then inject a failure while removing the previous take and verify the new take stays visible and the cleanup failure is reported.

**Acceptance Scenarios**:

1. **Given** an existing screenshot workflow, **When** Start Over is confirmed and nothing fails, **Then** the new take starts at step 1 with fresh folders and manifest, and the previous take is removed only after the replacement exists.
2. **Given** an existing workflow, **When** moving the previous take to the holding area fails, **Then** the request fails and the previous take is unchanged at its original folder.
3. **Given** the previous take is in the holding area, **When** creating the new folders or writing the new manifest fails, **Then** every partial new item is removed, the previous take is restored at its original folder with the same contents and the request fails.
4. **Given** the new take is ready, **When** removing the held previous take fails, **Then** the new take stays visible and ready and the result reports the cleanup failure and where the leftover data is.
5. **Given** an existing video workflow, **When** Start Over is confirmed, **Then** the same replacement order applies and a failure restores the previous take.

### User Story 3 - Delete uses the same scoped primitive and leaves neighbours alone (Priority: P1)

Deleting a workflow uses the same ownership check, writer lock and staged removal as Start Over. The workflow disappears from the list only after the removal succeeds; if the removal fails, the workflow is restored or the failure is reported with a coherent visible state. Sibling workflows and unowned folders beside the target are untouched.

**Why this priority**: a delete that only sometimes succeeds, or that can reach a neighbour folder or an unowned directory, is the core safety risk of this card.

**Independent Test**: delete a confirmed workflow while a sibling workflow and an unowned folder sit in the same output root, verify the target is gone and the neighbours keep their exact contents and hashes; then make the final removal fail and verify the workflow is restored and the failure is reported.

**Acceptance Scenarios**:

1. **Given** a confirmed workflow inside the owned output root, **When** Delete workflow succeeds, **Then** the workflow folder is gone from the output root and no longer appears in the list, and the holding area no longer holds a copy.
2. **Given** the same output root, **When** the workflow is deleted, **Then** every sibling workflow, every unowned folder, and every other file in the output root keeps its exact paths and bytes.
3. **Given** a folder that is not an owned workflow or contains a linked path, **When** deletion or Start Over is requested for it, **Then** the request is refused before anything is moved and the folder is unchanged.
4. **Given** another management action holds the output-root lock, **When** Delete workflow or Start Over is requested, **Then** it is refused as busy and nothing changes.
5. **Given** the held copy cannot be removed, **When** Delete workflow runs, **Then** the original workflow is restored at its folder and the result reports the delete and cleanup failure honestly.

### User Story 4 - Interrupted or failed work is recovered and reported honestly (Priority: P2)

If the app closes or the process is interrupted partway through a delete or a start over, the next management action for the same output root finishes the job: it restores the previous take when the replacement was never completed, or completes the removal of a held copy that was already retired. Running recovery again changes nothing.

**Why this priority**: a partial delete or replacement must never be left as silent debris or a half-visible workflow.

**Independent Test**: build a workflow, interrupt the delete and the start over at each recorded phase, run the next management action and verify the expected recovered state; run a second recovery and verify nothing changes.

**Acceptance Scenarios**:

1. **Given** an operation was interrupted before the replacement was ready, **When** the next management action runs for that output root, **Then** the previous take is back at its original folder and the staging debris is gone.
2. **Given** an operation was interrupted after the replacement was ready but before the held copy was fully removed, **When** the next management action runs, **Then** the held copy is removed and the new take stays as it was.
3. **Given** recovery already completed, **When** it runs again, **Then** no file, folder or metadata changes.

### User Story 5 - The confirmations instruct and protect the operator (Priority: P2)

The existing Start Over dialog in the initialize window names the exact workflow and folder, starts with focus on Cancel so Escape never deletes, refuses a double click while it is processing, and reports a failure while returning to the intact previous workflow. The Delete confirmation contract for the management window is documented for the management UI card that builds that window.

**Why this priority**: the promise made in the dialog is what the operator relies on, and the management window that hosts the delete dialog is built by a later card.

**Independent Test**: open the Start Over confirmation in the initialize window, inspect the text, focus and button states, cancel and verify nothing changed, confirm a failing replacement and verify the intact previous state with a message; review the documented Delete contract against the management UI guide.

**Acceptance Scenarios**:

1. **Given** an existing workflow in the initialize window, **When** Start Over is opened, **Then** the dialog shows the exact workflow name and wrapped absolute folder path with consequence text and focus starts on Cancel.
2. **Given** the confirmation is processing, **When** the operator presses the destructive button again, **Then** the second press is ignored until the first finishes.
3. **Given** the replacement fails, **When** the Start Over finishes, **Then** the previous workflow is intact and the window shows a clear failure message.
4. **Given** the management window card reads the documented Delete contract, **Then** it has the exact name, wrapped absolute destination, consequence text, Cancel default, explicit Delete workflow button, stale identity and active session refusals, success ordering and failure InfoBar rules.

## Edge Cases

- The confirmation was opened for a workflow that was renamed, deleted or moved before the operator confirmed: the request is refused with nothing changed.
- The workflow name resolves to a different folder path than the one shown because the output folder setting changed: the request is refused.
- A capture or recording session becomes active between the confirmation and the commit: the request is refused after the output-root lock is held.
- Starting over a workflow whose folder no longer exists simply starts a new take without staging or a confirmation.
- Deleting while the workflow folder contains a linked path is refused before any move.
- The held copy cannot be removed after a successful delete stage: the original is restored and the failure reported.
- The held copy cannot be removed after a ready replacement: the new take stays visible and the leftover location is reported.
- A failure while restoring the previous take leaves the durable record in place so the next management action retries, and the workflow is reported as needing recovery rather than silently missing.
- A stale recovery record for a workflow that is already restored or already removed is cleared without touching anything else.
- Output-root lock busy because another management action is running: refused as busy with nothing changed.
- Path comparison is case-insensitive on Windows but must resolve to the same directory.
- Sibling workflow with a similar name (for example `Receiving` beside `Receiving - Take 2`): only the named folder is affected.

## Requirements › Functional Requirements

- **FR-001**: Both destructive actions — deleting a workflow through workflow management and starting a workflow over from the initialize window, in both screenshot and video capture modes — MUST require an explicit confirmation that names the exact workflow name and the exact full folder path the operator saw; a request without confirmation MUST be refused with nothing changed.
- **FR-002**: A confirmed request whose expected workflow name or expected folder path no longer matches the folder that would be destroyed MUST be refused with a clear error and nothing changed.
- **FR-003**: Cancelling or dismissing either confirmation MUST be side-effect free: no file or folder moved or removed, no session started, no recovery record written.
- **FR-004**: Both destructive actions MUST be refused while a capture or recording session is active, decided from live session state at call time and rechecked after the output-root lock is held, even when the UI showed the action as available.
- **FR-005**: Both destructive actions MUST go through one shared scoped deletion primitive that resolves the target inside the configured output root, refuses an unowned folder or a folder containing a linked path, and holds the per-output-root writer lock; a busy lock MUST be refused with nothing changed.
- **FR-006**: The shared primitive MUST move the owned workflow folder to a private recoverable holding location on the same volume before any removal and MUST NOT delete the visible workflow folder in place.
- **FR-007**: For Start Over, the replacement take (workflow folders and manifest) MUST be created and validated before the held previous take is removed; once the replacement is ready the new take is visible at the workflow folder.
- **FR-008**: When the move to the holding location fails, or the replacement cannot be prepared (folder creation or manifest write fails), the previous take MUST be restored at its original folder with identical contents, any partial replacement MUST be removed, no recovery record or held copy MUST remain, and the result MUST report failure.
- **FR-009**: When removing the held copy fails after a successful stage for delete, or after the replacement was prepared for Start Over, the result MUST report the cleanup failure honestly and name the leftover location; delete MUST restore the original workflow when the held copy cannot be removed, and Start Over MUST keep the ready new take visible.
- **FR-010**: The unfinished operation MUST be recorded in a durable journal before its first filesystem change; an interrupted operation MUST be recovered by the next management action for the same output root, restoring the previous take when the replacement was not completed or completing the removal of a retired copy, and a second recovery pass MUST change nothing.
- **FR-011**: Only the workflow being deleted or replaced may change: sibling workflows, unowned folders inside the output root, other files in the output root and the output root itself MUST stay byte-identical, and no file inside the target is rewritten rather than moved.
- **FR-012**: The Start Over confirmation in the initialize window MUST show the exact workflow name and the wrapped absolute folder path with consequence text, keep Cancel as the safe default so Escape cannot delete, disable re-entry while processing, and on failure return to the intact previous state with a visible message.
- **FR-013**: The Delete confirmation contract for the management window MUST be recorded for the management UI card: exact workflow name, wrapped absolute destination, consequence text, Cancel default, explicit Delete workflow button, stale identity and active session refusals, removing the list entry only after success, and a failed delete returning to the intact selection with an InfoBar.
- **FR-014**: A successful confirmed delete MUST leave the workflow absent from both the output root and the workflow list; a successful Start Over MUST begin a new take at step 1 while keeping the existing invalid-name, unowned-target and busy refusals.
- **FR-015**: All new tests MUST create fixtures only under an owned temporary root they remove afterwards, and MUST prove that a sibling workflow and an unowned folder beside the target are unchanged.
- **FR-016**: The existing delete, start, Start Over and video arming behaviours and their tests MUST keep passing once the new confirmation values are supplied.

## Key Entities

- **Workflow folder** *(existing)*: the owned directory under the output root that holds a workflow's manifest, activity log, screen captures and review or annotation files.
- **Destructive request** (new): the confirmed identity of the target: workflow name, expected full folder path, confirmation flag and whether the action is a delete or a start over.
- **Held copy** (new): the workflow folder moved to a private holding location under the output root, kept until the replacement is ready or until the delete is committed.
- **Deletion journal** (new): the durable, schema-versioned record of an unfinished delete or start over: action, workflow name, original folder path, holding location, phase and whether the replacement was prepared.
- **Management result and session start result** *(existing, extended)*: report success or failure and, when cleanup failed, the honest cleanup notice and leftover location.
- **Workflow manifest, activity log, review sidecar and annotation spec** *(existing)*: never reshaped or rewritten by this change.

## Success Criteria › Measurable Outcomes

- **SC-001**: Every unconfirmed or mismatched delete and Start Over request in the focused tests is refused with an identical before and after file inventory.
- **SC-002**: Cancelling either confirmation leaves the workflow folder byte-identical, starts no session and writes no recovery record.
- **SC-003**: Every delete and Start Over attempted while a session is active is refused, including when the window wrongly reports that no session is running.
- **SC-004**: For each injected failure (move to holding, replacement folder creation, manifest write, removal of the held copy) the test shows either a byte-for-byte restored previous take or an honestly reported cleanup with a coherent visible state, and a retry after the cause is cleared succeeds.
- **SC-005**: An operation interrupted at each recorded phase is recovered by the next management action, and a second recovery pass changes nothing.
- **SC-006**: In every delete and Start Over test the sibling workflow, the unowned folder and the parent files keep their exact hashes.
- **SC-007**: The full Screenshots test suite passes, the Release x64 build reports zero warnings and the local verification gate passes.

## Non-goals

- Building the workflow management window and its Delete confirmation dialog; this card records that contract for the management UI card.
- Changing stored schema versions, file formats, or renaming anything outside the target workflow.
- Rewriting, editing or re-encoding raw screenshots, annotated output or video bytes.
- Adding a background cleanup service or scheduled sweeper.
- Changing the workflow list, rename, edit steps or edit details behaviour.
- Any commit, push or hosted CI.

## Rules for this change

- No new package; keep xUnit with FluentAssertions.
- Additive public surface; keep the existing management result and error codes and add only what confirmation, staging and cleanup reporting need.
- Core stays platform-neutral (no WinUI or windowing types).
- Raw pixels stay immutable; owned data is moved, never rewritten.
- Tests write only under an owned temporary root and never touch a real user workflow folder.
- One distinct Spec Kit task per check C04.01, C04.02, C04.03 and C04.04; keep each check ID on its task line.
- CI stays local through eng/verify-ci.ps1; no commit, push or hosted CI.

## Verification plan

1. Run the focused tests for each check: confirmation with exact workflow and folder plus stale and active refusals, the shared staged primitive and replacement order, injected failures and cleanup recovery, and sibling and unowned safety under owned temporary roots.
2. Run the full MTM_WinUI3_Library.Workflow_Screenshots.Tests suite.
3. Build MTM_WinUI3_Library.Workflow_Screenshots.slnx in Release x64 and confirm no new warnings.
4. Run the local gate `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` through card closeout.
5. Record separate view results for `11-delete` (documented integration contract) and `12-overwrite` (inspected Start Over dialog), and all five MCP dispositions in `mtm-mcp.json` beside the feature tasks.

## Assumptions

- Confirmation is represented in Core by a request carrying a confirmed flag, the expected workflow name and the expected full folder path the operator saw.
- The holding location is a private folder under the configured output root on the same volume with one uniquely named child per operation; the durable journal sits in the output root. Proposed names for the plan: holding folder `.mtm-staging`, journal `.mtm-delete.journal.json`.
- Recovery runs at the start of the next management action for the same output root (list, delete, rename, edit steps, edit details, start over) and on an explicit recovery call.
- Windows path comparison is case-insensitive while requiring the same resolved directory.
- The Delete dialog is built by the management window card; this card documents its contract and updates the existing Start Over dialog in the initialize window.
- A workflow folder that disappears between opening the dialog and confirming is reported as not found with nothing changed.
- Starting over when no workflow folder exists simply starts a new take without staging or a confirmation.
- New failure codes follow the existing style; proposed: `ConfirmationRequired`, `ConfirmationMismatch`, `TargetMissing`, `DeleteRecoveryRequired`, `CleanupFailed`.

## Exact values to keep

- Check IDs `C04.01`, `C04.02`, `C04.03`, `C04.04`
- UI guides `11-delete`, `12-overwrite`
- Existing error codes `InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `DeleteFailed`
- New error codes `ConfirmationRequired`, `ConfirmationMismatch`, `TargetMissing`, `DeleteRecoveryRequired`, `CleanupFailed`
- Dialog button and title text `Start Over…`, `Start over?`, `Delete and start over`, `Delete workflow`, `Cancel`
- Gate line `MTM-CONSTITUTION: PASS`
