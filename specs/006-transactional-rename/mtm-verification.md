# MTM Verification Report: 006-transactional-rename (C02)

verify-tasks: PASS 18 of 19 tasks checked (T001-T018) against the tree; T019 stays open because the local CI setup verifier fails; engine, models, commands, tests and docs inspected, no phantom completions.
verify.run: PASS focused workflow command tests 26/26, full Screenshots suite 180/180, Release x64 build 0 warnings 0 errors, layout contract exit 0, verify-libraries Screenshots exit 0; verify-ci stops at the pre-existing Spec Kit setup verifier failure.
review.run: PASS independent read-only review (approve-with-notes) of the new model, rename engine, changed commands, tests and narrative spec; no blockers, five minor or nit notes recorded below.
tdd.verify: PASS failing reproduction recorded against the pre-change rename (1 failed), fix implemented in the rename engine, regression 26/26 focused and 180/180 full; boundary-injection tests cover every move, rewrite, validation, commit and cleanup boundary.

- Card: C02 (workflow-files), checks C02.01-C02.04
- Feature path: `specs/006-transactional-rename`
- Dispatch: Spec Kit Companion Auto selected in VS Code Chat; specify -> plan -> tasks -> implement followed the installed command bodies because the host cannot dispatch nested commands from inside one turn.
- Companion state: `implementing`; T001-T018 checked through the task writer; T019 open.

## Check-to-test map

| Check | Task | Tests driving the public surface (`RenameAsync` / `RecoverPendingRenameAsync`) |
| --- | --- | --- |
| C02.01 | T007 | `Rename_ShouldRefuseInvalidEscapingAndIdenticalNames_WithoutChangingInventory`, `Rename_ShouldRefuseTargetCollisions_IncludingCaseInsensitive_AndAllowCaseOnlyRename`, `Rename_ShouldRefuseLinkedPathAndUnreadableMetadata_WithRenameInvalidMap`; full map coverage in `Rename_ShouldMapEveryWorkflowFileAndUpdateOnlyStructuredReferences` |
| C02.02 | T002 | `Rename_ShouldMapEveryWorkflowFileAndUpdateOnlyStructuredReferences` |
| C02.03 | T010, T012 | `Rename_ShouldRollBackToOriginalInventory_WhenFailureIsInjectedAtEveryBoundary`, `Rename_ShouldRollBack_WhenASidecarIsLocked`, `Rename_ShouldKeepJournalAndReportRecoveryRequired_WhenRollbackCannotFinish`, `Recovery_ShouldRestoreOriginalInventory_AfterInterruptionAtEveryBoundary`, `RecoverPendingRenameAsync_ShouldHonourSessionCheckAndWriterLock` |
| C02.04 | T014 | `Rename_ShouldMapDuplicateRawHashesByFileName_AndLeavePrefixOnlyNamesAlone`, `Rename_ShouldSucceed_WhenOptionalSidecarsAreMissing`, `Rename_ShouldRenameVideoAndManifestVideoMetadata` (plus the collision and locked-sidecar tests above) |

## What was implemented

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotRenameJournal.cs`: schema-versioned journal, move entry and rewrite models with the `Enum_WorkflowScreenshotRenameRole` values `manifest`, `activity`, `controls`, `review`, `annotation`, `video`, `raw`, `rendered` listed in `data-model.md`.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowRename.cs`: preflight map and validation (containment, case-insensitive direct-child collision with a case-only allowance, reparse-point scan, duplicate destination detection, unreadable metadata refusal), durable journal write with flush to disk, folder staging and per-file moves through unique temporary names on the same volume, JSON-node rewrites of structured fields only, staged validation (inventory set, byte hashes, rewritten text, changed reference resolution), commit move and journal cleanup, rollback on any failure before commit, and idempotent recovery of a leftover journal derived from the file system.
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotWorkflowCommands.cs`: `RenameAsync` keeps every guard, session check and the output-root writer lock, runs recovery under the lock, then delegates to the engine; new `RecoverPendingRenameAsync`; old `RenameWorkflowFiles`, `RenameEmbeddedName` and `WriteAtomic` removed.
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotWorkflowCommandsTests.cs`: 12 new tests (14 existing workflow command tests unchanged and passing).
- `Workflow_Screenshots_Spec.md`: rename bullet records the journaled transaction, rollback, recovery and case-only support.

## Recorded verification

| Command | Result |
| --- | --- |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj --filter "FullyQualifiedName~Service_WorkflowScreenshotWorkflowCommandsTests" -p:Platform=x64` | Passed, 26 passed, 0 failed |
| `dotnet test MTM_WinUI3_Library.Workflow_Screenshots.Tests/MTM_WinUI3_Library.Workflow_Screenshots.Tests.csproj -p:Platform=x64` | Passed, 180 passed, 0 failed (baseline 168 plus 12 new) |
| `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64` | Build succeeded, 0 warnings, 0 errors |
| `python -B eng/check-layout.py .` | Layout checks passed, exit 0 |
| `pwsh -NoProfile -File eng/verify-libraries.ps1 -Library Screenshots` | exit 0 (includes the 180 tests and the screenshot skill script tests) |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` | exit 1 at the Spec Kit setup verifier, see the blocked gate below |

## TDD evidence

- Red: `Rename_ShouldMapEveryWorkflowFileAndUpdateOnlyStructuredReferences` failed against the pre-change `RenameWorkflowFiles` path (1 failed after adding the test, 14 existing tests still passing).
- Fix: the journaled rename engine and the command delegation above.
- Green: 26/26 focused, 180/180 full suite, Release build clean.
- Determinism: the boundary tests first record the full boundary list from one successful rename of the full-sidecar workflow (journal, folder staging, every move and rename, every rewrite, validation, commit and cleanup) and then inject each boundary in turn on a fresh workflow.
- The engine exposes an internal `BoundaryHook` (visible through the existing `InternalsVisibleTo`) and throws an internal `WorkflowScreenshotRenameInterruptedException` to simulate process death without rollback.

