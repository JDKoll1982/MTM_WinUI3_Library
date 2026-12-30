using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotAnnotationPreflightTests
{
    private static (TempDirectory Temp, string RawDirectory, string RawPath) CreateRaw(int width = 400, int height = 300)
    {
        var temp = new TempDirectory();
        var rawDirectory = temp.Combine("raw");
        Directory.CreateDirectory(rawDirectory);
        var rawPath = Path.Combine(rawDirectory, "flow-001.png");
        File.WriteAllBytes(rawPath, TestImages.CreatePng(width, height, SKColors.SlateGray));
        return (temp, rawDirectory, rawPath);
    }

    [Fact]
    public void Validate_ShouldPass_WhenAnnotationsStayInsideBoundsAndAvoidMasks()
    {
        var (temp, rawDirectory, _) = CreateRaw();
        using var _ = temp;
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "flow-001.png",
                    TitleBar = new Model_WorkflowScreenshotTitleBar { Text = "Review" },
                    Crop = new(10, 10, 380, 280),
                    Redactions = [new Model_WorkflowScreenshotRedaction { Box = new(20, 20, 40, 40), Mode = "solid" }],
                    Highlights = [new Model_WorkflowScreenshotHighlight { Box = new(100, 100, 80, 40) }],
                    Callouts = [new Model_WorkflowScreenshotCallout { Box = new(100, 100, 80, 40), Number = 1, Badge = new(62, 105) }],
                    Arrows = [new Model_WorkflowScreenshotArrow { From = new(300, 200), To = new(200, 160) }],
                    Zooms = [new Model_WorkflowScreenshotZoom { Source = new(200, 40, 40, 40), Target = new(250, 180, 60, 60) }],
                    Captions = [new Model_WorkflowScreenshotCaption { Text = "Check the value", Anchor = "bottom-left" }],
                },
            ],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors));
    }

    [Fact]
    public void Validate_ShouldRejectUnsupportedSchemaVersion()
    {
        var (temp, rawDirectory, _) = CreateRaw();
        using var _ = temp;
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            SchemaVersion = 2,
            Images = [new Model_WorkflowScreenshotImageAnnotation { Source = "flow-001.png" }],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.Errors.Should().ContainSingle(error => error.Contains("Unsupported schemaVersion 2"));
    }

    [Fact]
    public void Validate_ShouldRejectDuplicateOutputNames_CaseInsensitively()
    {
        var (temp, rawDirectory, _) = CreateRaw();
        using var _ = temp;
        File.Copy(Path.Combine(rawDirectory, "flow-001.png"), Path.Combine(rawDirectory, "flow-002.png"));
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation { Source = "flow-001.png", Output = "Result.png" },
                new Model_WorkflowScreenshotImageAnnotation { Source = "flow-002.png", Output = "result.PNG" },
            ],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.Errors.Should().Contain(error => error.Contains("Duplicate output file name"));
    }

    [Fact]
    public void Validate_ShouldRejectZoomOverlappingMask()
    {
        var (temp, rawDirectory, _) = CreateRaw();
        using var _ = temp;
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "flow-001.png",
                    Redactions = [new Model_WorkflowScreenshotRedaction { Box = new(50, 50, 80, 80), Mode = "solid" }],
                    Zooms = [new Model_WorkflowScreenshotZoom { Source = new(40, 40, 40, 40), Target = new(200, 200, 80, 80) }],
                },
            ],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.Errors.Should().Contain(error => error.Contains("overlaps a redaction mask"));
    }

    [Fact]
    public void Validate_ShouldRejectBadgeOutsideCrop()
    {
        var (temp, rawDirectory, _) = CreateRaw();
        using var _ = temp;
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "flow-001.png",
                    Crop = new(100, 100, 200, 150),
                    Callouts = [new Model_WorkflowScreenshotCallout { Box = new(120, 120, 80, 40), Number = 1, Badge = new(95, 130) }],
                },
            ],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.Errors.Should().Contain(error => error.Contains("callouts[].badge") && error.Contains("outside"));
    }

    [Fact]
    public void Validate_ShouldRejectCaptionThatDoesNotFit()
    {
        var (temp, rawDirectory, _) = CreateRaw(200, 100);
        using var _ = temp;
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "flow-001.png",
                    Captions = [new Model_WorkflowScreenshotCaption { Text = "This caption is far too wide for the output image", Anchor = "bottom-left" }],
                },
            ],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.Errors.Should().Contain(error => error.Contains("captions[] panel") && error.Contains("does not fit"));
    }

    [Fact]
    public void Validate_ShouldRejectCropOutsideBoundsAndFractionalRoundedAwayOutput()
    {
        var (temp, rawDirectory, _) = CreateRaw();
        using var _ = temp;
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation { Source = "flow-001.png", Crop = new(390, 290, 40, 40) },
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "flow-001.png",
                    Output = "second.png",
                    Crop = new(0, 0, 0.4f, 0.4f),
                },
            ],
        };

        var result = Service_WorkflowScreenshotAnnotationPreflight.Validate(rawDirectory, spec);

        result.Errors.Should().Contain(error => error.Contains("crop [390, 290, 40, 40]") && error.Contains("outside"));
        result.Errors.Should().Contain(error => error.Contains("zero-size output"));
    }
}
