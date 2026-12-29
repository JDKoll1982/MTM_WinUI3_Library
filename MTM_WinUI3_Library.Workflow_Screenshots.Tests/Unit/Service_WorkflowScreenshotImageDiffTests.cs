using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotImageDiffTests
{
    private readonly Service_WorkflowScreenshotImageDiff _diff = new();

    [Fact]
    public void ComputeChangedPercent_ShouldReturnZero_WhenImagesAreIdentical()
    {
        var first = TestImages.CreatePng(120, 80, SKColors.White);
        var second = TestImages.CreatePng(120, 80, SKColors.White);

        _diff.ComputeChangedPercent(first, second).Should().Be(0);
    }

    [Fact]
    public void ComputeChangedPercent_ShouldReturnHighChangePercent_WhenHalfTheImageChanged()
    {
        var before = TestImages.CreatePng(120, 80, SKColors.White);
        var after = TestImages.CreatePng(120, 80, SKColors.White, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };
            canvas.DrawRect(60, 0, 60, 80, paint);
        });

        var changed = _diff.ComputeChangedPercent(before, after);

        changed.Should().BeGreaterThan(35);
        changed.Should().BeLessThan(65);
    }

    [Fact]
    public void ComputeChangedPercent_ShouldReturn100_WhenDimensionsDiffer()
    {
        var before = TestImages.CreatePng(120, 80, SKColors.White);
        var after = TestImages.CreatePng(120, 90, SKColors.White);

        _diff.ComputeChangedPercent(before, after).Should().Be(100);
    }

    [Fact]
    public void ComputeChangedPercent_ShouldReturn100_WhenBytesAreNotAnImage()
    {
        _diff.ComputeChangedPercent([1, 2, 3], [4, 5, 6]).Should().Be(100);
    }
}
