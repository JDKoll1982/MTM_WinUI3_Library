using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Cli;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class CliApplicationTests
{
    [Fact]
    public void Run_ShouldScaffoldValidateAndRender_WhenWorkflowFolderContainsRawScreenshots()
    {
        using var temp = new TempDirectory();
        var workflowFolder = temp.Combine("docs", "Tutorial Screenshots", "CliFlow");
        var rawFolder = Path.Combine(workflowFolder, "raw");
        Directory.CreateDirectory(rawFolder);
        var rawPng = TestImages.CreatePng(200, 120, SKColors.SlateGray);
        File.WriteAllBytes(Path.Combine(rawFolder, "CliFlow-001.png"), rawPng);

        var stdout = new StringWriter();
        var stderr = new StringWriter();

        CliApplication.Run(["scaffold-spec", "--workflow-dir", workflowFolder], stdout, stderr).Should().Be(0);
        var specPath = Path.Combine(workflowFolder, "CliFlow.annotations.json");
        File.Exists(specPath).Should().BeTrue();
        var scaffolded = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
            File.ReadAllText(specPath),
            WorkflowScreenshotJson.Options);
        scaffolded!.Images.Should().ContainSingle(entry => entry.Source == "CliFlow-001.png");

        scaffolded.Images[0].TitleBar = new Model_WorkflowScreenshotTitleBar { Text = "CliFlow step 1" };
        File.WriteAllText(specPath, JsonSerializer.Serialize(scaffolded, WorkflowScreenshotJson.Options));

        stdout = new StringWriter();
        stderr = new StringWriter();
        CliApplication.Run(["validate", "--workflow-dir", workflowFolder], stdout, stderr).Should().Be(0);

        stdout = new StringWriter();
        stderr = new StringWriter();
        CliApplication.Run(["render", "--workflow-dir", workflowFolder], stdout, stderr).Should().Be(0);
        var annotatedPath = Path.Combine(workflowFolder, "annotated", "CliFlow-001.png");
        File.Exists(annotatedPath).Should().BeTrue();
        using var annotated = SKBitmap.Decode(annotatedPath);
        annotated.Height.Should().Be(120 + 64);

        stdout = new StringWriter();
        stderr = new StringWriter();
        CliApplication.Run(["list", "--workflow-dir", workflowFolder], stdout, stderr).Should().Be(0);
        stdout.ToString().Should().Contain("CliFlow");
    }

    [Fact]
    public void Run_ShouldReturnErrorCode_WhenWorkflowFolderDoesNotExist()
    {
        using var temp = new TempDirectory();
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var exitCode = CliApplication.Run(
            ["render", "--workflow-dir", temp.Combine("missing")],
            stdout,
            stderr);

        exitCode.Should().Be(1);
        stderr.ToString().Should().Contain("workflow folder not found");
    }

    [Fact]
    public void Run_ShouldReturnErrorCode_WhenSpecFileIsMissing()
    {
        using var temp = new TempDirectory();
        var workflowFolder = temp.Combine("EmptyFlow");
        Directory.CreateDirectory(Path.Combine(workflowFolder, "raw"));
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var exitCode = CliApplication.Run(
            ["render", "--workflow-dir", workflowFolder],
            stdout,
            stderr);

        exitCode.Should().Be(1);
        stderr.ToString().Should().Contain("annotation spec not found");
    }

    [Fact]
    public void Run_ShouldReportSharedPreflightErrors_WhenSpecUnsafe()
    {
        using var temp = new TempDirectory();
        var workflowFolder = temp.Combine("docs", "Tutorial Screenshots", "UnsafeFlow");
        Directory.CreateDirectory(Path.Combine(workflowFolder, "raw"));
        File.WriteAllBytes(Path.Combine(workflowFolder, "raw", "UnsafeFlow-001.png"), TestImages.CreatePng(200, 200, SKColors.Gray));
        var spec = new Model_WorkflowScreenshotAnnotationSpec
        {
            SchemaVersion = 2,
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "UnsafeFlow-001.png",
                    Redactions = [new Model_WorkflowScreenshotRedaction { Box = new(20, 20, 60, 60), Mode = "solid" }],
                    Zooms = [new Model_WorkflowScreenshotZoom { Source = new(40, 40, 20, 20), Target = new(120, 120, 40, 40) }],
                },
            ],
        };
        File.WriteAllText(
            Path.Combine(workflowFolder, "UnsafeFlow.annotations.json"),
            JsonSerializer.Serialize(spec, WorkflowScreenshotJson.Options));
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var exitCode = CliApplication.Run(["validate", "--workflow-dir", workflowFolder], stdout, stderr);

        exitCode.Should().Be(1);
        stderr.ToString().Should().Contain("Unsupported schemaVersion 2");
        stderr.ToString().Should().Contain("overlaps a redaction mask");
        Directory.Exists(Path.Combine(workflowFolder, "annotated")).Should().BeFalse();
    }

    [Fact]
    public void Run_ShouldPrintHelp_WhenHelpArgumentProvided()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();

        var exitCode = CliApplication.Run(["help"], stdout, stderr);

        exitCode.Should().Be(0);
        stdout.ToString().Should().Contain("workflow-shots");
        stderr.ToString().Should().BeEmpty();
    }
}
