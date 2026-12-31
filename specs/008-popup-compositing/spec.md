# Feature Specification: Correct popup compositing

## What changes

Popup compositing stops guessing transparency from pixel colours and instead isolates the captured popup's real content shape from its opaque-black PrintWindow margin, then blends the content over the untouched base capture with restored fractional edge coverage and source-over in screen coordinates. Near-black interiors and pure-black popup text stay fully opaque while the margin and rounded corners reveal the host window behind them.

## User Scenarios & Testing

### User Story 1 - The measured black-band case is reproduced in a test (Priority: P1)

A saved capture of a 1380 × 725 host window shows a ComboBox dropdown body at `rgb(54,54,54)`, then a pure-black band across x=380..390, then the host window at `rgb(43,43,43)`. The same capture has pure-black text glyphs inside the popup body. A synthetic reproduction of that geometry must exist so every later change is judged against it.

**Why this priority**: the defect was measured on a real saved screenshot; without an exact reproduction the fix cannot be proven.

**Independent Test**: build a 1380 × 725 host PNG at `rgb(43,43,43)` and a popup PNG whose surface is `rgb(54,54,54)` with pure-black glyph pixels and a 10-pixel pure-black right margin, compose them with the popup placed so its margin lands on x=380..390, and assert the pixels of the band, the body, the glyph and the host.

**Acceptance Scenarios**:

1. **Given** the synthetic 1380 × 725 host and the popup described above, **When** the composer runs, **Then** every pixel of the band x=380..390 equals the host colour `rgb(43,43,43)`.
2. **Given** the same composition, **When** pixels inside the dropdown body are read, **Then** the surface is exactly `rgb(54,54,54)` and pure-black glyph pixels are exactly `rgb(0,0,0)` with full opacity.
3. **Given** the same composition, **When** a pixel of the host outside the popup is compared with the base capture, **Then** it is unchanged.

### User Story 2 - Outer margin is isolated from content by shape, not colour (Priority: P1)

PrintWindow renders a popup's transparent margin, shadow and rounded corner cut-outs as opaque pure black. The composer measures where the real content begins and ends, keeps everything inside that measured content shape fully opaque regardless of its colour, and makes everything outside it transparent so the host shows through. Along the rounded boundary each pixel gets its fractional coverage back and the result is blended source-over in screen coordinates.

**Why this priority**: this is the defect fix itself; chroma-keying black pixels would erase dark-theme content and pure-black text.

**Independent Test**: compose popups whose margin is pure black around a dark surface, a pure-black surface and a surface with pure-black glyphs; assert the margin reveals the host, the rounded corner pixels are a fractional blend of surface and host, and no interior pixel changes value.

**Acceptance Scenarios**:

1. **Given** a popup PNG with an all-black outer margin on one or more edges, **When** it is composited, **Then** only the margin becomes transparent and the content bounds are the bounding box of the non-margin pixels.
2. **Given** a popup whose surface is near-black or contains pure-black text, **When** it is composited, **Then** those pixels stay fully opaque with their exact captured colour.
3. **Given** a rounded content corner, **When** it is composited over a host, **Then** the boundary pixels carry fractional alpha between the surface and the host, there is no pure-black halo, and the corner is smooth and anti-aliased.
4. **Given** a host window in light or dark colours, **When** the same popup is composited, **Then** the result inside the popup content is identical and the margin equals whatever the base capture already contained, so the outcome does not depend on the host background.
5. **Given** a base capture, **When** popups are composited, **Then** every base pixel outside popup content is byte-identical to the input and the base PNG is returned unchanged when there are no usable overlays.

### User Story 3 - Geometry held for every popup and window arrangement (Priority: P2)

Compositing is exercised for popups that extend past the base window, for negative multi-monitor origins, for scaled (DPI) captures, for stacked z-order and for several simultaneous popups, across the ComboBox dropdown, Flyout, MenuFlyout and context menu surfaces in light and dark themes.

**Why this priority**: the geometry is screen-coordinate based and the defect was reported for several popup kinds; each arrangement must keep the mask aligned with the content.

