# Implementation Plan: Correct popup compositing

## Summary

Rewrite the Core popup composer so a captured popup's real content shape decides what is opaque, not pixel darkness. `PrintWindow` renders the popup's transparent margin, shadow and rounded-corner cut-outs as exact pure black, so the composer measures the content rectangle by trimming whole pure-black outer border rows and columns, keeps every pixel inside that measured shape fully opaque (including near-black surfaces and pure-black text), and restores fractional coverage on the rounded boundary from the coverage against black. Overlays are blended source-over in screen coordinates on a transparent union canvas that carries the untouched base capture; nothing samples or fills with the host background colour. `Service_WorkflowScreenshotWindowCapture` keeps calling `Compose` with the same arguments.

## Project Structure

```text
MTM_WinUI3_Library.Workflow_Screenshots.Core/
  Helpers/
    Helper_WorkflowScreenshotPopupShape.cs               # new: measure content bounds, rounded-rect coverage
  Services/
    Service_WorkflowScreenshotPopupComposer.cs           # changed: shape-masked composition, no colour keying
MTM_WinUI3_Library.Workflow_Screenshots.Tests/
  Unit/
    Service_WorkflowScreenshotPopupComposerTests.cs      # changed: measured case, geometry matrix, pixel assertions
specs/008-popup-compositing/
  spec.md plan.md research.md data-model.md tasks.md mtm-verification.md mtm-mcp.json evidence/
```

**Structure Decision**: one new Core helper holding the geometry (pure functions over a bitmap and a rectangle), the existing composer rewritten around it, and the existing test class extended. The overlay record and the capture service stay unchanged so the WinUI project needs no edit.

## Call paths

```calls composite popups over the untouched base capture
  CaptureWindowPng() @ MTM_WinUI3_Library.Workflow_Screenshots/Services/Service_WorkflowScreenshotWindowCapture.cs:189
    Compose() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs:13
+     Helper_WorkflowScreenshotPopupShape **new** @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs
+       MeasureContentBounds() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs
+       ComputeCoverage() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs
-     ApplyRoundedCornerTransparency() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs:113
-     ApplyCorner() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs:133
```
note: `CaptureWindowPng` and `Model_WorkflowScreenshotPopupOverlay` keep their shape; the composer no longer reads any host colour.

```calls pin the measured case and geometry matrix
  Compose() @ MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs:13
    CreatePng() @ MTM_WinUI3_Library.Workflow_Screenshots.Tests/TestSupport/TestSupport.cs:52
    Service_WorkflowScreenshotPopupComposerTests @ MTM_WinUI3_Library.Workflow_Screenshots.Tests/Unit/Service_WorkflowScreenshotPopupComposerTests.cs:10
```
note: synthetic host and popup PNGs are drawn with `TestImages.CreatePng`; the 1380 × 725 reproduction and every geometry arrangement go through the public `Compose`.

## Code pins

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots.Core/Helpers/Helper_WorkflowScreenshotPopupShape.cs hl=1
while (top <= bottom && IsRowPureBlack(bitmap, top, left, right)) top++;
```
pin 1 `IsRowPureBlack`: only a whole outer border row or column of pure black is trimmed as margin; no interior pixel is ever classified by colour.

```csharp sketch MTM_WinUI3_Library.Workflow_Screenshots.Core/Services/Service_WorkflowScreenshotPopupComposer.cs hl=2
var stored = masked.GetPixel(x, y);
var straight = (byte)Math.Min(255, Math.Round(stored.Red / coverage));
masked.SetPixel(x, y, new SKColor(straight, straight, straight, alpha));
```
pin 2 `coverage`: PrintWindow already multiplied the edge colour against black, so dividing it back lets the source-over blend supply the coverage exactly once.

## States

```states popup pixel coverage
Captured: The popup PNG arrives with its PrintWindow margin rendered opaque pure black. (start)
Masked: Content bounds are measured, the margin outside them is transparent and the rounded boundary carries fractional coverage.
Composited: The masked popup is blended source-over over the untouched base at its screen position. (final)
Captured -> Masked: measure content bounds and apply rounded coverage
Masked -> Composited: draw source-over in screen coordinates
grid:
Captured | Masked | Composited
```
note: the composer holds no state between calls; each overlay walks the three stages in enumeration order on one union canvas.

## Constitution Check

| Principle | Assessment |
| --- | --- |
| I. Library-First and Host-Agnostic Boundaries | PASS — the composer and shape helper stay in platform-neutral Core and use only SkiaSharp; no WinUI or windowing type is referenced. |
| II. Naming and Namespace Discipline | PASS — `Helper_WorkflowScreenshotPopupShape` joins `Core/Helpers` under the existing prefix; `Service_WorkflowScreenshotPopupComposer` and `Model_WorkflowScreenshotPopupOverlay` keep their names and namespaces. |
| III. WinUI 3 View Purity | PASS — no XAML, code-behind or window change; `Service_WorkflowScreenshotWindowCapture` is untouched and the TestHost is only inspected during the Windows pass. |
| IV. Offline, Local-Only and Privacy Safe | PASS — the change is pure in-memory pixel maths on capture bytes with no I/O, no network and no new file format; evidence is synthetic. |
| V. Test-Backed Behaviour | PASS — the measured 1380 × 725 case, the geometry matrix, corner coverage, near-black interiors and base immutability are pinned by pixel assertions in xUnit tests that fail on the old composer. |
| VI. Small, Complete, Documented Surfaces | PASS — the public `Compose` signature is unchanged; the new helper is internal to Core and documented; research, data model and the feature report are recorded. |
| VII. Build and Platform Constraints | PASS — .NET 10 x64, existing packages only, zero new warnings. |

MTM-CONSTITUTION: PASS
