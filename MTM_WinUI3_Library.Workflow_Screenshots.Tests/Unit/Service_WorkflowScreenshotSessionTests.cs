using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotSessionTests
{
    private static (Service_WorkflowScreenshotSession Session, Service_WorkflowScreenshotWorkspace Workspace, TestTimeProvider Time)
        CreateSession()
    {
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var manifestStore = new Service_WorkflowScreenshotManifestStore();
        var time = new TestTimeProvider();
        return (new Service_WorkflowScreenshotSession(workspace, manifestStore, time), workspace, time);
    }

    [Fact]
    public void Start_ShouldRejectInvalidName_WhenNameIsNotFileNameSafe()
    {
        using var temp = new TempDirectory();
        var (session, _, _) = CreateSession();

        var result = session.Start(temp.Path, "TestApp", "bad/name");

        result.Success.Should().BeFalse();
        result.Error.Should().NotBeNullOrWhiteSpace();
        session.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Start_ShouldRejectExistingWorkflow_WhenNotStartingOver()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        var paths = workspace.GetPaths(temp.Path, "Existing Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        File.WriteAllText(Path.Combine(paths.RawDirectory, "keep.txt"), "keep");

        var result = session.Start(temp.Path, "TestApp", "Existing Flow", startOver: false);

        result.Success.Should().BeFalse();
        result.Error.Should().Contain("already exists");
        File.Exists(Path.Combine(paths.RawDirectory, "keep.txt")).Should().BeTrue();
        session.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Start_ShouldCreateFoldersAndManifest_WhenNameIsValid()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();

        var result = session.Start(temp.Path, "TestApp", "Receiving Guided");

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        Directory.Exists(paths.RawDirectory).Should().BeTrue();
        Directory.Exists(paths.AnnotatedDirectory).Should().BeTrue();
        File.Exists(paths.ManifestFilePath).Should().BeTrue();

        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(paths.ManifestFilePath),
            WorkflowScreenshotJson.Options);
        manifest.Should().NotBeNull();
        manifest!.WorkflowName.Should().Be("Receiving Guided");
        manifest.AppName.Should().Be("TestApp");
        manifest.StartedAtUtc.Should().Be(time.UtcNow);
        manifest.Steps.Should().BeEmpty();
    }

    [Fact]
    public void SaveCapture_ShouldWriteNumberedFilesAndManifestSteps_WhenCalledRepeatedly()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var png = TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White);

        var first = session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.SessionStart, "Session start", "Test Window");
        var second = session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.Manual, "Manual capture", "Test Window");
        var third = session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep, "Enter PO", "Test Window");

        first!.Step.FileName.Should().Be("Receiving Guided-001.png");
        second!.Step.FileName.Should().Be("Receiving Guided-002.png");
        third!.Step.FileName.Should().Be("Receiving Guided-003.png");
        File.Exists(Path.Combine(paths.RawDirectory, "Receiving Guided-001.png")).Should().BeTrue();
        File.Exists(Path.Combine(paths.RawDirectory, "Receiving Guided-003.png")).Should().BeTrue();
        session.StepCount.Should().Be(3);

        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(paths.ManifestFilePath),
            WorkflowScreenshotJson.Options);
        manifest!.Steps.Should().HaveCount(3);
        manifest.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.SessionStart);
        manifest.Steps[1].StepName.Should().Be("Manual capture");
        manifest.Steps[2].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep);
        manifest.Steps[2].StepName.Should().Be("Enter PO");
        manifest.Steps[2].WindowTitle.Should().Be("Test Window");
    }

    [Fact]
    public void Start_ShouldDeleteExistingFolder_WhenStartingOver()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        var paths = workspace.GetPaths(temp.Path, "Existing Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        var staleRaw = Path.Combine(paths.RawDirectory, "old-001.png");
        var staleAnnotated = Path.Combine(paths.AnnotatedDirectory, "old-001.png");
        File.WriteAllText(staleRaw, "old");
        File.WriteAllText(staleAnnotated, "old");
        time.UtcNow = time.UtcNow.AddMinutes(5);

        var result = session.Start(temp.Path, "TestApp", "Existing Flow", startOver: true);

        result.Success.Should().BeTrue();
        File.Exists(staleRaw).Should().BeFalse();
        File.Exists(staleAnnotated).Should().BeFalse();
        Directory.Exists(paths.RawDirectory).Should().BeTrue();
        session.StepCount.Should().Be(0);
        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(paths.ManifestFilePath),
            WorkflowScreenshotJson.Options);
        manifest!.StartedAtUtc.Should().Be(time.UtcNow);
    }

    [Fact]
    public void Stop_ShouldRecordEndedAtAndClearActiveSession_WhenSessionIsActive()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        time.UtcNow = time.UtcNow.AddMinutes(2);

        session.Stop();

        session.IsActive.Should().BeFalse();
        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(paths.ManifestFilePath),
            WorkflowScreenshotJson.Options);
        manifest!.EndedAtUtc.Should().Be(time.UtcNow);
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        manifest.WorkflowCompletedAtUtc.Should().BeNull();
    }

    [Fact]
    public void MarkWorkflowCompleted_ShouldKeepCompletionTimestampSeparateFromEndedAt()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var completionTime = time.UtcNow.AddMinutes(1);
        var endTime = time.UtcNow.AddMinutes(2);

        time.UtcNow = completionTime;
        session.MarkWorkflowCompleted();
        time.UtcNow = endTime;
        session.Stop();

        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(paths.ManifestFilePath),
            WorkflowScreenshotJson.Options);
        manifest!.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.WorkflowCompletedAtUtc.Should().Be(completionTime);
        manifest.EndedAtUtc.Should().Be(endTime);
    }

    [Fact]
    public void SaveCapture_ShouldLeaveNoTemporaryFilesInRawFolder()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var png = TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White);

        var saved = session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.Manual, "Manual capture");

        saved.Should().NotBeNull();
        Directory.GetFiles(paths.RawDirectory, "*.tmp").Should().BeEmpty();
        File.ReadAllBytes(saved!.FilePath).Should().Equal(png);
    }

    [Fact]
    public void ReconcileRawFiles_ShouldRemoveTempAndPreserveUnmatchedFilesUnderUnmatched()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var png = TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White);
        var saved = session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.Manual, "Manual capture");
        var interruptedTemp = Path.Combine(paths.RawDirectory, "Receiving Guided-002.png.abc.tmp");
        File.WriteAllBytes(interruptedTemp, [1, 2, 3]);
        var orphan = Path.Combine(paths.RawDirectory, "Receiving Guided-099.png");
        var orphanBytes = new byte[] { 9, 8, 7, 6 };
        File.WriteAllBytes(orphan, orphanBytes);

        var result = workspace.ReconcileRawFiles(temp.Path, "Receiving Guided");

        result.RemovedTempFiles.Should().Be(1);
        result.MovedUnmatchedFiles.Should().Be(1);
        result.MissingManifestFiles.Should().BeEmpty();
        File.Exists(interruptedTemp).Should().BeFalse();
        File.Exists(orphan).Should().BeFalse();
        File.Exists(saved!.FilePath).Should().BeTrue();
        var movedPath = Path.Combine(paths.RawDirectory, "unmatched", "Receiving Guided-099.png");
        File.Exists(movedPath).Should().BeTrue();
        File.ReadAllBytes(movedPath).Should().Equal(orphanBytes);
    }

    [Fact]
    public void ReconcileRawFiles_ShouldReportMissingManifestFiles_WithoutDeletingManifest()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var saved = session.SaveCapture(
            TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White),
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            "Manual capture")!;
        File.Delete(saved.FilePath);

        var result = workspace.ReconcileRawFiles(temp.Path, "Receiving Guided");

        result.MissingManifestFiles.Should().Contain(saved.Step.FileName);
        session.StepCount.Should().Be(1);
    }

    [Fact]
    public void SuggestAvailableWorkflowName_ShouldReturnNextFreeTakeName()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();

        workspace.SuggestAvailableWorkflowName(temp.Path, "Receiving Guided").Should().Be("Receiving Guided");

        Directory.CreateDirectory(workspace.GetPaths(temp.Path, "Receiving Guided").WorkflowDirectory);
        workspace.SuggestAvailableWorkflowName(temp.Path, "Receiving Guided").Should().Be("Receiving Guided - Take 2");

        Directory.CreateDirectory(workspace.GetPaths(temp.Path, "Receiving Guided - Take 2").WorkflowDirectory);
        workspace.SuggestAvailableWorkflowName(temp.Path, "Receiving Guided - Take 2").Should().Be("Receiving Guided - Take 3");
    }
}