**Independent Test**: compose synthetic captures for each arrangement and assert the popup content position, the revealed margin, stacked order and unchanged base.

**Acceptance Scenarios**:

1. **Given** a popup that extends past the base window edge, **When** it is composited, **Then** the canvas expands, popup content is placed at its screen position and the expanded area outside both captures is transparent rather than a colour sampled from the host.
2. **Given** negative screen origins (a monitor left of or above the primary), **When** base and popup are composited, **Then** every pixel lands at the difference of screen coordinates.
3. **Given** a popup captured at 125, 150 or 200 percent scale, **When** it is composited, **Then** the corner radius and content bounds scale with the capture and the mask still matches the captured content.
4. **Given** two or three simultaneous popups, **When** they are composited in enumeration order, **Then** later overlays draw over earlier ones with the same margin treatment and the base outside all of them is unchanged.

### User Story 4 - Pixels prove the result and the Windows pass compares on-screen appearance (Priority: P1)

The fix is proven by pixel assertions on host visibility, rounded corners and intact near-black interiors, and by inspecting the live TestHost with WinApp to compare the composed capture with what the screen actually shows while a real WinUI ComboBox dropdown is open (view `28-popup`).

**Why this priority**: the card is `shots`-gated and the defect is a visual mismatch; the guide requires runtime evidence from the real control, never a mockup substitute.

**Independent Test**: run the Core composer pixel assertions and the Windows pass that opens a real ComboBox dropdown on the synthetic TestHost, screenshots it on screen and records the observation under view `28-popup`.

**Acceptance Scenarios**:

1. **Given** the composer tests, **When** they run, **Then** they assert host visibility through the margin, fractional rounded corner coverage and unchanged near-black interior pixels.
2. **Given** the TestHost with `TestHost.ModeDropdown` expanded, **When** the Windows pass inspects it with WinApp, **Then** the on-screen screenshot and the observation are recorded under view `28-popup` with differences stated.

## Edge Cases

- A popup PNG that is entirely pure black has no measurable content; it is composited as the full rounded rectangle, never erased.
- A popup PNG that is empty or cannot be decoded is ignored, as today, and the base capture is returned.
- A content shape smaller than twice the corner radius clamps the radius so the rounded rectangle stays valid.
- A popup with no corner radius uses a plain rectangular shape.
- Base and overlays that do not overlap any screen area return the base unchanged.
- Overlay pixels that already carry real alpha (for example a test fixture drawn transparent) keep their alpha behaviour; PrintWindow's opaque black margin is the only thing reinterpreted, and only by geometry.
- A popup that extends beyond the base capture expands the canvas; the area outside both the base and popup content is transparent.
- Negative screen origins and mixed DPI scale produce identical relative placement.

## Requirements › Functional Requirements

- **FR-001**: The composer MUST reproduce the measured 1380 × 725 case as a test: host `rgb(43,43,43)`, dropdown body `rgb(54,54,54)`, pure-black band across x=380..390, pure-black interior text.
- **FR-002**: The composer MUST isolate a popup's outer margin from its content from measured bounds or shape: a border row or column of the popup capture that is pure black over its whole span outside the content is margin; the bounding box of the remaining pixels is the content shape.
- **FR-003**: The composer MUST keep every pixel inside the measured content shape opaque with its captured colour, including near-black surfaces and pure-black text; it MUST NOT decide transparency from pixel colour inside content.
- **FR-004**: The composer MUST give the rounded boundary fractional coverage recovered from the coverage against black and blend every overlay source-over in screen coordinates.
- **FR-005**: The composer MUST leave the base capture unchanged outside popup content and MUST NOT fill margins or expanded canvas with a colour sampled from the host background.
- **FR-006**: The result MUST be independent of the host background colour and MUST work for light and dark host content.
- **FR-007**: Compositing MUST hold for clipping at the base edge and canvas expansion, negative multi-monitor origins, DPI-scaled captures, z-order and several simultaneous popups, for ComboBox dropdown, Flyout, MenuFlyout and context menu surfaces in both themes.
- **FR-008**: Tests MUST add pixel assertions for host visibility through the margin, rounded corner coverage and intact near-black interiors.
- **FR-009**: The Windows pass MUST inspect the live TestHost with WinApp while a real WinUI ComboBox dropdown is open and record the on-screen observation and the comparison under view `28-popup`.
- **FR-010**: The change MUST be limited to the popup composer path and its tests; the base window capture, popup window enumeration, annotation, manifest and review stay unchanged.

