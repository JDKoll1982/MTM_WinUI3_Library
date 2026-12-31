using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotSettledFrameComparerTests
{
    private const int Width = 1000;
    private const int Height = 100;

    private readonly Service_WorkflowScreenshotSettledFrameComparer _comparer = new();

    private static byte[] WithChangedPixels(int count)
    {
        return TestImages.CreatePng(Width, Height, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
            var remaining = count;
            for (var y = 0; y < Height && remaining > 0; y++)
            {
                var row = Math.Min(Width, remaining);
                canvas.DrawRect(0, y, row, 1, paint);
                remaining -= row;
            }
        });
    }

    private static byte[] SinglePixelAt(int x, int y)
    {
        return TestImages.CreatePng(Width, Height, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
            canvas.DrawRect(x, y, 1, 1, paint);
        });
    }

    [Fact]
    public void CompareChangedPercent_ShouldReturnZero_WhenFramesAreIdentical()
    {
        var frame = TestImages.CreatePng(Width, Height, SKColors.Black);

        _comparer.CompareChangedPercent(frame, frame).Should().Be(0);
    }

    [Fact]
    public void CompareChangedPercent_ShouldReturnExactlyTolerance_WhenFiftyOfOneHundredThousandPixelsChanged()
    {
        var previous = TestImages.CreatePng(Width, Height, SKColors.Black);
        var current = WithChangedPixels(50);

        _comparer.CompareChangedPercent(previous, current).Should().Be(0.05);
    }

    [Fact]
    public void CompareChangedPercent_ShouldReturnJustAboveTolerance_WhenFiftyOneOfOneHundredThousandPixelsChanged()
    {
        var previous = TestImages.CreatePng(Width, Height, SKColors.Black);
        var current = WithChangedPixels(51);

        var changed = _comparer.CompareChangedPercent(previous, current);

        changed.Should().Be(0.051);
        changed.Should().BeGreaterThan(0.05);
    }

    [Fact]
    public void CompareChangedPercent_ShouldScanTheFullFrame_WhenChangeIsInAColumnTheSampledDiffSkips()
    {
        var previous = TestImages.CreatePng(Width, Height, SKColors.Black);
        var current = SinglePixelAt(1, 0);

        _comparer.CompareChangedPercent(previous, current).Should().Be(0.001);
        new Service_WorkflowScreenshotImageDiff().ComputeChangedPercent(previous, current).Should().Be(0);
    }

    [Fact]
    public void CompareChangedPercent_ShouldReturnNull_WhenDimensionsDiffer()
    {
        var previous = TestImages.CreatePng(Width, Height, SKColors.Black);
        var resized = TestImages.CreatePng(Width, Height + 1, SKColors.Black);

        _comparer.CompareChangedPercent(previous, resized).Should().BeNull();
    }

    [Fact]
    public void CompareChangedPercent_ShouldReturnNull_WhenBytesAreEmptyOrNotAnImage()
    {
        var frame = TestImages.CreatePng(Width, Height, SKColors.Black);

        _comparer.CompareChangedPercent([], frame).Should().BeNull();
        _comparer.CompareChangedPercent(frame, [1, 2, 3]).Should().BeNull();
    }

    [Fact]
    public void CompareChangedPercent_ShouldMeasureTinyChanges_ThatTheSavedFrameThresholdWouldReject()
    {
        var previous = TestImages.CreatePng(Width, Height, SKColors.Black);
        var current = WithChangedPixels(20);

        var changed = _comparer.CompareChangedPercent(previous, current);

        changed.Should().Be(0.02);
        Model_WorkflowScreenshotSettings.DefaultAutoCaptureMinimumChangePercent.Should().Be(1.5);
        changed.Should().BeLessThan(Model_WorkflowScreenshotSettings.DefaultAutoCaptureMinimumChangePercent);
    }
}
