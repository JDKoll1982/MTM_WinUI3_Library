# Tasks: Correct popup compositing

Task lines keep the plain `- [ ] T###` form the repository closeout checker reads; wave headings and join lines give the dependency order.

## Phase 1: Setup

None: the Core helper and service folders, the Screenshots test project with xUnit, FluentAssertions and SkiaSharp, and the local CI script already exist.

## Phase 2: US1 (P1) — The measured black-band case is reproduced

- [x] T001 [US1] Add the measured-case reproduction test for E03.01: host PNG 1380 x 725 at rgb(43,43,43); popup PNG whose body is rgb(54,54,54) with pure-black glyph pixels and a 10-pixel pure-black right margin placed so the margin lands on x=380..390; assert the band pixels equal the host rgb(43,43,43), the body equals rgb(54,54,54), the glyph equals opaque rgb(0,0,0), and a host pixel outside the popup is unchanged (data-model.md Content bounds; Composition pipeline steps 1 to 6) · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotPopupComposerTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T002 [US1] Implement content-bounds measurement in Helper_WorkflowScreenshotPopupShape (trim whole pure-black top and bottom rows, then whole pure-black left and right columns; fall back to the full PNG when nothing remains) and rewrite Compose to clear pixels outside the measured content bounds, clear the union canvas to transparent, draw the base at its screen offset and draw each masked overlay source-over (data-model.md Content bounds Trim order, Pure black, Empty result) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs

**Checkpoint**: the measured 1380 x 725 case shows the host through x=380..390 with the body and pure-black glyph intact (E03.01).

## Phase 3: US2 (P1) — Outer margin is isolated from content by shape, not colour

- [x] T003 [US2] Add the shape and blend tests for E03.02: pure-black margin trimmed on each single edge and on all four edges; near-black surface rgb(54,54,54) and pure-black glyph pixels stay opaque and exact; rounded corner boundary pixels strictly between surface and host with no pure-black halo; the same popup over a light host rgb(240,240,240) and a dark host rgb(43,43,43) keeps identical content and host-dependent margin; base pixels outside popup content are byte-identical and the base PNG array is returned unchanged when there are no decoded overlays; a popup drawn with real transparent pixels keeps its alpha; expanded canvas outside the base and the popup content is transparent (data-model.md Coverage mask, Composition pipeline steps 3 to 5) · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotPopupComposerTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T004 [US2] Implement rounded-rectangle coverage in Helper_WorkflowScreenshotPopupShape (radius clamped to half the content shape, signed-distance interior and exterior tests, 8 x 8 supersample in the boundary band) and in the composer restore fractional edge coverage (straight colour = stored / coverage clamped to 255, alpha = round(coverage x 255)) blended source-over in screen coordinates; delete ApplyRoundedCornerTransparency, ApplyCorner and the base bottom-left background sampling (data-model.md Coverage mask values and geometry rules) · MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs

**Checkpoint**: margin reveals the host, rounded corners are anti-aliased, near-black interiors are intact, the base capture is unchanged (E03.02).

## Phase 4: US3 (P2) — Geometry held for every popup and window arrangement

- [x] T005 [US3] Add the geometry tests for E03.03: a popup clipped at and extending over the base edge expands the canvas; negative multi-monitor origins place base and popup at the difference of screen coordinates; captures at 125, 150 and 200 percent scale with scaled radius keep the mask aligned to the content; three stacked overlays draw in z-order; simultaneous ComboBox dropdown, Flyout, MenuFlyout and context menu overlays in light and dark themes; square corners (radius 0) and a radius larger than half the shape stay valid (data-model.md Coverage mask geometry rules; Composition pipeline step 2) · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotPopupComposerTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T006 [US3] Fix the geometry cases T005 exposes so every arrangement passes: exact union arithmetic for negative and expanded origins, radius clamp to half the measured content shape and binary coverage for square corners · MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs, MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs

**Checkpoint**: every popup arrangement composites correctly (E03.03).

## Phase 5: US4 (P1) — Pixel proof and the Windows pass

- [x] T007 [US4] Add the E03.04 pixel assertions as dedicated named checks: host colour visible across the whole revealed margin, rounded corner pixels strictly between host and surface with no pure-black halo, and near-black and pure-black interior pixels exact and opaque · MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotPopupComposerTests.cs

**⟶ Wait for Wave 1 to finish, then:**

- [x] T008 [US4] Windows pass: build the TestHost Release x64, launch it with WinApp, expand the real ComboBox TestHost.ModeDropdown, take the on-screen screenshot, compare it with the composed capture, and record control names, automation focus order, differences and observed behaviour under view 28-popup with the screenshot as evidence · specs/008-popup-compositing/mtm-verification.md, specs/008-popup-compositing/evidence/

**Checkpoint**: pixels and the live Windows observation agree with the on-screen popup (E03.04).

## Phase 6: Polish

- [x] T009 Document the popup compositing integration contract in the feature report: overlay fields, the PrintWindow pure-black margin assumption, coverage restoration and what WindowCapture must keep passing · specs/008-popup-compositing/mtm-verification.md

**⟶ Wait for Wave 1 to finish, then:**

- [x] T010 Run verify-tasks, verify.run, review.run and tdd.verify locally for this feature and record their PASS lines with observations in the report · specs/008-popup-compositing/mtm-verification.md

**⟶ Wait for Wave 2 to finish, then:**

- [x] T011 Validate against Success Criteria: focused popup composer tests, full Screenshots test project, Release x64 build with zero warnings and `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots`; record counts and the five MCP dispositions in mtm-verification.md and mtm-mcp.json · specs/008-popup-compositing/mtm-verification.md, specs/008-popup-compositing/mtm-mcp.json

## Dependencies & Execution Order

- US1 (T001 test then T002 bounds and transparent union canvas) → US2 (T003 shape and blend tests then T004 rounded coverage and removal of the colour key) → US3 (T005 geometry tests then T006 geometry fixes) → US4 (T007 pixel assertions then T008 Windows pass) → Polish (T009 → T010 → T011).
- Inside each story the test task runs first and fails before its implementation wave; T001, T003, T005 and T007 share the composer test class, so each runs after the previous story's implementation lands.
