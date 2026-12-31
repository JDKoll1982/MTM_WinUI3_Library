using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotManifestTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ended = new(2026, 12, 29, 12, 0, 12, TimeSpan.Zero);

    [Fact]
    public void Save_ShouldWriteSchemaVersion2ScreenshotManifestWithExactCasing()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Fictional Rack.json");
        var manifest = new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Fictional Rack",
            AppName = "Synthetic Capture Laboratory",
            StartedAtUtc = Started,
            RepoRoot = temp.Path,
            OutputFolderRelativePath = "captures",
            ActivityFileName = "Fictional Rack.activity.json",
            Notes = "Synthetic note",
            Steps =
            [
                new Model_WorkflowScreenshotStep
                {
                    StepNumber = 1,
                    FileName = "Fictional Rack-001.png",
                    CapturedAtUtc = Started.AddSeconds(1),
                    Trigger = Enum_WorkflowScreenshotCaptureTrigger.Manual,
                    StepName = "Dock scan",
                    WindowTitle = "Synthetic host",
                },
            ],
        };

        new Service_WorkflowScreenshotManifestStore().Save(path, manifest);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        root.GetProperty("schemaVersion").GetInt32().Should().Be(Model_WorkflowScreenshotManifest.CurrentSchemaVersion);
        root.GetProperty("captureMode").GetString().Should().Be("screenshots");
        root.GetProperty("notes").GetString().Should().Be("Synthetic note");
        root.TryGetProperty("video", out _).Should().BeFalse();
        root.TryGetProperty("CaptureMode", out _).Should().BeFalse();
        root.GetProperty("startedAtUtc").GetDateTimeOffset().Offset.Should().Be(TimeSpan.Zero);
        root.GetProperty("steps")[0].GetProperty("stepName").GetString().Should().Be("Dock scan");
        root.GetProperty("steps")[0].GetProperty("fileName").GetString().Should().Be("Fictional Rack-001.png");
        root.EnumerateObject().Should().OnlyContain(property => char.IsLower(property.Name[0]));

        var reloaded = new Service_WorkflowScreenshotManifestStore().Load(path);
        reloaded.Should().NotBeNull();
        reloaded!.SchemaVersion.Should().Be(2);
        reloaded.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        reloaded.Notes.Should().Be("Synthetic note");
        reloaded.Steps.Should().ContainSingle(step => step.StepName == "Dock scan");
    }

    [Fact]
    public void Save_ShouldWriteVideoMetadataWithExactNamesUnitsAndNoSteps()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Fictional Rack.json");
        var manifest = new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Fictional Rack",
            AppName = "Synthetic Capture Laboratory",
            StartedAtUtc = Started,
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
            RepoRoot = temp.Path,
            OutputFolderRelativePath = "captures",
            Video = new Model_WorkflowScreenshotVideoMetadata
            {
                FileName = "Fictional Rack.mp4",
                StartedAtUtc = Started,
                EndedAtUtc = Ended,
                Width = 1380,
                Height = 725,
                FrameRate = 30,
                DurationMs = 12345,
            },
        };

        var store = new Service_WorkflowScreenshotManifestStore();
        store.Save(path, manifest);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        root.GetProperty("schemaVersion").GetInt32().Should().Be(2);
        root.GetProperty("captureMode").GetString().Should().Be("video");
        root.GetProperty("steps").GetArrayLength().Should().Be(0);
        var video = root.GetProperty("video");
        video.GetProperty("fileName").GetString().Should().Be("Fictional Rack.mp4");
        video.GetProperty("startedAtUtc").GetDateTimeOffset().Offset.Should().Be(TimeSpan.Zero);
        video.GetProperty("endedAtUtc").GetDateTimeOffset().Offset.Should().Be(TimeSpan.Zero);
        video.GetProperty("width").GetInt32().Should().Be(1380);
        video.GetProperty("height").GetInt32().Should().Be(725);
        video.GetProperty("frameRate").GetDouble().Should().Be(30);
        video.GetProperty("durationMs").GetInt64().Should().Be(12345);
        video.TryGetProperty("DurationMs", out _).Should().BeFalse();
        video.TryGetProperty("durationMilliseconds", out _).Should().BeFalse();
        video.EnumerateObject().Should().OnlyContain(property => char.IsLower(property.Name[0]));

        var reloaded = store.Load(path);
        reloaded.Should().NotBeNull();
        reloaded!.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Video);
        reloaded.Steps.Should().BeEmpty();
        reloaded.Video.Should().BeEquivalentTo(manifest.Video);
    }

    [Fact]
    public void Workspace_paths_should_expose_video_and_controls_paths_without_changing_screenshot_names()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();

        var screenshots = workspace.GetPaths(temp.Path, "Fictional Rack", "captures");
        screenshots.ManifestFilePath.Should().EndWith(Path.Combine("Fictional Rack", "Fictional Rack.json"));
        screenshots.RawDirectory.Should().EndWith(Path.Combine("Fictional Rack", "raw"));
        screenshots.AnnotatedDirectory.Should().EndWith(Path.Combine("Fictional Rack", "annotated"));
        screenshots.ActivityLogFilePath.Should().EndWith(Path.Combine("Fictional Rack", "Fictional Rack.activity.json"));
        screenshots.VideoFilePath.Should().EndWith(Path.Combine("Fictional Rack", "Fictional Rack.mp4"));
        screenshots.ControlsFilePath.Should().EndWith(Path.Combine("Fictional Rack", "Fictional Rack.controls.json"));

        var video = workspace.GetPathsForMode(
            temp.Path,
            "Fictional Rack",
            Enum_WorkflowScreenshotCaptureMode.Video,
            "captures");
        video.VideoFilePath.Should().Be(screenshots.VideoFilePath);
        video.ControlsFilePath.Should().Be(screenshots.ControlsFilePath);
        video.RawDirectory.Should().BeEmpty();
        video.AnnotatedDirectory.Should().BeEmpty();

        var screenshotMode = workspace.GetPathsForMode(
            temp.Path,
            "Fictional Rack",
            Enum_WorkflowScreenshotCaptureMode.Screenshots,
            "captures");
        screenshotMode.Should().Be(screenshots);
    }

    [Fact]
    public void Save_should_leave_no_temporary_file_when_the_manifest_cannot_be_replaced()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Locked Flow.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        store.Save(
            path,
            new Model_WorkflowScreenshotManifest
            {
                WorkflowName = "Locked Flow",
                AppName = "Synthetic Capture Laboratory",
                StartedAtUtc = Started,
                RepoRoot = temp.Path,
                OutputFolderRelativePath = "captures",
                Notes = "Original note",
            });
        var originalBytes = File.ReadAllBytes(path);
        var updated = store.Load(path)!;
        updated.Notes = "Updated note";
        updated.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed;
        updated.EndedAtUtc = Ended;
        updated.WorkflowCompletedAtUtc = Ended;

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var failure = Record.Exception(() => store.Save(path, updated));
            (failure is IOException or UnauthorizedAccessException).Should().BeTrue(
                "a manifest held open for reading cannot be replaced");
            File.ReadAllBytes(path).Should().Equal(originalBytes);
            File.Exists(path + ".tmp").Should().BeFalse();
        }

        store.Save(path, updated);

        var reloaded = store.Load(path)!;
        reloaded.Notes.Should().Be("Updated note");
        reloaded.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        reloaded.EndedAtUtc.Should().Be(Ended);
        reloaded.WorkflowCompletedAtUtc.Should().Be(Ended);
        File.Exists(path + ".tmp").Should().BeFalse();
    }

    [Fact]
    public void Load_should_read_v1_fixture_as_screenshots_and_upgrade_only_on_explicit_save()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Legacy Flow.json");
        const string v1Json = """
            {
              "schemaVersion": 1,
              "workflowName": "Legacy Flow",
              "appName": "Synthetic Host",
              "startedAtUtc": "2026-12-29T12:00:00+00:00",
              "endedAtUtc": "2026-12-29T12:05:00+00:00",
              "completion": "Completed",
              "workflowCompletedAtUtc": "2026-12-29T12:05:00+00:00",
              "repoRoot": "C:\\Synthetic",
              "outputFolderRelativePath": "docs/Tutorial Screenshots",
              "activityFileName": "Legacy Flow.activity.json",
              "steps": [
                {
                  "stepNumber": 1,
                  "fileName": "Legacy Flow-001.png",
                  "capturedAtUtc": "2026-12-29T12:00:01+00:00",
                  "trigger": "SessionStart",
                  "stepName": "Open form"
                }
              ]
            }
            """;
        File.WriteAllText(path, v1Json);
        var originalBytes = File.ReadAllBytes(path);
        var store = new Service_WorkflowScreenshotManifestStore();

        var loaded = store.Load(path);

        loaded.Should().NotBeNull();
        loaded!.SchemaVersion.Should().Be(Model_WorkflowScreenshotManifest.LegacySchemaVersion);
        loaded.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        loaded.Video.Should().BeNull();
        loaded.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        loaded.EndedAtUtc.Should().Be(new DateTimeOffset(2026, 12, 29, 12, 5, 0, TimeSpan.Zero));
        loaded.WorkflowCompletedAtUtc.Should().Be(new DateTimeOffset(2026, 12, 29, 12, 5, 0, TimeSpan.Zero));
        loaded.Steps.Should().ContainSingle();
        loaded.Steps[0].StepName.Should().Be("Open form");
        loaded.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.SessionStart);
        File.ReadAllBytes(path).Should().Equal(originalBytes);

        store.Save(path, loaded);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        document.RootElement.GetProperty("schemaVersion").GetInt32().Should().Be(2);
        document.RootElement.GetProperty("captureMode").GetString().Should().Be("screenshots");
        document.RootElement.GetProperty("steps").GetArrayLength().Should().Be(1);
        document.RootElement.GetProperty("steps")[0].GetProperty("fileName").GetString().Should().Be("Legacy Flow-001.png");
        var upgraded = store.Load(path);
        upgraded!.SchemaVersion.Should().Be(2);
        upgraded.Steps[0].StepName.Should().Be("Open form");
    }

    [Fact]
    public void Load_and_Save_should_reject_unsupported_future_schema_versions_clearly()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("Future.json");
        File.WriteAllText(path, """{ "schemaVersion": 3, "workflowName": "Future" }""");
        var store = new Service_WorkflowScreenshotManifestStore();

        store.Invoking(item => item.Load(path))
            .Should().Throw<WorkflowScreenshotManifestException>()
            .WithMessage("*Unsupported manifest schemaVersion 3*Supported versions are 1 and 2*");

        var future = new Model_WorkflowScreenshotManifest
        {
            SchemaVersion = 3,
            WorkflowName = "Future",
        };
        store.Invoking(item => item.Save(path, future))
            .Should().Throw<WorkflowScreenshotManifestException>()
            .WithMessage("*Unsupported manifest schemaVersion 3*");
    }

    [Fact]
    public void Save_should_reject_impossible_mixed_or_incomplete_video_states()
    {
        using var temp = new TempDirectory();
        var store = new Service_WorkflowScreenshotManifestStore();
        var videoStep = new Model_WorkflowScreenshotStep { StepNumber = 1, FileName = "Fictional-001.png" };
        var video = new Model_WorkflowScreenshotVideoMetadata
        {
            FileName = "Fictional.mp4",
            StartedAtUtc = Started,
            EndedAtUtc = Ended,
            Width = 100,
            Height = 100,
            FrameRate = 30,
            DurationMs = 10,
        };

        var videoWithSteps = new Model_WorkflowScreenshotManifest
        {
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
            Steps = [videoStep],
        };
        store.Invoking(item => item.Save(temp.Combine("mixed-steps.json"), videoWithSteps))
            .Should().Throw<WorkflowScreenshotManifestException>()
            .WithMessage("*video manifest cannot contain screenshot steps*");

        var screenshotsWithVideo = new Model_WorkflowScreenshotManifest
        {
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Screenshots,
            Video = video,
        };
        store.Invoking(item => item.Save(temp.Combine("mixed-video.json"), screenshotsWithVideo))
            .Should().Throw<WorkflowScreenshotManifestException>()
            .WithMessage("*screenshots manifest cannot contain video metadata*");

        var invalidVideos = new[]
        {
            new Model_WorkflowScreenshotVideoMetadata { FileName = " ", Width = 100, Height = 100, FrameRate = 30 },
            new Model_WorkflowScreenshotVideoMetadata { FileName = "a.mp4", Width = 0, Height = 100, FrameRate = 30 },
            new Model_WorkflowScreenshotVideoMetadata { FileName = "a.mp4", Width = 100, Height = 100, FrameRate = 0 },
            new Model_WorkflowScreenshotVideoMetadata { FileName = "a.mp4", Width = 100, Height = 100, FrameRate = 30, DurationMs = -1 },
            new Model_WorkflowScreenshotVideoMetadata { FileName = "a.mp4", Width = 100, Height = 100, FrameRate = 30, StartedAtUtc = Ended, EndedAtUtc = Started },
        };
        foreach (var invalidVideo in invalidVideos)
        {
            var manifest = new Model_WorkflowScreenshotManifest
            {
                CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
                Video = invalidVideo,
            };
            store.Invoking(item => item.Save(temp.Combine("invalid-video.json"), manifest))
                .Should().Throw<WorkflowScreenshotManifestException>();
        }
    }
}
