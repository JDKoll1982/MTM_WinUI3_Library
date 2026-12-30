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
                    var overlayBitmap = Helper_WorkflowScreenshotBitmap.Decode(overlay.PngBytes);
                    ApplyRoundedCornerTransparency(overlayBitmap, overlay.CornerRadius);
                    decoded.Add((overlayBitmap, overlay));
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
            var backgroundSample = baseBitmap.GetPixel(0, baseBitmap.Height - 1);
            var backgroundColor = new SKColor(
                backgroundSample.Red,
                backgroundSample.Green,
                backgroundSample.Blue,
                byte.MaxValue);

            using (var canvas = new SKCanvas(outputBitmap))
            {
                canvas.Clear(backgroundColor);
                canvas.DrawBitmap(baseBitmap, baseScreenLeft - left, baseScreenTop - top);

                foreach (var (overlayBitmap, overlay) in decoded)
                {
                    var destination = new SKRect(
                        overlay.ScreenLeft - left,
                        overlay.ScreenTop - top,
                        overlay.ScreenLeft - left + overlayBitmap.Width,
                        overlay.ScreenTop - top + overlayBitmap.Height);
                    using var paint = new SKPaint { BlendMode = SKBlendMode.SrcOver };
                    canvas.DrawBitmap(overlayBitmap, destination, paint);
                }
            }

            using var image = SKImage.FromBitmap(outputBitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }
        finally
        {
            foreach (var (overlayBitmap, _) in decoded)
            {
                overlayBitmap.Dispose();
            }
        }
    }

    private static void ApplyRoundedCornerTransparency(SKBitmap bitmap, float cornerRadius)
    {
        if (cornerRadius <= 0)
        {
            return;
        }

        var size = (int)Math.Ceiling(cornerRadius) + 2;
        size = Math.Min(size, Math.Min(bitmap.Width, bitmap.Height) / 2);
        if (size <= 1)
        {
            return;
        }

        ApplyCorner(bitmap, size, 0, 0, 1, 1);
        ApplyCorner(bitmap, size, bitmap.Width - 1, 0, -1, 1);
        ApplyCorner(bitmap, size, 0, bitmap.Height - 1, 1, -1);
        ApplyCorner(bitmap, size, bitmap.Width - 1, bitmap.Height - 1, -1, -1);
    }

    private static void ApplyCorner(
        SKBitmap bitmap,
        int size,
        int xStart,
        int yStart,
        int xDirection,
        int yDirection)
    {
        var background = bitmap.GetPixel(
            xStart + xDirection * (size - 1),
            yStart + yDirection * (size - 1));
        if (background.Alpha < 250)
        {
            return;
        }

        var backgroundMax = Math.Max(background.Red, Math.Max(background.Green, background.Blue));
        var backgroundMin = Math.Min(background.Red, Math.Min(background.Green, background.Blue));
        if (backgroundMax <= 16 || backgroundMax - backgroundMin > 8)
        {
            return;
        }

        for (var yOffset = 0; yOffset < size; yOffset++)
        {
            for (var xOffset = 0; xOffset < size; xOffset++)
            {
                var x = xStart + xDirection * xOffset;
                var y = yStart + yDirection * yOffset;
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha < 250)
                {
                    continue;
                }

                var pixelMax = Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue));
                var pixelMin = Math.Min(pixel.Red, Math.Min(pixel.Green, pixel.Blue));
                if (pixelMax - pixelMin > 12 || pixelMax >= backgroundMax)
                {
                    continue;
                }

                // PrintWindow renders transparent rounded corners against black. Recover the
                // edge alpha from the darkened background color and keep the true background RGB.
                var alpha = (byte)Math.Clamp(
                    (int)Math.Round(pixelMax * 255.0 / backgroundMax),
                    0,
                    255);
                bitmap.SetPixel(x, y, new SKColor(
                    background.Red,
                    background.Green,
                    background.Blue,
                    alpha));
            }
        }
    }
}
