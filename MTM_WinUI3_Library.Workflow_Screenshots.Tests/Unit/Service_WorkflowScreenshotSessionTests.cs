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
        new Service_WorkflowScreenshotManifestStore().Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Existing Flow",
            AppName = "TestApp",
            StartedAtUtc = time.UtcNow,
        });
        time.UtcNow = time.UtcNow.AddMinutes(5);

        var result = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                paths.WorkflowDirectory,
                Confirmed: true));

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

    [Fact]
    public void StartOver_ShouldRefuseMissingMismatchedAndLiveSessionConfirmation_WithoutTouchingThePreviousTake()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        var paths = workspace.GetPaths(temp.Path, "Existing Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        File.WriteAllText(Path.Combine(paths.RawDirectory, "Existing Flow-001.png"), "old raw");
        File.WriteAllText(Path.Combine(paths.AnnotatedDirectory, "Existing Flow-001.png"), "old annotated");
        var before = HashInventory(paths.WorkflowDirectory);
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");

        var missing = session.Start(temp.Path, "TestApp", "Existing Flow", startOver: true);
        var unconfirmed = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                paths.WorkflowDirectory));
        var wrongPath = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                Path.Combine(temp.Path, "other"),
                Confirmed: true));
        var wrongAction = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "Existing Flow",
                paths.WorkflowDirectory,
                Confirmed: true));
        var liveSession = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                paths.WorkflowDirectory,
                Confirmed: true),
            isSessionActive: () => true);

        missing.ErrorCode.Should().Be("ConfirmationRequired");
        unconfirmed.ErrorCode.Should().Be("ConfirmationRequired");
        wrongPath.ErrorCode.Should().Be("ConfirmationMismatch");
        wrongAction.ErrorCode.Should().Be("ConfirmationMismatch");
        liveSession.ErrorCode.Should().Be("SessionActive");
        session.IsActive.Should().BeFalse();
        HashInventory(paths.WorkflowDirectory).Should().Equal(before);
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal("Existing Flow");
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
        Directory.Exists(Path.Combine(outputRoot, ".mtm-staging")).Should().BeFalse();
    }

    [Fact]
    public void StartOver_ShouldStageThePreviousTakeBeforeWritingTheReplacement_AndCommitAfterValidation()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var manifestStore = new Service_WorkflowScreenshotManifestStore();
        var time = new TestTimeProvider();
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion(time);
        var session = new Service_WorkflowScreenshotSession(workspace, manifestStore, time, deletion);
        var paths = workspace.GetPaths(temp.Path, "Existing Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        var oldRaw = Path.Combine(paths.RawDirectory, "Existing Flow-001.png");
        var oldBytes = new byte[] { 7, 8, 9 };
        File.WriteAllBytes(oldRaw, oldBytes);
        manifestStore.Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Existing Flow",
            AppName = "TestApp",
            StartedAtUtc = time.UtcNow,
        });
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var sibling = workspace.GetPaths(temp.Path, "Existing Flow - Take 2");
        Directory.CreateDirectory(sibling.RawDirectory);
        manifestStore.Save(sibling.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Existing Flow - Take 2",
            AppName = "TestApp",
            StartedAtUtc = time.UtcNow,
        });
        File.WriteAllBytes(Path.Combine(sibling.RawDirectory, "take2-001.png"), [4, 5, 6]);
        var unowned = Path.Combine(outputRoot, "Unowned Notes");
        Directory.CreateDirectory(unowned);
        File.WriteAllText(Path.Combine(unowned, "notes.txt"), "keep me");
        var siblingBefore = HashInventory(sibling.WorkflowDirectory);
        var unownedBefore = HashInventory(unowned);
        var observations = new List<string>();
        byte[]? heldBytes = null;
        deletion.BoundaryHook = name =>
        {
            observations.Add(name);
            if (name == "after-stage")
            {
                Directory.Exists(paths.WorkflowDirectory).Should().BeFalse("the previous take is held before a new folder exists");
                File.Exists(paths.ManifestFilePath).Should().BeFalse("the previous take is held before a new manifest exists");
            }

            if (name == "before-remove-held")
            {
                Directory.Exists(paths.RawDirectory).Should().BeTrue("the replacement folders exist before the held copy is removed");
                File.Exists(paths.ManifestFilePath).Should().BeTrue("the replacement manifest exists before the held copy is removed");
                var journal = JsonSerializer.Deserialize<Model_WorkflowScreenshotDeletionJournal>(
                    File.ReadAllText(Path.Combine(outputRoot, ".mtm-delete.journal.json")),
                    WorkflowScreenshotJson.Options)!;
                journal.Phase.Should().Be("ReplacementPrepared");
                heldBytes = File.ReadAllBytes(Path.Combine(journal.HoldingPath, "raw", "Existing Flow-001.png"));
            }
        };
        time.Advance(TimeSpan.FromMinutes(3));

        var result = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                paths.WorkflowDirectory,
                Confirmed: true));

        result.Success.Should().BeTrue();
        observations.Should().ContainInOrder("after-stage", "before-commit", "before-remove-held", "after-cleanup");
        heldBytes.Should().Equal(oldBytes, "the previous take is moved and never rewritten");
        session.StepCount.Should().Be(0);
        File.Exists(oldRaw).Should().BeFalse();
        HashInventory(sibling.WorkflowDirectory).Should().Equal(siblingBefore);
        HashInventory(unowned).Should().Equal(unownedBefore);
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().BeEquivalentTo(["Existing Flow", "Existing Flow - Take 2", "Unowned Notes"]);
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
        var manifest = manifestStore.Load(paths.ManifestFilePath)!;
        manifest.WorkflowName.Should().Be("Existing Flow");
        manifest.StartedAtUtc.Should().Be(time.UtcNow);
    }

    [Fact]
    public async Task Start_ShouldRecoverAPendingDeleteBeforeStarting_SoThePreviousTakeIsRestored()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var manifestStore = new Service_WorkflowScreenshotManifestStore();
        var paths = workspace.GetPaths(temp.Path, "Recovered Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Recovered Flow-001.png"), [1, 2, 3]);
        manifestStore.Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Recovered Flow",
            AppName = "TestApp",
            StartedAtUtc = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero),
        });
        var before = HashInventory(paths.WorkflowDirectory);
        var commands = new Service_WorkflowScreenshotWorkflowCommands();
        commands.DeletionBoundaryHook = name =>
        {
            if (name == "after-stage")
            {
                throw new WorkflowScreenshotDeletionInterruptedException(name);
            }
        };
        var interrupted = await commands.DeleteAsync(
            temp.Path,
            null,
            "Recovered Flow",
            new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                "Recovered Flow",
                paths.WorkflowDirectory,
                Confirmed: true),
            () => false);
        interrupted.Success.Should().BeFalse();
        commands.DeletionBoundaryHook = null;
        var (session, _, _) = CreateSession();

        var result = session.Start(temp.Path, "TestApp", "Recovered Flow");

        result.Success.Should().BeFalse("the recovered previous take makes the name exist again");
        result.Error.Should().Contain("already exists");
        HashInventory(paths.WorkflowDirectory).Should().Equal(before);
        Directory.EnumerateFileSystemEntries(Path.Combine(temp.Path, "docs", "Tutorial Screenshots"))
            .Select(Path.GetFileName).Should().Equal("Recovered Flow");
    }

    [Fact]
    public void StartOver_ShouldRefuseAManifestlessFolder_AsUnownedWithoutChangingIt()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        var paths = workspace.GetPaths(temp.Path, "Legacy Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        File.WriteAllText(Path.Combine(paths.RawDirectory, "keep.txt"), "keep");
        var before = HashInventory(paths.WorkflowDirectory);

        var result = session.Start(
            temp.Path,
            "TestApp",
            "Legacy Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Legacy Flow",
                paths.WorkflowDirectory,
                Confirmed: true));

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("UnownedTarget");
        HashInventory(paths.WorkflowDirectory).Should().Equal(before);
    }

    [Fact]
    public void StartOver_ShouldStartANewTakeWithoutStagingOrConfirmation_WhenNoFolderExists()
    {
        using var temp = new TempDirectory();
        var (session, workspace, _) = CreateSession();
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");

        var result = session.Start(temp.Path, "TestApp", "Fresh Flow", startOver: true);

        result.Success.Should().BeTrue();
        var paths = workspace.GetPaths(temp.Path, "Fresh Flow");
        File.Exists(paths.ManifestFilePath).Should().BeTrue();
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName).Should().Equal("Fresh Flow");
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
    }

    [Fact]
    public void StartOver_ShouldRestoreTheByteIdenticalPreviousTake_WhenPreparationFailsAtEachStep()
    {
        foreach (var failure in new[] { "move-to-holding", "folder-creation", "manifest-write" })
        {
            using var temp = new TempDirectory();
            var workspace = new Service_WorkflowScreenshotWorkspace();
            var manifestStore = new FailingManifestStore();
            var time = new TestTimeProvider();
            var deletion = new Service_WorkflowScreenshotWorkflowDeletion(time);
            var session = new Service_WorkflowScreenshotSession(workspace, manifestStore, time, deletion);
            var paths = workspace.GetPaths(temp.Path, "Existing Flow");
            Directory.CreateDirectory(paths.RawDirectory);
            Directory.CreateDirectory(paths.AnnotatedDirectory);
            File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Existing Flow-001.png"), [5, 4, 3]);
            manifestStore.Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
            {
                WorkflowName = "Existing Flow",
                AppName = "TestApp",
                StartedAtUtc = time.UtcNow,
            });
            var before = HashInventory(paths.WorkflowDirectory);
            var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
            var request = new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                paths.WorkflowDirectory,
                Confirmed: true);

            if (failure == "move-to-holding")
            {
                deletion.BoundaryHook = name =>
                {
                    if (name == "before-stage")
                    {
                        throw new IOException("Injected move failure.");
                    }
                };
            }
            else if (failure == "folder-creation")
            {
                session.FolderFaultInjector = folder =>
                {
                    if (string.Equals(folder, paths.RawDirectory, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("Injected folder creation failure.");
                    }
                };
            }
            else
            {
                manifestStore.FailNextSaves = 1;
            }

            var failed = session.Start(temp.Path, "TestApp", "Existing Flow", startOver: true, confirmation: request);

            failed.Success.Should().BeFalse($"{failure} must fail the start over");
            session.IsActive.Should().BeFalse($"{failure} must leave no active session");
            HashInventory(paths.WorkflowDirectory).Should().Equal(before, $"{failure} must restore the previous take byte for byte");
            Directory.EnumerateFileSystemEntries(outputRoot).Select(Path.GetFileName)
                .Should().Equal(["Existing Flow"], $"{failure} must leave no journal, holding copy or partial replacement");

            deletion.BoundaryHook = null;
            session.FolderFaultInjector = null;
            manifestStore.FailNextSaves = 0;
            var retry = session.Start(temp.Path, "TestApp", "Existing Flow", startOver: true, confirmation: request);

            retry.Success.Should().BeTrue($"{failure} must succeed once the cause is cleared");
            File.Exists(Path.Combine(paths.RawDirectory, "Existing Flow-001.png")).Should().BeFalse();
            session.Stop();
        }
    }

    [Fact]
    public async Task StartOver_ShouldKeepTheReadyNewTake_AndReportCleanup_WhenTheHeldCopyCannotBeRemoved()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var manifestStore = new Service_WorkflowScreenshotManifestStore();
        var time = new TestTimeProvider();
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion(time);
        var session = new Service_WorkflowScreenshotSession(workspace, manifestStore, time, deletion);
        var paths = workspace.GetPaths(temp.Path, "Existing Flow");
        Directory.CreateDirectory(paths.RawDirectory);
        Directory.CreateDirectory(paths.AnnotatedDirectory);
        File.WriteAllText(Path.Combine(paths.RawDirectory, "Existing Flow-001.png"), "old");
        manifestStore.Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Existing Flow",
            AppName = "TestApp",
            StartedAtUtc = time.UtcNow,
        });
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        deletion.BoundaryHook = name =>
        {
            if (name == "before-remove-held")
            {
                throw new IOException("Injected removal failure.");
            }
        };

        var result = session.Start(
            temp.Path,
            "TestApp",
            "Existing Flow",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                "Existing Flow",
                paths.WorkflowDirectory,
                Confirmed: true));

        result.Success.Should().BeTrue("the ready new take stays visible");
        result.ErrorCode.Should().Be("CleanupFailed");
        result.CleanupNotice.Should().Contain("could not be removed");
        result.LeftoverPath.Should().StartWith(Path.Combine(outputRoot, ".mtm-staging"));
        Directory.Exists(result.LeftoverPath).Should().BeTrue();
        File.Exists(paths.ManifestFilePath).Should().BeTrue();
        File.Exists(Path.Combine(paths.RawDirectory, "Existing Flow-001.png")).Should().BeFalse();
        session.IsActive.Should().BeTrue();
        session.Stop();

        deletion.BoundaryHook = null;
        var commands = new Service_WorkflowScreenshotWorkflowCommands();
        var recovered = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

        recovered.Success.Should().BeTrue();
        Directory.Exists(result.LeftoverPath).Should().BeFalse("recovery removes the held copy");
        File.Exists(Path.Combine(outputRoot, ".mtm-delete.journal.json")).Should().BeFalse();
        File.Exists(paths.ManifestFilePath).Should().BeTrue("the new take stays as it was");
    }

    [Fact]
    public async Task StartOver_ShouldFinishHeldCopyRemovalOnRecovery_AfterInterruptionOnceReplacementWasReady()
    {
        foreach (var boundary in new[] { "after-commit-journal", "before-remove-held", "after-remove-held" })
        {
            using var temp = new TempDirectory();
            var workspace = new Service_WorkflowScreenshotWorkspace();
            var manifestStore = new Service_WorkflowScreenshotManifestStore();
            var time = new TestTimeProvider();
            var deletion = new Service_WorkflowScreenshotWorkflowDeletion(time);
            var session = new Service_WorkflowScreenshotSession(workspace, manifestStore, time, deletion);
            var paths = workspace.GetPaths(temp.Path, "Ready Flow");
            Directory.CreateDirectory(paths.RawDirectory);
            Directory.CreateDirectory(paths.AnnotatedDirectory);
            File.WriteAllText(Path.Combine(paths.RawDirectory, "old.txt"), "old");
            manifestStore.Save(paths.ManifestFilePath, new Model_WorkflowScreenshotManifest
            {
                WorkflowName = "Ready Flow",
                AppName = "TestApp",
                StartedAtUtc = time.UtcNow,
            });
            var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
            deletion.BoundaryHook = name =>
            {
                if (string.Equals(name, boundary, StringComparison.Ordinal))
                {
                    throw new WorkflowScreenshotDeletionInterruptedException(name);
                }
            };

            var interrupted = session.Start(
                temp.Path,
                "TestApp",
                "Ready Flow",
                startOver: true,
                confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                    Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                    "Ready Flow",
                    paths.WorkflowDirectory,
                    Confirmed: true));

            interrupted.Success.Should().BeFalse($"interruption at {boundary} must not report success");
            interrupted.ErrorCode.Should().Be("DeleteRecoveryRequired");
            session.IsActive.Should().BeFalse();
            File.Exists(Path.Combine(outputRoot, ".mtm-delete.journal.json")).Should().BeTrue();
            deletion.BoundaryHook = null;
            var commands = new Service_WorkflowScreenshotWorkflowCommands();

            var recovered = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);

            recovered.Success.Should().BeTrue($"recovery after {boundary} must succeed");
            File.Exists(paths.ManifestFilePath).Should().BeTrue("the ready new take stays visible");
            File.Exists(Path.Combine(paths.RawDirectory, "old.txt")).Should().BeFalse();
            Directory.EnumerateFileSystemEntries(outputRoot).Select(Path.GetFileName).Should().Equal("Ready Flow");
            var second = await commands.RecoverPendingDeleteAsync(temp.Path, null, () => false);
            second.Success.Should().BeTrue();
            Directory.EnumerateFileSystemEntries(outputRoot).Select(Path.GetFileName).Should().Equal("Ready Flow");
        }
    }

    private static (Model_WorkflowScreenshotWorkflowPaths Paths, TestTimeProvider Time) CreateSavedScreenshotWorkflow(
        string repoRoot,
        string workflowName,
        int steps = 2,
        Enum_WorkflowScreenshotWorkflowCompletion? completion = null)
    {
        var (session, workspace, time) = CreateSession();
        session.Start(repoRoot, "TestApp", workflowName);
        var png = TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White);
        for (var index = 0; index < steps; index++)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            session.SaveCapture(png, Enum_WorkflowScreenshotCaptureTrigger.Manual, $"Step {index + 1}", "Test Window");
        }

        if (completion == Enum_WorkflowScreenshotWorkflowCompletion.Completed)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            session.MarkWorkflowCompleted();
        }
        else if (completion == Enum_WorkflowScreenshotWorkflowCompletion.Incomplete)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            session.MarkWorkflowIncomplete();
        }

        time.Advance(TimeSpan.FromSeconds(5));
        session.Stop();
        return (workspace.GetPaths(repoRoot, workflowName), time);
    }

    private static Model_WorkflowScreenshotManifest LoadSavedManifest(string manifestPath) =>
        JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            File.ReadAllText(manifestPath),
            WorkflowScreenshotJson.Options)!;

    private static Dictionary<string, string> HashInventoryWithout(string directory, params string[] excludedRelativePaths)
    {
        var excluded = new HashSet<string>(excludedRelativePaths, StringComparer.OrdinalIgnoreCase);
        return HashInventory(directory)
            .Where(pair => !excluded.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    [Fact]
    public async Task Resume_ShouldReopenTheSavedScreenshotWorkflow_AndKeepEverySavedStepAndFileByteIdentical()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Resume Flow", steps: 2);
        var manifestBefore = LoadSavedManifest(paths.ManifestFilePath);
        var before = HashInventoryWithout(
            paths.WorkflowDirectory,
            "Resume Flow.json",
            "Resume Flow.activity.json");
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Resume Flow");

        result.Success.Should().BeTrue(result.Error);
        result.WorkflowName.Should().Be("Resume Flow");
        session.IsActive.Should().BeTrue();
        session.WorkflowName.Should().Be("Resume Flow");
        session.StepCount.Should().Be(2);
        var manifestAfter = LoadSavedManifest(paths.ManifestFilePath);
        manifestAfter.Steps.Should().BeEquivalentTo(manifestBefore.Steps, options => options.WithStrictOrdering());
        HashInventoryWithout(paths.WorkflowDirectory, "Resume Flow.json", "Resume Flow.activity.json")
            .Should().Equal(before);
    }

    [Fact]
    public async Task Resume_ShouldRefuseADamagedRun_AsResumeDamaged_AndLeaveTheFolderByteIdentical()
    {
        using (var temp = new TempDirectory())
        {
            var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Gap Flow", steps: 2);
            var manifest = LoadSavedManifest(paths.ManifestFilePath);
            manifest.Steps[1].StepNumber = 3;
            new Service_WorkflowScreenshotManifestStore().Save(paths.ManifestFilePath, manifest);
            var before = HashInventory(paths.WorkflowDirectory);
            var (session, _, _) = CreateSession();

            var result = await session.ResumeAsync(temp.Path, "Gap Flow");

            result.Success.Should().BeFalse();
            result.ErrorCode.Should().Be("ResumeDamaged");
            HashInventory(paths.WorkflowDirectory).Should().Equal(before);
            session.IsActive.Should().BeFalse();
        }

        using (var temp = new TempDirectory())
        {
            var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Missing Raw Flow", steps: 2);
            File.Delete(Path.Combine(paths.RawDirectory, "Missing Raw Flow-002.png"));
            var before = HashInventory(paths.WorkflowDirectory);
            var (session, _, _) = CreateSession();

            var result = await session.ResumeAsync(temp.Path, "Missing Raw Flow");

            result.Success.Should().BeFalse();
            result.ErrorCode.Should().Be("ResumeDamaged");
            HashInventory(paths.WorkflowDirectory).Should().Equal(before);
            session.IsActive.Should().BeFalse();
        }

        using (var temp = new TempDirectory())
        {
            var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Unknown Raw Flow", steps: 2);
            File.WriteAllBytes(Path.Combine(paths.RawDirectory, "Unknown Raw Flow-006.png"), [1, 2, 3]);
            var before = HashInventory(paths.WorkflowDirectory);
            var (session, _, _) = CreateSession();

            var result = await session.ResumeAsync(temp.Path, "Unknown Raw Flow");

            result.Success.Should().BeFalse();
            result.ErrorCode.Should().Be("ResumeDamaged");
            HashInventory(paths.WorkflowDirectory).Should().Equal(before);
            session.IsActive.Should().BeFalse();
        }
    }

    [Fact]
    public async Task Resume_ShouldRefuseMissingUnreadableUnownedBusyActiveAndVideoRuns_WithNothingWritten()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();

        var legacy = workspace.GetPaths(temp.Path, "Legacy Flow");
        Directory.CreateDirectory(legacy.RawDirectory);
        File.WriteAllText(Path.Combine(legacy.RawDirectory, "keep.txt"), "keep");
        var legacyBefore = HashInventory(legacy.WorkflowDirectory);
        var (missingSession, _, _) = CreateSession();
        var missing = await missingSession.ResumeAsync(temp.Path, "Legacy Flow");
        missing.Success.Should().BeFalse();
        missing.ErrorCode.Should().Be("ManifestMissing");
        HashInventory(legacy.WorkflowDirectory).Should().Equal(legacyBefore);
        missingSession.IsActive.Should().BeFalse();

        var (malformedPaths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Malformed Flow", steps: 1);
        File.WriteAllText(malformedPaths.ManifestFilePath, "{ not valid json");
        var malformedBefore = HashInventory(malformedPaths.WorkflowDirectory);
        var (malformedSession, _, _) = CreateSession();
        var malformed = await malformedSession.ResumeAsync(temp.Path, "Malformed Flow");
        malformed.Success.Should().BeFalse();
        malformed.ErrorCode.Should().Be("ManifestUnreadable");
        HashInventory(malformedPaths.WorkflowDirectory).Should().Equal(malformedBefore);

        var (unsupportedPaths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Future Flow", steps: 1);
        var future = LoadSavedManifest(unsupportedPaths.ManifestFilePath);
        future.SchemaVersion = 99;
        File.WriteAllText(
            unsupportedPaths.ManifestFilePath,
            JsonSerializer.Serialize(future, WorkflowScreenshotJson.Options));
        var unsupportedBefore = HashInventory(unsupportedPaths.WorkflowDirectory);
        var (unsupportedSession, _, _) = CreateSession();
        var unsupported = await unsupportedSession.ResumeAsync(temp.Path, "Future Flow");
        unsupported.Success.Should().BeFalse();
        unsupported.ErrorCode.Should().Be("ManifestUnreadable");
        HashInventory(unsupportedPaths.WorkflowDirectory).Should().Equal(unsupportedBefore);

        var (unownedPaths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Owned Flow", steps: 1);
        var renamed = LoadSavedManifest(unownedPaths.ManifestFilePath);
        renamed.WorkflowName = "Different Flow";
        new Service_WorkflowScreenshotManifestStore().Save(unownedPaths.ManifestFilePath, renamed);
        var unownedBefore = HashInventory(unownedPaths.WorkflowDirectory);
        var (unownedSession, _, _) = CreateSession();
        var unowned = await unownedSession.ResumeAsync(temp.Path, "Owned Flow");
        unowned.Success.Should().BeFalse();
        unowned.ErrorCode.Should().Be("UnownedTarget");
        HashInventory(unownedPaths.WorkflowDirectory).Should().Equal(unownedBefore);

        var (busyPaths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Busy Flow", steps: 1);
        var busyBefore = HashInventory(busyPaths.WorkflowDirectory);
        var lockFilePath = Service_WorkflowScreenshotOutputLock.GetLockFilePath(temp.Path, null);
        Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
        using (new FileStream(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var (busySession, _, _) = CreateSession();
            var busy = await busySession.ResumeAsync(temp.Path, "Busy Flow");
            busy.Success.Should().BeFalse();
            busy.ErrorCode.Should().Be("Busy");
            busySession.IsActive.Should().BeFalse();
            HashInventory(busyPaths.WorkflowDirectory).Should().Equal(busyBefore);
        }

        CreateSavedScreenshotWorkflow(temp.Path, "Active Flow", steps: 1);
        var (activeCallbackSession, _, _) = CreateSession();
        var activeCallback = await activeCallbackSession.ResumeAsync(
            temp.Path,
            "Active Flow",
            isSessionActive: () => true);
        activeCallback.Success.Should().BeFalse();
        activeCallback.ErrorCode.Should().Be("SessionActive");
        activeCallbackSession.IsActive.Should().BeFalse();

        var (running, _, _) = CreateSession();
        running.Start(temp.Path, "TestApp", "Running Flow");
        var alreadyActive = await running.ResumeAsync(temp.Path, "Running Flow");
        alreadyActive.Success.Should().BeFalse();
        alreadyActive.ErrorCode.Should().Be("SessionActive");
        running.IsActive.Should().BeTrue("the running session is untouched");
        running.Stop();

        var videoPaths = workspace.GetPaths(temp.Path, "Video Flow");
        Directory.CreateDirectory(videoPaths.WorkflowDirectory);
        new Service_WorkflowScreenshotManifestStore().Save(videoPaths.ManifestFilePath, new Model_WorkflowScreenshotManifest
        {
            WorkflowName = "Video Flow",
            AppName = "TestApp",
            StartedAtUtc = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero),
            CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
        });
        var videoBefore = HashInventory(videoPaths.WorkflowDirectory);
        var (videoSession, _, _) = CreateSession();
        var video = await videoSession.ResumeAsync(temp.Path, "Video Flow");
        video.Success.Should().BeFalse();
        video.ErrorCode.Should().Be("VideoResumeUnsupported");
        HashInventory(videoPaths.WorkflowDirectory).Should().Equal(videoBefore);
        videoSession.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Resume_ShouldReturnACompletedRunToInProgress_WithClearedDates_AndKeepItsSteps()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(
            temp.Path,
            "Completed Flow",
            steps: 2,
            completion: Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        var before = LoadSavedManifest(paths.ManifestFilePath);
        before.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        before.EndedAtUtc.Should().NotBeNull();
        before.WorkflowCompletedAtUtc.Should().NotBeNull();
        var filesBefore = HashInventoryWithout(
            paths.WorkflowDirectory,
            "Completed Flow.json",
            "Completed Flow.activity.json");
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Completed Flow");

        result.Success.Should().BeTrue(result.Error);
        var after = LoadSavedManifest(paths.ManifestFilePath);
        after.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        after.EndedAtUtc.Should().BeNull();
        after.WorkflowCompletedAtUtc.Should().BeNull();
        after.Steps.Should().BeEquivalentTo(before.Steps, options => options.WithStrictOrdering());
        HashInventoryWithout(paths.WorkflowDirectory, "Completed Flow.json", "Completed Flow.activity.json")
            .Should().Equal(filesBefore);
    }

    [Fact]
    public async Task Resume_ShouldReturnAnIncompleteRunToInProgress_WithClearedEndDate()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(
            temp.Path,
            "Incomplete Flow",
            steps: 1,
            completion: Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        var before = LoadSavedManifest(paths.ManifestFilePath);
        before.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        before.EndedAtUtc.Should().NotBeNull();
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Incomplete Flow");

        result.Success.Should().BeTrue(result.Error);
        var after = LoadSavedManifest(paths.ManifestFilePath);
        after.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        after.EndedAtUtc.Should().BeNull();
        after.WorkflowCompletedAtUtc.Should().BeNull();
        after.Steps.Should().HaveCount(1);
    }

    [Fact]
    public async Task Resume_ShouldAppendTheNextCaptureAtTheNextStepNumber_WithoutOverwritingAnyPriorFile()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Append Flow", steps: 2);
        var filesBefore = HashInventoryWithout(
            paths.WorkflowDirectory,
            "Append Flow.json",
            "Append Flow.activity.json");
        var (session, _, time) = CreateSession();
        var resumed = await session.ResumeAsync(temp.Path, "Append Flow");
        resumed.Success.Should().BeTrue(resumed.Error);

        time.Advance(TimeSpan.FromSeconds(5));
        var capture = session.SaveCapture(
            TestImages.CreatePng(24, 12, SkiaSharp.SKColors.Black),
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            "After resume",
            "Test Window");

        capture.Should().NotBeNull();
        capture!.Step.StepNumber.Should().Be(3);
        capture.Step.FileName.Should().Be("Append Flow-003.png");
        File.Exists(Path.Combine(paths.RawDirectory, "Append Flow-003.png")).Should().BeTrue();
        var filesAfter = HashInventoryWithout(
            paths.WorkflowDirectory,
            "Append Flow.json",
            "Append Flow.activity.json");
        foreach (var pair in filesBefore)
        {
            filesAfter.Should().Contain(pair, "no pre-existing raw or annotated file may change");
        }

        filesAfter.Should().HaveCount(filesBefore.Count + 1);
    }

    [Fact]
    public async Task Resume_ShouldRefuseATakenNextFileName_AsResumeConflict_WithoutChangingAnything()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Conflict Flow", steps: 2);
        var planted = Path.Combine(paths.AnnotatedDirectory, "Conflict Flow-003.png");
        File.WriteAllBytes(planted, [9, 9, 9]);
        var before = HashInventory(paths.WorkflowDirectory);
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Conflict Flow");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ResumeConflict");
        HashInventory(paths.WorkflowDirectory).Should().Equal(before);
        File.ReadAllBytes(planted).Should().Equal(new byte[] { 9, 9, 9 });
        session.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Resume_ShouldRefuseARawFileAtTheNextStepName_AsResumeConflict_WithoutChangingAnything()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Raw Conflict Flow", steps: 2);
        var planted = Path.Combine(paths.RawDirectory, "Raw Conflict Flow-003.png");
        File.WriteAllBytes(planted, [7, 7, 7]);
        var before = HashInventory(paths.WorkflowDirectory);
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Raw Conflict Flow");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ResumeConflict");
        HashInventory(paths.WorkflowDirectory).Should().Equal(before);
        File.ReadAllBytes(planted).Should().Equal(new byte[] { 7, 7, 7 });
        session.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Resume_ShouldStartAtStepOne_WhenTheSavedWorkflowHasNoSteps()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Empty Flow", steps: 0);
        var (session, _, time) = CreateSession();

        var resumed = await session.ResumeAsync(temp.Path, "Empty Flow");

        resumed.Success.Should().BeTrue(resumed.Error);
        time.Advance(TimeSpan.FromSeconds(5));
        var capture = session.SaveCapture(
            TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White),
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            "First",
            "Test Window");
        capture.Should().NotBeNull();
        capture!.Step.StepNumber.Should().Be(1);
        capture.Step.FileName.Should().Be("Empty Flow-001.png");
        File.Exists(Path.Combine(paths.RawDirectory, "Empty Flow-001.png")).Should().BeTrue();
    }

    [Fact]
    public async Task Resume_ShouldContinueNumberingAcrossMultipleResumes_WithoutReusingANumber()
    {
        using var temp = new TempDirectory();
        CreateSavedScreenshotWorkflow(temp.Path, "Repeat Flow", steps: 1);

        var (first, _, firstTime) = CreateSession();
        (await first.ResumeAsync(temp.Path, "Repeat Flow")).Success.Should().BeTrue();
        firstTime.Advance(TimeSpan.FromSeconds(5));
        var second = first.SaveCapture(
            TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White),
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            "Second",
            "Test Window");
        second.Should().NotBeNull();
        second!.Step.StepNumber.Should().Be(2);
        firstTime.Advance(TimeSpan.FromSeconds(5));
        first.Stop();

        var (secondSession, _, secondTime) = CreateSession();
        (await secondSession.ResumeAsync(temp.Path, "Repeat Flow")).Success.Should().BeTrue();
        secondTime.Advance(TimeSpan.FromSeconds(5));
        var third = secondSession.SaveCapture(
            TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White),
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            "Third",
            "Test Window");
        third.Should().NotBeNull();
        third!.Step.StepNumber.Should().Be(3);
        third.Step.FileName.Should().Be("Repeat Flow-003.png");
        var paths = new Service_WorkflowScreenshotWorkspace().GetPaths(temp.Path, "Repeat Flow");
        File.Exists(Path.Combine(paths.RawDirectory, "Repeat Flow-001.png")).Should().BeTrue();
        File.Exists(Path.Combine(paths.RawDirectory, "Repeat Flow-002.png")).Should().BeTrue();
        File.Exists(Path.Combine(paths.RawDirectory, "Repeat Flow-003.png")).Should().BeTrue();
    }

    private static Model_WorkflowScreenshotActivityLog LoadSavedActivityLog(string activityLogPath) =>
        JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(activityLogPath),
            WorkflowScreenshotJson.Options)!;

    private static Model_WorkflowScreenshotControlsFile LoadSavedControls(string controlsFilePath) =>
        JsonSerializer.Deserialize<Model_WorkflowScreenshotControlsFile>(
            File.ReadAllText(controlsFilePath),
            WorkflowScreenshotJson.Options)!;

    [Fact]
    public async Task Resume_ShouldAppendOneSessionMarker_AndKeepEveryEarlierActivityEntry()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Marker Flow", steps: 1);
        var beforeLog = LoadSavedActivityLog(paths.ActivityLogFilePath);
        beforeLog.Events.Should().NotBeEmpty();
        var (session, _, time) = CreateSession();
        time.Advance(TimeSpan.FromMinutes(3));

        var result = await session.ResumeAsync(temp.Path, "Marker Flow");

        result.Success.Should().BeTrue(result.Error);
        var afterLog = LoadSavedActivityLog(paths.ActivityLogFilePath);
        afterLog.SchemaVersion.Should().Be(Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion);
        afterLog.StartedAtUtc.Should().Be(beforeLog.StartedAtUtc);
        afterLog.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        afterLog.EndedAtUtc.Should().BeNull();
        afterLog.Events.Should().HaveCount(beforeLog.Events.Count + 1);
        JsonSerializer.Serialize(afterLog.Events.Take(beforeLog.Events.Count), WorkflowScreenshotJson.Options)
            .Should().Be(JsonSerializer.Serialize(beforeLog.Events, WorkflowScreenshotJson.Options));
        var marker = afterLog.Events[^1];
        marker.Action.Should().Be("sessionStarted");
        marker.Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.App);
        marker.Sequence.Should().Be(beforeLog.Events[^1].Sequence + 1);
        marker.TimestampUtc.Should().Be(time.UtcNow);
        marker.ElapsedMs.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Resume_ShouldKeepPublishedControlIds_AndAppendNewDescriptorsAfterThem()
    {
        using var temp = new TempDirectory();
        var (session, workspace, time) = CreateSession();
        session.Start(temp.Path, "TestApp", "Control Flow");
        var saveControl = new Model_WorkflowScreenshotControlDescriptor
        {
            Type = "Button",
            Name = "Save",
            AutomationId = "SaveButton",
            ClassName = "Button",
            Bounds = [10, 20, 30, 40],
            WindowLabel = "Order",
        };
        var saveId = session.RegisterControl(saveControl);
        saveId.Should().NotBeNull();
        session.SaveActivityLog();
        time.Advance(TimeSpan.FromSeconds(5));
        session.Stop();
        var paths = workspace.GetPaths(temp.Path, "Control Flow");
        var controlsBefore = LoadSavedControls(paths.ControlsFilePath);
        controlsBefore.Controls.Should().ContainKey(saveId!);
        var (resumed, _, _) = CreateSession();

        var result = await resumed.ResumeAsync(temp.Path, "Control Flow");

        result.Success.Should().BeTrue(result.Error);
        resumed.RegisterControl(saveControl).Should().Be(saveId, "a published control keeps its identifier");
        var quantityControl = new Model_WorkflowScreenshotControlDescriptor
        {
            Type = "Edit",
            Name = "Quantity",
            AutomationId = "QuantityBox",
            ClassName = "Edit",
            Bounds = [50, 60, 70, 80],
            WindowLabel = "Order",
        };
        var quantityId = resumed.RegisterControl(quantityControl);
        quantityId.Should().NotBeNull();
        quantityId.Should().NotBe(saveId);
        resumed.SaveActivityLog();
        var controlsAfter = LoadSavedControls(paths.ControlsFilePath);
        controlsAfter.Controls[saveId!].Name.Should().Be("Save");
        controlsAfter.Controls[quantityId!].Name.Should().Be("Quantity");
        controlsAfter.Controls.Should().HaveCount(controlsBefore.Controls.Count + 1);
    }

    [Fact]
    public async Task Resume_ShouldPreserveALegacyVersionOneActivityLog_AndRewriteItAtTheCurrentVersion()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Legacy Activity Flow", steps: 1);
        var current = LoadSavedActivityLog(paths.ActivityLogFilePath);
        current.SchemaVersion = Model_WorkflowScreenshotActivityLog.LegacySchemaVersion;
        File.WriteAllText(
            paths.ActivityLogFilePath,
            JsonSerializer.Serialize(current, WorkflowScreenshotJson.Options));
        var legacyEvents = current.Events;
        var metadataBefore = LoadSavedManifest(paths.ManifestFilePath);
        var filesBefore = HashInventoryWithout(
            paths.WorkflowDirectory,
            "Legacy Activity Flow.json",
            "Legacy Activity Flow.activity.json");
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Legacy Activity Flow");

        result.Success.Should().BeTrue(result.Error);
        var afterLog = LoadSavedActivityLog(paths.ActivityLogFilePath);
        afterLog.SchemaVersion.Should().Be(Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion);
        afterLog.Events.Should().HaveCount(legacyEvents.Count + 1);
        JsonSerializer.Serialize(afterLog.Events.Take(legacyEvents.Count), WorkflowScreenshotJson.Options)
            .Should().Be(JsonSerializer.Serialize(legacyEvents, WorkflowScreenshotJson.Options));
        afterLog.Events[^1].Action.Should().Be("sessionStarted");
        afterLog.Events[^1].Sequence.Should().Be(legacyEvents[^1].Sequence + 1);
        HashInventoryWithout(
                paths.WorkflowDirectory,
                "Legacy Activity Flow.json",
                "Legacy Activity Flow.activity.json")
            .Should().Equal(filesBefore);
        var metadataAfter = LoadSavedManifest(paths.ManifestFilePath);
        metadataAfter.StartedAtUtc.Should().Be(metadataBefore.StartedAtUtc);
        metadataAfter.WorkflowName.Should().Be(metadataBefore.WorkflowName);
        metadataAfter.Steps.Should().BeEquivalentTo(metadataBefore.Steps, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Resume_ShouldPreserveALegacyVersionOneManifest_AndRewriteItAtTheCurrentVersion()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Legacy Manifest Flow", steps: 2);
        var current = LoadSavedManifest(paths.ManifestFilePath);
        current.SchemaVersion = Model_WorkflowScreenshotManifest.LegacySchemaVersion;
        File.WriteAllText(
            paths.ManifestFilePath,
            JsonSerializer.Serialize(current, WorkflowScreenshotJson.Options));
        var metadataBefore = LoadSavedManifest(paths.ManifestFilePath);
        var stepsBefore = metadataBefore.Steps;
        var filesBefore = HashInventoryWithout(
            paths.WorkflowDirectory,
            "Legacy Manifest Flow.json",
            "Legacy Manifest Flow.activity.json");
        var (session, _, _) = CreateSession();

        var result = await session.ResumeAsync(temp.Path, "Legacy Manifest Flow");

        result.Success.Should().BeTrue(result.Error);
        var after = LoadSavedManifest(paths.ManifestFilePath);
        after.SchemaVersion.Should().Be(Model_WorkflowScreenshotManifest.CurrentSchemaVersion);
        after.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        after.Steps.Should().BeEquivalentTo(stepsBefore, options => options.WithStrictOrdering());
        after.StartedAtUtc.Should().Be(metadataBefore.StartedAtUtc);
        after.WorkflowName.Should().Be(metadataBefore.WorkflowName);
        after.AppName.Should().Be(metadataBefore.AppName);
        HashInventoryWithout(
                paths.WorkflowDirectory,
                "Legacy Manifest Flow.json",
                "Legacy Manifest Flow.activity.json")
            .Should().Equal(filesBefore);
    }

    [Fact]
    public async Task Resume_ShouldAppendTwoSessionMarkersInOrder_AcrossTwoResumes()
    {
        using var temp = new TempDirectory();
        var (paths, _) = CreateSavedScreenshotWorkflow(temp.Path, "Twice Flow", steps: 1);
        var beforeLog = LoadSavedActivityLog(paths.ActivityLogFilePath);
        var initialMarkers = beforeLog.Events.Count(entry => entry.Action == "sessionStarted");

        var (first, _, firstTime) = CreateSession();
        firstTime.Advance(TimeSpan.FromMinutes(1));
        (await first.ResumeAsync(temp.Path, "Twice Flow")).Success.Should().BeTrue();
        first.Stop();

        var (second, _, secondTime) = CreateSession();
        secondTime.Advance(TimeSpan.FromMinutes(2));
        (await second.ResumeAsync(temp.Path, "Twice Flow")).Success.Should().BeTrue();

        var afterSecond = LoadSavedActivityLog(paths.ActivityLogFilePath);
        var markers = afterSecond.Events.Where(entry => entry.Action == "sessionStarted").ToList();
        markers.Should().HaveCount(initialMarkers + 2);
        markers[^2].TimestampUtc.Should().Be(firstTime.UtcNow);
        markers[^1].TimestampUtc.Should().Be(secondTime.UtcNow);
        markers[^1].Sequence.Should().BeGreaterThan(markers[^2].Sequence);
        afterSecond.Events.Select(entry => entry.Sequence).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Resume_ShouldKeepHashesAndMetadata_ForCompletedAndIncompleteRuns_AcrossMultipleResumes()
    {
        foreach (var completion in new[]
        {
            Enum_WorkflowScreenshotWorkflowCompletion.Completed,
            Enum_WorkflowScreenshotWorkflowCompletion.Incomplete,
        })
        {
            using var temp = new TempDirectory();
            var name = $"{completion} Flow";
            var (paths, _) = CreateSavedScreenshotWorkflow(
                temp.Path,
                name,
                steps: 2,
                completion: completion);
            var manifestFile = $"{name}.json";
            var activityFile = $"{name}.activity.json";
            var metadataBefore = LoadSavedManifest(paths.ManifestFilePath);
            var filesBefore = HashInventoryWithout(paths.WorkflowDirectory, manifestFile, activityFile);

            for (var round = 1; round <= 2; round++)
            {
                var (session, _, time) = CreateSession();
                time.Advance(TimeSpan.FromMinutes(round));
                var result = await session.ResumeAsync(temp.Path, name);
                result.Success.Should().BeTrue(result.Error);

                var manifest = LoadSavedManifest(paths.ManifestFilePath);
                manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
                manifest.EndedAtUtc.Should().BeNull();
                manifest.WorkflowCompletedAtUtc.Should().BeNull();
                manifest.StartedAtUtc.Should().Be(metadataBefore.StartedAtUtc);
                manifest.WorkflowName.Should().Be(metadataBefore.WorkflowName);
                manifest.AppName.Should().Be(metadataBefore.AppName);
                manifest.Steps.Take(metadataBefore.Steps.Count)
                    .Should().BeEquivalentTo(metadataBefore.Steps, options => options.WithStrictOrdering());
                var afterResume = HashInventoryWithout(paths.WorkflowDirectory, manifestFile, activityFile);
                foreach (var pair in filesBefore)
                {
                    afterResume.Should().Contain(pair, "every pre-existing file keeps its hash");
                }

                time.Advance(TimeSpan.FromSeconds(5));
                var capture = session.SaveCapture(
                    TestImages.CreatePng(20, 10, SkiaSharp.SKColors.White),
                    Enum_WorkflowScreenshotCaptureTrigger.Manual,
                    $"Round {round}",
                    "Test Window");
                capture.Should().NotBeNull();
                capture!.Step.StepNumber.Should().Be(2 + round);
                session.Stop();
            }
        }
    }

    [Fact]
    public async Task Resume_ShouldKeepTheRunIntact_WhenAWriteIsInterrupted_AndSucceedOnRetry()
    {
        using (var temp = new TempDirectory())
        {
            var (paths, _) = CreateSavedScreenshotWorkflow(
                temp.Path,
                "Interrupted Activity Flow",
                steps: 2,
                completion: Enum_WorkflowScreenshotWorkflowCompletion.Completed);
            var manifestBytes = File.ReadAllBytes(paths.ManifestFilePath);
            var activityBytes = File.ReadAllBytes(paths.ActivityLogFilePath);
            var before = HashInventory(paths.WorkflowDirectory);
            var (session, _, _) = CreateSession();
            session.WriteFaultInjector = (path, _) =>
            {
                if (string.Equals(path, paths.ActivityLogFilePath, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException("Injected activity log write failure.");
                }
            };

            var interrupted = await session.ResumeAsync(temp.Path, "Interrupted Activity Flow");

            interrupted.Success.Should().BeFalse();
            interrupted.ErrorCode.Should().Be("ResumeFailed");
            session.IsActive.Should().BeFalse();
            File.ReadAllBytes(paths.ManifestFilePath).Should().Equal(manifestBytes);
            File.ReadAllBytes(paths.ActivityLogFilePath).Should().Equal(activityBytes);
            Directory.EnumerateFiles(paths.WorkflowDirectory, "*", SearchOption.AllDirectories)
                .Should().NotContain(file => file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
            HashInventory(paths.WorkflowDirectory).Should().Equal(before);

            session.WriteFaultInjector = null;
            var retried = await session.ResumeAsync(temp.Path, "Interrupted Activity Flow");

            retried.Success.Should().BeTrue(retried.Error);
            var manifest = LoadSavedManifest(paths.ManifestFilePath);
            manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
            manifest.EndedAtUtc.Should().BeNull();
            manifest.WorkflowCompletedAtUtc.Should().BeNull();
            manifest.Steps.Should().HaveCount(2);
        }

        using (var temp = new TempDirectory())
        {
            var (paths, _) = CreateSavedScreenshotWorkflow(
                temp.Path,
                "Interrupted Manifest Flow",
                steps: 1,
                completion: Enum_WorkflowScreenshotWorkflowCompletion.Completed);
            var manifestBytes = File.ReadAllBytes(paths.ManifestFilePath);
            var activityBytes = File.ReadAllBytes(paths.ActivityLogFilePath);
            var before = HashInventory(paths.WorkflowDirectory);
            var session = new Service_WorkflowScreenshotSession(
                new Service_WorkflowScreenshotWorkspace(),
                new FailingManifestStore { FailNextSaves = 1 },
                new TestTimeProvider());

            var interrupted = await session.ResumeAsync(temp.Path, "Interrupted Manifest Flow");

            interrupted.Success.Should().BeFalse();
            interrupted.ErrorCode.Should().Be("ResumeFailed");
            session.IsActive.Should().BeFalse();
            File.ReadAllBytes(paths.ManifestFilePath).Should().Equal(manifestBytes);
            File.ReadAllBytes(paths.ActivityLogFilePath).Should().Equal(activityBytes);
            Directory.EnumerateFiles(paths.WorkflowDirectory, "*", SearchOption.AllDirectories)
                .Should().NotContain(file => file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
            HashInventory(paths.WorkflowDirectory).Should().Equal(before);

            var retried = await session.ResumeAsync(temp.Path, "Interrupted Manifest Flow");

            retried.Success.Should().BeTrue(retried.Error);
            LoadSavedManifest(paths.ManifestFilePath).Completion
                .Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        }
    }

    private static Dictionary<string, string> HashInventory(string directory)
    {
        var inventory = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
            inventory[relative] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
        }

        return inventory;
    }

    private sealed class FailingManifestStore : IService_WorkflowScreenshotManifestStore
    {
        private readonly Service_WorkflowScreenshotManifestStore _inner = new();

        public int FailNextSaves { get; set; }

        public void Save(string filePath, Model_WorkflowScreenshotManifest manifest)
        {
            if (FailNextSaves > 0)
            {
                FailNextSaves--;
                throw new IOException("Injected manifest write failure.");
            }

            _inner.Save(filePath, manifest);
        }
    }
}
