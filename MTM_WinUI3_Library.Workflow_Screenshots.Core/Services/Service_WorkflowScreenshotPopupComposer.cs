using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Composites transient popup windows onto a base window capture so open ComboBox dropdowns,
/// flyouts and menus remain visible in the saved screenshot.
/// </summary>
public sealed class Service_WorkflowScreenshotPopupComposer
{
    public byte[] Compose(
        byte[] basePng,
        int baseScreenLeft,
        int baseScreenTop,
        IReadOnlyList<Model_WorkflowScreenshotPopupOverlay> overlays)
    {
        ArgumentNullException.ThrowIfNull(basePng);
        ArgumentNullException.ThrowIfNull(overlays);

        using var baseBitmap = Helper_WorkflowScreenshotBitmap.Decode(basePng);
        if (overlays.Count == 0)
        {
            return basePng;
        }

        var decoded = new List<(SKBitmap Bitmap, Model_WorkflowScreenshotPopupOverlay Overlay)>();
        try
        {
            foreach (var overlay in overlays)
            {
                if (overlay.PngBytes.Length == 0)
                {
                    continue;
                }

                try
                {
                    decoded.Add((Helper_WorkflowScreenshotBitmap.Decode(overlay.PngBytes), overlay));
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException)
                {
                    // Ignore a popup that closed between enumeration and capture.
                }
            }

            if (decoded.Count == 0)
            {
                return basePng;
            }

            var left = baseScreenLeft;
            var top = baseScreenTop;
            var right = baseScreenLeft + baseBitmap.Width;
            var bottom = baseScreenTop + baseBitmap.Height;
            foreach (var (overlayBitmap, overlay) in decoded)
            {
                left = Math.Min(left, overlay.ScreenLeft);
                top = Math.Min(top, overlay.ScreenTop);
                right = Math.Max(right, overlay.ScreenLeft + overlayBitmap.Width);
                bottom = Math.Max(bottom, overlay.ScreenTop + overlayBitmap.Height);
            }

            var width = right - left;
            var height = bottom - top;
            if (width <= 0 || height <= 0)
            {
                return basePng;
            }

            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var outputBitmap = new SKBitmap(info);
            using (var canvas = new SKCanvas(outputBitmap))
            {
                canvas.Clear(SKColors.Transparent);
                using var paint = new SKPaint { BlendMode = SKBlendMode.SrcOver };
                canvas.DrawBitmap(baseBitmap, baseScreenLeft - left, baseScreenTop - top, paint);

                foreach (var (overlayBitmap, overlay) in decoded)
                {
                    using var masked = MaskPopupContent(overlayBitmap, overlay.CornerRadius);
                    canvas.DrawBitmap(masked, overlay.ScreenLeft - left, overlay.ScreenTop - top, paint);
                }
            }

            using var image = SKImage.FromBitmap(outputBitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }
        finally
        {
            foreach (var (bitmap, _) in decoded)
            {
                bitmap.Dispose();
            }
        }
    }

    private static SKBitmap MaskPopupContent(SKBitmap bitmap, float cornerRadius)
    {
        var bounds = Helper_WorkflowScreenshotPopupShape.MeasureContentBounds(bitmap);
        var masked = new SKBitmap(bitmap.Info);
        using (var canvas = new SKCanvas(masked))
        {
            canvas.Clear(SKColors.Transparent);
            var content = new SKRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
            canvas.DrawBitmap(bitmap, content, content);
        }

        var radius = Math.Min(cornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f);
        if (radius <= 0)
        {
            return masked;
        }

        // PrintWindow renders the transparent margin as opaque pure black, so only the boundary
        // band of the rounded content shape is rewritten: the interior keeps its captured pixels.
        var band = (int)Math.Ceiling(radius) + 1;
        for (var y = bounds.Top; y < bounds.Bottom; y++)
        {
            var onRowBand = y < bounds.Top + band || y >= bounds.Bottom - band;
            for (var x = bounds.Left; x < bounds.Right; x++)
            {
                if (!onRowBand && x >= bounds.Left + band && x < bounds.Right - band)
                {
                    x = bounds.Right - band - 1;
                    continue;
                }

                var coverage = Helper_WorkflowScreenshotPopupShape.ComputeCoverage(x, y, bounds, radius);
                if (coverage >= 1.0)
                {
                    continue;
                }

                if (coverage <= 0.0)
                {
                    masked.SetPixel(x, y, SKColors.Transparent);
                    continue;
                }

                var pixel = masked.GetPixel(x, y);
                if (pixel.Alpha < 255)
                {
                    var scaledAlpha = (byte)Math.Clamp((int)Math.Round(pixel.Alpha * coverage), 0, 255);
                    masked.SetPixel(x, y, scaledAlpha == 0
                        ? SKColors.Transparent
                        : new SKColor(pixel.Red, pixel.Green, pixel.Blue, scaledAlpha));
                    continue;
                }

                var peak = Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue));
                if (peak == 0)
                {
                    masked.SetPixel(x, y, SKColors.Transparent);
                    continue;
                }

                masked.SetPixel(x, y, new SKColor(
                    RestoreChannel(pixel.Red, coverage),
                    RestoreChannel(pixel.Green, coverage),
                    RestoreChannel(pixel.Blue, coverage),
                    (byte)Math.Clamp((int)Math.Round(255 * coverage), 1, 254)));
            }
        }

        return masked;
    }

    // PrintWindow already multiplied the boundary colour against black; dividing it back by the
    // geometric coverage lets the source-over blend apply the coverage exactly once.
    private static byte RestoreChannel(byte channel, double coverage)
    {
        if (channel == 0)
        {
            return 0;
        }

        return (byte)Math.Clamp((int)Math.Round(channel / coverage), 0, 255);
    }
}
