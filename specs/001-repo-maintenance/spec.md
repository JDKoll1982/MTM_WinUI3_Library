# Feature Specification: Repository maintenance foundation

## Overview
Prepare the shared maintenance assets for both MTM_WinUI3_Library libraries: scoped instruction files, development skills, documentation guides, CI workflow, layout verification and the active Wayfinding source tripwire. This is the additive baseline for later feature work.

## User Scenarios & Testing
1. A developer opens the repository and finds scoped instructions for Factory Wayfinding, Workflow Screenshots and shared maintenance under `.github/instructions`.
2. A developer finds root development skills under `.github/skills` that describe the installed APIs and current guides instead of the historical starter locations.
3. CI runs the Workflow Screenshots build/tests and the Wayfinding guard from `eng/wayfinding/guard.py`.
4. The layout checker validates the expected repository structure and reports stale guidance.

## Requirements
- **A02.01**: Preview `tools/stage.py .` and `--check-patches` before writing; compare existing `.github` items.
- **A02.02**: Stage all 16 additive payload files; preserve root solution, project references, `.specify`, generated wrappers, agents, prompts, hooks, VS Code settings and existing work; adapt casing for Skills folders.
- **A02.03**: Apply patches 06 and 07 individually; remove obsolete host recommendations for workflow detection configuration; verify both library skills describe the installed API.
- **A02.04**: Make `eng/wayfinding/guard.py` the active CI path; run `eng/check-layout.py .` and record migration adjustments.

## Success Criteria
- All 16 payload files exist at their intended paths and match the payload byte-for-byte.
- Patches 06 and 07 are applied cleanly (or ported equivalently) and `git apply --check --reverse` matches.
- `eng/check-layout.py .` passes, along with the repository build, tests and setup verification.

## Assumptions
- The historical archive folders (`docs/MTM_Capture_Window_v2`, `MTM_Screenshot_Review_v3`, `MTM_Screenshot_Toolkit`, `MTM_Wayfinding_Starter`) remain untouched by this card.
