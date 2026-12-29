using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotAnnotationRendererTests
{
    private readonly Service_WorkflowScreenshotAnnotationRenderer _renderer = new();

    [Fact]
    public void RenderImage_ShouldProduceAnnotatedPngWithTitleBar_WhenSpecContainsAllAnnotationKinds()
    {
        using var temp = new TempDirectory();
        var raw = temp.Combine("raw.png");
        File.WriteAllBytes(
            raw,
            TestImages.CreatePng(420, 300, new SKColor(64, 64, 64), canvas =>
            {
                using var paint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
                canvas.DrawRect(40, 40, 120, 60, paint);
            }));

        var annotation = new Model_WorkflowScreenshotImageAnnotation
        {
            Source = "raw.png",
            TitleBar = new Model_WorkflowScreenshotTitleBar { Text = "Enter the PO number", Subtitle = "Step 1" },
            Highlights = [new Model_WorkflowScreenshotHighlight { Box = new(40, 40, 120, 60) }],
            Callouts = [new Model_WorkflowScreenshotCallout { Box = new(40, 40, 120, 60), Number = 1 }],
            Arrows = [new Model_WorkflowScreenshotArrow { From = new(350, 80), To = new(170, 70), Label = "PO field" }],
            Captions = [new Model_WorkflowScreenshotCaption { Text = "Type the PO number", Anchor = "bottom-left" }],
            Redactions = [new Model_WorkflowScreenshotRedaction { Box = new(260, 200, 120, 60), Mode = "pixelate" }],
            Zooms = [new Model_WorkflowScreenshotZoom { Source = new(40, 40, 120, 60), Target = new(220, 160, 160, 80), Label = "Zoom" }],
        };

        var output = temp.Combine("out", "annotated.png");
        _renderer.RenderImage(raw, output, annotation);

        File.Exists(output).Should().BeTrue();
        using var bitmap = SKBitmap.Decode(output);
        bitmap.Width.Should().Be(420);
        bitmap.Height.Should().Be(364);

        var accentStrip = bitmap.GetPixel(2, 2);
        accentStrip.Red.Should().Be(0x4F);
        accentStrip.Green.Should().Be(0xA8);
        accentStrip.Blue.Should().Be(0xFF);

        var panel = bitmap.GetPixel(400, 10);
        panel.Red.Should().Be(0x20);
        panel.Green.Should().Be(0x25);
        panel.Blue.Should().Be(0x2C);
    }

    [Fact]
    public void RenderImage_ShouldCropOutput_WhenCropIsSpecified()
    {
        using var temp = new TempDirectory();
        var raw = temp.Combine("raw.png");
        File.WriteAllBytes(
            raw,
            TestImages.CreatePng(300, 200, SKColors.White, canvas =>
            {
                using var paint = new SKPaint { Color = SKColors.Red, Style = SKPaintStyle.Fill };
                canvas.DrawRect(100, 50, 60, 40, paint);
            }));

        var annotation = new Model_WorkflowScreenshotImageAnnotation
        {
            Source = "raw.png",
            Crop = new(100, 50, 120, 80),
        };
        var output = temp.Combine("annotated.png");

        _renderer.RenderImage(raw, output, annotation);

        using var bitmap = SKBitmap.Decode(output);
        bitmap.Width.Should().Be(120);
        bitmap.Height.Should().Be(80);
        var croppedOrigin = bitmap.GetPixel(0, 0);
        croppedOrigin.Red.Should().BeGreaterThan(200);
        croppedOrigin.Green.Should().BeLessThan(50);
        croppedOrigin.Blue.Should().BeLessThan(50);
        var bottomRight = bitmap.GetPixel(119, 79);
        bottomRight.Red.Should().BeGreaterThan(240);
        bottomRight.Green.Should().BeGreaterThan(240);
        bottomRight.Blue.Should().BeGreaterThan(240);
    }

    [Fact]
    public void RenderImage_ShouldThrow_WhenCalloutBoxHasNoSize()
    {
        using var temp = new TempDirectory();
        var raw = temp.Combine("raw.png");
        File.WriteAllBytes(raw, TestImages.CreatePng(100, 100, SKColors.White));
        var annotation = new Model_WorkflowScreenshotImageAnnotation
        {
            Source = "raw.png",
            Callouts = [new Model_WorkflowScreenshotCallout { Box = new(10, 10, 0, 20), Number = 1 }],
        };

        var act = () => _renderer.RenderImage(raw, temp.Combine("out.png"), annotation);

        act.Should().Throw<InvalidOperationException>().WithMessage("*callouts[].box*");
    }

    [Fact]
    public void Render_ShouldThrowFileNotFound_WhenRawScreenshotIsMissing()
    {
        using var temp = new TempDirectory();
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images = [new Model_WorkflowScreenshotImageAnnotation { Source = "missing.png" }],
        };

        var act = () => _renderer.Render(temp.Combine("raw"), temp.Combine("annotated"), spec);

        act.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void Render_ShouldOnlyRenderRequestedImage_WhenFilterIsProvided()
    {
        using var temp = new TempDirectory();
        var rawDirectory = temp.Combine("raw");
        Directory.CreateDirectory(rawDirectory);
        var png = TestImages.CreatePng(60, 40, SKColors.Gray);
        File.WriteAllBytes(Path.Combine(rawDirectory, "a.png"), png);
        File.WriteAllBytes(Path.Combine(rawDirectory, "b.png"), png);
        var annotatedDirectory = temp.Combine("annotated");
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation { Source = "a.png" },
                new Model_WorkflowScreenshotImageAnnotation { Source = "b.png" },
            ],
        };

        var result = _renderer.Render(rawDirectory, annotatedDirectory, spec, onlySourceFileName: "b.png");

        result.RenderedFiles.Should().ContainSingle();
        File.Exists(Path.Combine(annotatedDirectory, "b.png")).Should().BeTrue();
        File.Exists(Path.Combine(annotatedDirectory, "a.png")).Should().BeFalse();
    }

    [Fact]
    public void Deserialize_ShouldReadArrayAndObjectGeometry_WhenSpecJsonUsesCompactSyntax()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "workflow": "Demo",
              "images": [
                {
                  "source": "Demo-001.png",
                  "titleBar": { "text": "Step 1", "subtitle": "Enter PO" },
                  "crop": [10, 20, 100, 200],
                  "callouts": [ { "box": [1, 2, 3, 4], "number": 2, "badge": [5, 6] } ],
                  "arrows": [ { "from": [7, 8], "to": [9, 10] } ],
                  "redactions": [ { "box": { "x": 11, "y": 12, "width": 13, "height": 14 }, "mode": "solid" } ]
                }
              ]
            }
            """;

        var spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(json, WorkflowScreenshotJson.Options);

        spec.Should().NotBeNull();
        spec!.Workflow.Should().Be("Demo");
        var image = spec.Images.Should().ContainSingle().Subject;
        image.TitleBar!.Text.Should().Be("Step 1");
        image.Crop.Should().Be(new Model_WorkflowScreenshotRect(10, 20, 100, 200));
        image.Callouts[0].Box.Should().Be(new Model_WorkflowScreenshotRect(1, 2, 3, 4));
        image.Callouts[0].Badge.Should().Be(new Model_WorkflowScreenshotPoint(5, 6));
        image.Arrows[0].From.Should().Be(new Model_WorkflowScreenshotPoint(7, 8));
        image.Arrows[0].To.Should().Be(new Model_WorkflowScreenshotPoint(9, 10));
        image.Redactions[0].Box.Should().Be(new Model_WorkflowScreenshotRect(11, 12, 13, 14));
        image.Redactions[0].Mode.Should().Be("solid");
    }

    [Fact]
    public void Serialize_ShouldWriteGeometryAsArrays_WhenRoundTrippingSpec()
    {
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "Demo-001.png",
                    Callouts = [new Model_WorkflowScreenshotCallout { Box = new(1, 2, 3, 4), Number = 1 }],
                },
            ],
        };

        var json = JsonSerializer.Serialize(spec, WorkflowScreenshotJson.Options);

        json.Should().Contain("[");
        json.Should().Contain("1");
        var roundTripped = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(json, WorkflowScreenshotJson.Options);
        roundTripped!.Images[0].Callouts[0].Box.Should().Be(new Model_WorkflowScreenshotRect(1, 2, 3, 4));
    }
}
