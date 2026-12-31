using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

/// <summary>
/// Measures the real content rectangle of a popup capture whose transparent PrintWindow margin
/// arrives as opaque pure black, so compositing can isolate the margin by shape instead of colour.
/// </summary>
internal static class Helper_WorkflowScreenshotPopupShape
{
    private const int SupersampleGrid = 8;

    private const double BandHalfWidth = 0.75;

    internal readonly record struct ContentBounds(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;

        public int Height => Bottom - Top;
    }

    internal static ContentBounds MeasureContentBounds(SKBitmap bitmap)
    {
        var left = 0;
        var top = 0;
        var right = bitmap.Width;
        var bottom = bitmap.Height;

        while (top < bottom && IsRowPureBlack(bitmap, top, left, right))
        {
            top++;
        }

        while (bottom > top && IsRowPureBlack(bitmap, bottom - 1, left, right))
        {
            bottom--;
        }

        while (left < right && IsColumnPureBlack(bitmap, left, top, bottom))
        {
            left++;
        }

        while (right > left && IsColumnPureBlack(bitmap, right - 1, top, bottom))
        {
            right--;
        }

        return left < right && top < bottom
            ? new ContentBounds(left, top, right, bottom)
            : new ContentBounds(0, 0, bitmap.Width, bitmap.Height);
    }

    internal static double ComputeCoverage(int x, int y, ContentBounds bounds, float cornerRadius)
    {
        var radius = Math.Min(cornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f);
        if (radius <= 0)
        {
            return x >= bounds.Left && x < bounds.Right && y >= bounds.Top && y < bounds.Bottom ? 1.0 : 0.0;
        }

        var distance = SignedDistance(x + 0.5, y + 0.5, bounds, radius);
        if (distance <= -BandHalfWidth)
        {
            return 1.0;
        }

        if (distance >= BandHalfWidth)
        {
            return 0.0;
        }

        var inside = 0;
        for (var sampleY = 0; sampleY < SupersampleGrid; sampleY++)
        {
            for (var sampleX = 0; sampleX < SupersampleGrid; sampleX++)
            {
                var pointX = x + ((sampleX + 0.5) / SupersampleGrid);
                var pointY = y + ((sampleY + 0.5) / SupersampleGrid);
                if (IsInsideRoundedRectangle(pointX, pointY, bounds, radius))
                {
                    inside++;
                }
            }
        }

        return inside / (double)(SupersampleGrid * SupersampleGrid);
    }

    private static bool IsInsideRoundedRectangle(double x, double y, ContentBounds bounds, double radius)
    {
        var clampedX = Math.Clamp(x, bounds.Left + radius, bounds.Right - radius);
        var clampedY = Math.Clamp(y, bounds.Top + radius, bounds.Bottom - radius);
        var dx = x - clampedX;
        var dy = y - clampedY;
        return (dx * dx) + (dy * dy) <= radius * radius;
    }

    private static double SignedDistance(double x, double y, ContentBounds bounds, double radius)
    {
        var halfWidth = bounds.Width / 2.0;
        var halfHeight = bounds.Height / 2.0;
        var qx = Math.Abs(x - (bounds.Left + halfWidth)) - (halfWidth - radius);
        var qy = Math.Abs(y - (bounds.Top + halfHeight)) - (halfHeight - radius);
        var outsideX = Math.Max(qx, 0);
        var outsideY = Math.Max(qy, 0);
        var outside = Math.Sqrt((outsideX * outsideX) + (outsideY * outsideY));
        var inside = Math.Min(Math.Max(qx, qy), 0);
        return outside + inside - radius;
    }

    private static bool IsRowPureBlack(SKBitmap bitmap, int y, int left, int right)
    {
        for (var x = left; x < right; x++)
        {
            if (!IsPureBlack(bitmap.GetPixel(x, y)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsColumnPureBlack(SKBitmap bitmap, int x, int top, int bottom)
    {
        for (var y = top; y < bottom; y++)
        {
            if (!IsPureBlack(bitmap.GetPixel(x, y)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPureBlack(SKColor color) =>
        color.Red == 0 && color.Green == 0 && color.Blue == 0;
}
