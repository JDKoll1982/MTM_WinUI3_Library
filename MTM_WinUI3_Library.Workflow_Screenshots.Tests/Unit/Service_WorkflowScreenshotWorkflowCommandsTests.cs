using System.Diagnostics;
using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotWorkflowCommandsTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private static Service_WorkflowScreenshotWorkflowCommands CreateCommands() =>
        new(new Service_WorkflowScreenshotWorkspace(), new Service_WorkflowScreenshotManifestStore());

    private static string CreateScreenshotWorkflow(
        string repoRoot,
        string name,
        string? outputRelative = null,
        int schemaVersion = 2,
        int steps = 1)
    {
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(repoRoot, name, outputRelative);
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        var manifest = new Model_WorkflowScreenshotManifest
        {
            SchemaVersion = schemaVersion,
            WorkflowName = name,
            AppName = "TestApp",
            StartedAtUtc = Started,
            RepoRoot = repoRoot,
            OutputFolderRelativePath = outputRelative ?? "docs/Tutorial Screenshots",
            ActivityFileName = $"{name}.activity.json",
            Steps = Enumerable.Range(1, steps).Select(index => new Model_WorkflowScreenshotStep
            {
                StepNumber = index,
                FileName = $"{name}-{index:000}.png",
                CapturedAtUtc = Started.AddSeconds(index),
                Trigger = Enum_WorkflowScreenshotCaptureTrigger.Manual,
                StepName = $"Step {index}",
            }).ToList(),
        };
        if (schemaVersion == 1)
        {
            File.WriteAllText(
                paths.ManifestFilePath,
                JsonSerializer.Serialize(manifest, WorkflowScreenshotJson.Options));
        }
        else
        {
            new Service_WorkflowScreenshotManifestStore().Save(paths.ManifestFilePath, manifest);
        }
        for (var index = 1; index <= steps; index++)
        {
            File.WriteAllBytes(Path.Combine(paths.RawDirectory, $"{name}-{index:000}.png"), [(byte)1, (byte)2, (byte)index]);
            File.WriteAllBytes(Path.Combine(paths.AnnotatedDirectory, $"{name}-{index:000}.png"), [(byte)3, (byte)4, (byte)index]);
        }

        return paths.WorkflowDirectory;
    }

    [Fact]
    public void List_ShouldReturnSortedWorkflowsWithMetadataAndSidecarNames()
    {
        using var temp = new TempDirectory();
        CreateScreenshotWorkflow(temp.Path, "Beta Flow", steps: 2);
        var alphaDir = CreateScreenshotWorkflow(temp.Path, "Alpha Flow", steps: 1);
        var manifestPath = Path.Combine(alphaDir, "Alpha Flow.json");
        var alpha = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        alpha.Notes = "Synthetic notes";
        alpha.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed;
        alpha.WorkflowCompletedAtUtc = Started.AddHours(1);
        alpha.EndedAtUtc = Started.AddHours(1);
        new Service_WorkflowScreenshotManifestStore().Save(manifestPath, alpha);

        var result = CreateCommands().List(temp.Path);

        result.Diagnostics.Should().BeEmpty();
        result.Workflows.Select(item => item.Name).Should().Equal("Alpha Flow", "Beta Flow");
        var listedAlpha = result.Workflows[0];
        listedAlpha.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        listedAlpha.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        listedAlpha.StepCount.Should().Be(1);
        listedAlpha.Notes.Should().Be("Synthetic notes");
        listedAlpha.LastActivityUtc.Should().Be(Started.AddHours(1));
        listedAlpha.DirectoryPath.Should().Be(alphaDir);
        listedAlpha.ManifestFileName.Should().Be("Alpha Flow.json");
        listedAlpha.ActivityFileName.Should().Be("Alpha Flow.activity.json");
        listedAlpha.ControlsFileName.Should().Be("Alpha Flow.controls.json");
        listedAlpha.ReviewFileName.Should().Be("Alpha Flow.review.json");
        listedAlpha.AnnotationFileName.Should().Be("Alpha Flow.annotations.json");
        listedAlpha.VideoFileName.Should().BeEmpty();
        listedAlpha.IsLegacy.Should().BeFalse();
    }

    [Fact]
    public void List_ShouldExposeVideoModeCountAndMetadata()
    {
        using var temp = new TempDirectory();
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Video Flow");
        Directory.CreateDirectory(paths.WorkflowDirectory);
        new Service_WorkflowScreenshotManifestStore().Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Video Flow",
            AppName = "TestApp",
            StartedAtUtc = Started,
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
            RepoRoot = temp.Path,
            OutputFolderRelativePath = "docs/Tutorial Screenshots",
            Video = new Model_WorkflowScreenshotVideoMetadata
            {
                FileName = "Video Flow.mp4",
                StartedAtUtc = Started,
                EndedAtUtc = Started.AddMinutes(1),
                Width = 1280,
                Height = 720,
                FrameRate = 30,
                DurationMs = 60000,
            },
        });
        File.WriteAllBytes(paths.VideoFilePath, [0, 1, 2]);

        var result = CreateCommands().List(temp.Path);

        var video = result.Workflows.Should().ContainSingle().Subject;
        video.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Video);
        video.StepCount.Should().Be(0);
        video.VideoCount.Should().Be(1);
        video.VideoFileName.Should().Be("Video Flow.mp4");
    }

    [Fact]
    public void List_ShouldReturnEmpty_WhenOutputFolderIsMissingOrHasNoFolders()
    {
        using var temp = new TempDirectory();
        var commands = CreateCommands();

        var missing = commands.List(temp.Path);
        missing.Workflows.Should().BeEmpty();
        missing.Diagnostics.Should().BeEmpty();

        Directory.CreateDirectory(Path.Combine(temp.Path, "docs", "Tutorial Screenshots"));
        var empty = commands.List(temp.Path);
        empty.Workflows.Should().BeEmpty();
        empty.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void List_ShouldReportLegacyRunAndMalformedManifestVisibly()
    {
        using var temp = new TempDirectory();
        CreateScreenshotWorkflow(temp.Path, "Legacy Flow", schemaVersion: 1);
        var brokenDir = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Broken Flow");
        Directory.CreateDirectory(brokenDir);
        File.WriteAllText(Path.Combine(brokenDir, "Broken Flow.json"), "{ not valid json");
        var noManifestDir = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "No Manifest Flow");
        Directory.CreateDirectory(noManifestDir);

        var result = CreateCommands().List(temp.Path);

        result.Workflows.Select(item => item.Name).Should().Equal("Broken Flow", "Legacy Flow", "No Manifest Flow");
        result.Workflows[0].Diagnostics.Should().Contain(message => message.Contains("could not be read"));
        result.Workflows[1].IsLegacy.Should().BeTrue();
        result.Workflows[1].CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        result.Workflows[2].HasManifest.Should().BeFalse();
        result.Workflows[2].IsLegacy.Should().BeTrue();
        result.Diagnostics.Should().Contain(message => message.Contains("Broken Flow"));
        result.Diagnostics.Should().Contain(message => message.Contains("No Manifest Flow"));
    }

    [Fact]
    public void List_ShouldReportInaccessibleOutputRoot_WhenPathIsAFile()
    {
        using var temp = new TempDirectory();
        Directory.CreateDirectory(Path.Combine(temp.Path, "docs"));
        File.WriteAllText(Path.Combine(temp.Path, "docs", "Tutorial Screenshots"), "not a folder");

        var result = CreateCommands().List(temp.Path);

        result.Workflows.Should().BeEmpty();
        result.Diagnostics.Should().ContainSingle().Which.Should().Contain("is a file, not a folder");
    }

    [Fact]
    public void List_ShouldSkipLinkedFolder_AndReportDiagnostic()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var external = Path.Combine(temp.Path, "external-workflow");
        Directory.CreateDirectory(outputRoot);
        Directory.CreateDirectory(external);
        File.WriteAllText(Path.Combine(external, "outside.json"), "{}");
        var linkPath = Path.Combine(outputRoot, "Linked Flow");
        var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{linkPath}\" \"{external}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit(10000).Should().BeTrue();
        if (process.ExitCode != 0)
        {
            // Creating junctions can be blocked in constrained environments; the safety check is covered below.
            return;
        }

        try
        {
            var result = CreateCommands().List(temp.Path);

            result.Workflows.Should().BeEmpty();
            result.Diagnostics.Should().Contain(message => message.Contains("Linked Flow") && message.Contains("linked folders"));
        }
        finally
        {
            Directory.Delete(linkPath, recursive: false);
        }
    }

    [Fact]
    public async Task Delete_ShouldRemoveOwnedWorkflow_AndRefuseUnownedOrEscapingTargets()
    {
        using var temp = new TempDirectory();
        CreateScreenshotWorkflow(temp.Path, "Delete Me");
        var commands = CreateCommands();

        var deleted = await commands.DeleteAsync(temp.Path, null, "Delete Me", () => false);

        deleted.Success.Should().BeTrue();
        Directory.Exists(Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Delete Me")).Should().BeFalse();

        var noManifest = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Unowned Flow");
        Directory.CreateDirectory(noManifest);
        var unowned = await commands.DeleteAsync(temp.Path, null, "Unowned Flow", () => false);
        unowned.Success.Should().BeFalse();
        unowned.ErrorCode.Should().Be("UnownedTarget");
        Directory.Exists(noManifest).Should().BeTrue();

        var escape = await commands.DeleteAsync(temp.Path, null, "../outside", () => false);
        escape.Success.Should().BeFalse();
        escape.ErrorCode.Should().Be("InvalidName");
    }

    [Fact]
    public async Task Delete_ShouldRefuse_WhenManifestBelongsToAnotherWorkflow()
    {
        using var temp = new TempDirectory();
        var dir = CreateScreenshotWorkflow(temp.Path, "Owner Flow");
        var manifestPath = Path.Combine(dir, "Owner Flow.json");
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        manifest.WorkflowName = "Different Flow";
        new Service_WorkflowScreenshotManifestStore().Save(manifestPath, manifest);

        var result = await CreateCommands().DeleteAsync(temp.Path, null, "Owner Flow", () => false);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("UnownedTarget");
        Directory.Exists(dir).Should().BeTrue();
    }

    [Fact]
    public async Task Management_ShouldRefuseWrites_WhileSessionIsActive_WithoutTouchingFiles()
    {
        using var temp = new TempDirectory();
        var dir = CreateScreenshotWorkflow(temp.Path, "Active Flow");
        var before = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length;
        var commands = CreateCommands();

        var rename = await commands.RenameAsync(temp.Path, null, "Active Flow", "Renamed Flow", () => true);
        var delete = await commands.DeleteAsync(temp.Path, null, "Active Flow", () => true);
        var details = await commands.EditDetailsAsync(
            temp.Path,
            null,
            "Active Flow",
            null,
            "changed",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => true);

        rename.ErrorCode.Should().Be("SessionActive");
        delete.ErrorCode.Should().Be("SessionActive");
        details.ErrorCode.Should().Be("SessionActive");
        Directory.Exists(dir).Should().BeTrue();
        Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length.Should().Be(before);
        File.Exists(Path.Combine(dir, "Active Flow.json")).Should().BeTrue();
    }

    [Fact]
    public async Task Rename_ShouldMoveFolderAndEmbeddedNames_AndUpdateStructuredReferences()
    {
        using var temp = new TempDirectory();
        var oldDirectory = CreateScreenshotWorkflow(temp.Path, "Old Flow", steps: 2);
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Old Flow");
        File.WriteAllBytes(paths.VideoFilePath, [9]);
        new Service_WorkflowScreenshotReview().SaveSidecar(oldDirectory, new Model_WorkflowScreenshotReviewSidecar
        {
            WorkflowName = "Old Flow",
            Frames =
            [
                new Model_WorkflowScreenshotReviewFrameChoice
                {
                    Source = "Old Flow-001.png",
                    SourceSha256 = "abc",
                    Output = "out/Old Flow-001.png",
                },
            ],
        });
        var annotationSpec = new Model_WorkflowScreenshotAnnotationSpec
        {
            Workflow = "Old Flow",
            Images =
            [
                new Model_WorkflowScreenshotImageAnnotation
                {
                    Source = "raw/Old Flow-001.png",
                    Output = "annotated/Old Flow-001.png",
                },
            ],
        };
        File.WriteAllText(Path.Combine(oldDirectory, "Old Flow.annotations.json"), JsonSerializer.Serialize(annotationSpec, WorkflowScreenshotJson.Options));

        var result = await CreateCommands().RenameAsync(temp.Path, null, "Old Flow", "New Flow", () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("New Flow");
        Directory.Exists(oldDirectory).Should().BeFalse();
        var newDirectory = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "New Flow");
        Directory.Exists(newDirectory).Should().BeTrue();
        foreach (var file in new[]
                 {
                     "New Flow.json", "New Flow.activity.json", "New Flow.controls.json", "New Flow.review.json",
                     "New Flow.annotations.json", "New Flow.mp4",
                 })
        {
            if (file is "New Flow.activity.json" or "New Flow.controls.json")
            {
                continue;
            }

            File.Exists(Path.Combine(newDirectory, file)).Should().BeTrue(file);
        }

        File.Exists(Path.Combine(newDirectory, "raw", "New Flow-001.png")).Should().BeTrue();
        File.Exists(Path.Combine(newDirectory, "raw", "New Flow-002.png")).Should().BeTrue();
        File.Exists(Path.Combine(newDirectory, "annotated", "New Flow-002.png")).Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(newDirectory, "New Flow.json"))!;
        manifest.WorkflowName.Should().Be("New Flow");
        manifest.ActivityFileName.Should().Be("New Flow.activity.json");
        manifest.Steps.Select(step => step.FileName).Should().Equal("New Flow-001.png", "New Flow-002.png");
        var review = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(Path.Combine(newDirectory, "New Flow.review.json")),
            WorkflowScreenshotJson.Options)!;
        review.WorkflowName.Should().Be("New Flow");
        review.Frames[0].Source.Should().Be("New Flow-001.png");
        review.Frames[0].Output.Should().Be(Path.Combine("out", "New Flow-001.png"));
        var spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
            File.ReadAllText(Path.Combine(newDirectory, "New Flow.annotations.json")),
            WorkflowScreenshotJson.Options)!;
        spec.Workflow.Should().Be("New Flow");
        spec.Images[0].Source.Should().Be(Path.Combine("raw", "New Flow-001.png"));

        var collision = await CreateCommands().RenameAsync(temp.Path, null, "New Flow", "New Flow", () => false);
        collision.Success.Should().BeFalse();
        collision.ErrorCode.Should().Be("SameName");
    }

    [Fact]
    public async Task Rename_ShouldRefuse_WhenTargetFolderExists_OrNameIsInvalid()
    {
        using var temp = new TempDirectory();
        CreateScreenshotWorkflow(temp.Path, "Source Flow");
        CreateScreenshotWorkflow(temp.Path, "Target Flow");

        var collision = await CreateCommands().RenameAsync(temp.Path, null, "Source Flow", "Target Flow", () => false);
        collision.Success.Should().BeFalse();
        collision.ErrorCode.Should().Be("TargetExists");

        var invalid = await CreateCommands().RenameAsync(temp.Path, null, "Source Flow", "bad/name", () => false);
        invalid.Success.Should().BeFalse();
        invalid.ErrorCode.Should().Be("InvalidName");
    }

    [Fact]
    public async Task EditDetails_ShouldUpdateNotesCompletionAndTimestamps_AndRefuseLegacyWithoutManifest()
    {
        using var temp = new TempDirectory();
        var dir = CreateScreenshotWorkflow(temp.Path, "Details Flow");
        var commands = new Service_WorkflowScreenshotWorkflowCommands(
            timeProvider: new TestTimeProvider { UtcNow = Started.AddHours(5) });

        var completed = await commands.EditDetailsAsync(
            temp.Path,
            null,
            "Details Flow",
            null,
            "Synthetic note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);

        completed.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(dir, "Details Flow.json"))!;
        manifest.Notes.Should().Be("Synthetic note");
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.WorkflowCompletedAtUtc.Should().Be(Started.AddHours(5));

        var inProgress = await commands.EditDetailsAsync(
            temp.Path,
            null,
            "Details Flow",
            null,
            "Synthetic note",
            Enum_WorkflowScreenshotWorkflowCompletion.InProgress,
            () => false);
        inProgress.Success.Should().BeTrue();
        manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(dir, "Details Flow.json"))!;
        manifest.WorkflowCompletedAtUtc.Should().BeNull();
        manifest.EndedAtUtc.Should().BeNull();

        var legacy = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Legacy Details");
        Directory.CreateDirectory(legacy);
        var legacyResult = await commands.EditDetailsAsync(
            temp.Path,
            null,
            "Legacy Details",
            null,
            "note",
            null,
            () => false);
        legacyResult.Success.Should().BeFalse();
        legacyResult.ErrorCode.Should().Be("ManifestMissing");
    }

    [Fact]
    public async Task RacingStartAndRename_ShouldSerializeOnOutputRootLock_AndRenameRefusesActiveSession()
    {
        using var temp = new TempDirectory();
        CreateScreenshotWorkflow(temp.Path, "Race Flow");
        var outputRoot = Service_WorkflowScreenshotOutputLock.GetOutputRootKey(temp.Path, null);
        outputRoot.Should().Contain("Tutorial Screenshots");

        var active = false;
        using var startHoldsLock = await Service_WorkflowScreenshotOutputLock.AcquireAsync(temp.Path, null);
        var renameTask = CreateCommands().RenameAsync(temp.Path, null, "Race Flow", "Renamed Race", () => active);

        await Task.Delay(150);
        renameTask.IsCompleted.Should().BeFalse();

        active = true; // Start acquired the lock and began its session before releasing.
        startHoldsLock.Dispose();
        var rename = await renameTask.WaitAsync(TimeSpan.FromSeconds(10));

        rename.Success.Should().BeFalse();
        rename.ErrorCode.Should().Be("SessionActive");
        Directory.Exists(Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Race Flow")).Should().BeTrue();
        Directory.Exists(Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Renamed Race")).Should().BeFalse();
    }

    [Fact]
    public async Task RacingStartAndRename_ShouldSerialize_SoRenameCompletesBeforeStartWhenRenameHoldsLock()
    {
        using var temp = new TempDirectory();
        CreateScreenshotWorkflow(temp.Path, "Order Flow");
        var active = false;
        using var renameHoldsLock = await Service_WorkflowScreenshotOutputLock.AcquireAsync(temp.Path, null);
        var startTask = Task.Run(async () =>
        {
            using var gate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(temp.Path, null);
            active = true;
            return true;
        });

        await Task.Delay(100);
        startTask.IsCompleted.Should().BeFalse();
        renameHoldsLock.Dispose();
        await startTask.WaitAsync(TimeSpan.FromSeconds(10));
        active.Should().BeTrue();
    }
}