## Key Entities

- **Popup overlay** (existing): captured popup PNG bytes, its screen position and the corner radius of its content shape.
- **Content bounds** (new): the rectangle inside the popup PNG that holds real content, measured by trimming pure-black outer margin rows and columns.
- **Coverage mask** (new): per-pixel fractional coverage of the rounded content shape; zero outside, one inside, fractional on the rounded boundary.
- **Base capture** (existing): the opaque window capture the popups are composited over; its pixels outside popup content stay unchanged.

## Success Criteria › Measurable Outcomes

- **SC-001**: The 1380 × 725 synthetic case yields host `rgb(43,43,43)` at x=380..390, `rgb(54,54,54)` in the body and `rgb(0,0,0)` opaque at glyph pixels.
- **SC-002**: Rounded corner pixels are strictly between host and surface colours, with no pixel of the margin left pure black.
- **SC-003**: Pure-black and near-black popup content is unchanged and fully opaque in dark and light host captures.
- **SC-004**: Every popup arrangement (clipping, negative origin, DPI scale, stacked z-order, simultaneous popups, four popup kinds in both themes) has a passing pixel test.
- **SC-005**: The Windows pass records the on-screen look of the open ComboBox dropdown on the TestHost under view `28-popup`.
- **SC-006**: The full Screenshots test suite passes and the Release x64 build reports zero warnings.

## Non-goals

- Changing how popups are enumerated, classified or captured, or altering the base window capture.
- Reconstructing the popup's real drop shadow as a synthetic shadow gradient.
- Any change to annotation, review, manifest, workflow commands or the settled-frame policy.
- Any WinUI control or window layout change; the TestHost is only inspected as it is.

## Rules for this change

- Core stays platform-neutral; SkiaSharp is already referenced.
- Keep the `Service_WorkflowScreenshotPopupComposer.Compose` signature; existing callers stay valid.
- No new third-party package; tests use xUnit, FluentAssertions, SkiaSharp and the existing `TestImages` helper.
- CI stays local through the repository verification script; no commit or push.
- Never substitute the mockup for runtime evidence; the Windows pass uses the real WinUI control already on the TestHost.

## Verification plan

1. Run the popup composer tests, including the 1380 × 725 reproduction and the geometry matrix.
2. Review pixel evidence for host visibility, corner coverage and near-black interiors.
3. Run the full Screenshots test project and the Release x64 build.
4. Run the Windows pass with WinApp on the built TestHost and a real ComboBox dropdown, recording view `28-popup`.
5. Run the local verification script through the card closeout.

## Assumptions

- PrintWindow renders the popup's transparent margin and shadow as exact `rgb(0,0,0)` and its anti-aliased edges as the content colour already multiplied against black.
- The corner radius supplied on the overlay (theme overlay corner radius scaled by the window DPI) describes the rounded content shape; a zero radius means square corners.
- WinUI popup surfaces and text are never uniformly pure black across an entire border row or column, so trimming whole pure-black border rows and columns never enters content.
- Expanded canvas outside the base capture has no host pixels to show; transparent is the honest value there.

## Exact values to keep

- Reproduction size `1380` × `725`
- Black band `x=380..390`
- Dropdown body `rgb(54,54,54)`, host `rgb(43,43,43)`, margin `rgb(0,0,0)`
- Popup kinds `ComboBox`, `Flyout`, `MenuFlyout`, `context menu`; themes light and dark
- Scales `125`, `150`, `200` percent
- Check IDs `E03.01`, `E03.02`, `E03.03`, `E03.04`
- View ID `28-popup`
- Gate line `MTM-CONSTITUTION: PASS`
