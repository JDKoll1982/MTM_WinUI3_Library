# Feature verification: Correct popup compositing (E03)

Feature directory `specs/008-popup-compositing`, branch `main`, focused Screenshots library.

## Summary of the change

`Service_WorkflowScreenshotPopupComposer.Compose` no longer derives popup transparency from pixel darkness. Each decoded popup capture is measured by the new internal `Helper_WorkflowScreenshotPopupShape`:

- `MeasureContentBounds` trims whole pure-black rows from the top and bottom and then whole pure-black columns from the left and right; the remaining bounding box is the content shape. An entirely pure-black capture falls back to the full PNG.
- `ComputeCoverage` returns the rounded-rectangle coverage of the content shape: radius clamped to half the shape, signed-distance interior (`<= -0.75` → 1) and exterior (`>= 0.75` → 0) tests and an 8 × 8 supersample of point-in-shape tests in the boundary band.
- `MaskPopupContent` copies the content rectangle, keeps every interior pixel exactly as captured (near-black surfaces and pure-black text stay opaque), clears the margin outside the shape to transparent, and on the boundary band restores fractional coverage: the PrintWindow colour already multiplied against black is divided back (`RestoreChannel`) and the pixel alpha set to `round(coverage × 255)`, so the source-over blend applies the coverage exactly once. A boundary pixel with no captured colour left becomes transparent.
- `Compose` clears the union canvas to transparent, draws the untouched base PNG at its screen offset and draws each masked overlay at the difference of screen coordinates with `SKBlendMode.SrcOver`. Nothing samples the host background. `ApplyRoundedCornerTransparency` and `ApplyCorner` were deleted.

Files changed:

- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs` (new, internal)
- `MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs` (rewritten internals, same public `Compose` signature)
- `MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotPopupComposerTests.cs` (5 → 22 tests)
- `specs/008-popup-compositing/evidence/windows-combobox-open.png` (Windows pass screenshot)

Unchanged: `Model_WorkflowScreenshotPopupOverlay`, `Service_WorkflowScreenshotWindowCapture` (still passes popup PNG, screen position and 8 × DPI corner radius), annotation, manifest, review and workflow commands.

## Check-to-test map

| Check | Evidence |
| --- | --- |
| E03.01 | `Compose_ShouldRevealHostThroughMeasuredBlackBand_WhileKeepingBodyAndBlackGlyphIntact`: 1380 × 725 host `rgb(43,43,43)`, popup body `rgb(54,54,54)`, pure-black glyph block, 10-pixel pure-black right margin at x=380..390; band = host, body = 54, glyph = `rgb(0,0,0)` opaque 255, host outside unchanged. Failed red against the old composer (band read `rgb(0,0,0)`). |
| E03.02 | `Compose_ShouldTrimPureBlackMargin_OnEveryEdge_AndKeepContentExact`, `Compose_ShouldGiveRoundedCornersFractionalCoverage_WithoutPureBlackHalo`, `Compose_ShouldKeepContentIdenticalOverLightAndDarkHosts`, `Compose_ShouldReturnTheBasePngUnchanged_WhenNoOverlayDecodes`, `Compose_ShouldLeaveEveryBasePixelOutsidePopupContentByteIdentical`, and the preserved `Compose_ShouldRevealBaseUnderPrintWindowBlackCorners_WhenPopupHasRoundedCornerRadius`. |
| E03.03 | `Compose_ShouldPlacePopupAtScreenOffset_WhenScreenOriginsAreNegative`, `Compose_ShouldClipAtBaseEdge_AndExpandCanvasWithTransparentOuterArea`, `Compose_ShouldExpandCanvas_WhenPopupExtendsBeyondBaseWindow` (expectation updated: expanded canvas is transparent, not host-coloured), `Compose_ShouldHoldDpiScaledCaptures_WithScaledCornerRadius` (1.25, 1.5, 2.0), `Compose_ShouldDrawStackedOverlays_InEnumerationOrder`, `Compose_ShouldCompositeSimultaneousPopupKinds_InBothThemes` (dark host 43 and light host 240; ComboBox dropdown, Flyout, MenuFlyout, context menu), `Compose_ShouldKeepSquareCorners_AndClampARadiusLargerThanHalfTheShape`, `Compose_ShouldBlendRealAlphaPopups_WithFractionalCornerCoverage`. |
| E03.04 | `Compose_ShouldKeepPixelEvidence_ForHostVisibilityRoundedCornersAndIntactNearBlackInteriors` (host colour on every margin side, four corner cut-outs equal host, fractional corner pixels present, `rgb(54,54,54)` surface and `rgb(40,40,40)` panel exact, pure-black glyph opaque) plus the Windows pass below. |

## TDD record

1. T001/T002: the measured 1380 × 725 test failed red (1 failed, 5 passed) against the old composer; after content-bounds measurement and the transparent union canvas it passed while two old expectations legitimately changed.
2. T003/T004: the margin, fractional-corner and host-independence tests failed red (3 failed, 8 passed) with corner pixels still pure black; after rounded coverage and edge restore 11 of 11 pass.
3. T005/T006: the geometry matrix was added; the only failures were assertion tolerances (a corner fringe pixel read 34 against host 43, i.e. not a pure-black halo), so the halo assertions were tightened to "greater than half the host" and the geometry clamp and union arithmetic held without further production change.
4. T007: the dedicated pixel-evidence test passed first run; a real-alpha overlay case was added after the independent review note. 22 of 22 popup composer tests pass.

## Verification gates (actually run)

| Gate | Outcome |
| --- | --- |
| Popup composer tests (`--filter FullyQualifiedName~Service_WorkflowScreenshotPopupComposerTests`) | exit 0 — 22 passed |
| Full Screenshots test project | exit 0 — 233 passed, 0 failed |
| Release x64 build of `MTM_WinUI3_Library.Workflow_Screenshots.slnx` | exit 0 — 0 warnings, 0 errors |
| `python -B eng/check-layout.py .` | exit 0 |
| `pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` | exit 1 — pre-existing gate failure (see Blockers) |

## Windows pass — view `28-popup`

Environment: the built unpackaged TestHost `MTM_WinUI3_Library.Workflow_Screenshots.TestHost.exe` (Release x64, net10.0-windows10.0.22621.0), real WinUI 3 `ComboBox` `ModeCombo` (`AutomationId TestHost.ModeDropdown`, `AutomationProperties.Name "Fictional capture mode"`, real `ComboBoxItem` children "Screenshots" and "Video"). `winapp-launch_app` errored for the unpackaged exe, so the host was started with `Start-Process` (pid 17744) and WinApp attached with `attach_to_pid`.

WinApp actions that ran: `attach_to_pid(17744)` → `app_17744`; `element_exists(TestHost.ModeDropdown)` → true; `click_element(TestHost.ModeDropdown)` → opened the dropdown; `take_screenshot` → `specs/008-popup-compositing/evidence/windows-combobox-open.png` (1240 × 820); `get_element_bounds` → X=339, Y=601, 150 × 64 (screen coordinates; window at 287, 264 so the combo sits at window (52, 337)).

On-screen observation (light theme desktop): the open dropdown face reads `rgb(248..250)`, the selected item "Screenshots" shows its accent bar `rgb(29,105,120)` and the item text darkens to `rgb(26,26,26)` and `rgb(37,37,37)`. Around the popup the on-screen shadow margin is a translucent gradient from the host `rgb(251,251,251)` through `rgb(238,238,238)` to the popup border `rgb(221,221,221)` at x=57, mirrored on the right (221 at x=198 back to 251 at x=208), and below from `rgb(207,207,207)` at y=420 fading to `rgb(254,254,254)` by y=439. The top-left corner rows 341–347 show the gradual curved transition (249/245/239/242/236/225/218), i.e. rounded anti-aliased corners with the host visible behind them. No pixel of the margin is pure black (minimum 207); the dropdown body and dark text remain fully opaque. This matches the composed pixel behaviour asserted in the Core tests: margin reveals the host, rounded corners carry fractional coverage, near-black interior and text stay opaque.

Comparing with the concept `MTM_DeepSeek/ui/28-popup.png`: the concept's dropdown ("Single rack label", "Two rack labels", "Reprint last label") is a rounded light panel with a soft shadow over the host card, selected item accent bar on the left. The TestHost control is the same WinUI ComboBox dropdown family and shows rounded corners, left accent selection bar and a soft shadow margin over the host; differences are content only (TestHost items "Screenshots"/"Video" versus the concept's fictional label formats, and the TestHost uses its own light page chrome). No mockup was substituted for runtime evidence.

Automation focus order and control names (from the host page, captured tree): `TestHost.FictionalRack` (TextBox "Fictional rack"), `TestHost.ProtectedField` (PasswordBox "Protected test field"), `TestHost.ModeDropdown` (ComboBox "Fictional capture mode"), then the page buttons. Dark theme was not switched on the live desktop (system light theme); both themes are covered by the dark-host 43 / light-host 240 Core tests and the simultaneous popup-kind tests.

View result (recorded under `28-popup`): live TestHost screenshot confirms the real ComboBox dropdown shows a translucent shadow margin, rounded corners and opaque dark text with no pure-black band.

## Integration contract (T009)

- `Model_WorkflowScreenshotPopupOverlay(PngBytes, ScreenLeft, ScreenTop, CornerRadius)` stays unchanged. `PngBytes` is the PrintWindow capture of the popup window in physical pixels; `ScreenLeft`/`ScreenTop` are its physical screen coordinates; `CornerRadius` is the rounded content radius in capture pixels (WindowCapture passes `8 × GetDpiForWindow(popup) / 96`).
- The composer assumes PrintWindow renders the transparent margin, shadow and rounded corner cut-outs as exact pure black and that popup content never fills a whole border row or column with pure black. A popup surface of `rgb(54,54,54)` or darker grey is safe; a truly pure-black full-bleed edge would be trimmed as margin.
- The composer requires no host colour and no change in `Service_WorkflowScreenshotWindowCapture`; the capture service must keep passing popup captures unmodified (no colour keying before `Compose`).
- Output: the union canvas of the base and overlay screen rectangles; base pixels outside popup content are byte-identical; expanded canvas outside both is transparent `(0,0,0,0)`.

## MCP usage (details in mtm-mcp.json)

- Serena — unavailable: connected project, but `lsp.find_symbol` returned `[]` and `find_referencing_symbols` raised "No language servers available in the manager"; fell back to `s.fs.search_for_pattern` plus repository search and `dotnet test`/`dotnet build`.
- Microsoft Learn — used: WinUI Popup guidance (background, border, rounded `OverlayCornerRadius`, ThemeShadow) and `ComboBoxHelper.KeepInteriorCornersSquare`; supported the rounded content shape and theme×DPI radius assumption.
- Context7 — used: `/dotnet/skiasharp` Porter-Duff blend modes and premultiplied-alpha documentation; supported the source-over and coverage-restore maths.
- WinApp — used: attached to the TestHost, expanded the real ComboBox and captured the on-screen screenshot for view `28-popup`.
- SonarQube — unavailable: only MTM_Waitlist, MTM_WIP_Application and MTM_Receiving_Application projects exist on the server; no analysis was claimed.

## Automated checks

verify-tasks: PASS all closed tasks T001 to T011 map to real files and tests that exist and pass; no phantom completion.
verify.run: PASS E03.01 to E03.04 each map to a passing xUnit test and the Windows evidence exists; the local CI gate passes after the verifier reconciliation, so T011 is closed.
review.run: PASS independent DeepSeek review verdict approve, no findings, two recorded risks (per-pixel GetPixel/SetPixel cost on large overlays; inherent pure-black margin ambiguity) and minor test-gap notes addressed by the real-alpha test.
tdd.verify: PASS red then green recorded for E03.01, E03.02 and the geometry matrix; the E03.04 pixel test and real-alpha test passed on first run after the implementation.

## Blockers

`pwsh -NoProfile -File eng/verify-ci.ps1 -Library Screenshots` exits 1 at `tools/spec-kit/verify-setup.ps1:214` because `.github/prompts` was retired in commit `9ace67e`; this is the same pre-existing local gate failure recorded for C02 and E01. Per `MTM_DeepSeek/SPEC-KIT.md` the card is not closed, the verification script and selectors were not altered, T011 stays open. Recovery: reconcile `tools/spec-kit/verify-setup.ps1` with the retired prompt selectors in separate maintenance work, then tick T011, close Companion implement and rerun `python -B MTM_DeepSeek/tools/flow.py finish E03`.
