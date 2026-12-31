# Implementation Plan: Semantic interaction log foundation

## Technical Context
- Core models: `Model_WorkflowScreenshotActivityLog` (schemaVersion 2, `Interaction` category, `ControlId`, `Redacted`), new `Model_WorkflowScreenshotControlsFile` / `Model_WorkflowScreenshotControlDescriptor` (short JSON keys t/n/id/c/r/w via JsonPropertyName).
- Core services: new `Service_WorkflowScreenshotControlRegistry` (short IDs c1..cN, dedupe, resume seeding), `Service_WorkflowScreenshotControlsStore` (atomic save, schema validation), `Helper_WorkflowScreenshotEventSanitizer` (labels, messages, severity, property keys/values, exception bodies); extended `Service_WorkflowScreenshotSession` (schema 2 log, controls persistence, generation-ordered snapshots, separate `LastActivityError`/`LastControlsError`); sanitized `RecordAppLogEvent` in the WinUI service.
- Tests: `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotSemanticLogTests.cs` (xUnit + FluentAssertions), plus internal `InternalsVisibleTo` and a write fault injector for deterministic IO failures.

## Constitution Check
| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — models, registry, store, sanitizer and session ordering live in platform-neutral Core; UI only forwards sanitized host events. |
| II. Naming and Namespace Discipline | PASS — new types use existing prefixes and folder namespaces; async methods unaffected. |
| III. WinUI 3 View Purity | PASS — no view changes in this card. |
| IV. Offline, Local-Only and Privacy Safe | PASS — local sidecars only; host exception bodies redacted; sensitive property keys and secret assignments redacted; no unrestricted typing or text stream introduced. |
| V. Test-Backed Behaviour | PASS — 13 focused tests cover schema v2, fixture comparison, registry identity/resume, missing controls, ordered writes, separate failures, old v1 sessions, late callbacks and simultaneous stop. |
| VI. Small, Complete, Documented Surfaces | PASS — additive models with schema constants; existing activity filename and reader compatibility retained. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, no new packages, 0 warnings/errors. |

MTM-CONSTITUTION: PASS

## Scope and Approach
1. Extend activity model to schema 2 and add controls descriptor model.
2. Add sanitizer, controls store and registry with stable short IDs and resume seeding.
3. Rework session Start/SaveActivityLog/Stop for ordered atomic writes (controls before activity), generation-based flush ordering, separate diagnostics and start rollback.
4. Sanitize `RecordAppLogEvent`; add tests; run local CI gate.

## Rollback
Revert Core model/service changes, session rewrite, sanitizer usage and remove the new test file; manifests/settings unchanged.