## Independent review (review.run)

Fresh read-only reviewer read `.specify/extensions/companion/commands/reference/review-rubric.md` and the changed files. Verdict: approve-with-notes.

- Minor: rewritten embedded paths use platform separators (`raw\New Flow-001.png`) because `TryRenameEmbeddedPath` uses `Path.Combine`; kept to match the existing C01 assertion and the previous helper's behaviour, and `ResolveReference` normalises both separators.
- Minor: recovery deliberately always rolls back to the original inventory; a rename interrupted after commit but before journal cleanup is reverted.
- Nit: `WorkflowScreenshotRenameInterruptedException` is internal test scaffolding in Core.
- Nit: `RenameAsync` calls `Recover` and then `Rename`, which calls `Recover` again; idempotent and harmless.
- Nit: `IsDestinationTaken` maps an access failure to `TargetExists`; conservative refusal.

## Requirements check (fresh worker)

A fresh read-only worker received only the ten Functional Requirements and the changed file paths. Verdict: FR-001 through FR-010 all `met`; `FOUND: 0` (no missing, at risk or conflict lines).

## 09-rename dialog contract (T016)

Owner: Manage window ContentDialog (guide `09-rename`), built by the management UI card. The Core card records the contract only.

| Service result | Dialog behaviour |
| --- | --- |
| `Success` | Close the dialog and refresh the list only after the service returns success (guide rule "Refresh after service success only"). |
| `Busy` | Keep the dialog open, keep the draft name, inline InfoBar: another operation is using the output folder; allow Retry. |
| `SessionActive` | Keep the dialog open, inline InfoBar: a capture or recording session is active. |
| `TargetExists` | Keep the dialog open, inline InfoBar: the name collides with an existing folder or file (case-insensitive); do not close, let the operator edit. |
| `InvalidName`, `SameName` | Inline validation InfoBar under the name TextBox (also produced by `Helper_WorkflowScreenshotName.TryNormalize` / `RenameAsync` preflight). |
| `UnownedTarget` | Keep the dialog open, inline InfoBar: the source workflow is missing, unowned or linked. |
| `RenameInvalidMap` | Keep the dialog open, inline InfoBar: linked path, duplicate destination or unreadable metadata; nothing moved. |
| `RenameFailed` | Keep the dialog open, inline InfoBar: the rename failed and was rolled back; retrying with the same name is safe. |
| `RenameRecoveryRequired` | Keep the dialog open, inline InfoBar: rollback could not finish and the journal was kept; tell the operator to retry, which calls `RenameAsync` (automatic recovery under the lock) or `RecoverPendingRenameAsync`. |

- Progress: the dialog may show an indeterminate progress state while awaiting `RenameWorkflowAsync`; controls stay disabled until the result returns; active state changes invalidate submission.
- Busy and collision never close the dialog and never refresh the list.
- Recovery is idempotent: a repeated attempt or a `RecoverPendingRenameAsync` call after a restored inventory reports success with no workflow name.

## Blocked local CI gate (T019 open)

`pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` fails before the library step:

1. Repository layout contract: `python -B eng/check-layout.py .` passes.
2. Spec Kit setup verification: `specify` is on PATH (`C:\Users\johnk\.local\bin\specify.exe`), so `tools/spec-kit/verify-setup.ps1` runs and stops at line 214: `Get-ChildItem .github/prompts` fails because `.github/prompts` does not exist.
3. `.github/prompts` was removed in commit `9ace67e` (retired prompt selectors) while `SpecKit_Setup.md` still lists 76 prompt selectors, and the verifier still checks `speckit.*.prompt.md` counts. This is the known mismatch described in `MTM_DeepSeek/SPEC-KIT.md`.
4. The Companion doctor reports 0 problems and 4 warnings (template/trace only).
5. `eng/verify-libraries.ps1 -Library Screenshots` run directly passes (exit 0).

Per `MTM_DeepSeek/SPEC-KIT.md` the failure is recorded and the card stays open: no prompt selector is recreated and no check is disabled. Recovery: reconcile `tools/spec-kit/verify-setup.ps1` with the intended installation in separate maintenance work, then rerun `python -B MTM_DeepSeek/tools/flow.py finish C02`.

## MCP usage

Dispositions for serena, microsoft-learn, context7, winapp and sonarqube are recorded in `mtm-mcp.json` beside this report. Summary: Microsoft Learn documented `File.Move`/`Directory.Move` failure on existing destinations and across volumes; Context7 resolved xUnit and returned generic async assertion patterns checked against the pinned xUnit 2.9.3 and FluentAssertions 8.10.0 APIs; Serena's C# symbol lookup was unavailable (no language server configured) and repository search plus local build/test were used; SonarQube has no project for this repository and local analyzers/tests were used; WinApp is out of scope for this Core-only card.

## Unresolved concerns

- Local CI gate blocked by the stale prompt-selector check in `tools/spec-kit/verify-setup.ps1`; card not marked verified.
- Companion doctor template warning: tasks.md phase headings are numbered phases with inline `[US#]` tags rather than "User Story" headings.
- Reviewer minor notes listed above (platform separators in rewritten embedded paths; recovery always rolls back; duplicated idempotent recovery call).
- AC11 remains PARTIAL (unrelated to this card and not advanced).
