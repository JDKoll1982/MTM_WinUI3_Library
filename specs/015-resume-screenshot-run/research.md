# Research: Resume a screenshot run

## Decision: resume is a new operation on the Core capture session, called by the shared WinUI service

The platform-neutral `Service_WorkflowScreenshotSession` gains a public `Resume(...)` method that returns the existing `Model_WorkflowScreenshotSessionStartResult` record. The shared WinUI `Service_WorkflowScreenshots.ResumeWorkflowAsync` keeps its current validation call and then calls the session instead of returning the `NotAvailable` refusal.

**Rationale**: the session owns the live state a resumed run needs (manifest, paths, activity log, control registry, step numbering and the atomic write helper). The session-start result already carries success, error code, error message, paths and workflow name, so no new model is needed.

**Alternatives considered**: a new Core command-service method that also owns session state (duplicates the session as a second owner of the same state); a new resume result model (the existing start result already has every field the shared service maps).

## Decision: the output-root writer lock is taken for the validate-and-write span only

Resume acquires the existing `Service_WorkflowScreenshotOutputLock` for the whole read, validate and write span, maps contention to `Busy`, and releases it before it returns. It does not hold the lock while the resumed session is active, exactly like `Start`.

**Rationale**: every management operation already serialises through this lock, and the resume has to read the manifest, validate files and rewrite two files without another action or process interleaving. Holding it for the whole session would block read-only management work and would change how `Start` behaves.

**Alternatives considered**: rely on the session's `IsActive` flag alone (does not cover another process or a management operation running concurrently); hold the lock until `Stop` (changes the established lock lifetime).

## Decision: the damage check is read-only and the next file name is checked too

Resume validates that the manifest's steps are numbered 1 to N in list order, that each step's raw file exists directly in `raw/`, that no `.png` sits directly in `raw/` that the manifest does not list, and that the file name the next step would take is free in `raw/` and `annotated/`.

**Rationale**: `Service_WorkflowScreenshotWorkspace.ReconcileRawFilesInDirectory` repairs by deleting `.tmp` files and moving unlisted PNGs into `raw/unmatched`; resume must not mutate a folder it is about to refuse. Edit steps stays the explicit repair. Subfolders such as `raw/unmatched` are therefore not examined, and annotated images stay optional per step.

**Alternatives considered**: call `ReconcileRawFiles` during resume (a silent mutation that hides the damage); check only the manifest steps (a new capture could then collide with a raw file the manifest does not know about).

## Decision: refusal codes are `ResumeDamaged`, `ResumeConflict` and `ResumeFailed`, with the existing pre-check codes kept

The existing `ValidateResumeAsync` codes stay (`InvalidOutputRoot`, `InvalidName`, `SessionActive`, `Busy`, `UnownedTarget`, `ManifestUnreadable`, `VideoResumeUnsupported`) and it gains the missing-manifest refusal as `ManifestMissing`. The session's resume returns `ResumeDamaged` for a damaged run, `ResumeConflict` for a taken next file name and `ResumeFailed` when a read or write fails part-way.

**Rationale**: the management UI shows one message per refusal and has to tell "repair the run" from "free the file name" from "retry". Core management APIs return result records instead of throwing.

**Alternatives considered**: one generic failure code (the operator cannot act on it); throwing exceptions (breaks the result-record convention of every management command).

## Decision: manifest first, activity log second, and the manifest is restored when the second write fails

Resume reads both files first, then saves the manifest through the existing manifest store (which writes atomically, validates and upgrades a version 1 manifest to the current schema version 2) and then writes the activity log atomically through the session's existing write helper. When the activity write fails, resume writes the manifest's original bytes back, resets the session state and returns `ResumeFailed`.

**Rationale**: the manifest is what the list and review views read, and the manifest store already implements the upgrade-on-save and the temp-file cleanup the constitution asks for. Restoring the original bytes keeps the "a failed resume leaves the folder as it was" promise without a journal file. The session's write fault hook fires on the activity write, so the interruption case is testable without touching production paths.

**Alternatives considered**: a rename-style journal (more machinery than a two-file swap needs); write the activity log first (the log would claim a resumed session while the manifest still says Completed).

