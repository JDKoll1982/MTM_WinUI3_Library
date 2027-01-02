using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Helper_WorkflowScreenshotVideoCanvasTests
{
    [Fact]
    public void GetCanvasSize_ShouldRoundAnOddFirstFrameUpToEven_AndKeepAnEvenFrameAsItIs()
    {
        var odd = Helper_WorkflowScreenshotVideoCanvas.GetCanvasSize(1281, 801);
        odd.Width.Should().Be(1282);
        odd.Height.Should().Be(802);

        var even = Helper_WorkflowScreenshotVideoCanvas.GetCanvasSize(1920, 1080);
        even.Width.Should().Be(1920);
        even.Height.Should().Be(1080);

        var half = Helper_WorkflowScreenshotVideoCanvas.GetCanvasSize(500, 333);
        half.Width.Should().Be(500);
        half.Height.Should().Be(334);
    }

    [Fact]
    public void GetFitRectangle_ShouldUseTheLargestCentredAspectPreservingRectangle()
    {
        var squareInWide = Helper_WorkflowScreenshotVideoCanvas.GetFitRectangle(1282, 802, 800, 800);
        squareInWide.Should().Be(new SKRectI(240, 0, 1042, 802));

        var wideInWide = Helper_WorkflowScreenshotVideoCanvas.GetFitRectangle(1282, 802, 2000, 500);
        wideInWide.Left.Should().Be(0);
        wideInWide.Width.Should().Be(1282);
        wideInWide.Height.Should().Be(320);
        Math.Abs(wideInWide.Top - (802 - wideInWide.Height) / 2).Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public void Compose_ShouldFillThePaddingWithTheNeutralTone_AndKeepTheSourceAspectWithinOnePixel()
    {
        const int sourceWidth = 300;
        const int sourceHeight = 100;
        using var source = CreateSource(sourceWidth, sourceHeight, new SKColor(0xE0, 0x20, 0x20, 0xFF));
        var (canvasWidth, canvasHeight) = Helper_WorkflowScreenshotVideoCanvas.GetCanvasSize(400, 400);
        var buffer = new byte[4 * canvasWidth * canvasHeight];

        Helper_WorkflowScreenshotVideoCanvas.Compose(source, canvasWidth, canvasHeight, buffer);

        buffer.Should().HaveCount(4 * canvasWidth * canvasHeight);
        PixelAt(buffer, canvasWidth, 0, 0).Should().Be(Helper_WorkflowScreenshotVideoCanvas.PaddingFill);
        PixelAt(buffer, canvasWidth, canvasWidth - 1, canvasHeight - 1).Should().Be(Helper_WorkflowScreenshotVideoCanvas.PaddingFill);

        var content = Bounds(buffer, canvasWidth, canvasHeight, Helper_WorkflowScreenshotVideoCanvas.PaddingFill);
        content.Should().Be(new SKRectI(0, 133, 400, 266), "a 3:1 source fills the 400 pixel width at 133 pixels high, centred");
        Math.Abs(content.Width - (content.Height * (double)sourceWidth / sourceHeight)).Should().BeLessThanOrEqualTo(1.0);
        PixelAt(buffer, canvasWidth, content.MidX, content.MidY).Should().Be(new SKColor(0xE0, 0x20, 0x20, 0xFF));
    }

    [Fact]
    public void Compose_ShouldFitAMuchSmallerAndAMuchLargerSource_IntoTheSameFixedCanvas()
    {
        var (canvasWidth, canvasHeight) = Helper_WorkflowScreenshotVideoCanvas.GetCanvasSize(320, 240);

        foreach (var (width, height) in new[] { (16, 12), (4000, 3000) })
        {
            using var source = CreateSource(width, height, new SKColor(0x10, 0xC0, 0x30, 0xFF));
            var buffer = new byte[4 * canvasWidth * canvasHeight];

            Helper_WorkflowScreenshotVideoCanvas.Compose(source, canvasWidth, canvasHeight, buffer);

            var content = Bounds(buffer, canvasWidth, canvasHeight, Helper_WorkflowScreenshotVideoCanvas.PaddingFill);
            content.Should().Be(
                new SKRectI(0, 0, canvasWidth, canvasHeight),
                "a 4:3 source of any size fills the 4:3 canvas exactly, so nothing is drawn over the padding");
            Math.Abs(content.Width - (content.Height * (double)width / height)).Should().BeLessThanOrEqualTo(1.0);
        }
    }

    [Fact]
    public void Compose_ShouldCompoundTranslucentSourcePixelsOverTheNeutralFill()
    {
        using var source = new SKBitmap(new SKImageInfo(64, 48, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(source))
        {
            canvas.Clear(new SKColor(0xFF, 0xFF, 0xFF, 0x80));
        }

        var buffer = new byte[4 * 64 * 48];

        Helper_WorkflowScreenshotVideoCanvas.Compose(source, 64, 48, buffer);

        for (var index = 0; index < buffer.Length; index += 4)
        {
            buffer[index + 3].Should().Be(0xFF, "no composed pixel stays translucent");

            // Half-transparent white over #141414 lands strictly between the fill and white,
            // so a canvas that skipped the draw would fail this.
            buffer[index].Should().BeGreaterThan(Helper_WorkflowScreenshotVideoCanvas.PaddingFill.Blue);
            buffer[index].Should().BeLessThan(0xFF);
            buffer[index + 1].Should().BeGreaterThan(Helper_WorkflowScreenshotVideoCanvas.PaddingFill.Green);
            buffer[index + 2].Should().BeGreaterThan(Helper_WorkflowScreenshotVideoCanvas.PaddingFill.Red);
        }
    }

    [Fact]
    public void Compose_ShouldWriteTopDownRgb32BytesOfTheCanvasSize()
    {
        using var source = new SKBitmap(new SKImageInfo(8, 4, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(source))
        {
            canvas.Clear(new SKColor(0x00, 0x00, 0xFF, 0xFF));
            using var paint = new SKPaint { Color = new SKColor(0xFF, 0x00, 0x00, 0xFF) };
            canvas.DrawRect(new SKRect(0, 0, 8, 2), paint);
        }

        var buffer = new byte[4 * 8 * 4];

        Helper_WorkflowScreenshotVideoCanvas.Compose(source, 8, 4, buffer);

        buffer.Should().HaveCount(4 * 8 * 4);
        PixelAt(buffer, 8, 0, 0).Should().Be(new SKColor(0xFF, 0x00, 0x00, 0xFF));
        PixelAt(buffer, 8, 0, 3).Should().Be(new SKColor(0x00, 0x00, 0xFF, 0xFF));
    }

    private static SKBitmap CreateSource(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        return bitmap;
    }

    private static SKColor PixelAt(byte[] buffer, int width, int x, int y)
    {
        var index = ((y * width) + x) * 4;
        return new SKColor(buffer[index + 2], buffer[index + 1], buffer[index], buffer[index + 3]);
    }

    private static SKRectI Bounds(byte[] buffer, int width, int height, SKColor fill)
    {
        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (PixelAt(buffer, width, x, y) == fill)
                {
                    continue;
                }

                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        return maxX < 0 ? SKRectI.Empty : new SKRectI(minX, minY, maxX + 1, maxY + 1);
    }
}
