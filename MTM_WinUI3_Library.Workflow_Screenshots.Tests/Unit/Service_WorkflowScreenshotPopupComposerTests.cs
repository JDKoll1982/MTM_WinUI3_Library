using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotPopupComposerTests
{
    private const int BaseLeft = 100;
    private const int BaseTop = 100;
    private readonly Service_WorkflowScreenshotPopupComposer _composer = new();

    [Fact]
    public void Compose_ShouldOverlayPopupAtRelativeScreenPosition_WhenPopupIsInsideBaseWindow()
    {
        var basePng = TestImages.CreatePng(60, 40, SKColors.White);
        var overlayPng = TestImages.CreatePng(20, 10, SKColors.Red);

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 10, BaseTop + 5)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(60);
        bitmap.Height.Should().Be(40);
        bitmap.GetPixel(12, 7).Should().Be(SKColors.Red);
        bitmap.GetPixel(1, 1).Should().Be(SKColors.White);
    }

    [Fact]
    public void Compose_ShouldExpandCanvas_WhenPopupExtendsBeyondBaseWindow()
    {
        var basePng = TestImages.CreatePng(40, 30, SKColors.White);
        var overlayPng = TestImages.CreatePng(20, 10, SKColors.Red);

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 30, BaseTop + 20)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.Width.Should().Be(50);
        bitmap.Height.Should().Be(30);
        bitmap.GetPixel(35, 25).Should().Be(SKColors.Red);
        bitmap.GetPixel(45, 5).Should().Be(SKColors.White);
    }

    [Fact]
    public void Compose_ShouldDrawLaterOverlayOnTop_WhenOverlaysOverlap()
    {
        var basePng = TestImages.CreatePng(40, 40, SKColors.White);
        var red = TestImages.CreatePng(20, 20, SKColors.Red);
        var blue = TestImages.CreatePng(20, 20, SKColors.Blue);

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [
                new Model_WorkflowScreenshotPopupOverlay(red, BaseLeft + 5, BaseTop + 5),
                new Model_WorkflowScreenshotPopupOverlay(blue, BaseLeft + 10, BaseTop + 10),
            ]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(7, 7).Should().Be(SKColors.Red);
        bitmap.GetPixel(18, 18).Should().Be(SKColors.Blue);
    }

    [Fact]
    public void Compose_ShouldKeepBasePixelsUnderTransparentPopupCorners_WhenPopupHasRoundedEdges()
    {
        var basePng = TestImages.CreatePng(40, 40, SKColors.White);
        var overlayPng = TestImages.CreatePng(20, 20, SKColors.Transparent, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.Green, Style = SKPaintStyle.Fill };
            canvas.DrawRect(4, 4, 12, 12, paint);
        });

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 10, BaseTop + 10)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10, 10).Should().Be(SKColors.White);
        bitmap.GetPixel(18, 18).Should().Be(SKColors.Green);
    }

    [Fact]
    public void Compose_ShouldRevealBaseUnderPrintWindowBlackCorners_WhenPopupHasRoundedCornerRadius()
    {
        var background = new SKColor(46, 46, 46);
        var basePng = TestImages.CreatePng(60, 60, SKColors.White);
        var overlayPng = TestImages.CreatePng(40, 40, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint
            {
                Color = background,
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
            };
            canvas.DrawRoundRect(new SKRect(0, 0, 40, 40), 8, 8, paint);
        });

        var result = _composer.Compose(
            basePng,
            BaseLeft,
            BaseTop,
            [new Model_WorkflowScreenshotPopupOverlay(overlayPng, BaseLeft + 10, BaseTop + 10, 8)]);

        using var bitmap = SKBitmap.Decode(result);
        bitmap.GetPixel(10, 10).Should().Be(SKColors.White);
        bitmap.GetPixel(11, 11).Should().Be(SKColors.White);
        bitmap.GetPixel(30, 30).Should().Be(background);
    }
}
