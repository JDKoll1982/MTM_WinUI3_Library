using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotActivityLogTests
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
    public void Start_ShouldCreateActivityLogWithSessionStarted_WhenNameIsValid()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();

        var result = session.Start(temp.Path, "TestApp", "Receiving Guided");

        result.Success.Should().BeTrue();
        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        File.Exists(paths.ActivityLogFilePath).Should().BeTrue();
        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(paths.ManifestFilePath),
            WorkflowScreenshotJson.Options);
        manifest!.ActivityFileName.Should().Be("Receiving Guided.activity.json");
        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(paths.ActivityLogFilePath),
            WorkflowScreenshotJson.Options);
        activity!.StartedAtUtc.Should().Be(time.UtcNow);
        activity.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        activity.Events.Should().ContainSingle();
        activity.Events[0].Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.App);
        activity.Events[0].Action.Should().Be("sessionStarted");
        activity.Events[0].ElapsedMs.Should().Be(0);
    }

    [Fact]
    public void SaveCapture_ShouldPersistCaptureSavedEvent_WhenCaptureIsSaved()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        time.UtcNow = time.UtcNow.AddMilliseconds(500);
        var png = TestImages.CreatePng(20, 10, SKColors.White);

        session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.UiChange, "Screen change", "Test Window");

        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(paths.ActivityLogFilePath),
            WorkflowScreenshotJson.Options);
        activity!.Events.Should().HaveCount(2);
        var captureEvent = activity.Events[1];
        captureEvent.Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.App);
        captureEvent.Action.Should().Be("captureSaved");
        captureEvent.ElapsedMs.Should().BeApproximately(500, 0.1);
        captureEvent.Properties!["stepNumber"]!.ToString().Should().Be("1");
        captureEvent.Properties["fileName"]!.ToString().Should().Be("Receiving Guided-001.png");
        captureEvent.Properties["trigger"]!.ToString().Should().Be("UiChange");
    }

    [Fact]
    public void Stop_ShouldSerializeAllCategoriesAndCompletion_WhenEventsWereRecorded()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Receiving Guided");
        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Mouse,
            "leftButtonDown",
            configure: e =>
            {
                e.WindowTitle = "Main";
                e.ScreenX = 10;
                e.ScreenY = 20;
                e.ClientX = 3;
                e.ClientY = 4;
                e.Button = "left";
            });
        session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Keyboard,
            "keyDown",
            configure: e =>
            {
                e.VirtualKey = 65;
                e.Key = "A";
                e.Modifiers = "Ctrl";
            });
        session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.App,
            "log",
            configure: e =>
            {
                e.Severity = "INFO";
                e.Message = "Saved";
                e.Context = "Service_Test";
                e.Properties = new Dictionary<string, object?> { ["id"] = 42 };
            });
        time.UtcNow = time.UtcNow.AddSeconds(2);
        session.MarkWorkflowCompleted();

        var paths = workspace.GetPaths(temp.Path, "Receiving Guided");
        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(paths.ActivityLogFilePath),
            WorkflowScreenshotJson.Options);
        activity!.Events.Should().HaveCount(5);
        activity.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        activity.Events.Select(e => e.Sequence).Should().BeEquivalentTo([1, 2, 3, 4, 5]);
        activity.Events[1].Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.Mouse);
        activity.Events[1].Action.Should().Be("leftButtonDown");
        activity.Events[1].ElapsedMs.Should().BeApproximately(1000, 0.1);
        activity.Events[2].Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.Keyboard);
        activity.Events[2].Key.Should().Be("A");
        activity.Events[3].Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.App);
        activity.Events[3].Message.Should().Be("Saved");
        activity.Events[4].Action.Should().Be("workflowCompleted");

        time.UtcNow = time.UtcNow.AddSeconds(1);
        session.Stop();
        var stopped = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(paths.ActivityLogFilePath),
            WorkflowScreenshotJson.Options);
        stopped!.EndedAtUtc.Should().Be(time.UtcNow);
        stopped.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        stopped.Events[^1].Action.Should().Be("sessionStopped");
        stopped.Events[^1].ElapsedMs.Should().BeApproximately(4000, 0.1);
    }
}
