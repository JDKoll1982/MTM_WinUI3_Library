# Implementation Plan: Repository maintenance foundation

## Technical Context
- Repository: MTM_WinUI3_Library, .NET 10, x64 Windows, seven existing guidance skills, one CI workflow.
- Inputs: `MTM_DeepSeek/payload` (16 additive files), patches `06-host-skills.patch` and `07-wayfinding-tool-paths.patch`.
- Tooling: `python -B MTM_DeepSeek/tools/stage.py .`, `git apply`, `python -B eng/check-layout.py .`, `dotnet build`, `dotnet test`, `pwsh -File tools/spec-kit/verify-setup.ps1`.

## Constitution Check
| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — only repository guidance, CI and checks; no library/host boundary changes. |
| II. Naming and Namespace Discipline | PASS — no production type changes. |
| III. WinUI 3 View Purity | PASS — no XAML/view changes. |
| IV. Offline, Local-Only and Privacy Safe | PASS — CI uses local synthetic fixtures and read-only checkout; no data leaves local machine. |
| V. Test-Backed Behaviour | PASS — maintenance changes verified by layout, setup, build and test commands. |
| VI. Small, Complete, Documented Surfaces | PASS — documentation and skills are updated to current guides. |
| VII. Build and Platform Constraints | PASS — x64 .NET 10; no new packages or warnings. |

MTM-CONSTITUTION: PASS

## Scope and Approach
1. Stage additive payload files after preview; never overwrite conflicts.
2. Apply patches 06 and 07 individually with `git apply --check` first.
3. Verify layout and run existing build/tests/setup verification.
4. Roll back by deleting only the staged additive files and reverting the two patches if needed.

## Ownership
- `.github/instructions/**`, `.github/skills/**`, `.github/workflows/**`, `docs/factory-wayfinding/**`, `docs/workflow-screenshots/**`, `eng/**`, `.github/workflows/factory-wayfinding.yml`.
