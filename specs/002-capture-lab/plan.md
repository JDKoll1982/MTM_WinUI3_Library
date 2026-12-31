# Implementation Plan: Isolated capture testing laboratory

## Technical Context
- New project `MTM_WinUI3_Library.Workflow_Screenshots.TestHost` targeting `net10.0-windows10.0.22621.0`, minimum 17763, x64 WinExe.
- Reuses `AddWorkflowScreenshots`, `IService_WorkflowScreenshotService` and `WorkflowScreenshotTitleBarButton`; custom `TestHostSettingsStore`/`TestHostFixture` route output to `%TEMP%\MTM_WinUI3_Library\Workflow_Screenshots_TestHost\{guid}\captures`.
- Test fixtures live in `MTM_WinUI3_Library.Workflow_Screenshots.Tests/TestSupport`.

## Constitution Check
| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — test host is separate; no host code added to Core or library. |
| II. Naming and Namespace Discipline | PASS — new project/type names match repository prefixes and namespaces match folders. |
| III. WinUI 3 View Purity | PASS — layout uses theme resources, responsive two-column grid with MinWidth, automation names/IDs. |
| IV. Offline, Local-Only and Privacy Safe | PASS — all output in private temp root, static fictional labels, protected field value never displayed or logged. |
| V. Test-Backed Behaviour | PASS — deterministic clock/frame source/media sink fixtures covered by focused xUnit + FluentAssertions tests. |
| VI. Small, Complete, Documented Surfaces | PASS — launch instructions documented in docs/workflow-screenshots/README.md. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, Windows App SDK 2.7.0, no new warnings. |

MTM-CONSTITUTION: PASS

## Scope and Approach
1. Add TestHost project files and project reference to the combined solution.
2. Run the host to confirm clean startup and clean up the temporary root.
3. Add Core test fixtures and tests; run Screenshots tests and layout check.
4. Roll back by removing the new project folder, solution entry, fixture file and test file.

## Ownership
`MTM_WinUI3_Library.Workflow_Screenshots.TestHost/**`, `MTM_WinUI3_Library.Workflow_Screenshots.slnx`, `MTM_WinUI3_Library.Workflow_Screenshots.Tests/TestSupport/**`, `.gitignore`, `docs/workflow-screenshots/README.md`.
