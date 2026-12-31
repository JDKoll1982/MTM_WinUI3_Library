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
