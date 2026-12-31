# Implementation Plan: Versioned manifest and capture modes

## Technical Context
- Core models: `Model_WorkflowScreenshotManifest`, `Model_WorkflowScreenshotVideoMetadata`, `Enum_WorkflowScreenshotCaptureMode`, `Model_WorkflowScreenshotWorkflowPaths`.
- Core services: `Service_WorkflowScreenshotManifestStore`, `Service_WorkflowScreenshotWorkspace`, `Helper_WorkflowScreenshotName`.
- Tests: `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotManifestTests.cs` using xUnit + FluentAssertions.

## Constitution Check
| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — changes only in platform-neutral Core. |
| II. Naming and Namespace Discipline | PASS — new types use repository prefixes and folder namespaces. |
| III. WinUI 3 View Purity | PASS — no XAML/view changes. |
| IV. Offline, Local-Only and Privacy Safe | PASS — local JSON only; notes are optional; no network. |
| V. Test-Backed Behaviour | PASS — six focused manifest/path tests cover v2, v1 migration, casing, units, mixed states and future versions. |
| VI. Small, Complete, Documented Surfaces | PASS — manifest store diagnostics and additive path properties; no documented format removed. |
| VII. Build and Platform Constraints | PASS — .NET 10, no new packages, no warnings. |

MTM-CONSTITUTION: PASS

## Scope and Approach
1. Extend manifest model and JSON enum mapping (`screenshots`/`video`).
2. Add video/controls paths to the paths record and mode-aware workspace overload; keep screenshot paths unchanged.
3. Make manifest load read-only with clear validation, and upgrade to v2 only on Save.
4. Add tests and run the Screenshots suite.

## Rollback
Revert the Core model/store/workspace/helper edits and delete the new test file; v1 manifests remain readable.
