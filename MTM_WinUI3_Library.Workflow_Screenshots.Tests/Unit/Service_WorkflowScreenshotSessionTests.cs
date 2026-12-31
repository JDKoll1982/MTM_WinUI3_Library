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
