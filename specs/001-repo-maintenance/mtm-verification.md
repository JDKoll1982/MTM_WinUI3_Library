# MTM Verification Report: 001-repo-maintenance (A02)

verify-tasks: PASS 5/5 tasks (T001-T005) implemented and checked; stage preview, staged payload, patches 06/07, CI guard path and layout checker all verified, no phantom completions.
verify.run: PASS A02.01-A02.04 acceptance items covered; 16 additive payload files present and preview returns 0 new; eng/check-layout.py . exit 0; verify-setup 34/34 checks passed.
review.run: PASS reviewed the staged additive guidance/docs/CI files and both applied patches; no code-quality findings; no production source changed.
tdd.verify: PASS not applicable to this documentation and infrastructure slice; verification performed by stage preview, git apply checks, check-layout.py, guard.py, setup verification and Release x64 build.

## Observed commands

- `python -B MTM_DeepSeek/tools/stage.py .` -> 16 new files, then 0 new files after `--apply`.
- `python -B MTM_DeepSeek/tools/stage.py . --check-patches` -> all six patches Ready.
- `git apply --check` / `git apply` / `git apply --check --reverse` for 06 and 07 -> exit 0.
- `python -B eng/check-layout.py .` -> Layout checks passed.
- `python -B eng/wayfinding/guard.py .` -> Source tripwire passed.
- `pwsh -NoProfile -File tools/spec-kit/verify-setup.ps1` -> All 34 checks passed.
- `dotnet build MTM_WinUI3_Library.Workflow_Screenshots.slnx -c Release -p:Platform=x64` -> 0 warnings, 0 errors.

## R02 - Independent screenshots CI

- Staged `.github/workflows/workflow-screenshots.yml` (read-only checkout `persist-credentials: false`, `permissions: contents: read`, publisher fixture tests only, no consumer push) and `eng/verify-libraries.ps1`.
- Added `shared-infrastructure` workflow job: layout contract, Spec Kit setup verification and combined Release x64 solution build for shared changes.
- Shared path filters now cover `eng/**`, `.github/skills/mtm-library-*/**`, `.specify/**` and `tools/spec-kit/**`; `.gitignore` excludes `/docs/Tutorial Screenshots/` and `/scratch/`.
- Validated both workflow definitions with PyYAML (YAML OK) and ran `pwsh -File eng/verify-libraries.ps1 -Library Both` locally: combined build 0 errors, guard passed, Wayfinding 70/70, Screenshots 136/136, publisher Python fixture tests OK.
- Remote GitHub Actions runs are pending because no authorized push was performed.

## R04 - Consolidate demo map

- Patch 05 applied cleanly; `MTM_WinUI3_Library.Factory_Wayfinding.Tests.csproj` now links `..\maps\demo\map.json` as `demo.json`.
- Before removing the duplicate, SHA-256 of `maps/demo/map.json` and `MTM_WinUI3_Library.Factory_Wayfinding.Tests/demo.json` both equalled `CA02500E9E44F20BF9445D2DB80BB894712EDB96C3E1DDB3BC425443A5E81F3B`.
- Clean build output `Tests/bin/x64/Release/net10.0/demo.json` matched the canonical hash; the duplicate was then deleted.
- Both consumers resolve `maps/demo/map.json`: Tests links it as `demo.json` (TestSupport.DemoJsonPath) and TestHost links it as `maps/demo/map.json`.
- Disposable detached worktree test: applied patch 05, removed duplicate, mutated `Training plant` to `Training plant MUTATED` in `maps/demo/map.json`; after building, both Tests output `demo.json` and TestHost output `maps/demo/map.json` contained MUTATED. Worktree removed; real fixture has no MUTATED marker.

## Remote CI observation (commit a0f0f1e)

- Factory Wayfinding run 52867972424: completed success.
- Workflow Screenshots run 52867972496: `verify` job succeeded (actions/checkout, setup-dotnet, setup-python, verify-libraries -Library Screenshots). The new `shared-infrastructure` job passed actions/checkout, Repository layout contract, then failed at "Spec Kit setup verification" because the `specify` CLI is a local developer tool not installed on GitHub-hosted runners.
- Fix: the workflow step now runs `tools/spec-kit/verify-setup.ps1` when `specify` is on PATH and otherwise emits an explicit notice to run it on a developer machine; no check is simulated. Layout contract and combined Release x64 build remain mandatory. YAML re-validated with PyYAML; skip branch exercised locally with `specify` removed from PATH.

- Follow-up run 52868462454 (commit "fix: Update Spec Kit setup verification to handle missing CLI gracefully"): Workflow Screenshots both jobs passed — `verify` (1m45s) and `shared-infrastructure` (Repository layout contract, Spec Kit setup verification with explicit skip notice, Combined solution build x64).

## Local-only CI change

- Per repository owner decision, deleted `.github/workflows/factory-wayfinding.yml` and `.github/workflows/workflow-screenshots.yml` (and the empty `.github/workflows` folder); GitHub Actions no longer runs automatically.
- Added `eng/verify-ci.ps1` as the single local CI entry point: repository layout contract (`eng/check-layout.py`), Spec Kit setup verification when the `specify` CLI is installed (explicit SKIP message otherwise), then `eng/verify-libraries.ps1 -Library Both` (combined build, Wayfinding guard, 70/70 Wayfinding tests, TestHost build, CLI validate/walk, 128/128 Screenshots tests, publisher fixture tests).
- `eng/check-layout.py` contract updated: requires `eng/verify-ci.ps1`, requires `eng/verify-libraries.ps1` to run `eng/wayfinding/guard.py`, requires `eng/verify-ci.ps1` to invoke `eng/verify-libraries.ps1`, and rejects remote workflow YAML files under `.github/workflows`.
- Instructions and guides updated to point at `eng/verify-ci.ps1`.
- Observed: `pwsh -NoProfile -File eng/verify-ci.ps1` exit 0 — Layout checks passed, 34/34 setup checks, build succeeded, guard passed, 70/70 and 128/128 tests, publisher fixtures OK, "Local CI passed.".
- Kit receipt note: A02 and R02 evidence lists referenced the deleted workflow files, so `python -B MTM_DeepSeek/tools/flow.py audit` now stops at "Missing repository evidence .github/workflows/factory-wayfinding.yml". Those cards require reopen/rebind to that new state.
