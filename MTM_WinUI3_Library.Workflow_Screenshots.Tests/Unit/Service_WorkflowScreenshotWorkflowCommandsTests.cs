using System.Diagnostics;
using System.Security.Cryptography;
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

    private static Model_WorkflowScreenshotDestructiveRequest ConfirmedDelete(
        string repoRoot,
        string name,
        string action = Model_WorkflowScreenshotDestructiveRequest.DeleteAction) =>
        new(
            action,
            name,
            new Service_WorkflowScreenshotWorkspace().GetPaths(repoRoot, name).WorkflowDirectory,
            Confirmed: true);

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

        var deleted = await commands.DeleteAsync(
            temp.Path, null, "Delete Me", ConfirmedDelete(temp.Path, "Delete Me"), () => false);

        deleted.Success.Should().BeTrue();
        Directory.Exists(Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Delete Me")).Should().BeFalse();

        var noManifest = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Unowned Flow");
        Directory.CreateDirectory(noManifest);
        var unowned = await commands.DeleteAsync(
            temp.Path, null, "Unowned Flow", ConfirmedDelete(temp.Path, "Unowned Flow"), () => false);
        unowned.Success.Should().BeFalse();
        unowned.ErrorCode.Should().Be("UnownedTarget");
        Directory.Exists(noManifest).Should().BeTrue();

        var escape = await commands.DeleteAsync(
            temp.Path,
            null,
            "../outside",
            new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "../outside",
                "../outside",
                Confirmed: true),
            () => false);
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

        var result = await CreateCommands().DeleteAsync(
            temp.Path, null, "Owner Flow", ConfirmedDelete(temp.Path, "Owner Flow"), () => false);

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
        var delete = await commands.DeleteAsync(
            temp.Path, null, "Active Flow", ConfirmedDelete(temp.Path, "Active Flow"), () => true);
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

    private static Dictionary<string, string> HashInventory(string directory)
    {
        var inventory = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
            inventory[relative] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        }

        return inventory;
    }

    private static Dictionary<string, string> HashInventoryWithoutManifest(string directory, string manifestFileName)
    {
        var inventory = HashInventory(directory);
        inventory.Remove(manifestFileName);
        return inventory;
    }

    private static string ManifestFingerprintWithoutEditableFields(string manifestPath)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        foreach (var editable in new[] { "notes", "completion", "endedAtUtc", "workflowCompletedAtUtc" })
        {
            node.Remove(editable);
        }

        return node.ToJsonString();
    }

    private static void SeedFullSidecarSet(string repoRoot, string name)
    {
        var directory = Path.Combine(repoRoot, "docs", "Tutorial Screenshots", name);
        var store = new Service_WorkflowScreenshotManifestStore();
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var manifest = store.Load(manifestPath)!;
        manifest.Notes = $"Notes for {name} stay untouched";
        manifest.Steps[0].StepName = $"Step one of {name}";
        manifest.Steps[0].WindowTitle = $"{name} window";
        store.Save(manifestPath, manifest);

        File.WriteAllText(
            Path.Combine(directory, $"{name}.activity.json"),
            JsonSerializer.Serialize(
                new Model_WorkflowScreenshotActivityLog
                {
                    WorkflowName = name,
                    AppName = "TestApp",
                    StartedAtUtc = Started,
                    Events =
                    [
                        new Model_WorkflowScreenshotActivityEvent
                        {
                            Sequence = 1,
                            TimestampUtc = Started.AddSeconds(1),
                            Category = Enum_WorkflowScreenshotActivityCategory.Interaction,
                            Action = "click",
                            Message = $"Entry describing {name} in user text",
                        },
                    ],
                },
                WorkflowScreenshotJson.Options));
        File.WriteAllText(Path.Combine(directory, $"{name}.controls.json"), "{\"schemaVersion\":2,\"controls\":{}}");
        new Service_WorkflowScreenshotReview().SaveSidecar(
            directory,
            new Model_WorkflowScreenshotReviewSidecar
            {
                WorkflowName = name,
                Frames =
                [
                    new Model_WorkflowScreenshotReviewFrameChoice
                    {
                        Source = $"{name}-001.png",
                        SourceSha256 = "sha-one",
                        Output = $"out/{name}-001.png",
                        VisibleState = $"{name} visible state",
                        Instruction = $"Review {name} instruction",
                        AltText = $"{name} alt text",
                    },
                    new Model_WorkflowScreenshotReviewFrameChoice
                    {
                        Source = $"{name}-002.png",
                        SourceSha256 = "sha-two",
                        Output = $"custom/{name} export.png",
                        VisibleState = "Second frame",
                    },
                ],
            });
        File.WriteAllText(
            Path.Combine(directory, $"{name}.annotations.json"),
            JsonSerializer.Serialize(
                new Model_WorkflowScreenshotAnnotationSpec
                {
                    Workflow = name,
                    Images =
                    [
                        new Model_WorkflowScreenshotImageAnnotation
                        {
                            Source = $"raw/{name}-001.png",
                            Output = $"annotated/{name}-001.png",
                            Captions = [new Model_WorkflowScreenshotCaption { Text = $"{name} caption" }],
                        },
                        new Model_WorkflowScreenshotImageAnnotation
                        {
                            Source = $"{name}-002.png",
                            Output = $"exports/{name} export.png",
                        },
                    ],
                },
                WorkflowScreenshotJson.Options));
        File.WriteAllBytes(Path.Combine(directory, $"{name}.mp4"), [0x10, 0x20, 0x30, 0x40]);
    }

    [Fact]
    public async Task Rename_ShouldMapEveryWorkflowFileAndUpdateOnlyStructuredReferences()
    {
        using var temp = new TempDirectory();
        var oldDirectory = CreateScreenshotWorkflow(temp.Path, "Old Flow", steps: 2);
        SeedFullSidecarSet(temp.Path, "Old Flow");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(oldDirectory);

        var result = await CreateCommands().RenameAsync(temp.Path, null, "Old Flow", "New Flow", () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("New Flow");
        Directory.Exists(oldDirectory).Should().BeFalse();
        var newDirectory = Path.Combine(outputRoot, "New Flow");
        HashInventory(newDirectory).Keys.Should().BeEquivalentTo(new[]
        {
            "New Flow.json",
            "New Flow.activity.json",
            "New Flow.controls.json",
            "New Flow.review.json",
            "New Flow.annotations.json",
            "New Flow.mp4",
            "raw/New Flow-001.png",
            "raw/New Flow-002.png",
            "annotated/New Flow-001.png",
            "annotated/New Flow-002.png",
        });
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal("New Flow");
        File.Exists(Path.Combine(outputRoot, ".mtm-rename.journal.json")).Should().BeFalse();

        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(newDirectory, "New Flow.json"))!;
        manifest.WorkflowName.Should().Be("New Flow");
        manifest.ActivityFileName.Should().Be("New Flow.activity.json");
        manifest.Steps.Select(step => step.FileName).Should().Equal("New Flow-001.png", "New Flow-002.png");
        manifest.Notes.Should().Be("Notes for Old Flow stay untouched");
        manifest.Steps[0].StepName.Should().Be("Step one of Old Flow");
        manifest.Steps[0].WindowTitle.Should().Be("Old Flow window");

        var activity = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(Path.Combine(newDirectory, "New Flow.activity.json")),
            WorkflowScreenshotJson.Options)!;
        activity.WorkflowName.Should().Be("New Flow");
        activity.Events[0].Message.Should().Be("Entry describing Old Flow in user text");

        var review = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(Path.Combine(newDirectory, "New Flow.review.json")),
            WorkflowScreenshotJson.Options)!;
        review.WorkflowName.Should().Be("New Flow");
        review.Frames[0].Source.Should().Be("New Flow-001.png");
        review.Frames[0].Output.Should().Be(Path.Combine("out", "New Flow-001.png"));
        review.Frames[0].VisibleState.Should().Be("Old Flow visible state");
        review.Frames[0].Instruction.Should().Be("Review Old Flow instruction");
        review.Frames[0].AltText.Should().Be("Old Flow alt text");
        review.Frames[0].SourceSha256.Should().Be("sha-one");
        review.Frames[1].Output.Should().Be("custom/Old Flow export.png");

        var spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
            File.ReadAllText(Path.Combine(newDirectory, "New Flow.annotations.json")),
            WorkflowScreenshotJson.Options)!;
        spec.Workflow.Should().Be("New Flow");
        spec.Images[0].Source.Should().Be(Path.Combine("raw", "New Flow-001.png"));
        spec.Images[0].Output.Should().Be(Path.Combine("annotated", "New Flow-001.png"));
        spec.Images[0].Captions[0].Text.Should().Be("Old Flow caption");
        spec.Images[1].Source.Should().Be("New Flow-002.png");
        spec.Images[1].Output.Should().Be("exports/Old Flow export.png");

        var after = HashInventory(newDirectory);
        after["raw/New Flow-001.png"].Should().Be(before["raw/Old Flow-001.png"]);
        after["raw/New Flow-002.png"].Should().Be(before["raw/Old Flow-002.png"]);
        after["annotated/New Flow-001.png"].Should().Be(before["annotated/Old Flow-001.png"]);
        after["annotated/New Flow-002.png"].Should().Be(before["annotated/Old Flow-002.png"]);
        after["New Flow.mp4"].Should().Be(before["Old Flow.mp4"]);
    }

    [Fact]
    public async Task Rename_ShouldRefuseInvalidEscapingAndIdenticalNames_WithoutChangingInventory()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Source Flow");
        var before = HashInventory(directory);
        var commands = CreateCommands();

        foreach (var bad in new[] { "", "   ", "bad/name", "bad\\name", "CON", "Name.", "../outside" })
        {
            var result = await commands.RenameAsync(temp.Path, null, "Source Flow", bad, () => false);
            result.Success.Should().BeFalse();
            result.ErrorCode.Should().Be("InvalidName", $"\"{bad}\" is not a valid workflow name");
        }

        var same = await commands.RenameAsync(temp.Path, null, "Source Flow", "Source Flow", () => false);
        same.Success.Should().BeFalse();
        same.ErrorCode.Should().Be("SameName");
        Directory.EnumerateFileSystemEntries(Path.Combine(temp.Path, "docs", "Tutorial Screenshots"))
            .Should().ContainSingle().Which.Should().Be(directory);
        HashInventory(directory).Should().Equal(before);
    }

    [Fact]
    public async Task Rename_ShouldRefuseTargetCollisions_IncludingCaseInsensitive_AndAllowCaseOnlyRename()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        CreateScreenshotWorkflow(temp.Path, "Source Flow");
        CreateScreenshotWorkflow(temp.Path, "Target Flow");
        var before = HashInventory(Path.Combine(outputRoot, "Source Flow"));

        var existing = await CreateCommands().RenameAsync(temp.Path, null, "Source Flow", "Target Flow", () => false);
        existing.Success.Should().BeFalse();
        existing.ErrorCode.Should().Be("TargetExists");

        CreateScreenshotWorkflow(temp.Path, "Other Flow");
        Directory.CreateDirectory(Path.Combine(outputRoot, "case target"));
        var unowned = await CreateCommands().RenameAsync(temp.Path, null, "Other Flow", "Case Target", () => false);
        unowned.Success.Should().BeFalse();
        unowned.ErrorCode.Should().Be("TargetExists");
        Directory.Exists(Path.Combine(outputRoot, "Other Flow")).Should().BeTrue();

        var caseOnly = await CreateCommands().RenameAsync(temp.Path, null, "Source Flow", "SOURCE FLOW", () => false);

        caseOnly.Success.Should().BeTrue();
        caseOnly.WorkflowName.Should().Be("SOURCE FLOW");
        var names = Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).ToList();
        names.Should().Contain("SOURCE FLOW");
        names.Should().NotContain("Source Flow");
        var after = HashInventory(Path.Combine(outputRoot, "SOURCE FLOW"));
        after.Keys.Should().BeEquivalentTo(new[]
        {
            "SOURCE FLOW.json", "raw/SOURCE FLOW-001.png", "annotated/SOURCE FLOW-001.png",
        });
        after["raw/SOURCE FLOW-001.png"].Should().Be(before["raw/Source Flow-001.png"]);
        after["annotated/SOURCE FLOW-001.png"].Should().Be(before["annotated/Source Flow-001.png"]);
    }

    [Fact]
    public async Task Rename_ShouldRefuseLinkedPathAndUnreadableMetadata_WithRenameInvalidMap()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var directory = CreateScreenshotWorkflow(temp.Path, "Broken Meta Flow");
        File.WriteAllText(Path.Combine(directory, "Broken Meta Flow.review.json"), "{ not valid json");
        var before = HashInventory(directory);

        var unreadable = await CreateCommands().RenameAsync(temp.Path, null, "Broken Meta Flow", "Renamed Meta Flow", () => false);

        unreadable.Success.Should().BeFalse();
        unreadable.ErrorCode.Should().Be("RenameInvalidMap");
        HashInventory(directory).Should().Equal(before);
        Directory.Exists(Path.Combine(outputRoot, "Renamed Meta Flow")).Should().BeFalse();
        File.Exists(Path.Combine(outputRoot, ".mtm-rename.journal.json")).Should().BeFalse();

        var linkedDirectory = CreateScreenshotWorkflow(temp.Path, "Linked Flow");
        var external = Path.Combine(temp.Path, "external");
        Directory.CreateDirectory(external);
        var junction = Path.Combine(linkedDirectory, "raw", "attached");
        var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{external}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit(10000).Should().BeTrue();
        if (process.ExitCode != 0)
        {
            // Creating junctions can be blocked in constrained environments.
            return;
        }

        try
        {
            var linked = await CreateCommands().RenameAsync(temp.Path, null, "Linked Flow", "Moved Linked Flow", () => false);

            linked.Success.Should().BeFalse();
            linked.ErrorCode.Should().Be("RenameInvalidMap");
            Directory.Exists(linkedDirectory).Should().BeTrue();
            Directory.Exists(Path.Combine(outputRoot, "Moved Linked Flow")).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(junction, recursive: false);
        }
    }

    [Fact]
    public async Task Rename_ShouldRollBackToOriginalInventory_WhenFailureIsInjectedAtEveryBoundary()
    {
        var recorder = CreateCommands();
        var boundaries = new List<string>();
        recorder.RenameBoundaryHook = boundaries.Add;
        using (var discovery = new TempDirectory())
        {
            CreateScreenshotWorkflow(discovery.Path, "Old Flow", steps: 2);
            SeedFullSidecarSet(discovery.Path, "Old Flow");
            var discovered = await recorder.RenameAsync(discovery.Path, null, "Old Flow", "New Flow", () => false);
            discovered.Success.Should().BeTrue();
        }

        boundaries.Should().Contain(name => name.StartsWith("before-move-", StringComparison.Ordinal));
        boundaries.Should().Contain(name => name.StartsWith("after-rewrite-", StringComparison.Ordinal));
        boundaries.Should().Contain("before-validation");
        boundaries.Should().Contain("before-commit");
        boundaries.Should().Contain("before-cleanup");
        var injectable = boundaries.Where(name => name != "after-cleanup").ToList();

        foreach (var boundary in injectable)
        {
            using var temp = new TempDirectory();
            var directory = CreateScreenshotWorkflow(temp.Path, "Old Flow", steps: 2);
            SeedFullSidecarSet(temp.Path, "Old Flow");
            var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
            var before = HashInventory(directory);
            var commands = CreateCommands();
            var target = boundary;
            commands.RenameBoundaryHook = name =>
            {
                if (string.Equals(name, target, StringComparison.Ordinal))
                {
                    throw new IOException($"Injected failure at {target}.");
                }
            };

            var result = await commands.RenameAsync(temp.Path, null, "Old Flow", "New Flow", () => false);

            result.Success.Should().BeFalse($"failure at {boundary} must fail the rename");
            result.ErrorCode.Should().Be("RenameFailed", $"failure at {boundary} must be rolled back");
            Directory.Exists(directory).Should().BeTrue($"failure at {boundary} must restore the original folder");
            HashInventory(directory).Should().Equal(before, $"failure at {boundary} must restore the original inventory");
            Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
                .Should().ContainSingle().Which.Should().Be("Old Flow", $"failure at {boundary} must leave no staging folder");
            File.Exists(Path.Combine(outputRoot, ".mtm-rename.journal.json"))
                .Should().BeFalse($"failure at {boundary} must remove the journal");
            Directory.EnumerateFiles(outputRoot).Should().BeEmpty($"failure at {boundary} must leave no stray file");
        }
    }

    [Fact]
    public async Task Rename_ShouldRollBack_WhenASidecarIsLocked()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Locked Flow", steps: 2);
        SeedFullSidecarSet(temp.Path, "Locked Flow");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var reviewPath = Path.Combine(directory, "Locked Flow.review.json");
        var before = HashInventory(directory);

        Model_WorkflowScreenshotManagementResult result;
        using (new FileStream(reviewPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await CreateCommands().RenameAsync(temp.Path, null, "Locked Flow", "Renamed Locked Flow", () => false);
        }

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("RenameInvalidMap");
        result.ErrorMessage.Should().Contain("review");
        Directory.Exists(directory).Should().BeTrue();
        HashInventory(directory).Should().Equal(before);
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal("Locked Flow");
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();

        var retry = await CreateCommands().RenameAsync(temp.Path, null, "Locked Flow", "Renamed Locked Flow", () => false);

        retry.Success.Should().BeTrue();
        Directory.Exists(Path.Combine(outputRoot, "Renamed Locked Flow")).Should().BeTrue();
    }

    [Fact]
    public async Task Rename_ShouldKeepJournalAndReportRecoveryRequired_WhenRollbackCannotFinish()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Recovery Flow", steps: 2);
        SeedFullSidecarSet(temp.Path, "Recovery Flow");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(directory);
        var commands = CreateCommands();
        commands.RenameBoundaryHook = name =>
        {
            if (name == "after-rename-0")
            {
                throw new WorkflowScreenshotRenameInterruptedException(name);
            }
        };

        var interrupted = await commands.RenameAsync(temp.Path, null, "Recovery Flow", "Recovered Flow", () => false);

        interrupted.Success.Should().BeFalse();
        interrupted.ErrorCode.Should().Be("RenameFailed");
        var journalPath = Path.Combine(outputRoot, ".mtm-rename.journal.json");
        File.Exists(journalPath).Should().BeTrue();
        var journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotRenameJournal>(
            File.ReadAllText(journalPath),
            WorkflowScreenshotJson.Options)!;
        var staging = Path.Combine(outputRoot, journal.StagingName);
        Directory.Exists(staging).Should().BeTrue();
        var movedFirst = Path.Combine(staging, journal.Entries[0].To);
        File.Exists(movedFirst).Should().BeTrue();

        commands.RenameBoundaryHook = null;
        Model_WorkflowScreenshotManagementResult blocked;
        using (new FileStream(movedFirst, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            blocked = await commands.RecoverPendingRenameAsync(temp.Path, null, () => false);
        }

        blocked.Success.Should().BeFalse();
        blocked.ErrorCode.Should().Be("RenameRecoveryRequired");
        File.Exists(journalPath).Should().BeTrue();
        Directory.Exists(staging).Should().BeTrue();

        var recovered = await commands.RecoverPendingRenameAsync(temp.Path, null, () => false);

        recovered.Success.Should().BeTrue();
        recovered.WorkflowName.Should().Be("Recovery Flow");
        Directory.Exists(directory).Should().BeTrue();
        HashInventory(directory).Should().Equal(before);
        File.Exists(journalPath).Should().BeFalse();
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal("Recovery Flow");
    }

    [Fact]
    public async Task Recovery_ShouldRestoreOriginalInventory_AfterInterruptionAtEveryBoundary()
    {
        var recorder = CreateCommands();
        var boundaries = new List<string>();
        recorder.RenameBoundaryHook = boundaries.Add;
        using (var discovery = new TempDirectory())
        {
            CreateScreenshotWorkflow(discovery.Path, "Old Flow", steps: 2);
            SeedFullSidecarSet(discovery.Path, "Old Flow");
            (await recorder.RenameAsync(discovery.Path, null, "Old Flow", "New Flow", () => false)).Success.Should().BeTrue();
        }

        boundaries.Should().Contain("after-cleanup");
        foreach (var boundary in boundaries)
        {
            using var temp = new TempDirectory();
            var directory = CreateScreenshotWorkflow(temp.Path, "Old Flow", steps: 2);
            SeedFullSidecarSet(temp.Path, "Old Flow");
            var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
            var before = HashInventory(directory);
            var commands = CreateCommands();
            var target = boundary;
            commands.RenameBoundaryHook = name =>
            {
                if (string.Equals(name, target, StringComparison.Ordinal))
                {
                    throw new WorkflowScreenshotRenameInterruptedException(target);
                }
            };

            var interrupted = await commands.RenameAsync(temp.Path, null, "Old Flow", "New Flow", () => false);

            interrupted.Success.Should().BeFalse($"interruption at {boundary} must not report success");
            commands.RenameBoundaryHook = null;
            var journalPath = Path.Combine(outputRoot, ".mtm-rename.journal.json");
            var journalLeft = File.Exists(journalPath);

            var recovered = await commands.RecoverPendingRenameAsync(temp.Path, null, () => false);

            recovered.Success.Should().BeTrue($"recovery after {boundary} must succeed");
            if (boundary == "after-cleanup")
            {
                recovered.WorkflowName.Should().BeNull($"recovery after {boundary} has nothing to recover");
                journalLeft.Should().BeFalse();
                Directory.Exists(directory).Should().BeFalse();
                HashInventory(Path.Combine(outputRoot, "New Flow")).Should().NotBeEmpty();
                continue;
            }

            journalLeft.Should().Be(boundary != "before-journal", $"journal presence after interruption at {boundary}");
            recovered.WorkflowName.Should().Be(
                boundary == "before-journal" ? null : "Old Flow",
                $"recovery after {boundary} restores the journal's workflow");
            Directory.Exists(directory).Should().BeTrue($"recovery after {boundary} must restore the original folder");
            HashInventory(directory).Should().Equal(before, $"recovery after {boundary} must restore the original inventory");
            Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
                .Should().ContainSingle().Which.Should().Be("Old Flow", $"recovery after {boundary} must remove the staging folder");
            Directory.EnumerateFiles(outputRoot).Should().BeEmpty($"recovery after {boundary} must remove the journal");
            File.Exists(journalPath).Should().BeFalse();

            var second = await commands.RecoverPendingRenameAsync(temp.Path, null, () => false);

            second.Success.Should().BeTrue();
            second.WorkflowName.Should().BeNull();
            HashInventory(directory).Should().Equal(before);
        }
    }

    [Fact]
    public async Task RecoverPendingRenameAsync_ShouldHonourSessionCheckAndWriterLock()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Guard Flow", steps: 2);
        SeedFullSidecarSet(temp.Path, "Guard Flow");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(directory);
        var commands = CreateCommands();
        commands.RenameBoundaryHook = name =>
        {
            if (name == "after-folder-stage")
            {
                throw new WorkflowScreenshotRenameInterruptedException(name);
            }
        };
        (await commands.RenameAsync(temp.Path, null, "Guard Flow", "Moved Guard Flow", () => false))
            .Success.Should().BeFalse();
        commands.RenameBoundaryHook = null;

        var active = await commands.RecoverPendingRenameAsync(temp.Path, null, () => true);

        active.Success.Should().BeFalse();
        active.ErrorCode.Should().Be("SessionActive");
        File.Exists(Path.Combine(outputRoot, ".mtm-rename.journal.json")).Should().BeTrue();

        using (var held = await Service_WorkflowScreenshotOutputLock.AcquireAsync(temp.Path, null))
        {
            var waiting = commands.RecoverPendingRenameAsync(temp.Path, null, () => false);
            await Task.Delay(200);
            waiting.IsCompleted.Should().BeFalse();
            held.Dispose();

            var recovered = await waiting.WaitAsync(TimeSpan.FromSeconds(10));

            recovered.Success.Should().BeTrue();
            recovered.WorkflowName.Should().Be("Guard Flow");
        }

        Directory.Exists(directory).Should().BeTrue();
        HashInventory(directory).Should().Equal(before);
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().ContainSingle().Which.Should().Be("Guard Flow");
    }

    [Fact]
    public async Task Rename_ShouldMapDuplicateRawHashesByFileName_AndLeavePrefixOnlyNamesAlone()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Dup Flow", steps: 2);
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Dup Flow");
        var duplicateBytes = new byte[] { 0x7A, 0x7B, 0x7C };
        File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Dup Flow-001.png"), duplicateBytes);
        File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Dup Flow-002.png"), duplicateBytes);
        File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Dup Flowery-001.png"), [0x01, 0x02]);
        File.WriteAllBytes(Path.Combine(paths.AnnotatedDirectory, "Dup Flowery-001.png"), [0x03, 0x04]);
        new Service_WorkflowScreenshotReview().SaveSidecar(
            directory,
            new Model_WorkflowScreenshotReviewSidecar
            {
                WorkflowName = "Dup Flow",
                BlockingIssues = ["Dup Flow blocking issue stays"],
                Frames =
                [
                    new Model_WorkflowScreenshotReviewFrameChoice
                    {
                        Source = "Dup Flow-001.png",
                        SourceSha256 = "same-hash",
                        Output = "annotated/Dup Flow-001.png",
                    },
                    new Model_WorkflowScreenshotReviewFrameChoice
                    {
                        Source = "Dup Flow-002.png",
                        SourceSha256 = "same-hash",
                        Output = "annotated/Dup Flow-002.png",
                    },
                ],
            });
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");

        var result = await CreateCommands().RenameAsync(temp.Path, null, "Dup Flow", "Renamed Dup Flow", () => false);

        result.Success.Should().BeTrue();
        var newDirectory = Path.Combine(outputRoot, "Renamed Dup Flow");
        var after = HashInventory(newDirectory);
        after.Should().ContainKey("raw/Renamed Dup Flow-001.png");
        after.Should().ContainKey("raw/Renamed Dup Flow-002.png");
        after["raw/Renamed Dup Flow-001.png"].Should().Be(after["raw/Renamed Dup Flow-002.png"]);
        after.Should().ContainKey("raw/Dup Flowery-001.png");
        after.Should().ContainKey("annotated/Dup Flowery-001.png");
        after.Keys.Should().NotContain("raw/Renamed Dup Flowery-001.png");
        var review = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(Path.Combine(newDirectory, "Renamed Dup Flow.review.json")),
            WorkflowScreenshotJson.Options)!;
        review.Frames[0].Source.Should().Be("Renamed Dup Flow-001.png");
        review.Frames[1].Source.Should().Be("Renamed Dup Flow-002.png");
        review.Frames[0].SourceSha256.Should().Be("same-hash");
        review.Frames[1].SourceSha256.Should().Be("same-hash");
        review.BlockingIssues.Should().Equal("Dup Flow blocking issue stays");
    }

    [Fact]
    public async Task Rename_ShouldSucceed_WhenOptionalSidecarsAreMissing()
    {
        using var temp = new TempDirectory();
        var oldDirectory = CreateScreenshotWorkflow(temp.Path, "Bare Flow", steps: 1);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");

        var result = await CreateCommands().RenameAsync(temp.Path, null, "Bare Flow", "Renamed Bare Flow", () => false);

        result.Success.Should().BeTrue();
        Directory.Exists(oldDirectory).Should().BeFalse();
        HashInventory(Path.Combine(outputRoot, "Renamed Bare Flow")).Keys.Should().BeEquivalentTo(new[]
        {
            "Renamed Bare Flow.json", "raw/Renamed Bare Flow-001.png", "annotated/Renamed Bare Flow-001.png",
        });
    }

    [Fact]
    public async Task Rename_ShouldRenameVideoAndManifestVideoMetadata()
    {
        using var temp = new TempDirectory();
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Video Flow");
        Directory.CreateDirectory(paths.WorkflowDirectory);
        var store = new Service_WorkflowScreenshotManifestStore();
        store.Save(
            paths.ManifestFilePath,
            new Model_WorkflowScreenshotManifest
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
        var videoBytes = new byte[] { 0x00, 0x01, 0x02, 0x03, 0x04 };
        File.WriteAllBytes(paths.VideoFilePath, videoBytes);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");

        var result = await CreateCommands().RenameAsync(temp.Path, null, "Video Flow", "Renamed Video Flow", () => false);

        result.Success.Should().BeTrue();
        var newDirectory = Path.Combine(outputRoot, "Renamed Video Flow");
        File.Exists(Path.Combine(newDirectory, "Renamed Video Flow.mp4")).Should().BeTrue();
        File.Exists(Path.Combine(newDirectory, "Video Flow.mp4")).Should().BeFalse();
        File.ReadAllBytes(Path.Combine(newDirectory, "Renamed Video Flow.mp4")).Should().Equal(videoBytes);
        var manifest = store.Load(Path.Combine(newDirectory, "Renamed Video Flow.json"))!;
        manifest.WorkflowName.Should().Be("Renamed Video Flow");
        manifest.Video!.FileName.Should().Be("Renamed Video Flow.mp4");
    }

    private static void SeedStepEditSidecars(string repoRoot, string name, int steps)
    {
        var directory = Path.Combine(repoRoot, "docs", "Tutorial Screenshots", name);
        var store = new Service_WorkflowScreenshotManifestStore();
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var manifest = store.Load(manifestPath)!;
        for (var index = 0; index < manifest.Steps.Count; index++)
        {
            manifest.Steps[index].StepName = $"Step name {index + 1}";
            manifest.Steps[index].WindowTitle = $"Window {index + 1}";
        }

        store.Save(manifestPath, manifest);
        new Service_WorkflowScreenshotReview().SaveSidecar(
            directory,
            new Model_WorkflowScreenshotReviewSidecar
            {
                WorkflowName = name,
                Frames = Enumerable.Range(1, steps).Select(index => new Model_WorkflowScreenshotReviewFrameChoice
                {
                    Source = $"{name}-{index:000}.png",
                    SourceSha256 = $"sha-{index}",
                    Output = index == 2
                        ? $"custom/{name} cover.png"
                        : Path.Combine("out", $"{name}-{index:000}.png"),
                    VisibleState = $"Visible {index}",
                    AltText = $"Alt {index}",
                }).ToList(),
            });
        File.WriteAllText(
            Path.Combine(directory, $"{name}.annotations.json"),
            JsonSerializer.Serialize(
                new Model_WorkflowScreenshotAnnotationSpec
                {
                    Workflow = name,
                    Images = Enumerable.Range(1, steps).Select(index => new Model_WorkflowScreenshotImageAnnotation
                    {
                        Source = index % 2 == 1
                            ? Path.Combine("raw", $"{name}-{index:000}.png")
                            : $"{name}-{index:000}.png",
                        Output = index == 2
                            ? $"exports/{name} cover.png"
                            : Path.Combine("annotated", $"{name}-{index:000}.png"),
                        Captions = [new Model_WorkflowScreenshotCaption { Text = $"{name} caption {index}" }],
                    }).ToList(),
                },
                WorkflowScreenshotJson.Options));
        File.WriteAllBytes(Path.Combine(directory, "annotated", $"{name} cover.png"), [0xAA, 0xBB]);
    }

    private static void CreateVideoWorkflow(string repoRoot, string name)
    {
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(repoRoot, name);
        Directory.CreateDirectory(paths.WorkflowDirectory);
        new Service_WorkflowScreenshotManifestStore().Save(
            paths.ManifestFilePath,
            new Model_WorkflowScreenshotManifest
            {
                WorkflowName = name,
                AppName = "TestApp",
                StartedAtUtc = Started,
                CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
                RepoRoot = repoRoot,
                OutputFolderRelativePath = "docs/Tutorial Screenshots",
                Video = new Model_WorkflowScreenshotVideoMetadata
                {
                    FileName = $"{name}.mp4",
                    StartedAtUtc = Started,
                    EndedAtUtc = Started.AddMinutes(1),
                    Width = 1280,
                    Height = 720,
                    FrameRate = 30,
                    DurationMs = 60000,
                },
            });
    }

    [Fact]
    public async Task EditSteps_List_ShouldReturnNumberFileStepNameTriggerAndTimestampInManifestOrder()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "List Flow", steps: 3);
        var store = new Service_WorkflowScreenshotManifestStore();
        var manifestPath = Path.Combine(directory, "List Flow.json");
        var manifest = store.Load(manifestPath)!;
        manifest.Steps[1].Trigger = Enum_WorkflowScreenshotCaptureTrigger.UiChange;
        manifest.Steps[1].StepName = "Second step";
        manifest.Steps[2].StepName = null;
        store.Save(manifestPath, manifest);

        var result = await CreateCommands().ListStepsAsync(temp.Path, null, "List Flow", () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("List Flow");
        result.Steps.Should().HaveCount(3);
        result.Steps.Select(step => step.StepNumber).Should().Equal(1, 2, 3);
        result.Steps.Select(step => step.FileName).Should().Equal(
            "List Flow-001.png", "List Flow-002.png", "List Flow-003.png");
        result.Steps[0].StepName.Should().Be("Step 1");
        result.Steps[1].StepName.Should().Be("Second step");
        result.Steps[2].StepName.Should().BeNull();
        result.Steps[1].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.UiChange);
        result.Steps[1].CapturedAtUtc.Should().Be(Started.AddSeconds(2));
    }

    [Fact]
    public async Task EditSteps_List_ShouldRefuseVideoWorkflowAndMissingManifest()
    {
        using var temp = new TempDirectory();
        CreateVideoWorkflow(temp.Path, "Video List");
        var legacyDirectory = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Legacy List");
        Directory.CreateDirectory(Path.Combine(legacyDirectory, "raw"));
        File.WriteAllBytes(Path.Combine(legacyDirectory, "raw", "Legacy List-001.png"), [1, 2, 3]);

        var video = await CreateCommands().ListStepsAsync(temp.Path, null, "Video List", () => false);
        var legacy = await CreateCommands().ListStepsAsync(temp.Path, null, "Legacy List", () => false);

        video.Success.Should().BeFalse();
        video.ErrorCode.Should().Be("VideoStepsUnsupported");
        video.Steps.Should().BeEmpty();
        legacy.Success.Should().BeFalse();
        legacy.ErrorCode.Should().Be("ManifestMissing");
        legacy.Steps.Should().BeEmpty();
    }

    [Fact]
    public async Task EditSteps_Rename_ShouldChangeStepNameOnly_WithoutTouchingFilesOrReferences()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Rename Step Flow", steps: 3);
        SeedStepEditSidecars(temp.Path, "Rename Step Flow", steps: 3);
        var store = new Service_WorkflowScreenshotManifestStore();
        var manifestPath = Path.Combine(directory, "Rename Step Flow.json");
        var before = HashInventory(directory);
        var beforeManifest = store.Load(manifestPath)!;

        var result = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Rename Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, "Rename", "Renamed middle step"),
            () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("Rename Step Flow");
        var renamed = store.Load(manifestPath)!;
        renamed.Steps.Select(step => step.StepName).Should().Equal("Step name 1", "Renamed middle step", "Step name 3");
        renamed.Steps.Select(step => step.StepNumber).Should().Equal(1, 2, 3);
        renamed.Steps.Select(step => step.FileName).Should().Equal(beforeManifest.Steps.Select(step => step.FileName));
        renamed.Steps.Select(step => step.Trigger).Should().Equal(beforeManifest.Steps.Select(step => step.Trigger));
        renamed.Steps.Select(step => step.CapturedAtUtc).Should().Equal(beforeManifest.Steps.Select(step => step.CapturedAtUtc));
        renamed.Notes.Should().Be(beforeManifest.Notes);
        var after = HashInventory(directory);
        after.Keys.Should().BeEquivalentTo(before.Keys);
        foreach (var path in before.Keys.Where(path => path != "Rename Step Flow.json"))
        {
            after[path].Should().Be(before[path], $"{path} must not change when only a step name is edited");
        }

        var cleared = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Rename Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, "rename", "   "),
            () => false);

        cleared.Success.Should().BeTrue();
        store.Load(manifestPath)!.Steps[1].StepName.Should().BeNull();
    }

    [Fact]
    public async Task EditSteps_MoveUpAndMoveDown_ShouldRenumberRawAndAnnotatedContiguously()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Reorder Flow", steps: 4);
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Reorder Flow");
        var manifestPath = Path.Combine(directory, "Reorder Flow.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var rawBefore = Enumerable.Range(1, 4)
            .ToDictionary(index => index, index => File.ReadAllBytes(Path.Combine(paths.RawDirectory, $"Reorder Flow-{index:000}.png")));
        var annotatedBefore = Enumerable.Range(1, 4)
            .ToDictionary(index => index, index => File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, $"Reorder Flow-{index:000}.png")));

        var movedUp = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Reorder Flow",
            new Model_WorkflowScreenshotStepEditRequest(2, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);

        movedUp.Success.Should().BeTrue();
        var afterUp = store.Load(manifestPath)!;
        afterUp.Steps.Select(step => step.StepName).Should().Equal("Step 1", "Step 3", "Step 2", "Step 4");
        afterUp.Steps.Select(step => step.StepNumber).Should().Equal(1, 2, 3, 4);
        afterUp.Steps.Select(step => step.FileName).Should().Equal(
            "Reorder Flow-001.png", "Reorder Flow-002.png", "Reorder Flow-003.png", "Reorder Flow-004.png");
        afterUp.Steps[1].CapturedAtUtc.Should().Be(Started.AddSeconds(3));
        HashInventory(directory).Keys.Should().BeEquivalentTo(new[]
        {
            "Reorder Flow.json",
            "raw/Reorder Flow-001.png",
            "raw/Reorder Flow-002.png",
            "raw/Reorder Flow-003.png",
            "raw/Reorder Flow-004.png",
            "annotated/Reorder Flow-001.png",
            "annotated/Reorder Flow-002.png",
            "annotated/Reorder Flow-003.png",
            "annotated/Reorder Flow-004.png",
        });
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Reorder Flow-001.png")).Should().Equal(rawBefore[1]);
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Reorder Flow-002.png")).Should().Equal(rawBefore[3]);
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Reorder Flow-003.png")).Should().Equal(rawBefore[2]);
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Reorder Flow-004.png")).Should().Equal(rawBefore[4]);
        File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Reorder Flow-002.png")).Should().Equal(annotatedBefore[3]);
        File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Reorder Flow-003.png")).Should().Equal(annotatedBefore[2]);

        var movedDown = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Reorder Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveDownOperation),
            () => false);

        movedDown.Success.Should().BeTrue();
        var afterDown = store.Load(manifestPath)!;
        afterDown.Steps.Select(step => step.StepName).Should().Equal("Step 1", "Step 2", "Step 3", "Step 4");
        afterDown.Steps.Select(step => step.StepNumber).Should().Equal(1, 2, 3, 4);
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Reorder Flow-002.png")).Should().Equal(rawBefore[2]);
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Reorder Flow-003.png")).Should().Equal(rawBefore[3]);
        File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Reorder Flow-002.png")).Should().Equal(annotatedBefore[2]);
        File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Reorder Flow-003.png")).Should().Equal(annotatedBefore[3]);
    }

    [Fact]
    public async Task EditSteps_Delete_ShouldHandleFirstLastMiddleAndOnlyStep()
    {
        static async Task AssertDeleteAsync(int deleteIndex, string[] expectedNames)
        {
            using var temp = new TempDirectory();
            var directory = CreateScreenshotWorkflow(temp.Path, "Delete Flow", steps: 4);
            var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Delete Flow");
            var manifestPath = Path.Combine(directory, "Delete Flow.json");
            var store = new Service_WorkflowScreenshotManifestStore();
            var rawBefore = Enumerable.Range(1, 4)
                .ToDictionary(index => index, index => File.ReadAllBytes(Path.Combine(paths.RawDirectory, $"Delete Flow-{index:000}.png")));

            var result = await CreateCommands().EditStepsAsync(
                temp.Path,
                null,
                "Delete Flow",
                new Model_WorkflowScreenshotStepEditRequest(deleteIndex, Model_WorkflowScreenshotStepEditRequest.DeleteOperation, Confirmed: true),
                () => false);

            result.Success.Should().BeTrue();
            var manifest = store.Load(manifestPath)!;
            manifest.Steps.Select(step => step.StepName).Should().Equal(expectedNames);
            manifest.Steps.Select(step => step.StepNumber).Should().Equal(Enumerable.Range(1, expectedNames.Length));
            manifest.Steps.Select(step => step.FileName).Should().Equal(
                Enumerable.Range(1, expectedNames.Length).Select(index => $"Delete Flow-{index:000}.png"));
            var inventory = HashInventory(directory);
            inventory.Keys.Should().BeEquivalentTo(new[] { "Delete Flow.json" }.Concat(
                Enumerable.Range(1, expectedNames.Length).Select(index => $"raw/Delete Flow-{index:000}.png")).Concat(
                Enumerable.Range(1, expectedNames.Length).Select(index => $"annotated/Delete Flow-{index:000}.png")));
            for (var index = 0; index < expectedNames.Length; index++)
            {
                var oldIndex = int.Parse(expectedNames[index].Replace("Step ", string.Empty, StringComparison.Ordinal));
                File.ReadAllBytes(Path.Combine(paths.RawDirectory, $"Delete Flow-{index + 1:000}.png"))
                    .Should().Equal(rawBefore[oldIndex]);
            }
        }

        await AssertDeleteAsync(0, ["Step 2", "Step 3", "Step 4"]);
        await AssertDeleteAsync(3, ["Step 1", "Step 2", "Step 3"]);
        await AssertDeleteAsync(1, ["Step 1", "Step 3", "Step 4"]);

        using var solo = new TempDirectory();
        var soloDirectory = CreateScreenshotWorkflow(solo.Path, "Solo Flow", steps: 1);
        var result = await CreateCommands().EditStepsAsync(
            solo.Path,
            null,
            "Solo Flow",
            new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.DeleteOperation, Confirmed: true),
            () => false);

        result.Success.Should().BeTrue();
        new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(soloDirectory, "Solo Flow.json"))!.Steps.Should().BeEmpty();
        Directory.GetFiles(Path.Combine(soloDirectory, "raw"), "*.png").Should().BeEmpty();
        Directory.GetFiles(Path.Combine(soloDirectory, "annotated"), "*.png").Should().BeEmpty();
    }

    [Fact]
    public async Task EditSteps_ShouldPreservePaddingWidthAndRenumberNonContiguousNumbersFrom001()
    {
        using var temp = new TempDirectory();
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Padded Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        var store = new Service_WorkflowScreenshotManifestStore();
        store.Save(
            paths.ManifestFilePath,
            new Model_WorkflowScreenshotManifest
            {
                WorkflowName = "Padded Flow",
                AppName = "TestApp",
                StartedAtUtc = Started,
                RepoRoot = temp.Path,
                OutputFolderRelativePath = "docs/Tutorial Screenshots",
                Steps = new[] { 1, 3, 5 }.Select((number, index) => new Model_WorkflowScreenshotStep
                {
                    StepNumber = number,
                    FileName = $"Padded Flow-{index + 1:0000}.png",
                    CapturedAtUtc = Started.AddSeconds(index + 1),
                    Trigger = Enum_WorkflowScreenshotCaptureTrigger.Manual,
                    StepName = $"Padded {index + 1}",
                }).ToList(),
            });
        for (var index = 1; index <= 3; index++)
        {
            File.WriteAllBytes(Path.Combine(paths.RawDirectory, $"Padded Flow-{index:0000}.png"), [(byte)index, 0x10]);
            File.WriteAllBytes(Path.Combine(paths.AnnotatedDirectory, $"Padded Flow-{index:0000}.png"), [(byte)index, 0x20]);
        }

        var result = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Padded Flow",
            new Model_WorkflowScreenshotStepEditRequest(2, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);

        result.Success.Should().BeTrue();
        var manifest = store.Load(paths.ManifestFilePath)!;
        manifest.Steps.Select(step => step.StepName).Should().Equal("Padded 1", "Padded 3", "Padded 2");
        manifest.Steps.Select(step => step.StepNumber).Should().Equal(1, 2, 3);
        manifest.Steps.Select(step => step.FileName).Should().Equal(
            "Padded Flow-0001.png", "Padded Flow-0002.png", "Padded Flow-0003.png");
        HashInventory(paths.WorkflowDirectory).Keys.Should().BeEquivalentTo(new[]
        {
            "Padded Flow.json",
            "raw/Padded Flow-0001.png",
            "raw/Padded Flow-0002.png",
            "raw/Padded Flow-0003.png",
            "annotated/Padded Flow-0001.png",
            "annotated/Padded Flow-0002.png",
            "annotated/Padded Flow-0003.png",
        });
        File.ReadAllBytes(Path.Combine(paths.RawDirectory, "Padded Flow-0002.png")).Should().Equal(new byte[] { 3, 0x10 });
        File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Padded Flow-0003.png")).Should().Equal(new byte[] { 2, 0x20 });
    }

    [Fact]
    public async Task EditSteps_Reorder_ShouldRepointManifestReviewAndAnnotationReferencesAndPreserveCustomOutputs()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Repoint Flow", steps: 4);
        SeedStepEditSidecars(temp.Path, "Repoint Flow", steps: 4);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(directory);

        var result = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Repoint Flow",
            new Model_WorkflowScreenshotStepEditRequest(2, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(directory, "Repoint Flow.json"))!;
        manifest.Steps.Select(step => step.StepName).Should().Equal("Step name 1", "Step name 3", "Step name 2", "Step name 4");
        manifest.Steps.Select(step => step.StepNumber).Should().Equal(1, 2, 3, 4);
        manifest.Steps.Select(step => step.FileName).Should().Equal(
            "Repoint Flow-001.png", "Repoint Flow-002.png", "Repoint Flow-003.png", "Repoint Flow-004.png");
        manifest.Steps.Select(step => step.WindowTitle).Should().Equal("Window 1", "Window 3", "Window 2", "Window 4");
        manifest.Steps[1].CapturedAtUtc.Should().Be(Started.AddSeconds(3));

        var review = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(Path.Combine(directory, "Repoint Flow.review.json")),
            WorkflowScreenshotJson.Options)!;
        review.Frames.Should().HaveCount(4);
        review.Frames.Select(frame => frame.SourceSha256).Should().Equal("sha-1", "sha-2", "sha-3", "sha-4");
        review.Frames[0].Source.Should().Be("Repoint Flow-001.png");
        review.Frames[0].Output.Should().Be(Path.Combine("out", "Repoint Flow-001.png"));
        review.Frames[1].Source.Should().Be("Repoint Flow-003.png");
        review.Frames[1].Output.Should().Be("custom/Repoint Flow cover.png");
        review.Frames[2].Source.Should().Be("Repoint Flow-002.png");
        review.Frames[2].Output.Should().Be(Path.Combine("out", "Repoint Flow-002.png"));
        review.Frames[3].Source.Should().Be("Repoint Flow-004.png");
        review.Frames[0].VisibleState.Should().Be("Visible 1");
        review.Frames[1].AltText.Should().Be("Alt 2");

        var spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
            File.ReadAllText(Path.Combine(directory, "Repoint Flow.annotations.json")),
            WorkflowScreenshotJson.Options)!;
        spec.Images.Should().HaveCount(4);
        spec.Images[0].Source.Should().Be(Path.Combine("raw", "Repoint Flow-001.png"));
        spec.Images[0].Output.Should().Be(Path.Combine("annotated", "Repoint Flow-001.png"));
        spec.Images[1].Source.Should().Be("Repoint Flow-003.png");
        spec.Images[1].Output.Should().Be("exports/Repoint Flow cover.png");
        spec.Images[2].Source.Should().Be(Path.Combine("raw", "Repoint Flow-002.png"));
        spec.Images[2].Output.Should().Be(Path.Combine("annotated", "Repoint Flow-002.png"));
        spec.Images[3].Source.Should().Be("Repoint Flow-004.png");
        spec.Images[3].Output.Should().Be(Path.Combine("annotated", "Repoint Flow-004.png"));
        spec.Images[0].Captions[0].Text.Should().Be("Repoint Flow caption 1");
        spec.Images[1].Captions[0].Text.Should().Be("Repoint Flow caption 2");

        var after = HashInventory(directory);
        after.Keys.Should().NotContain(path => path.Contains(".mtm-step-", StringComparison.Ordinal));
        after["raw/Repoint Flow-001.png"].Should().Be(before["raw/Repoint Flow-001.png"]);
        after["raw/Repoint Flow-002.png"].Should().Be(before["raw/Repoint Flow-003.png"]);
        after["raw/Repoint Flow-003.png"].Should().Be(before["raw/Repoint Flow-002.png"]);
        after["raw/Repoint Flow-004.png"].Should().Be(before["raw/Repoint Flow-004.png"]);
        after["annotated/Repoint Flow-002.png"].Should().Be(before["annotated/Repoint Flow-003.png"]);
        after["annotated/Repoint Flow-003.png"].Should().Be(before["annotated/Repoint Flow-002.png"]);
        after["annotated/Repoint Flow cover.png"].Should().Be(before["annotated/Repoint Flow cover.png"]);
        File.Exists(Path.Combine(outputRoot, ".mtm-step-edit.journal.json")).Should().BeFalse();
    }

    [Fact]
    public async Task EditSteps_Delete_ShouldRemoveFrameAndAnnotationForDeletedStep_AndPreserveUserText()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Prune Flow", steps: 3);
        SeedStepEditSidecars(temp.Path, "Prune Flow", steps: 3);

        var result = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Prune Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.DeleteOperation, Confirmed: true),
            () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(directory, "Prune Flow.json"))!;
        manifest.Steps.Select(step => step.StepName).Should().Equal("Step name 1", "Step name 3");
        manifest.Steps.Select(step => step.FileName).Should().Equal("Prune Flow-001.png", "Prune Flow-002.png");
        var review = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(Path.Combine(directory, "Prune Flow.review.json")),
            WorkflowScreenshotJson.Options)!;
        review.Frames.Select(frame => frame.SourceSha256).Should().Equal("sha-1", "sha-3");
        review.Frames.Select(frame => frame.Source).Should().Equal("Prune Flow-001.png", "Prune Flow-002.png");
        review.Frames[1].Output.Should().Be(Path.Combine("out", "Prune Flow-002.png"));
        review.Frames[1].VisibleState.Should().Be("Visible 3");
        var spec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
            File.ReadAllText(Path.Combine(directory, "Prune Flow.annotations.json")),
            WorkflowScreenshotJson.Options)!;
        spec.Images.Should().HaveCount(2);
        spec.Images.Select(image => image.Source).Should().Equal(
            Path.Combine("raw", "Prune Flow-001.png"),
            Path.Combine("raw", "Prune Flow-002.png"));
        spec.Images[1].Captions[0].Text.Should().Be("Prune Flow caption 3");
        File.Exists(Path.Combine(directory, "annotated", "Prune Flow cover.png")).Should().BeTrue();
    }

    [Fact]
    public async Task EditSteps_ShouldMapDuplicateHashesByFileName_AndPreservePixelBytes()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Dup Step Flow", steps: 3);
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Dup Step Flow");
        var duplicateBytes = new byte[] { 0x7A, 0x7B, 0x7C };
        File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Dup Step Flow-001.png"), duplicateBytes);
        File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Dup Step Flow-002.png"), duplicateBytes);
        File.WriteAllBytes(Path.Combine(paths.AnnotatedDirectory, "Dup Step Flow-001.png"), duplicateBytes);
        File.WriteAllBytes(Path.Combine(paths.AnnotatedDirectory, "Dup Step Flow-002.png"), duplicateBytes);
        SeedStepEditSidecars(temp.Path, "Dup Step Flow", steps: 3);
        var reviewPath = Path.Combine(directory, "Dup Step Flow.review.json");
        var review = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(reviewPath),
            WorkflowScreenshotJson.Options)!;
        review.Frames[0].SourceSha256 = "same-hash";
        review.Frames[1].SourceSha256 = "same-hash";
        File.WriteAllText(reviewPath, JsonSerializer.Serialize(review, WorkflowScreenshotJson.Options));

        var result = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Dup Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);

        result.Success.Should().BeTrue();
        var after = HashInventory(directory);
        after.Keys.Should().Contain("raw/Dup Step Flow-001.png");
        after.Keys.Should().Contain("raw/Dup Step Flow-002.png");
        after.Keys.Should().Contain("annotated/Dup Step Flow-001.png");
        after.Keys.Should().Contain("annotated/Dup Step Flow-002.png");
        var updatedReview = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
            File.ReadAllText(reviewPath),
            WorkflowScreenshotJson.Options)!;
        updatedReview.Frames[0].Source.Should().Be("Dup Step Flow-002.png");
        updatedReview.Frames[1].Source.Should().Be("Dup Step Flow-001.png");
        updatedReview.Frames[0].SourceSha256.Should().Be("same-hash");
        updatedReview.Frames[1].SourceSha256.Should().Be("same-hash");
        updatedReview.Frames[1].Output.Should().Be("custom/Dup Step Flow cover.png");
        var updatedSpec = JsonSerializer.Deserialize<Model_WorkflowScreenshotAnnotationSpec>(
            File.ReadAllText(Path.Combine(directory, "Dup Step Flow.annotations.json")),
            WorkflowScreenshotJson.Options)!;
        updatedSpec.Images[0].Source.Should().Be(Path.Combine("raw", "Dup Step Flow-002.png"));
        updatedSpec.Images[1].Source.Should().Be("Dup Step Flow-001.png");
        updatedSpec.Images[1].Output.Should().Be("exports/Dup Step Flow cover.png");
    }

    [Fact]
    public async Task EditSteps_ShouldSucceed_WhenAnnotatedFileIsMissing()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Sparse Flow", steps: 2);
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Sparse Flow");
        var oldAnnotatedOne = File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Sparse Flow-001.png"));
        File.Delete(Path.Combine(paths.AnnotatedDirectory, "Sparse Flow-002.png"));

        var result = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Sparse Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(directory, "Sparse Flow.json"))!;
        manifest.Steps.Select(step => step.StepName).Should().Equal("Step 2", "Step 1");
        Directory.GetFiles(paths.AnnotatedDirectory, "*.png").Select(Path.GetFileName)
            .Should().Equal("Sparse Flow-002.png");
        File.ReadAllBytes(Path.Combine(paths.AnnotatedDirectory, "Sparse Flow-002.png")).Should().Equal(oldAnnotatedOne);
    }

    [Fact]
    public async Task EditSteps_Move_ShouldRefuseBoundariesUnconfirmedDeleteAndInvalidRequests_WithoutChanges()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Boundary Flow", steps: 3);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(directory);
        var commands = CreateCommands();

        var upFirst = await commands.EditStepsAsync(
            temp.Path, null, "Boundary Flow",
            new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);
        var downLast = await commands.EditStepsAsync(
            temp.Path, null, "Boundary Flow",
            new Model_WorkflowScreenshotStepEditRequest(2, Model_WorkflowScreenshotStepEditRequest.MoveDownOperation),
            () => false);
        var unconfirmed = await commands.EditStepsAsync(
            temp.Path, null, "Boundary Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.DeleteOperation),
            () => false);
        var badIndex = await commands.EditStepsAsync(
            temp.Path, null, "Boundary Flow",
            new Model_WorkflowScreenshotStepEditRequest(-1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);
        var badOperation = await commands.EditStepsAsync(
            temp.Path, null, "Boundary Flow",
            new Model_WorkflowScreenshotStepEditRequest(0, "Explode"),
            () => false);

        upFirst.ErrorCode.Should().Be("StepBoundary");
        downLast.ErrorCode.Should().Be("StepBoundary");
        unconfirmed.ErrorCode.Should().Be("ConfirmationRequired");
        badIndex.ErrorCode.Should().Be("StepIndexInvalid");
        badOperation.ErrorCode.Should().Be("StepOperationUnknown");
        HashInventory(directory).Should().Equal(before);
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();

        using var solo = new TempDirectory();
        var soloDirectory = CreateScreenshotWorkflow(solo.Path, "One Step Flow", steps: 1);
        var soloUp = await CreateCommands().EditStepsAsync(
            solo.Path, null, "One Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);
        var soloDown = await CreateCommands().EditStepsAsync(
            solo.Path, null, "One Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.MoveDownOperation),
            () => false);
        soloUp.ErrorCode.Should().Be("StepBoundary");
        soloDown.ErrorCode.Should().Be("StepBoundary");
        Directory.GetFiles(soloDirectory, "*", SearchOption.AllDirectories).Length.Should().BeGreaterThan(0);

        using var video = new TempDirectory();
        CreateVideoWorkflow(video.Path, "Video Edit");
        var videoEdit = await CreateCommands().EditStepsAsync(
            video.Path, null, "Video Edit",
            new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.RenameOperation, "Nope"),
            () => false);
        videoEdit.ErrorCode.Should().Be("VideoStepsUnsupported");
    }

    [Fact]
    public async Task EditSteps_ShouldRefuseMissingOriginalLinkedPathUnreadableMetadataAndCollision_WithoutChanges()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var missingDirectory = CreateScreenshotWorkflow(temp.Path, "Missing Raw Flow", steps: 2);
        File.Delete(Path.Combine(missingDirectory, "raw", "Missing Raw Flow-002.png"));
        var missingBefore = HashInventory(missingDirectory);
        var missing = await CreateCommands().EditStepsAsync(
            temp.Path, null, "Missing Raw Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);
        missing.ErrorCode.Should().Be("StepEditInvalidMap");
        HashInventory(missingDirectory).Should().Equal(missingBefore);

        var brokenDirectory = CreateScreenshotWorkflow(temp.Path, "Broken Step Flow", steps: 2);
        File.WriteAllText(Path.Combine(brokenDirectory, "Broken Step Flow.review.json"), "{ not valid json");
        var brokenBefore = HashInventory(brokenDirectory);
        var broken = await CreateCommands().EditStepsAsync(
            temp.Path, null, "Broken Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);
        broken.ErrorCode.Should().Be("StepEditInvalidMap");
        HashInventory(brokenDirectory).Should().Equal(brokenBefore);

        var collisionDirectory = CreateScreenshotWorkflow(temp.Path, "Collision Flow", steps: 2);
        var collisionPaths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Collision Flow");
        var collisionManifestPath = Path.Combine(collisionDirectory, "Collision Flow.json");
        var collisionStore = new Service_WorkflowScreenshotManifestStore();
        var collisionManifest = collisionStore.Load(collisionManifestPath)!;
        collisionManifest.Steps[1].FileName = "Custom Shot.png";
        collisionStore.Save(collisionManifestPath, collisionManifest);
        File.Move(
            Path.Combine(collisionPaths.RawDirectory, "Collision Flow-002.png"),
            Path.Combine(collisionPaths.RawDirectory, "Custom Shot.png"));
        File.Move(
            Path.Combine(collisionPaths.AnnotatedDirectory, "Collision Flow-002.png"),
            Path.Combine(collisionPaths.AnnotatedDirectory, "Custom Shot.png"));
        File.WriteAllBytes(Path.Combine(collisionPaths.RawDirectory, "Collision Flow-002.png"), [0x55, 0x66]);
        var collisionBefore = HashInventory(collisionDirectory);
        var collision = await CreateCommands().EditStepsAsync(
            temp.Path, null, "Collision Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);
        collision.ErrorCode.Should().Be("StepEditInvalidMap");
        HashInventory(collisionDirectory).Should().Equal(collisionBefore);

        var linkedDirectory = CreateScreenshotWorkflow(temp.Path, "Linked Step Flow", steps: 2);
        var external = Path.Combine(temp.Path, "external");
        Directory.CreateDirectory(external);
        var junction = Path.Combine(linkedDirectory, "raw", "attached");
        var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{external}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit(10000).Should().BeTrue();
        if (process.ExitCode == 0)
        {
            try
            {
                var linked = await CreateCommands().EditStepsAsync(
                    temp.Path, null, "Linked Step Flow",
                    new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                    () => false);
                linked.ErrorCode.Should().Be("StepEditInvalidMap");
                Directory.Exists(linkedDirectory).Should().BeTrue();
            }
            finally
            {
                Directory.Delete(junction, recursive: false);
            }
        }

        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
    }

    [Fact]
    public async Task EditSteps_ShouldRollBack_OnLockedAnnotatedFile_AndSucceedAfterRelease()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Locked Step Flow", steps: 3);
        SeedStepEditSidecars(temp.Path, "Locked Step Flow", steps: 3);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var annotatedTwo = Path.Combine(directory, "annotated", "Locked Step Flow-002.png");
        var before = HashInventory(directory);

        Model_WorkflowScreenshotManagementResult result;
        using (new FileStream(annotatedTwo, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await CreateCommands().EditStepsAsync(
                temp.Path,
                null,
                "Locked Step Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false);
        }

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("StepEditFailed");
        var after = HashInventory(directory);
        after.Should().Equal(before);
        after.Keys.Should().NotContain(path => path.Contains(".mtm-step-", StringComparison.Ordinal));
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();

        var retry = await CreateCommands().EditStepsAsync(
            temp.Path,
            null,
            "Locked Step Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => false);

        retry.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(Path.Combine(directory, "Locked Step Flow.json"))!;
        manifest.Steps.Select(step => step.StepName).Should().Equal("Step name 2", "Step name 1", "Step name 3");
        HashInventory(directory).Keys.Should().NotContain(path => path.Contains(".mtm-step-", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EditSteps_ShouldRollBackToOriginalInventory_WhenFailureIsInjectedAtEveryBoundary()
    {
        var recorder = CreateCommands();
        var boundaries = new List<string>();
        recorder.StepEditBoundaryHook = boundaries.Add;
        using (var discovery = new TempDirectory())
        {
            CreateScreenshotWorkflow(discovery.Path, "Inject Flow", steps: 3);
            SeedStepEditSidecars(discovery.Path, "Inject Flow", steps: 3);
            var discovered = await recorder.EditStepsAsync(
                discovery.Path, null, "Inject Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false);
            discovered.Success.Should().BeTrue();
        }

        boundaries.Should().Contain("before-validation");
        boundaries.Should().Contain("before-commit");
        boundaries.Should().Contain("after-commit");
        var injectable = boundaries.Where(name => name != "after-commit").ToList();

        foreach (var boundary in injectable)
        {
            using var temp = new TempDirectory();
            var directory = CreateScreenshotWorkflow(temp.Path, "Inject Flow", steps: 3);
            SeedStepEditSidecars(temp.Path, "Inject Flow", steps: 3);
            var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
            var before = HashInventory(directory);
            var commands = CreateCommands();
            var target = boundary;
            commands.StepEditBoundaryHook = name =>
            {
                if (string.Equals(name, target, StringComparison.Ordinal))
                {
                    throw new IOException($"Injected failure at {target}.");
                }
            };

            var result = await commands.EditStepsAsync(
                temp.Path, null, "Inject Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false);

            result.Success.Should().BeFalse($"failure at {boundary} must fail the edit");
            result.ErrorCode.Should().Be("StepEditFailed", $"failure at {boundary} must be rolled back");
            HashInventory(directory).Should().Equal(before, $"failure at {boundary} must restore the original inventory");
            Directory.EnumerateFiles(outputRoot).Should().BeEmpty($"failure at {boundary} must leave no journal or stray file");
        }
    }

    [Fact]
    public async Task Recovery_StepEdit_ShouldRestoreOriginalInventory_AfterInterruptionAtEveryBoundary()
    {
        Dictionary<string, string> committedInventory;
        var recorder = CreateCommands();
        var boundaries = new List<string>();
        recorder.StepEditBoundaryHook = boundaries.Add;
        using (var discovery = new TempDirectory())
        {
            var directory = CreateScreenshotWorkflow(discovery.Path, "Interrupt Flow", steps: 3);
            SeedStepEditSidecars(discovery.Path, "Interrupt Flow", steps: 3);
            (await recorder.EditStepsAsync(
                discovery.Path, null, "Interrupt Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false)).Success.Should().BeTrue();
            committedInventory = HashInventory(directory);
        }

        boundaries.Should().Contain("after-journal");
        boundaries.Should().Contain("before-commit");
        boundaries.Should().Contain("after-commit");

        foreach (var boundary in boundaries)
        {
            using var temp = new TempDirectory();
            var directory = CreateScreenshotWorkflow(temp.Path, "Interrupt Flow", steps: 3);
            SeedStepEditSidecars(temp.Path, "Interrupt Flow", steps: 3);
            var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
            var before = HashInventory(directory);
            var commands = CreateCommands();
            var target = boundary;
            commands.StepEditBoundaryHook = name =>
            {
                if (string.Equals(name, target, StringComparison.Ordinal))
                {
                    throw new WorkflowScreenshotStepEditInterruptedException(target);
                }
            };

            var interrupted = await commands.EditStepsAsync(
                temp.Path, null, "Interrupt Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false);

            interrupted.Success.Should().BeFalse($"interruption at {boundary} must not report success");
            commands.StepEditBoundaryHook = null;
            var journalPath = Path.Combine(outputRoot, ".mtm-step-edit.journal.json");
            var journalLeft = File.Exists(journalPath);

            var recovered = await commands.RecoverPendingStepEditAsync(temp.Path, null, () => false);

            recovered.Success.Should().BeTrue($"recovery after {boundary} must succeed");
            if (boundary == "after-commit")
            {
                recovered.WorkflowName.Should().BeNull($"recovery after {boundary} has nothing to recover");
                journalLeft.Should().BeFalse();
                var committedAfter = HashInventory(directory);
                committedAfter.Keys.Should().BeEquivalentTo(committedInventory.Keys);
                foreach (var key in committedInventory.Keys.Where(key => key != "Interrupt Flow.json"))
                {
                    committedAfter[key].Should().Be(committedInventory[key], $"{key} after interruption at {boundary}");
                }

                var committedManifest = new Service_WorkflowScreenshotManifestStore()
                    .Load(Path.Combine(directory, "Interrupt Flow.json"))!;
                committedManifest.Steps.Select(step => step.StepName)
                    .Should().Equal("Step name 2", "Step name 1", "Step name 3");
                continue;
            }

            journalLeft.Should().Be(boundary != "before-journal", $"journal presence after interruption at {boundary}");
            recovered.WorkflowName.Should().Be(
                boundary == "before-journal" ? null : "Interrupt Flow",
                $"recovery after {boundary} restores the journal's workflow");
            HashInventory(directory).Should().Equal(before, $"recovery after {boundary} must restore the original inventory");
            File.Exists(journalPath).Should().BeFalse();

            var second = await commands.RecoverPendingStepEditAsync(temp.Path, null, () => false);

            second.Success.Should().BeTrue();
            second.WorkflowName.Should().BeNull();
            HashInventory(directory).Should().Equal(before);
        }
    }

    [Fact]
    public async Task EditSteps_ShouldHonourSessionCheckAndWriterLock()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Edit Guard Flow", steps: 2);
        SeedStepEditSidecars(temp.Path, "Edit Guard Flow", steps: 2);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(directory);
        var commands = CreateCommands();

        var active = await commands.EditStepsAsync(
            temp.Path, null, "Edit Guard Flow",
            new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
            () => true);

        active.ErrorCode.Should().Be("SessionActive");
        HashInventory(directory).Should().Equal(before);
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();

        using (var held = await Service_WorkflowScreenshotOutputLock.AcquireAsync(temp.Path, null))
        {
            var waiting = commands.EditStepsAsync(
                temp.Path, null, "Edit Guard Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false);
            await Task.Delay(200);
            waiting.IsCompleted.Should().BeFalse();
            held.Dispose();

            var completed = await waiting.WaitAsync(TimeSpan.FromSeconds(10));

            completed.Success.Should().BeTrue();
        }
    }

    [Fact]
    public async Task StepEditRecovery_ShouldHandleOrphanJournalMalformedJournalSessionAndNullSteps()
    {
        using (var orphan = new TempDirectory())
        {
            var directory = CreateScreenshotWorkflow(orphan.Path, "Orphan Step Flow", steps: 2);
            var outputRoot = Path.Combine(orphan.Path, "docs", "Tutorial Screenshots");
            var commands = CreateCommands();
            commands.StepEditBoundaryHook = name =>
            {
                if (name == "after-journal")
                {
                    throw new WorkflowScreenshotStepEditInterruptedException(name);
                }
            };
            (await commands.EditStepsAsync(
                orphan.Path, null, "Orphan Step Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false)).Success.Should().BeFalse();
            commands.StepEditBoundaryHook = null;
            File.Exists(Path.Combine(outputRoot, ".mtm-step-edit.journal.json")).Should().BeTrue();
            Directory.Delete(directory, recursive: true);

            var orphanRecovery = await commands.RecoverPendingStepEditAsync(orphan.Path, null, () => false);

            orphanRecovery.Success.Should().BeTrue();
            orphanRecovery.WorkflowName.Should().BeNull();
            File.Exists(Path.Combine(outputRoot, ".mtm-step-edit.journal.json")).Should().BeFalse();
        }

        using (var guarded = new TempDirectory())
        {
            var directory = CreateScreenshotWorkflow(guarded.Path, "Session Step Flow", steps: 2);
            var outputRoot = Path.Combine(guarded.Path, "docs", "Tutorial Screenshots");
            var journalPath = Path.Combine(outputRoot, ".mtm-step-edit.journal.json");
            var commands = CreateCommands();
            commands.StepEditBoundaryHook = name =>
            {
                if (name == "after-journal")
                {
                    throw new WorkflowScreenshotStepEditInterruptedException(name);
                }
            };
            (await commands.EditStepsAsync(
                guarded.Path, null, "Session Step Flow",
                new Model_WorkflowScreenshotStepEditRequest(1, Model_WorkflowScreenshotStepEditRequest.MoveUpOperation),
                () => false)).Success.Should().BeFalse();
            commands.StepEditBoundaryHook = null;
            var before = HashInventory(directory);

            var active = await commands.RecoverPendingStepEditAsync(guarded.Path, null, () => true);

            active.ErrorCode.Should().Be("SessionActive");
            File.Exists(journalPath).Should().BeTrue();
            var recovered = await commands.RecoverPendingStepEditAsync(guarded.Path, null, () => false);
            recovered.Success.Should().BeTrue();
            recovered.WorkflowName.Should().Be("Session Step Flow");
            HashInventory(directory).Should().Equal(before);
            File.Exists(journalPath).Should().BeFalse();

            File.WriteAllText(
                journalPath,
                "{\"schemaVersion\":1,\"operationId\":\"x\",\"workflowName\":\"Session Step Flow\",\"operation\":\"MoveUp\",\"phase\":\"Staged\",\"entries\":null,\"rewrites\":[]}");
            var malformed = await commands.RecoverPendingStepEditAsync(guarded.Path, null, () => false);
            malformed.Success.Should().BeFalse();
            malformed.ErrorCode.Should().Be("StepEditRecoveryRequired");
            File.Exists(journalPath).Should().BeTrue();
            File.Delete(journalPath);
        }

        using (var nullSteps = new TempDirectory())
        {
            var directory = CreateScreenshotWorkflow(nullSteps.Path, "Null Steps Flow", steps: 2);
            var manifestPath = Path.Combine(directory, "Null Steps Flow.json");
            var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
            node["steps"] = null;
            File.WriteAllText(manifestPath, node.ToJsonString(WorkflowScreenshotJson.Options));

            var listed = await CreateCommands().ListStepsAsync(nullSteps.Path, null, "Null Steps Flow", () => false);
            var edited = await CreateCommands().EditStepsAsync(
                nullSteps.Path, null, "Null Steps Flow",
                new Model_WorkflowScreenshotStepEditRequest(0, Model_WorkflowScreenshotStepEditRequest.RenameOperation, "Name"),
                () => false);

            listed.Success.Should().BeFalse();
            listed.ErrorCode.Should().Be("ManifestUnreadable");
            edited.Success.Should().BeFalse();
            edited.ErrorCode.Should().Be("ManifestUnreadable");
        }
    }

    private static string ReadCompletionToken(string manifestPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        return document.RootElement.GetProperty("completion").GetString()!;
    }

    [Fact]
    public async Task EditDetails_ShouldRenameThroughTheTransactionalRename_AndStoreTrimmedNotes()
    {
        using var temp = new TempDirectory();
        var oldDirectory = CreateScreenshotWorkflow(temp.Path, "Details Rename", steps: 2);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var before = HashInventory(oldDirectory);
        var store = new Service_WorkflowScreenshotManifestStore();

        var result = await CreateCommands().EditDetailsAsync(
            temp.Path,
            null,
            "Details Rename",
            "  Renamed Details  ",
            "  Two-line\r\nnote  ",
            null,
            () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("Renamed Details");
        Directory.Exists(oldDirectory).Should().BeFalse();
        var newDirectory = Path.Combine(outputRoot, "Renamed Details");
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().ContainSingle().Which.Should().Be("Renamed Details");
        File.Exists(Path.Combine(outputRoot, ".mtm-rename.journal.json")).Should().BeFalse();
        var manifest = store.Load(Path.Combine(newDirectory, "Renamed Details.json"))!;
        manifest.WorkflowName.Should().Be("Renamed Details");
        manifest.Notes.Should().Be("Two-line\r\nnote");
        manifest.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Screenshots);
        manifest.Steps.Select(step => step.FileName).Should().Equal("Renamed Details-001.png", "Renamed Details-002.png");
        var after = HashInventory(newDirectory);
        after["raw/Renamed Details-001.png"].Should().Be(before["raw/Details Rename-001.png"]);
        after["annotated/Renamed Details-002.png"].Should().Be(before["annotated/Details Rename-002.png"]);
    }

    [Fact]
    public async Task EditDetails_ShouldClearNotes_WhenNotesAreBlankOrWhitespace()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Notes Flow");
        var manifestPath = Path.Combine(directory, "Notes Flow.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var commands = CreateCommands();

        foreach (var blank in new[] { null, "", "   ", " \r\n\t\n " })
        {
            var seeded = store.Load(manifestPath)!;
            seeded.Notes = "Seeded note";
            store.Save(manifestPath, seeded);

            var result = await commands.EditDetailsAsync(temp.Path, null, "Notes Flow", null, blank, null, () => false);

            result.Success.Should().BeTrue();
            store.Load(manifestPath)!.Notes.Should().BeNull($"\"{blank ?? "null"}\" clears the notes");
        }
    }

    [Fact]
    public async Task EditDetails_ShouldSaveOtherFieldsWithoutRenaming_WhenDisplayNameIsEmptyOrUnchanged()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Keep Name Flow");
        var manifestPath = Path.Combine(directory, "Keep Name Flow.json");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var store = new Service_WorkflowScreenshotManifestStore();
        var commands = CreateCommands();
        var before = HashInventory(directory)["raw/Keep Name Flow-001.png"];

        var unchangedNames = new[] { null, "", "   ", "Keep Name Flow", "  Keep Name Flow  " };
        for (var index = 0; index < unchangedNames.Length; index++)
        {
            var unchanged = unchangedNames[index];
            var expected = $"Notes {index}";

            var result = await commands.EditDetailsAsync(temp.Path, null, "Keep Name Flow", unchanged, expected, null, () => false);

            result.Success.Should().BeTrue($"\"{unchanged ?? "null"}\" is no rename");
            result.ErrorCode.Should().BeEmpty();
            result.WorkflowName.Should().Be("Keep Name Flow");
            Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
                .Should().ContainSingle().Which.Should().Be("Keep Name Flow");
            store.Load(manifestPath)!.Notes.Should().Be(expected);
            HashInventory(directory)["raw/Keep Name Flow-001.png"].Should().Be(before);
        }
    }

    [Fact]
    public async Task EditDetails_ShouldAllowCaseOnlyDisplayNameChange()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        CreateScreenshotWorkflow(temp.Path, "Case Details");

        var result = await CreateCommands().EditDetailsAsync(
            temp.Path, null, "Case Details", "CASE DETAILS", "Case note", null, () => false);

        result.Success.Should().BeTrue();
        result.WorkflowName.Should().Be("CASE DETAILS");
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().ContainSingle().Which.Should().Be("CASE DETAILS");
        var manifest = new Service_WorkflowScreenshotManifestStore()
            .Load(Path.Combine(outputRoot, "CASE DETAILS", "CASE DETAILS.json"))!;
        manifest.WorkflowName.Should().Be("CASE DETAILS");
        manifest.Notes.Should().Be("Case note");
    }

    [Fact]
    public async Task EditDetails_ShouldRefuseInvalidNewName_WithoutChangingAnything()
    {
        using var temp = new TempDirectory();
        var directory = CreateScreenshotWorkflow(temp.Path, "Invalid Target");
        var manifestPath = Path.Combine(directory, "Invalid Target.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var seeded = store.Load(manifestPath)!;
        seeded.Notes = "Original note";
        store.Save(manifestPath, seeded);
        var before = HashInventory(directory);
        var commands = CreateCommands();

        foreach (var bad in new[] { "bad/name", "bad\\name", "CON", "Name.", "../outside" })
        {
            var result = await commands.EditDetailsAsync(
                temp.Path,
                null,
                "Invalid Target",
                bad,
                "Changed note",
                Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                () => false);

            result.Success.Should().BeFalse($"\"{bad}\" is not a valid workflow name");
            result.ErrorCode.Should().Be("InvalidName");
            HashInventory(directory).Should().Equal(before);
        }

        Directory.EnumerateDirectories(Path.Combine(temp.Path, "docs", "Tutorial Screenshots")).Select(Path.GetFileName)
            .Should().ContainSingle().Which.Should().Be("Invalid Target");
    }

    [Fact]
    public async Task EditDetails_ShouldKeepVideoCaptureModeFileAndMetadata()
    {
        using var temp = new TempDirectory();
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Video Details");
        CreateVideoWorkflow(temp.Path, "Video Details");
        var videoBytes = new byte[] { 0x10, 0x20, 0x30, 0x40 };
        File.WriteAllBytes(paths.VideoFilePath, videoBytes);
        var store = new Service_WorkflowScreenshotManifestStore();
        var before = store.Load(paths.ManifestFilePath)!.Video!;

        var result = await CreateCommands().EditDetailsAsync(
            temp.Path,
            null,
            "Video Details",
            "Video Details Renamed",
            "Video note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);

        result.Success.Should().BeTrue();
        var movedDirectory = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "Video Details Renamed");
        File.ReadAllBytes(Path.Combine(movedDirectory, "Video Details Renamed.mp4")).Should().Equal(videoBytes);
        var manifestPath = Path.Combine(movedDirectory, "Video Details Renamed.json");
        var manifest = store.Load(manifestPath)!;
        manifest.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Video);
        manifest.Steps.Should().BeEmpty();
        manifest.Notes.Should().Be("Video note");
        manifest.Video!.FileName.Should().Be("Video Details Renamed.mp4");
        manifest.Video.StartedAtUtc.Should().Be(before.StartedAtUtc);
        manifest.Video.EndedAtUtc.Should().Be(before.EndedAtUtc);
        manifest.Video.Width.Should().Be(before.Width);
        manifest.Video.Height.Should().Be(before.Height);
        manifest.Video.FrameRate.Should().Be(before.FrameRate);
        manifest.Video.DurationMs.Should().Be(before.DurationMs);
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        document.RootElement.GetProperty("captureMode").GetString().Should().Be("video");
    }

    private static string SeedDetailsManifest(
        string repoRoot,
        string name,
        Enum_WorkflowScreenshotWorkflowCompletion completion,
        DateTimeOffset? endedAtUtc,
        DateTimeOffset? completedAtUtc,
        string? notes = null)
    {
        var directory = CreateScreenshotWorkflow(repoRoot, name);
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var manifest = store.Load(manifestPath)!;
        manifest.Completion = completion;
        manifest.EndedAtUtc = endedAtUtc;
        manifest.WorkflowCompletedAtUtc = completedAtUtc;
        manifest.Notes = notes;
        store.Save(manifestPath, manifest);
        return manifestPath;
    }

    [Fact]
    public async Task EditDetails_ShouldClearBothDates_WhenCompletionIsInProgress()
    {
        using var temp = new TempDirectory();
        var manifestPath = SeedDetailsManifest(
            temp.Path,
            "Progress Flow",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            Started.AddMinutes(5),
            Started.AddMinutes(5));
        var commands = new Service_WorkflowScreenshotWorkflowCommands(
            timeProvider: new TestTimeProvider { UtcNow = Started.AddHours(7) });

        var result = await commands.EditDetailsAsync(
            temp.Path, null, "Progress Flow", null, null, Enum_WorkflowScreenshotWorkflowCompletion.InProgress, () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        manifest.EndedAtUtc.Should().BeNull();
        manifest.WorkflowCompletedAtUtc.Should().BeNull();
        ReadCompletionToken(manifestPath).Should().Be("InProgress");
    }

    [Fact]
    public async Task EditDetails_ShouldRecordBothDatesFromTheClock_WhenCompletionIsCompleted()
    {
        using var temp = new TempDirectory();
        var manifestPath = SeedDetailsManifest(
            temp.Path, "Complete Flow", Enum_WorkflowScreenshotWorkflowCompletion.InProgress, null, null);
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        var result = await commands.EditDetailsAsync(
            temp.Path, null, "Complete Flow", null, null, Enum_WorkflowScreenshotWorkflowCompletion.Completed, () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.EndedAtUtc.Should().Be(clock.UtcNow);
        manifest.WorkflowCompletedAtUtc.Should().Be(clock.UtcNow);
        ReadCompletionToken(manifestPath).Should().Be("Completed");
    }

    [Fact]
    public async Task EditDetails_ShouldKeepEarlierEndDate_AndRecordOnlyTheMissingCompletionDate_WhenCompleted()
    {
        using var temp = new TempDirectory();
        var earlierEnd = Started.AddMinutes(3);
        var manifestPath = SeedDetailsManifest(
            temp.Path, "Earlier End Flow", Enum_WorkflowScreenshotWorkflowCompletion.Incomplete, earlierEnd, null);
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        var result = await commands.EditDetailsAsync(
            temp.Path, null, "Earlier End Flow", null, null, Enum_WorkflowScreenshotWorkflowCompletion.Completed, () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.EndedAtUtc.Should().Be(earlierEnd);
        manifest.WorkflowCompletedAtUtc.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task EditDetails_ShouldRecordTheEndDateAndClearCompletion_WhenIncomplete()
    {
        using var temp = new TempDirectory();
        var manifestPath = SeedDetailsManifest(
            temp.Path,
            "Incomplete Flow",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            null,
            Started.AddMinutes(4));
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);
        var store = new Service_WorkflowScreenshotManifestStore();

        var first = await commands.EditDetailsAsync(
            temp.Path, null, "Incomplete Flow", null, null, Enum_WorkflowScreenshotWorkflowCompletion.Incomplete, () => false);

        first.Success.Should().BeTrue();
        var manifest = store.Load(manifestPath)!;
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        manifest.EndedAtUtc.Should().Be(clock.UtcNow);
        manifest.WorkflowCompletedAtUtc.Should().BeNull();
        ReadCompletionToken(manifestPath).Should().Be("Incomplete");

        var earlierEnd = Started.AddMinutes(2);
        manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed;
        manifest.EndedAtUtc = earlierEnd;
        manifest.WorkflowCompletedAtUtc = Started.AddMinutes(4);
        store.Save(manifestPath, manifest);

        var second = await commands.EditDetailsAsync(
            temp.Path, null, "Incomplete Flow", null, null, Enum_WorkflowScreenshotWorkflowCompletion.Incomplete, () => false);

        second.Success.Should().BeTrue();
        manifest = store.Load(manifestPath)!;
        manifest.EndedAtUtc.Should().Be(earlierEnd);
        manifest.WorkflowCompletedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task EditDetails_ShouldKeepRecordedDates_WhenCompletedIsSavedAgain()
    {
        using var temp = new TempDirectory();
        var recordedEnd = Started.AddMinutes(5);
        var recordedCompletion = Started.AddMinutes(6);
        var manifestPath = SeedDetailsManifest(
            temp.Path,
            "Repeat Flow",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            recordedEnd,
            recordedCompletion);
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        var result = await commands.EditDetailsAsync(
            temp.Path, null, "Repeat Flow", null, "Saved again", Enum_WorkflowScreenshotWorkflowCompletion.Completed, () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        manifest.Notes.Should().Be("Saved again");
        manifest.EndedAtUtc.Should().Be(recordedEnd);
        manifest.WorkflowCompletedAtUtc.Should().Be(recordedCompletion);
    }

    [Fact]
    public async Task EditDetails_ShouldLeaveStatusAndDatesUntouched_WhenCompletionIsNull()
    {
        using var temp = new TempDirectory();
        var recordedEnd = Started.AddMinutes(5);
        var recordedCompletion = Started.AddMinutes(6);
        var manifestPath = SeedDetailsManifest(
            temp.Path,
            "Notes Only Flow",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            recordedEnd,
            recordedCompletion,
            "Old note");
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        var result = await commands.EditDetailsAsync(
            temp.Path, null, "Notes Only Flow", null, "New note", null, () => false);

        result.Success.Should().BeTrue();
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath)!;
        manifest.Notes.Should().Be("New note");
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.EndedAtUtc.Should().Be(recordedEnd);
        manifest.WorkflowCompletedAtUtc.Should().Be(recordedCompletion);
        ReadCompletionToken(manifestPath).Should().Be("Completed");
    }

    private static void CreateVideoDetailsWorkflow(string repoRoot, string name)
    {
        CreateVideoWorkflow(repoRoot, name);
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(repoRoot, name);
        File.WriteAllBytes(paths.VideoFilePath, [0x10, 0x20, 0x30, 0x40]);
        File.WriteAllText(paths.ControlsFilePath, "{\"schemaVersion\":2,\"controls\":{}}");
        File.WriteAllText(
            paths.ActivityLogFilePath,
            JsonSerializer.Serialize(
                new Model_WorkflowScreenshotActivityLog
                {
                    WorkflowName = name,
                    AppName = "TestApp",
                    StartedAtUtc = Started,
                    Events = [],
                },
                WorkflowScreenshotJson.Options));
    }

    private static async Task AssertDetailsEditTouchesOnlyManifestMetadataAsync(
        TempDirectory temp,
        string name,
        string manifestPath,
        Enum_WorkflowScreenshotCaptureMode expectedMode,
        int expectedStepCount,
        int expectedVideoCount)
    {
        var store = new Service_WorkflowScreenshotManifestStore();
        var directory = Path.GetDirectoryName(manifestPath)!;
        var manifestFileName = Path.GetFileName(manifestPath);
        var before = HashInventoryWithoutManifest(directory, manifestFileName);
        var beforeFingerprint = ManifestFingerprintWithoutEditableFields(manifestPath);
        var beforeManifest = store.Load(manifestPath)!;
        var beforeVideo = beforeManifest.Video is { } seededVideo
            ? JsonSerializer.Serialize(seededVideo, WorkflowScreenshotJson.Options)
            : null;
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);
        var transitions = new (Enum_WorkflowScreenshotWorkflowCompletion? Completion, string? Notes, Enum_WorkflowScreenshotWorkflowCompletion ExpectedStatus)[]
        {
            (Enum_WorkflowScreenshotWorkflowCompletion.Completed, "Completed transition", Enum_WorkflowScreenshotWorkflowCompletion.Completed),
            (Enum_WorkflowScreenshotWorkflowCompletion.Incomplete, "", Enum_WorkflowScreenshotWorkflowCompletion.Incomplete),
            (Enum_WorkflowScreenshotWorkflowCompletion.Completed, null, Enum_WorkflowScreenshotWorkflowCompletion.Completed),
            (Enum_WorkflowScreenshotWorkflowCompletion.InProgress, "   ", Enum_WorkflowScreenshotWorkflowCompletion.InProgress),
            (Enum_WorkflowScreenshotWorkflowCompletion.Incomplete, "Incomplete note", Enum_WorkflowScreenshotWorkflowCompletion.Incomplete),
            (Enum_WorkflowScreenshotWorkflowCompletion.InProgress, null, Enum_WorkflowScreenshotWorkflowCompletion.InProgress),
            (null, "", Enum_WorkflowScreenshotWorkflowCompletion.InProgress),
        };

        foreach (var (completion, notes, expectedStatus) in transitions)
        {
            clock.Advance(TimeSpan.FromMinutes(1));
            var expectedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

            var result = await commands.EditDetailsAsync(temp.Path, null, name, null, notes, completion, () => false);

            result.Success.Should().BeTrue($"saving {completion?.ToString() ?? "null"} with notes \"{notes ?? "null"}\" must succeed");
            HashInventoryWithoutManifest(directory, manifestFileName).Should().Equal(before);
            ManifestFingerprintWithoutEditableFields(manifestPath).Should().Be(beforeFingerprint);
            var manifest = store.Load(manifestPath)!;
            manifest.Steps.Should().HaveCount(expectedStepCount);
            manifest.Steps.Select(step => (step.StepNumber, step.FileName, step.StepName, step.CapturedAtUtc))
                .Should().Equal(beforeManifest.Steps.Select(step => (step.StepNumber, step.FileName, step.StepName, step.CapturedAtUtc)));
            var afterVideo = manifest.Video is { } afterVideoMetadata
                ? JsonSerializer.Serialize(afterVideoMetadata, WorkflowScreenshotJson.Options)
                : null;
            afterVideo.Should().Be(beforeVideo);
            manifest.Notes.Should().Be(expectedNotes);
            manifest.Completion.Should().Be(expectedStatus);

            var listed = commands.List(temp.Path, null).Workflows.Single(workflow => workflow.Name == name);
            listed.Notes.Should().Be(expectedNotes);
            listed.Completion.Should().Be(expectedStatus);
            listed.CaptureMode.Should().Be(expectedMode);
            listed.StepCount.Should().Be(expectedStepCount);
            listed.VideoCount.Should().Be(expectedVideoCount);
        }
    }

    [Fact]
    public async Task EditDetails_ShouldLeaveCapturedEvidenceByteIdentical_AcrossEveryCompletionTransition_ForScreenshotWorkflow()
    {
        using var temp = new TempDirectory();
        const string name = "Evidence Screenshot Flow";
        var directory = CreateScreenshotWorkflow(temp.Path, name, steps: 2);
        SeedFullSidecarSet(temp.Path, name);
        var manifestPath = Path.Combine(directory, $"{name}.json");

        await AssertDetailsEditTouchesOnlyManifestMetadataAsync(
            temp, name, manifestPath, Enum_WorkflowScreenshotCaptureMode.Screenshots, expectedStepCount: 2, expectedVideoCount: 0);
    }

    [Fact]
    public async Task EditDetails_ShouldLeaveCapturedEvidenceByteIdentical_AcrossEveryCompletionTransition_ForVideoWorkflow()
    {
        using var temp = new TempDirectory();
        const string name = "Evidence Video Flow";
        CreateVideoDetailsWorkflow(temp.Path, name);
        var manifestPath = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", name, $"{name}.json");

        await AssertDetailsEditTouchesOnlyManifestMetadataAsync(
            temp, name, manifestPath, Enum_WorkflowScreenshotCaptureMode.Video, expectedStepCount: 0, expectedVideoCount: 1);
    }

    [Fact]
    public async Task EditDetails_ShouldRefuseExclusivelyLockedManifest_AsManifestUnreadable_EvenWithANewName()
    {
        using var temp = new TempDirectory();
        const string name = "Exclusive Details";
        var directory = CreateScreenshotWorkflow(temp.Path, name);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var before = HashInventory(directory);
        var commands = CreateCommands();

        Model_WorkflowScreenshotManagementResult result;
        using (new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await commands.EditDetailsAsync(
                temp.Path,
                null,
                name,
                "Renamed Exclusive Details",
                "Locked note",
                Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                () => false);
        }

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ManifestUnreadable");
        HashInventory(directory).Should().Equal(before);
        File.Exists(manifestPath + ".tmp").Should().BeFalse();
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal(name);
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
    }

    [Fact]
    public async Task EditDetails_ShouldRefuseReadableLockedManifest_AsSaveFailed_WithNoTemporaryFile_AndSucceedAfterRelease()
    {
        using var temp = new TempDirectory();
        const string name = "Readable Locked Details";
        var directory = CreateScreenshotWorkflow(temp.Path, name);
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var before = HashInventory(directory);
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        using (new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var locked = await commands.EditDetailsAsync(
                temp.Path,
                null,
                name,
                null,
                "Locked note",
                Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                () => false);

            locked.Success.Should().BeFalse();
            locked.ErrorCode.Should().Be("SaveFailed");
            HashInventory(directory).Should().Equal(before);
            File.Exists(manifestPath + ".tmp").Should().BeFalse();
        }

        var retry = await commands.EditDetailsAsync(
            temp.Path,
            null,
            name,
            null,
            "Locked note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);

        retry.Success.Should().BeTrue();
        var manifest = store.Load(manifestPath)!;
        manifest.Notes.Should().Be("Locked note");
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.EndedAtUtc.Should().Be(clock.UtcNow);
        manifest.WorkflowCompletedAtUtc.Should().Be(clock.UtcNow);
        File.Exists(manifestPath + ".tmp").Should().BeFalse();
    }

    [Fact]
    public async Task EditDetails_ShouldRefuseReadableLockedManifestWithANewName_AsRenameFailed_AndSucceedAfterRelease()
    {
        using var temp = new TempDirectory();
        const string name = "Readable Rename Locked Details";
        var directory = CreateScreenshotWorkflow(temp.Path, name);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var before = HashInventory(directory);
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        using (new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var locked = await commands.EditDetailsAsync(
                temp.Path,
                null,
                name,
                "Renamed Readable Locked Details",
                "Locked note",
                Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                () => false);

            locked.Success.Should().BeFalse();
            locked.ErrorCode.Should().Be("RenameFailed");
            HashInventory(directory).Should().Equal(before);
            File.Exists(manifestPath + ".tmp").Should().BeFalse();
            Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal(name);
            Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
        }

        var retry = await commands.EditDetailsAsync(
            temp.Path,
            null,
            name,
            "Renamed Readable Locked Details",
            "Locked note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);

        retry.Success.Should().BeTrue();
        retry.WorkflowName.Should().Be("Renamed Readable Locked Details");
        var manifest = store.Load(
            Path.Combine(outputRoot, "Renamed Readable Locked Details", "Renamed Readable Locked Details.json"))!;
        manifest.Notes.Should().Be("Locked note");
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.EndedAtUtc.Should().Be(clock.UtcNow);
        manifest.WorkflowCompletedAtUtc.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task EditDetails_ShouldReturnRenameFailed_AndApplyNothing_WhenTheRenameIsRefusedByALockedSidecar()
    {
        using var temp = new TempDirectory();
        const string name = "Sidecar Locked Details";
        var directory = CreateScreenshotWorkflow(temp.Path, name, steps: 2);
        SeedFullSidecarSet(temp.Path, name);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var manifestPath = Path.Combine(directory, $"{name}.json");
        var reviewPath = Path.Combine(directory, $"{name}.review.json");
        var store = new Service_WorkflowScreenshotManifestStore();
        var before = HashInventory(directory);
        var seededNotes = store.Load(manifestPath)!.Notes;
        var clock = new TestTimeProvider { UtcNow = Started.AddHours(7) };
        var commands = new Service_WorkflowScreenshotWorkflowCommands(timeProvider: clock);

        Model_WorkflowScreenshotManagementResult result;
        using (new FileStream(reviewPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            result = await commands.EditDetailsAsync(
                temp.Path,
                null,
                name,
                "Renamed Sidecar Details",
                "Renamed note",
                Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                () => false);
        }

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("RenameFailed");
        HashInventory(directory).Should().Equal(before);
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal(name);
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
        var manifest = store.Load(manifestPath)!;
        manifest.WorkflowName.Should().Be(name);
        manifest.Notes.Should().Be(seededNotes);
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        manifest.EndedAtUtc.Should().BeNull();
        manifest.WorkflowCompletedAtUtc.Should().BeNull();

        var retry = await commands.EditDetailsAsync(
            temp.Path,
            null,
            name,
            "Renamed Sidecar Details",
            "Renamed note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);

        retry.Success.Should().BeTrue();
        retry.WorkflowName.Should().Be("Renamed Sidecar Details");
        var renamedManifest = store.Load(
            Path.Combine(outputRoot, "Renamed Sidecar Details", "Renamed Sidecar Details.json"))!;
        renamedManifest.Notes.Should().Be("Renamed note");
        renamedManifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        renamedManifest.EndedAtUtc.Should().Be(clock.UtcNow);
        renamedManifest.WorkflowCompletedAtUtc.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task EditDetails_ShouldRefuseLegacyAndMalformedManifests_BeforeAnyRename_WithNothingWritten()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var legacy = Path.Combine(outputRoot, "Legacy Details");
        Directory.CreateDirectory(Path.Combine(legacy, "raw"));
        File.WriteAllBytes(Path.Combine(legacy, "raw", "Legacy Details-001.png"), [1, 2, 3]);
        var malformed = Path.Combine(outputRoot, "Malformed Details");
        Directory.CreateDirectory(malformed);
        var malformedPath = Path.Combine(malformed, "Malformed Details.json");
        File.WriteAllText(malformedPath, "{ not valid json");
        var legacyBefore = HashInventory(legacy);
        var malformedBefore = HashInventory(malformed);
        var commands = CreateCommands();

        var legacyRename = await commands.EditDetailsAsync(
            temp.Path,
            null,
            "Legacy Details",
            "Renamed Legacy Details",
            "Legacy note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);
        legacyRename.Success.Should().BeFalse();
        legacyRename.ErrorCode.Should().Be("ManifestMissing");
        HashInventory(legacy).Should().Equal(legacyBefore);

        var legacyNotesOnly = await commands.EditDetailsAsync(
            temp.Path, null, "Legacy Details", null, "Legacy note", null, () => false);
        legacyNotesOnly.Success.Should().BeFalse();
        legacyNotesOnly.ErrorCode.Should().Be("ManifestMissing");
        HashInventory(legacy).Should().Equal(legacyBefore);

        var malformedRename = await commands.EditDetailsAsync(
            temp.Path,
            null,
            "Malformed Details",
            "Renamed Malformed Details",
            "Malformed note",
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            () => false);
        malformedRename.Success.Should().BeFalse();
        malformedRename.ErrorCode.Should().Be("ManifestUnreadable");
        HashInventory(malformed).Should().Equal(malformedBefore);

        var malformedNotesOnly = await commands.EditDetailsAsync(
            temp.Path, null, "Malformed Details", null, "Malformed note", null, () => false);
        malformedNotesOnly.Success.Should().BeFalse();
        malformedNotesOnly.ErrorCode.Should().Be("ManifestUnreadable");
        HashInventory(malformed).Should().Equal(malformedBefore);
        File.ReadAllText(malformedPath).Should().Be("{ not valid json");
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().BeEquivalentTo("Legacy Details", "Malformed Details");
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
    }

    [Fact]
    public async Task EditDetails_ShouldRefuseDuplicateDisplayNames_ExactlyOrByCase_WithoutChangingEitherWorkflow()
    {
        using var temp = new TempDirectory();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var source = CreateScreenshotWorkflow(temp.Path, "Duplicate Source");
        var target = CreateScreenshotWorkflow(temp.Path, "Duplicate Target");
        var store = new Service_WorkflowScreenshotManifestStore();
        var sourceManifestPath = Path.Combine(source, "Duplicate Source.json");
        var seeded = store.Load(sourceManifestPath)!;
        seeded.Notes = "Source note";
        store.Save(sourceManifestPath, seeded);
        var sourceBefore = HashInventory(source);
        var targetBefore = HashInventory(target);
        var commands = new Service_WorkflowScreenshotWorkflowCommands(
            timeProvider: new TestTimeProvider { UtcNow = Started.AddHours(7) });

        foreach (var duplicate in new[] { "Duplicate Target", "DUPLICATE TARGET", "duplicate target" })
        {
            var result = await commands.EditDetailsAsync(
                temp.Path,
                null,
                "Duplicate Source",
                duplicate,
                "Changed note",
                Enum_WorkflowScreenshotWorkflowCompletion.Completed,
                () => false);

            result.Success.Should().BeFalse($"\"{duplicate}\" already belongs to another workflow");
            result.ErrorCode.Should().Be("TargetExists");
            HashInventory(source).Should().Equal(sourceBefore);
            HashInventory(target).Should().Equal(targetBefore);
            var manifest = store.Load(sourceManifestPath)!;
            manifest.Notes.Should().Be("Source note");
            manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
            manifest.EndedAtUtc.Should().BeNull();
            manifest.WorkflowCompletedAtUtc.Should().BeNull();
        }

        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().BeEquivalentTo("Duplicate Source", "Duplicate Target");
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
    }

    [Fact]
    public async Task ValidateResume_ShouldRefuseAManifestlessOwnedFolderAsManifestMissing_AndKeepExistingRefusals()
    {
        using var temp = new TempDirectory();
        var commands = CreateCommands();
        var folder = Path.Combine(temp.Path, "docs", "Tutorial Screenshots", "No Manifest Flow");
        Directory.CreateDirectory(Path.Combine(folder, "raw"));
        File.WriteAllText(Path.Combine(folder, "raw", "keep.txt"), "keep");
        var before = HashInventory(folder);

        var missing = await commands.ValidateResumeAsync(temp.Path, null, "No Manifest Flow", () => false);

        missing.Success.Should().BeFalse("an owned folder with no manifest cannot be resumed");
        missing.ErrorCode.Should().Be("ManifestMissing");
        HashInventory(folder).Should().Equal(before);

        var invalidName = await commands.ValidateResumeAsync(temp.Path, null, "bad/name", () => false);
        invalidName.ErrorCode.Should().Be("InvalidName");

        var activeSession = await commands.ValidateResumeAsync(temp.Path, null, "No Manifest Flow", () => true);
        activeSession.ErrorCode.Should().Be("SessionActive");

        var unowned = await commands.ValidateResumeAsync(temp.Path, null, "Not There", () => false);
        unowned.ErrorCode.Should().Be("UnownedTarget");

        var video = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Video Resume");
        Directory.CreateDirectory(video.WorkflowDirectory);
        new Service_WorkflowScreenshotManifestStore().Save(video.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Video Resume",
            AppName = "TestApp",
            StartedAtUtc = Started,
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
        });
        var videoResult = await commands.ValidateResumeAsync(temp.Path, null, "Video Resume", () => false);
        videoResult.Success.Should().BeFalse();
        videoResult.ErrorCode.Should().Be("VideoResumeUnsupported");

        var lockFilePath = Service_WorkflowScreenshotOutputLock.GetLockFilePath(temp.Path, null);
        Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
        using (new FileStream(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var busy = await commands.ValidateResumeAsync(temp.Path, null, "Video Resume", () => false);
            busy.Success.Should().BeFalse();
            busy.ErrorCode.Should().Be("Busy");
        }
    }
}
