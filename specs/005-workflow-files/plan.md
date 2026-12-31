# Implementation Plan: Safe workflow discovery and management operations

## Technical Context
- New Core models: `Model_WorkflowScreenshotWorkflowSummary`, `Model_WorkflowScreenshotWorkflowListResult`, `Model_WorkflowScreenshotManagementResult`, `Model_WorkflowScreenshotStepEditRequest`, `WorkflowScreenshotManagementException`, `WorkflowScreenshotOutputLockedException`.
- New Core services: `Service_WorkflowScreenshotOutputLock` (per-output-root semaphore + temp lock file), `Service_WorkflowScreenshotWorkflowCatalog` (safe read-only listing with diagnostics), `Service_WorkflowScreenshotWorkflowCommands` (shared command layer with validation, lock, busy recheck).
- WinUI service: `IService_WorkflowScreenshotService` extended with `ListWorkflows`, `ResumeWorkflowAsync`, `RenameWorkflowAsync`, `DeleteWorkflowAsync`, `EditWorkflowStepsAsync`, `EditWorkflowDetailsAsync`, `OpenReviewAsync`; `Service_WorkflowScreenshots` delegates to the command layer, acquires the output lock during `StartSessionAsync`, and reports busy state.
- Tests: `Service_WorkflowScreenshotWorkflowCommandsTests` (xUnit + FluentAssertions).

## Constitution Check
| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — catalog, lock and command layer are platform-neutral Core; service only exposes delegates. |
| II. Naming and Namespace Discipline | PASS — repository prefixes and folder namespaces retained. |
| III. WinUI 3 View Purity | PASS — no view changes in this card. |
| IV. Offline, Local-Only and Privacy Safe | PASS — local filesystem only; path escape, linked folders and unowned targets are refused. |
| V. Test-Backed Behaviour | PASS — 14 focused tests cover listing, legacy/malformed/inaccessible/linked data, delete/rename/details safety, busy refusal and racing lock serialization. |
| VI. Small, Complete, Documented Surfaces | PASS — additive models and interface members; existing service contract untouched. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, no new packages, 0 warnings. |

MTM-CONSTITUTION: PASS

## Scope and Approach
1. Add discovery models and safe catalog.
2. Add output-root lock and shared command layer with validation and busy recheck.
3. Extend service surface and start-session lock; add tests.
4. Full transactional rename (C02), step editing (C03) and lifecycle/resume cards harden the command implementations.

## Rollback
Revert Core additions, interface/service extensions and remove the new test file.
