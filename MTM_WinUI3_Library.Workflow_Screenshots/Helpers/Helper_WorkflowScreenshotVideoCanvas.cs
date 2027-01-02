using SkiaSharp;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

/// <summary>
/// The fixed canvas of one video take: an even width and height taken from the first frame, and
/// the largest aspect-preserving rectangle inside it over one neutral dark fill. A resized
/// source changes only that rectangle and the padding bands, never the canvas.
/// </summary>
internal static class Helper_WorkflowScreenshotVideoCanvas
{
    /// <summary>The one neutral dark fill used for the padding bands.</summary>
    public static readonly SKColor PaddingFill = new(0x14, 0x14, 0x14, 0xFF);

    private static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.None);

    /// <summary>Rounds the first frame's size up to the nearest even width and height.</summary>
    public static (int Width, int Height) GetCanvasSize(int sourceWidth, int sourceHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceHeight, 1);
        return (ToEven(sourceWidth), ToEven(sourceHeight));
    }

    /// <summary>The largest rectangle of the source aspect that fits inside the canvas, centred.</summary>
    public static SKRectI GetFitRectangle(int canvasWidth, int canvasHeight, int sourceWidth, int sourceHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(canvasWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(canvasHeight, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceHeight, 1);

        var scale = Math.Min((double)canvasWidth / sourceWidth, (double)canvasHeight / sourceHeight);
        var width = Math.Clamp((int)Math.Round(sourceWidth * scale), 1, canvasWidth);
        var height = Math.Clamp((int)Math.Round(sourceHeight * scale), 1, canvasHeight);
        var left = (canvasWidth - width) / 2;
        var top = (canvasHeight - height) / 2;
        return new SKRectI(left, top, left + width, top + height);
    }

    /// <summary>
    /// Draws one decoded premultiplied Bgra8888 frame into a caller-provided top-down RGB32 buffer
    /// of <c>4 × canvasWidth × canvasHeight</c> bytes, over the neutral fill. Translucent source
    /// pixels are compounded over that fill, so the composed buffer holds no translucent pixel.
    /// </summary>
    public static void Compose(SKBitmap source, int canvasWidth, int canvasHeight, byte[] destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        var expected = 4 * canvasWidth * canvasHeight;
        if (destination.Length < expected)
        {
            throw new ArgumentException($"The canvas needs a {expected}-byte buffer.", nameof(destination));
        }

        var fit = GetFitRectangle(canvasWidth, canvasHeight, source.Width, source.Height);
        var info = new SKImageInfo(canvasWidth, canvasHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var image = SKImage.FromBitmap(source);
        unsafe
        {
            fixed (byte* destinationPointer = destination)
            {
                using var surface = SKSurface.Create(info, (IntPtr)destinationPointer, canvasWidth * 4)
                    ?? throw new InvalidOperationException("The canvas buffer could not be wrapped for drawing.");
                var canvas = surface.Canvas;
                canvas.Clear(PaddingFill);
                canvas.DrawImage(
                    image,
                    new SKRect(0, 0, source.Width, source.Height),
                    new SKRect(fit.Left, fit.Top, fit.Right, fit.Bottom),
                    Sampling,
                    null);
                surface.Flush();
            }
        }
    }

    private static int ToEven(int value) => (value + 1) & ~1;
}
