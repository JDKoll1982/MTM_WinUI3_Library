# Verification gate — MTM_WinUI3_Library

- Run `pwsh -NoProfile -File engerify-ci.ps1` from the repo root. It is the single local-only gate, timed with numbered progress and non-zero exit on first failure.
- Stages:
  1. `python -B eng/check-layout.py .` (layout contract; also rejects workflow YAML under `.github/workflows`).
  2. `eng/verify-libraries.ps1 -Library Both` — Release x64 solution build, Wayfinding tests (89), Screenshots tests (269), Wayfinding guard, Wayfinding TestHost build, CLI validate/walk, Screenshot publisher script tests.
  3. `dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx --verify-no-changes`.
  4. `tools/spec-kit/verify-setup.ps1` when `specify` is installed (33 checks).
- Focused variants: `-Library Wayfinding` or `-Library Screenshots`; focused tests with `dotnet test ... -c Release -p:Platform=x64 --filter ...`.
- Observed 2026-12-31: total 56.3s warm (78.9s first run); build 0 warnings/0 errors; format exit 0; all 33 Spec Kit checks passed.
- Rule: never report done without running the gate and pasting exit code, stage timings, warning counts and skipped/blocked checks. Re-read the full diff fresh and list defects before finishing.
- No hosted CI; `eng/verify-ci.ps1` is local only.