## Decision: the activity log gets a version-aware read beside the session's existing serializer

Resume reads the workflow's activity log through a new read helper on the session: schema versions 1 and 2 are accepted, every legacy entry is kept in order, and the log is rewritten at the current version. A missing log starts a fresh current-version log. The appended session marker is an app-category `sessionStarted` event at the next global sequence after the last entry, and the log's own completion and end time return to In progress and empty in step with the manifest.

**Rationale**: the manifest store already follows this exact pattern (1 and 2 accepted, anything else rejected, upgraded on write). The session is already the log's only reader and writer, so a second store class would duplicate the serialization helpers.

**Alternatives considered**: a new activity log store class (duplicates `SerializeActivityLog` and the atomic write); keeping the legacy file at version 1 (the spec asks for the current version on rewrite).

## Decision: control identifiers continue, and the controls file is not rewritten during a resume

Resume loads the existing controls file through `Service_WorkflowScreenshotControlsStore` into the existing `Service_WorkflowScreenshotControlRegistry`, which already keeps published identifiers and appends new descriptors. The controls file is written again only when a later capture or stop saves the activity snapshot, as it is today. A missing controls file starts an empty registry.

**Rationale**: the registry already guarantees identifier stability. Rewriting the file during the resume would change a file the resume has no reason to touch, and the controls store accepts only the current schema version, which is the only version that ever had a controls file.

**Alternatives considered**: write the controls file on resume (changes a file nothing changed); teach the controls store a version 1 format (no version 1 controls file ever existed).

## Decision: step numbering continues with the saved steps and keeps the existing file-name width

The existing `SaveCapture` already numbers the next step `Manifest.Steps.Count + 1`. Resume derives the numbering width from the saved step file names, so the new file matches the earlier ones when the padding setting changed meanwhile.

**Rationale**: keeps the folder's file names consistent and needs no change to `SaveCapture`.

**Alternatives considered**: always use the current padding setting (renames the shape of the folder half-way through); renumber the existing steps (never, raw captures are immutable).

## Decision: the activity log keeps the workflow's first start date

The resumed session builds a fresh activity writer, but the log's `StartedAtUtc` stays the workflow's first start and the new marker's elapsed time is measured from it, matching how every other event in the log is measured.

**Rationale**: the log is one chronological record of the workflow with one start, and the existing entries already carry elapsed values from that start.

**Alternatives considered**: reset the start date (changes the meaning of the earlier entries); add a per-session start field (a schema change the card rules out).

## Decision: tests extend the session and command test classes

The resume tests join `Service_WorkflowScreenshotSessionTests`, and the `ManifestMissing` tightening joins `Service_WorkflowScreenshotWorkflowCommandsTests`, reusing the existing owned temporary-root fixture and the session's write fault hook. A hash inventory helper is added in the test class that needs it.

**Rationale**: test classes are named after the type they pin. No new test project or package is needed.

**Alternatives considered**: a new resume test class (breaks the naming convention); a shared helper in `TestSupport` (only one class needs it today).

## Decision: `04-manager` is recorded as a Core integration contract, no separate contracts document

The management window does not exist yet; the `04-manager` guide describes it for card C08. This card records the integration contract for the Resume capture action (service operation, inputs, result shape and the refusal codes the window shows) in `mtm-verification.md`, exactly as card C05 recorded `10-details`.

**Rationale**: the contract a consumer codes against is the existing public service operation and its result record, both already present and named in the spec's Exact values section.

**Alternatives considered**: a `contracts/` document repeating the same identifiers (duplicates what `mtm-verification.md` already holds for this card family).

## Decision: the narrative spec records the tightened resume behaviour

`Workflow_Screenshots_Spec.md` gets the resume guarantees that were previously only implied: damaged runs and taken file names refuse, legacy activity logs are kept through the version-aware read, and video workflows stay refused.

**Rationale**: the constitution asks the narrative spec, README and docs to stay in sync with code.

**Alternatives considered**: leaving the narrative baseline untouched (it would still describe resume in one vague sentence).
