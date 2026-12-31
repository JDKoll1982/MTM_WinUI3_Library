# Data model: Correct popup compositing

## Popup overlay (existing, unchanged)

`Model_WorkflowScreenshotPopupOverlay(byte[] PngBytes, int ScreenLeft, int ScreenTop, float CornerRadius = 0)` in `MTM_WinUI3_Library.Workflow_Screenshots.Core/Models/Model_WorkflowScreenshotPopupOverlay.cs`.

| Member | Meaning |
| --- | --- |
| `PngBytes` | PNG of the popup window capture in physical pixels; margin rendered opaque black by PrintWindow. |
| `ScreenLeft`, `ScreenTop` | Physical screen position of the PNG's top-left corner. |
| `CornerRadius` | Radius in capture pixels of the rounded content shape; 0 means square corners. |

## Content bounds (new, internal)

`Helper_WorkflowScreenshotPopupShape.ContentBounds` — half-open rectangle `(Left, Top, Right, Bottom)` inside the popup PNG.

| Rule | Behaviour |
| --- | --- |
| Trim order | Whole pure-black rows from the top and bottom of the current span, then whole pure-black columns from the left and right. |
| Pure black | `Red == 0 && Green == 0 && Blue == 0`; alpha ignored because the capture is opaque. |
| Empty result | An entirely pure-black capture has no measurable margin; bounds fall back to the full PNG so it is drawn as the full rounded rectangle rather than erased. |

## Coverage mask (new, internal)

`Helper_WorkflowScreenshotPopupShape.ComputeCoverage(x, y, bounds, radius)` returns `double` in `[0, 1]`.

| Value | Pixel treatment |
| --- | --- |
| `0` | Cleared to transparent `(0,0,0,0)`; the host base shows through. |
| `1` | Captured pixel kept exactly as captured (premultiplied value and alpha unchanged). |
| `0 < c < 1` | Straight colour set to `stored / c` (clamped to 255) and alpha to `round(c * 255)`; source-over then yields `C*c + host*(1-c)`. |

| Geometry rule | Value |
| --- | --- |
| Radius clamp | `min(radius, width / 2, height / 2)`; radius ≤ 0 → rectangular containment (1 or 0 only). |
| Interior test | Signed distance of the pixel centre to the rounded rectangle ≤ -0.75 → coverage 1. |
| Exterior test | Signed distance ≥ 0.75 → coverage 0. |
| Boundary band | 8 × 8 supersample of point-in-rounded-rect tests; coverage = inside samples / 64. |
| Existing soft alpha | Pixels whose captured alpha is below 255 keep their straight colour and multiply their alpha by coverage. |

## Composition pipeline

1. Decode the base PNG; return it unchanged when there are no decodable overlays.
2. Union of the base screen rectangle and every decodable overlay's screen rectangle; empty union returns the base.
3. Create the union bitmap as `Bgra8888` / `Premul` and clear it to transparent.
4. Draw the base at `(baseLeft - left, baseTop - top)` with source-over.
5. For each overlay in enumeration order: copy the popup capture, clear everything outside the measured content bounds, apply coverage to the boundary band, draw the masked bitmap at `(overlay.ScreenLeft - left, overlay.ScreenTop - top)` with source-over.
6. Encode the union bitmap as PNG.
