using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotVideoSessionTests
{
    private const string WorkflowName = "Print Rack Label";

    [Fact]
    public async Task Session_ShouldFollowTheSixStates_WithEncoderInitializedOnceAndFramesOnlyWhileRecording()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        var clock = new FakeVideoClock();
        var session = new Service_WorkflowScreenshotVideoSession(fake, clock);

        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);

        var arm = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        arm.Success.Should().BeTrue();
        arm.Paths!.VideoFilePath.Should().Be(Path.Combine(arm.Paths.WorkflowDirectory, $"{WorkflowName}.mp4"));
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Armed);
        session.Generation.Should().BeGreaterThan(0);

        var captureNow = await session.CaptureNowAsync();
        captureNow.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.WaitingForHostAction);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction);
        fake.InitializeRequests.Should().BeEmpty("the encoder waits for the first eligible host action");

        var started = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(arm.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        started.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.RecordingStarted);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Recording);
        fake.InitializeRequests.Should().ContainSingle();
        fake.InitializeRequests[0].OutputPath.Should().Be(arm.Paths.VideoFilePath);
        fake.InitializeRequests[0].FrameRate.Should().Be(30);

        clock.Advance(TimeSpan.FromMilliseconds(500));
        (await session.AppendFrameAsync([1, 2, 3])).Should().BeTrue();
        clock.Advance(TimeSpan.FromMilliseconds(500));

        var paused = await session.PauseAsync();
        paused.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Paused);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Paused);
        clock.Advance(TimeSpan.FromSeconds(10));
        (await session.AppendFrameAsync([4])).Should().BeFalse("frames are not forwarded while paused");
        fake.Frames.Should().HaveCount(1);

        var resumed = await session.ResumeAsync();
        resumed.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Resumed);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Recording);
        clock.Advance(TimeSpan.FromMilliseconds(250));
        (await session.AppendFrameAsync([5])).Should().BeTrue();
        clock.Advance(TimeSpan.FromMilliseconds(250));

        var stopped = await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        stopped.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Finalized);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        fake.CompleteCalls.Should().Be(1);
        fake.Frames.Should().HaveCount(2);

        var finalized = session.LastFinalizeResult!;
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        finalized.HasVideoFile.Should().BeTrue();
        finalized.DurationMs.Should().Be(1500, "the paused ten seconds are excluded from the active recording time");
        finalized.FrameCount.Should().Be(2);
    }

    [Fact]
    public async Task Stop_ShouldFinalizeOnce_WhenStopRunsConcurrentlyWithWorkflowCompletion()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        var session = new Service_WorkflowScreenshotVideoSession(fake, new FakeVideoClock());
        var arm = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        await session.CaptureNowAsync();
        await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(arm.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        await session.AppendFrameAsync([1, 2, 3]);

        var stop = session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var completion = session.CompleteWorkflowAsync();
        await Task.WhenAll(stop, completion);

        var results = new[] { await stop, await completion };
        results.Count(result => result.Accepted).Should().Be(1);
        results.Count(result => result.Transition == Enum_WorkflowScreenshotVideoTransition.Finalized).Should().Be(1);
        results.Count(result => result.Transition == Enum_WorkflowScreenshotVideoTransition.Rejected).Should().Be(1);
        fake.CompleteCalls.Should().Be(1);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
    }

    [Fact]
    public async Task Arm_ShouldRejectAnEmptyOrInvalidName_WithoutCreatingAnything()
    {
        using var temp = new TempDirectory();
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), new FakeVideoClock());

        (await session.ArmAsync(temp.Path, "   ")).Success.Should().BeFalse();
        (await session.ArmAsync(temp.Path, "bad:name")).Success.Should().BeFalse();

        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        Directory.GetFileSystemEntries(temp.Path).Should().BeEmpty("nothing is created on disk for a rejected name");
    }

    [Fact]
    public async Task Arm_ShouldRejectAnExistingTake_AndReplaceItWithStartOver()
    {
        using var temp = new TempDirectory();
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), new FakeVideoClock());
        var first = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        first.Success.Should().BeTrue();
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var marker = Path.Combine(first.Paths!.WorkflowDirectory, "marker.txt");
        await File.WriteAllTextAsync(marker, "old take");

        var refused = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        refused.Success.Should().BeFalse();
        refused.Error.Should().Contain("already exists");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        File.Exists(marker).Should().BeTrue();

        var replaced = await session.ArmAsync(
            temp.Path,
            WorkflowName,
            "Training host",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                WorkflowName,
                first.Paths!.WorkflowDirectory,
                Confirmed: true));
        replaced.Success.Should().BeTrue();
        replaced.Generation.Should().BeGreaterThan(first.Generation);
        File.Exists(marker).Should().BeFalse("Start Over replaces the existing take folder");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Armed);
    }

    [Fact]
    public async Task Arm_ShouldRequireConfirmedStartOverRequest_AndRefuseMismatchOrLiveSession()
    {
        using var temp = new TempDirectory();
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), new FakeVideoClock());
        var first = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var marker = Path.Combine(first.Paths!.WorkflowDirectory, "marker.txt");
        await File.WriteAllTextAsync(marker, "old take");

        var missing = await session.ArmAsync(temp.Path, WorkflowName, "Training host", startOver: true);
        var unconfirmed = await session.ArmAsync(
            temp.Path,
            WorkflowName,
            "Training host",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                WorkflowName,
                first.Paths.WorkflowDirectory));
        var wrongPath = await session.ArmAsync(
            temp.Path,
            WorkflowName,
            "Training host",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                WorkflowName,
                Path.Combine(temp.Path, "other"),
                Confirmed: true));
        var wrongAction = await session.ArmAsync(
            temp.Path,
            WorkflowName,
            "Training host",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
                WorkflowName,
                first.Paths.WorkflowDirectory,
                Confirmed: true));
        var liveSession = await session.ArmAsync(
            temp.Path,
            WorkflowName,
            "Training host",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                WorkflowName,
                first.Paths.WorkflowDirectory,
                Confirmed: true),
            isSessionActive: () => true);

        missing.ErrorCode.Should().Be("ConfirmationRequired");
        unconfirmed.ErrorCode.Should().Be("ConfirmationRequired");
        wrongPath.ErrorCode.Should().Be("ConfirmationMismatch");
        wrongAction.ErrorCode.Should().Be("ConfirmationMismatch");
        liveSession.ErrorCode.Should().Be("SessionActive");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        File.Exists(marker).Should().BeTrue();
        Directory.Exists(Path.Combine(temp.Path, "docs", "Tutorial Screenshots", ".mtm-staging")).Should().BeFalse();
    }

    [Fact]
    public async Task Arm_StartOver_ShouldStageThePreviousTake_AndCommitAfterManifestWrite()
    {
        using var temp = new TempDirectory();
        var clock = new FakeVideoClock();
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion(clock);
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), clock, deletion);
        var first = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var marker = Path.Combine(first.Paths!.WorkflowDirectory, "marker.txt");
        await File.WriteAllTextAsync(marker, "old take");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var sibling = Path.Combine(outputRoot, "Sibling Take");
        Directory.CreateDirectory(sibling);
        await File.WriteAllTextAsync(Path.Combine(sibling, "sibling.txt"), "untouched sibling");
        var unowned = Path.Combine(outputRoot, "Unowned Notes");
        Directory.CreateDirectory(unowned);
        await File.WriteAllTextAsync(Path.Combine(unowned, "notes.txt"), "untouched notes");
        var siblingBytes = await File.ReadAllBytesAsync(Path.Combine(sibling, "sibling.txt"));
        var unownedBytes = await File.ReadAllBytesAsync(Path.Combine(unowned, "notes.txt"));
        var observations = new List<string>();
        deletion.BoundaryHook = name =>
        {
            observations.Add(name);
            if (name == "after-stage")
            {
                Directory.Exists(first.Paths.WorkflowDirectory).Should().BeFalse("the previous take is held before a new folder exists");
                File.Exists(first.Paths.ManifestFilePath).Should().BeFalse("the previous take is held before a new manifest exists");
            }

            if (name == "before-remove-held")
            {
                var manifest = new Service_WorkflowScreenshotManifestStore().Load(first.Paths.ManifestFilePath)!;
                manifest.WorkflowName.Should().Be(WorkflowName);
                manifest.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Video);
            }
        };

        var replaced = await session.ArmAsync(
            temp.Path,
            WorkflowName,
            "Training host",
            startOver: true,
            confirmation: new Model_WorkflowScreenshotDestructiveRequest(
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                WorkflowName,
                first.Paths.WorkflowDirectory,
                Confirmed: true));

        replaced.Success.Should().BeTrue();
        observations.Should().ContainInOrder("after-stage", "before-commit", "before-remove-held", "after-cleanup");
        File.Exists(marker).Should().BeFalse();
        (await File.ReadAllBytesAsync(Path.Combine(sibling, "sibling.txt"))).Should().Equal(siblingBytes);
        (await File.ReadAllBytesAsync(Path.Combine(unowned, "notes.txt"))).Should().Equal(unownedBytes);
        Directory.EnumerateDirectories(outputRoot).Select(Path.GetFileName)
            .Should().BeEquivalentTo([WorkflowName, "Sibling Take", "Unowned Notes"]);
        Directory.EnumerateFiles(outputRoot).Should().BeEmpty();
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Armed);
    }

    [Fact]
    public async Task Arm_StartOver_ShouldRefuseWhileTheOutputRootLockIsHeld_AndRestoreWhenTheCommitCannotBeRecorded()
    {
        using var temp = new TempDirectory();
        var clock = new FakeVideoClock();
        var deletion = new Service_WorkflowScreenshotWorkflowDeletion(clock);
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), clock, deletion);
        var first = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var marker = Path.Combine(first.Paths!.WorkflowDirectory, "marker.txt");
        await File.WriteAllTextAsync(marker, "old take");
        var outputRoot = Path.Combine(temp.Path, "docs", "Tutorial Screenshots");
        var request = new Model_WorkflowScreenshotDestructiveRequest(
            Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
            WorkflowName,
            first.Paths.WorkflowDirectory,
            Confirmed: true);

        var lockFilePath = Service_WorkflowScreenshotOutputLock.GetLockFilePath(temp.Path, null);
        Directory.CreateDirectory(Path.GetDirectoryName(lockFilePath)!);
        using (new FileStream(lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var busy = await session.ArmAsync(
                temp.Path, WorkflowName, "Training host", startOver: true, confirmation: request);

            busy.Success.Should().BeFalse();
            busy.ErrorCode.Should().Be("Busy");
        }

        File.Exists(marker).Should().BeTrue("a busy lock changes nothing");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);

        deletion.BoundaryHook = name =>
        {
            if (name == "before-commit")
            {
                throw new IOException("Injected commit failure.");
            }
        };
        var failed = await session.ArmAsync(
            temp.Path, WorkflowName, "Training host", startOver: true, confirmation: request);

        failed.Success.Should().BeFalse();
        failed.ErrorCode.Should().Be("DeleteFailed");
        File.Exists(marker).Should().BeTrue("the previous take is restored when the commit cannot be recorded");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        Directory.EnumerateFileSystemEntries(outputRoot).Select(Path.GetFileName).Should().Equal(WorkflowName);
    }

    [Fact]
    public async Task CaptureNow_ShouldEnterWaitingOnce_AndRejectRepeatedPresses()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        var session = new Service_WorkflowScreenshotVideoSession(fake, new FakeVideoClock());
        await session.ArmAsync(temp.Path, WorkflowName, "Training host");

        var first = await session.CaptureNowAsync();
        first.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.WaitingForHostAction);
        var second = await session.CaptureNowAsync();
        second.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Rejected);
        second.Accepted.Should().BeFalse();
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction);
        fake.InitializeRequests.Should().BeEmpty("the repeated press never re-arms or starts the encoder");
    }

    [Fact]
    public async Task NotifyHostAction_ShouldAcceptOnlyTheFirstLaterEligibleActionForTheCurrentGeneration()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        var session = new Service_WorkflowScreenshotVideoSession(fake, new FakeVideoClock());
        var first = await session.ArmAsync(temp.Path, WorkflowName, "Training host");

        var beforeCaptureNow = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        beforeCaptureNow.Accepted.Should().BeFalse("a host action before Capture Now is not a start");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Armed);
        fake.InitializeRequests.Should().BeEmpty();

        await session.CaptureNowAsync();

        var toolbar = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.ToolbarButton));
        toolbar.Accepted.Should().BeFalse("the initiating toolbar event is not eligible");
        var internalWindow = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.InternalWindow));
        internalWindow.Accepted.Should().BeFalse("library-owned internal windows are not eligible");
        var stale = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation - 1, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        stale.Accepted.Should().BeFalse("a delayed prior generation is not eligible");
        fake.InitializeRequests.Should().BeEmpty();
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction);

        var eligible = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        eligible.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.RecordingStarted);
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Recording);

        var whileRecording = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        whileRecording.Accepted.Should().BeFalse("further host actions do not restart recording");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Recording);
        await session.PauseAsync();
        var whilePaused = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        whilePaused.Accepted.Should().BeFalse();
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Paused);
        fake.InitializeRequests.Should().ContainSingle();

        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var second = await session.ArmAsync(temp.Path, WorkflowName + " Two", "Training host");
        second.Success.Should().BeTrue();
        await session.CaptureNowAsync();
        var staleAfterRearm = await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(first.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        staleAfterRearm.Accepted.Should().BeFalse("an earlier generation never starts the new take");
        session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction);
    }

    [Fact]
    public async Task Finalize_ShouldWriteOneMp4AtTheWorkflowRoot_WithNoRawOrAnnotatedFolders_AndEmptySteps()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        var clock = new FakeVideoClock();
        var session = new Service_WorkflowScreenshotVideoSession(fake, clock);
        var arm = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        await session.CaptureNowAsync();
        var recordingStartUtc = clock.UtcNow;
        await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(arm.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
        clock.Advance(TimeSpan.FromMilliseconds(400));
        await session.AppendFrameAsync([1, 2, 3]);
        clock.Advance(TimeSpan.FromMilliseconds(600));
        var endedUtc = clock.UtcNow;
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        var directory = arm.Paths!.WorkflowDirectory;
        Directory.Exists(Path.Combine(directory, "raw")).Should().BeFalse("video takes have no raw folder");
        Directory.Exists(Path.Combine(directory, "annotated")).Should().BeFalse("video takes have no annotated folder");
        Directory.GetFiles(directory).Select(Path.GetFileName).Should().BeEquivalentTo(
            new[] { $"{WorkflowName}.mp4", $"{WorkflowName}.json" });

        var manifest = new Service_WorkflowScreenshotManifestStore().Load(arm.Paths.ManifestFilePath);
        manifest.Should().NotBeNull();
        manifest!.CaptureMode.Should().Be(Enum_WorkflowScreenshotCaptureMode.Video);
        manifest.Steps.Should().BeEmpty();
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Completed);
        manifest.Video.Should().NotBeNull();
        manifest.Video!.FileName.Should().Be($"{WorkflowName}.mp4");
        manifest.Video.StartedAtUtc.Should().Be(recordingStartUtc);
        manifest.Video.EndedAtUtc.Should().Be(endedUtc);
        manifest.Video.Width.Should().Be(1920);
        manifest.Video.Height.Should().Be(1080);
        manifest.Video.FrameRate.Should().Be(30);
        manifest.Video.DurationMs.Should().Be(1000);
    }

    [Fact]
    public async Task SuggestedTakeName_ShouldReturnTheNextFreeTakeName_ForStartNewTake()
    {
        using var temp = new TempDirectory();
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), new FakeVideoClock());
        var first = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        first.Success.Should().BeTrue();
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        var suggestion = session.GetSuggestedTakeName(temp.Path, WorkflowName);
        suggestion.Should().Be($"{WorkflowName} - Take 2");

        var second = await session.ArmAsync(temp.Path, suggestion, "Training host");
        second.Success.Should().BeTrue();
        second.WorkflowName.Should().Be(suggestion);
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        session.GetSuggestedTakeName(temp.Path, WorkflowName).Should().Be($"{WorkflowName} - Take 3");
    }

    [Fact]
    public async Task Resume_ShouldStayRefusedForAFinalizedVideo_WithVideoResumeUnsupported()
    {
        using var temp = new TempDirectory();
        var session = new Service_WorkflowScreenshotVideoSession(FakeVideoEncoder.Succeeding(1280, 720), new FakeVideoClock());
        var arm = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        var commands = new Service_WorkflowScreenshotWorkflowCommands();
        var result = await commands.ValidateResumeAsync(temp.Path, null, arm.WorkflowName!, () => false);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("VideoResumeUnsupported");
    }

    [Fact]
    public async Task Stop_ShouldLeaveNoFileAndNoMetadata_WhenStoppedBeforeTheFirstFrame()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);

        var stopped = await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        stopped.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Finalized);
        scenario.Session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        fake.InitializeRequests.Should().BeEmpty("no eligible host action ever arrived");
        fake.CompleteCalls.Should().Be(0, "an empty take is never completed into a file");
        fake.AbortCalls.Should().Be(1);

        var finalized = scenario.Session.LastFinalizeResult!;
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        finalized.HasVideoFile.Should().BeFalse();
        finalized.Error.Should().Be(Service_WorkflowScreenshotVideoSession.EmptyTakeError);
        finalized.DurationMs.Should().Be(0, "no phantom duration is invented");
        finalized.FrameCount.Should().Be(0);
        finalized.VideoFileName.Should().BeNull();

        var directory = scenario.Paths.WorkflowDirectory;
        Directory.GetFiles(directory).Select(Path.GetFileName).Should().BeEquivalentTo(new[] { $"{WorkflowName}.json" });
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(scenario.Paths.ManifestFilePath);
        manifest!.Video.Should().BeNull("no video metadata is written for an empty take");
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
    }

    [Fact]
    public async Task Stop_ShouldLeaveNoFile_WhenRecordingStartedButNoFrameArrived()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();

        await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        fake.CompleteCalls.Should().Be(0);
        fake.AbortCalls.Should().Be(1);
        var finalized = scenario.Session.LastFinalizeResult!;
        finalized.HasVideoFile.Should().BeFalse();
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        finalized.Error.Should().Be(Service_WorkflowScreenshotVideoSession.EmptyTakeError);
        File.Exists(scenario.Paths.VideoFilePath).Should().BeFalse();
    }

    [Fact]
    public async Task Stop_ShouldReportIncompleteAndKeepNoFile_WhenTheEncoderFailsToComplete()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();
        await scenario.Session.AppendFrameAsync([1, 2, 3]);
        fake.CompleteResult = new Model_WorkflowScreenshotVideoEncodeResult(false, 0, 0, 30, 0, "encoder lost");

        await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        var finalized = scenario.Session.LastFinalizeResult!;
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        finalized.HasVideoFile.Should().BeFalse();
        finalized.Error.Should().Contain("encoder lost");
        fake.AbortCalls.Should().Be(1);
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(scenario.Paths.ManifestFilePath);
        manifest!.Video.Should().BeNull();
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
    }

    [Fact]
    public async Task Stop_ShouldWriteMetadataButStayIncomplete_WhenEncoderFailedButStillCompletedTheFile()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();
        await scenario.Session.AppendFrameAsync([1, 2, 3]);

        await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.EncoderFailed, "encoder hiccup");

        var finalized = scenario.Session.LastFinalizeResult!;
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        finalized.HasVideoFile.Should().BeTrue("the frames captured so far were finalized");
        finalized.Error.Should().Be("encoder hiccup");
        var manifest = new Service_WorkflowScreenshotManifestStore().Load(scenario.Paths.ManifestFilePath);
        manifest!.Video.Should().NotBeNull();
        manifest.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
    }

    [Fact]
    public async Task Stop_ShouldFinalizeIncomplete_WhenTheRecordedWindowIsLost()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();
        await scenario.Session.AppendFrameAsync([1, 2, 3]);

        await scenario.Session.StopAsync(
            Enum_WorkflowScreenshotVideoStopReason.RecordedWindowLost,
            "The recorded window closed.");

        var finalized = scenario.Session.LastFinalizeResult!;
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        finalized.Error.Should().Be("The recorded window closed.");
        finalized.HasVideoFile.Should().BeTrue();
    }

    [Fact]
    public async Task Stop_ShouldChangeNothing_WhenCalledRepeatedlyAfterFinalization()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();
        await scenario.Session.AppendFrameAsync([1, 2, 3]);
        await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);
        var firstResult = scenario.Session.LastFinalizeResult;
        var filesAfterFirst = Directory.GetFiles(scenario.Paths.WorkflowDirectory).Select(Path.GetFileName).ToArray();

        var again = await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        again.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Rejected);
        again.Accepted.Should().BeFalse();
        scenario.Session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        scenario.Session.LastFinalizeResult.Should().BeSameAs(firstResult);
        fake.CompleteCalls.Should().Be(1, "a second stop never finalizes the encoder twice");
        Directory.GetFiles(scenario.Paths.WorkflowDirectory).Select(Path.GetFileName)
            .Should().BeEquivalentTo(filesAfterFirst);
    }

    [Fact]
    public async Task Append_ShouldFinalizeIncomplete_WhenTheEncoderThrowsWhileRecording()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();
        (await scenario.Session.AppendFrameAsync([1, 2, 3])).Should().BeTrue();
        fake.AppendException = new InvalidOperationException("disk full");

        (await scenario.Session.AppendFrameAsync([4, 5, 6])).Should().BeFalse();

        scenario.Session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        var finalized = scenario.Session.LastFinalizeResult!;
        finalized.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        finalized.Error.Should().Contain("disk full");
        fake.CompleteCalls.Should().Be(1, "the frame already captured is finalized");
    }

    [Fact]
    public async Task PauseAndResume_ShouldNeverDuplicateWork_WhenPressedRepeatedly()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        var clock = new FakeVideoClock();
        var session = new Service_WorkflowScreenshotVideoSession(fake, clock);
        var arm = await session.ArmAsync(temp.Path, WorkflowName, "Training host");
        (await session.PauseAsync()).Accepted.Should().BeFalse("pause applies only while recording");
        (await session.ResumeAsync()).Accepted.Should().BeFalse("resume applies only while paused");
        await session.CaptureNowAsync();
        await session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(arm.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));

        clock.Advance(TimeSpan.FromMilliseconds(300));
        (await session.PauseAsync()).Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Paused);
        (await session.PauseAsync()).Accepted.Should().BeFalse("a repeated pause is rejected");
        clock.Advance(TimeSpan.FromSeconds(5));
        (await session.ResumeAsync()).Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Resumed);
        (await session.ResumeAsync()).Accepted.Should().BeFalse("a repeated resume is rejected");
        await session.PauseAsync();
        await session.ResumeAsync();
        clock.Advance(TimeSpan.FromMilliseconds(200));

        await session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        session.LastFinalizeResult!.DurationMs.Should().Be(500, "only the 300 ms and 200 ms active intervals count");
    }

    [Fact]
    public async Task Stop_ShouldReturnToIdleIncomplete_WhenFinalizingIsCancelledOrThrows()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1920, 1080);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        await scenario.StartRecordingAsync();
        await scenario.Session.AppendFrameAsync([1, 2, 3]);
        fake.CompleteException = new OperationCanceledException("finalization cancelled");

        var stopped = await scenario.Session.StopAsync(Enum_WorkflowScreenshotVideoStopReason.ManualStop);

        stopped.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Finalized);
        scenario.Session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        scenario.Session.LastFinalizeResult.Should().NotBeNull();
        scenario.Session.LastFinalizeResult!.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        scenario.Session.LastFinalizeResult.Error.Should().Contain("finalization cancelled");
        (await scenario.Session.ArmAsync(temp.Path, WorkflowName + " Again", "Training host")).Success
            .Should().BeTrue("the session must not stay stuck in Finalizing");
    }

    [Fact]
    public async Task NotifyHostAction_ShouldFinalizeIncomplete_WhenTheEncoderCannotStart()
    {
        using var temp = new TempDirectory();
        var fake = FakeVideoEncoder.Succeeding(1280, 720);
        await using var scenario = await VideoScenario.StartAsync(temp.Path, fake);
        fake.InitializeException = new InvalidOperationException("encoder missing");

        var result = await scenario.Session.NotifyHostActionAsync(
            new Model_WorkflowScreenshotHostAction(scenario.Session.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));

        result.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.Finalized);
        scenario.Session.State.Should().Be(Enum_WorkflowScreenshotVideoSessionState.Idle);
        scenario.Session.LastFinalizeResult!.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        scenario.Session.LastFinalizeResult.Error.Should().Contain("encoder missing");
        fake.AbortCalls.Should().Be(1);
        File.Exists(scenario.Paths.VideoFilePath).Should().BeFalse();
    }

    private sealed class VideoScenario : IAsyncDisposable
    {
        private VideoScenario(Service_WorkflowScreenshotVideoSession session, Model_WorkflowScreenshotWorkflowPaths paths)
        {
            Session = session;
            Paths = paths;
        }

        public Service_WorkflowScreenshotVideoSession Session { get; }

        public Model_WorkflowScreenshotWorkflowPaths Paths { get; }

        public static async Task<VideoScenario> StartAsync(string repoRoot, FakeVideoEncoder fake)
        {
            var session = new Service_WorkflowScreenshotVideoSession(fake, new FakeVideoClock());
            var arm = await session.ArmAsync(repoRoot, WorkflowName, "Training host");
            arm.Success.Should().BeTrue();
            await session.CaptureNowAsync();
            return new VideoScenario(session, arm.Paths!);
        }

        public async Task StartRecordingAsync()
        {
            var started = await Session.NotifyHostActionAsync(
                new Model_WorkflowScreenshotHostAction(Session.Generation, Enum_WorkflowScreenshotHostActionKind.HostUiAutomation));
            started.Transition.Should().Be(Enum_WorkflowScreenshotVideoTransition.RecordingStarted);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    internal sealed class FakeVideoEncoder : IService_WorkflowScreenshotVideoEncoder
    {
        private FakeVideoEncoder(Model_WorkflowScreenshotVideoEncodeResult completeResult)
        {
            CompleteResult = completeResult;
        }

        public Model_WorkflowScreenshotVideoEncodeResult CompleteResult { get; set; }

        public List<Model_WorkflowScreenshotVideoEncoderRequest> InitializeRequests { get; } = [];

        public List<byte[]> Frames { get; } = [];

        public int CompleteCalls { get; private set; }

        public int AbortCalls { get; private set; }

        public Exception? CompleteException { get; set; }

        public Exception? AppendException { get; set; }

        public Exception? InitializeException { get; set; }

        public static FakeVideoEncoder Succeeding(int width, int height) =>
            new(new Model_WorkflowScreenshotVideoEncodeResult(true, width, height, 30, 0, null));

        public string? OutputPath { get; private set; }

        public ValueTask InitializeAsync(
            Model_WorkflowScreenshotVideoEncoderRequest request,
            CancellationToken cancellationToken = default)
        {
            if (InitializeException is not null)
            {
                throw InitializeException;
            }

            OutputPath = request.OutputPath;
            InitializeRequests.Add(request);
            return ValueTask.CompletedTask;
        }

        public ValueTask AppendFrameAsync(byte[] framePng, CancellationToken cancellationToken = default)
        {
            if (AppendException is not null)
            {
                throw AppendException;
            }

            Frames.Add(framePng);
            return ValueTask.CompletedTask;
        }

        public ValueTask<Model_WorkflowScreenshotVideoEncodeResult> CompleteAsync(
            CancellationToken cancellationToken = default)
        {
            CompleteCalls++;
            if (CompleteException is not null)
            {
                throw CompleteException;
            }

            if (CompleteResult.Succeeded && OutputPath is not null)
            {
                File.WriteAllBytes(OutputPath, [0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70]);
            }

            return ValueTask.FromResult(CompleteResult);
        }

        public ValueTask AbortAsync()
        {
            AbortCalls++;
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class FakeVideoClock : TimeProvider
    {
        public const long Frequency = 10_000_000;

        private long _timestamp;

        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency => Frequency;

        public override long GetTimestamp() => _timestamp;

        public override DateTimeOffset GetUtcNow() => UtcNow;

        public void Advance(TimeSpan delta)
        {
            _timestamp += (long)Math.Round(delta.TotalSeconds * Frequency);
            UtcNow = UtcNow.Add(delta);
        }
    }
}
