# Research: Correct popup compositing

## The defect in the current composer

`Service_WorkflowScreenshotPopupComposer.Compose` decoded each popup capture and called `ApplyRoundedCornerTransparency`, which only inspected four square corner regions of size `ceil(radius) + 2`:

- It sampled the pixel at the inner corner of each square as the supposed surface colour and returned early when that sample was dark (`backgroundMax <= 16`) or coloured, so dark-theme popups kept opaque black corners.
- It treated only pixels darker than the sample as transparent, deriving alpha from `pixelMax * 255 / backgroundMax` — a colour key that cannot distinguish a rounded corner from black text or a black surface.
- It never touched the popup capture outside those four squares, so the pure-black shadow margin printed by `PrintWindow` (the measured band at x=380..390) stayed fully opaque.
- It cleared the union canvas to `GetPixel(0, Height - 1)` of the base capture, so transparent pixels and expanded canvas showed a colour sampled from the host background.

## What PrintWindow gives us

`Service_WorkflowScreenshotWindowCapture.CapturePngBytes` prints a window into a 32-bit top-down DIB. For popups the transparent margin, shadow and rounded corner cut-outs carry no alpha: they arrive as `rgb(0,0,0)` with all alpha bytes zero, which the capture turns into opaque 255. Anti-aliased boundary pixels are the content colour already multiplied against black. A real alpha capture is only possible when the alpha bytes are non-zero (`HasVisibleAlpha`), which PrintWindow does not produce for these popups.

## Decoding the required approach

- **Isolate margin from content by measured bounds or shape.** A margin pixel is pure black; a whole border row or column that is pure black across the current span is outside the content, so trimming those rows and columns from the four edges gives the content rectangle. The rounded content shape is that rectangle with the overlay's corner radius (theme overlay corner radius scaled by the popup DPI, already passed by `CaptureWindowPng`).
- **Never chroma-key all black pixels.** Once the content rectangle is measured, every pixel inside it is opaque with its captured value; no interior pixel's colour is consulted. Pure black glyphs and `rgb(54,54,54)` surfaces survive untouched, and a light or dark host makes no difference.
- **Restore fractional edge coverage.** For a boundary pixel with geometric coverage `c` inside the rounded shape, PrintWindow stored `C * c` (content blended against black). Setting the straight colour back to `stored / c` with alpha `c` makes the source-over blend compute `C * c + host * (1 - c)` — the correct anti-aliased edge.
- **Source-over in screen coordinates.** The output canvas is the union of the base and overlay screen rectangles. The base is drawn at its offset, then each masked overlay at the difference of screen coordinates, both with `SKBlendMode.SrcOver`. No colour is sampled from the base.
- **Leave the base capture unchanged.** With nothing drawn over a base pixel, opaque source-over reproduces it byte for byte; when no overlay decodes the original `basePng` array is returned.

## Geometry coverage

The rounded-rectangle signed distance to the pixel centre tells interior pixels (distance ≤ -0.75, coverage 1) and exterior pixels (distance ≥ 0.75, coverage 0) apart in constant time. Pixels in the boundary band are supersampled on an 8 × 8 grid of point-in-rounded-rect tests (64 samples, coverage in steps of 1/64), which gives deterministic fractional values on straight edges and circular corners without depending on Skia rasteriser clip behaviour.

## Alternatives rejected

- Measuring the content with the window's `DWMWA_EXTENDED_FRAME_BOUNDS` or a window region: the capture already crops by that attribute and the measured black band still lies inside it, so it cannot separate shadow margin from surface.
- Re-synthesising a drop shadow gradient: the captured margin has no alpha to recover, the requirement only asks that the margin reveal the window behind, and inventing a shadow is a design change outside the card.
- Rasterising the mask through an anti-aliased `SKCanvas.ClipPath`: Skia applies the clip coverage as a second multiply on top of the darkened stored colour, which darkens the edge twice; explicit coverage arithmetic is exact and testable.

## Windows verification approach

The built unpackaged TestHost (`MTM_WinUI3_Library.Workflow_Screenshots.TestHost`, Release x64) already contains a real `ComboBox` `ModeCombo` (`AutomationId TestHost.ModeDropdown`) and a button that opens its dropdown. WinApp launches it, expands the ComboBox, takes the on-screen screenshot and records the observation under view `28-popup`; the composed output is compared with what the screen shows.
