using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotReviewTests
{
    private static (TempDirectory Temp, string WorkflowFolder, Service_WorkflowScreenshotWorkspace Workspace, Service_WorkflowScreenshotSession Session, TestTimeProvider Time)
        CreateWorkflow()
    {
        var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var time = new TestTimeProvider();
        var session = new Service_WorkflowScreenshotSession(
            workspace,
            new Service_WorkflowScreenshotManifestStore(),
            time);
        session.Start(temp.Path, "TestApp", "Demo Flow");
        session.SaveCapture(
            TestImages.CreatePng(40, 30, SKColors.Gray),
            Enum_WorkflowScreenshotCaptureTrigger.SessionStart,
            "Session start");
        session.SaveCapture(
            TestImages.CreatePng(40, 30, SKColors.SlateGray),
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            "Manual capture");
        session.Stop();
        var paths = workspace.GetPaths(temp.Path, "Demo Flow");
        return (temp, paths.WorkflowDirectory, workspace, session, time);
    }

    [Fact]
    public void Load_ShouldReadManifestFramesAndWarnWhenCompletionIsNotRecorded()
    {
        var (temp, workflowFolder, _, _, _) = CreateWorkflow();
        using var _ = temp;
        var review = new Service_WorkflowScreenshotReview();

        var state = review.Load(workflowFolder);

        state.Frames.Should().HaveCount(2);
        state.Frames[0].SourceFileName.Should().Be("Demo Flow-001.png");
        state.Frames[0].StepName.Should().Be("Session start");
        state.Frames[0].SourceSha256.Should().HaveLength(64);
        state.Warnings.Should().Contain(warning => warning.Contains("completion is not recorded"));
        state.CanClaimFullWorkflow.Should().BeFalse();
        state.IsBlocked.Should().BeFalse();
    }

    [Fact]
    public void Load_ShouldBlockFullWorkflowClaimUntilCompletionIsRecorded()
    {
        var (temp, workflowFolder, _, _, _) = CreateWorkflow();
        using var _ = temp;
        var review = new Service_WorkflowScreenshotReview();
        var state = review.Load(workflowFolder);
        state.Sidecar.ClaimsFullWorkflow = true;

        var saved = review.Load(workflowFolder);
        review.SaveSidecar(workflowFolder, state.Sidecar);
        var reloaded = review.Load(workflowFolder);

        reloaded.BlockingIssues.Should().Contain(issue => issue.Contains("full-workflow claim is blocked"));
        reloaded.CanClaimFullWorkflow.Should().BeFalse();
    }

    [Fact]
    public void Load_ShouldAllowFullWorkflowClaimWhenCompletedWithoutBlockingIssues()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var time = new TestTimeProvider();
        var session = new Service_WorkflowScreenshotSession(
            workspace,
            new Service_WorkflowScreenshotManifestStore(),
            time);
        session.Start(temp.Path, "TestApp", "Complete Flow");
        session.SaveCapture(
            TestImages.CreatePng(40, 30, SKColors.Gray),
            Enum_WorkflowScreenshotCaptureTrigger.SessionStart,
            "Session start");
        session.MarkWorkflowCompleted();
        session.Stop();
        var folder = workspace.GetPaths(temp.Path, "Complete Flow").WorkflowDirectory;
        var review = new Service_WorkflowScreenshotReview();
        var state = review.Load(folder);
        state.Sidecar.ClaimsFullWorkflow = true;
        review.SaveSidecar(folder, state.Sidecar);

        var reloaded = review.Load(folder);

        reloaded.Warnings.Should().NotContain(warning => warning.Contains("completion is not recorded"));
        reloaded.IsBlocked.Should().BeFalse();
        reloaded.CanClaimFullWorkflow.Should().BeTrue();
    }

    [Fact]
    public void Load_ShouldKeepChoicesBySourceHash_AndDropThemWhenPixelsChange()
    {
        var (temp, workflowFolder, _, _, _) = CreateWorkflow();
        using var _ = temp;
        var review = new Service_WorkflowScreenshotReview();
        var state = review.Load(workflowFolder);
        var first = state.Frames[0];
        first.Choice.Selected = true;
        first.Choice.Decision = Enum_WorkflowScreenshotReviewDecision.Keep;
        first.Choice.AltText = "A reviewed step";
        first.Choice.PrivacyDisposition = "No private data";
        review.SaveSidecar(workflowFolder, state.Sidecar);

        var reloaded = review.Load(workflowFolder);
        reloaded.Frames[0].Choice.Selected.Should().BeTrue();
        reloaded.Frames[0].Choice.AltText.Should().Be("A reviewed step");
        reloaded.Frames[0].Choice.Decision.Should().Be(Enum_WorkflowScreenshotReviewDecision.Keep);

        File.WriteAllBytes(first.RawPath, TestImages.CreatePng(40, 30, SKColors.Red));
        var changed = review.Load(workflowFolder);

        changed.Frames[0].Choice.Selected.Should().BeFalse();
        changed.Frames[0].Choice.AltText.Should().BeNull();
        changed.Frames[0].SourceSha256.Should().NotBe(first.SourceSha256);
    }

    [Fact]
    public void Load_ShouldReportBlockingIssues_WhenSelectedFrameHasNoAltTextOrIsFlagged()
    {
        var (temp, workflowFolder, _, _, _) = CreateWorkflow();
        using var _ = temp;
        var review = new Service_WorkflowScreenshotReview();
        var state = review.Load(workflowFolder);
        state.Frames[0].Choice.Selected = true;
        state.Frames[1].Choice.Blocking = true;
        state.Frames[1].Choice.Issue = "Missing final state";
        review.SaveSidecar(workflowFolder, state.Sidecar);

        var reloaded = review.Load(workflowFolder);

        reloaded.BlockingIssues.Should().Contain(issue => issue.Contains("no alt text"));
        reloaded.BlockingIssues.Should().Contain(issue => issue.Contains("Missing final state"));
        reloaded.IsBlocked.Should().BeTrue();
    }

    [Fact]
    public void SaveSidecar_ShouldWriteAtomicallyWithoutLeavingTemporaryFiles()
    {
        var (temp, workflowFolder, _, _, _) = CreateWorkflow();
        using var _ = temp;
        var review = new Service_WorkflowScreenshotReview();
        var state = review.Load(workflowFolder);

        review.SaveSidecar(workflowFolder, state.Sidecar);

        File.Exists(state.SidecarPath).Should().BeTrue();
        Directory.GetFiles(workflowFolder, "*.tmp").Should().BeEmpty();
        var roundTripped = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(state.SidecarPath),
            WorkflowScreenshotJson.Options);
        roundTripped!.WorkflowName.Should().Be("Demo Flow");
    }
}
