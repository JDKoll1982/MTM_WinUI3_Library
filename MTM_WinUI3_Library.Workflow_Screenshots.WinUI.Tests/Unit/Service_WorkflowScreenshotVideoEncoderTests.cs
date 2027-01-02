using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Xml.Linq;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Infrastructure;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

public sealed class Service_WorkflowScreenshotVideoEncoderTests
{
    private static readonly string[] MediaPackageMarkers =
    [
        "ffmpeg",
        "libvlc",
        "videolan",
        "opencv",
        "naudio",
        "gstreamer",
        "mediafoundation",
        "sharpdx",
        "vortice",
        "mediatoolkit",
        "windows.media",
    ];

    [Fact]
    public void TheRegistration_ShouldResolveTheVideoEncoder_AndReturnADifferentInstancePerResolution()
    {
        var services = new RecordingServiceCollection();
        services.AddWorkflowScreenshots();

        var descriptor = services.Should()
            .ContainSingle(service => service.ServiceType == typeof(IService_WorkflowScreenshotVideoEncoder))
            .Subject;
        descriptor.Lifetime.Should().Be(ServiceLifetime.Transient);
        descriptor.ImplementationFactory.Should().NotBeNull();

        var provider = new MinimalServiceProvider(services);
        var first = descriptor.ImplementationFactory!(provider);
        var second = descriptor.ImplementationFactory!(provider);

        first.Should().BeOfType<Service_WorkflowScreenshotVideoEncoder>();
        first.Should().BeAssignableTo<IService_WorkflowScreenshotVideoEncoder>();
        second.Should().BeOfType<Service_WorkflowScreenshotVideoEncoder>();
        second.Should().NotBeSameAs(first);
    }

    [Fact]
    public async Task AStartedTake_ShouldOpenTheSinkOnAStagedPartialFileInTheTakeFolder_AndLeaveTheOutputPathEmpty()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));

        SpinWait.SpinUntil(() => factory.Created.Count > 0 && factory.Created[0].Opens.Count > 0, TimeSpan.FromSeconds(10))
            .Should().BeTrue("the first frame opens the sink on the take's worker");
        var sink = factory.Created.Should().ContainSingle().Subject;

        var opened = sink.Opens[0];
        Path.GetDirectoryName(opened.StagedPath).Should().Be(take.TakeDirectory);
        Path.GetFileName(opened.StagedPath).Should().MatchRegex($"^{System.Text.RegularExpressions.Regex.Escape(TakeFolder.WorkflowName)}\\.[0-9a-f]{{32}}\\.partial$");
        opened.Width.Should().Be(64);
        opened.Height.Should().Be(48);
        opened.FrameRate.Should().Be(30);
        File.Exists(take.OutputPath).Should().BeFalse("the staged file stays private until a successful finalize");

        await encoder.AbortAsync();
    }

    [Fact]
    public async Task CompletingATake_ShouldMoveTheStagedFileOntoTheOutputPath_AndLeaveNoStagedFileBesideIt()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));

        SpinWait.SpinUntil(() => factory.Created.Count > 0 && factory.Created[0].Opens.Count > 0, TimeSpan.FromSeconds(10))
            .Should().BeTrue();
        var sink = factory.Created.Should().ContainSingle().Subject;

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        result.Error.Should().BeNull();
        result.Width.Should().Be(64);
        result.Height.Should().Be(48);
        result.FrameRate.Should().Be(30);
        File.Exists(take.OutputPath).Should().BeTrue();
        Directory.GetFiles(take.TakeDirectory, "*.partial").Should().BeEmpty();
        sink.FinalizeCount.Should().Be(1);
        sink.DisposeCount.Should().Be(1);
    }

    [Fact]
    public void TheCoreAssembly_ShouldUseNoComOrMediaFoundationInterop_AndNoProjectShouldReferenceAMediaPackage()
    {
        var coreAssembly = typeof(IService_WorkflowScreenshotVideoEncoder).Assembly;

        foreach (var type in coreAssembly.GetTypes())
        {
            type.GetCustomAttribute<ComImportAttribute>().Should().BeNull($"{type.FullName} must not be a COM import");
            type.GetCustomAttribute<GeneratedComInterfaceAttribute>().Should().BeNull($"{type.FullName} must not declare COM interop");
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                method.GetCustomAttribute<DllImportAttribute>().Should().BeNull($"{type.FullName}.{method.Name} must not be a P/Invoke");
                method.GetCustomAttribute<LibraryImportAttribute>().Should().BeNull($"{type.FullName}.{method.Name} must not be a P/Invoke");
            }
        }

        foreach (var reference in coreAssembly.GetReferencedAssemblies())
        {
            var name = reference.Name ?? string.Empty;
            var allowed = name.StartsWith("System", StringComparison.Ordinal) || name == "SkiaSharp" || name == "netstandard";
            allowed.Should().BeTrue($"the platform-neutral Core must not reference {name}");
        }

        var root = Helper_WorkflowScreenshotRepoRoot.FindGitRoot(AppContext.BaseDirectory);
        root.Should().NotBeNull("the test runs from a folder inside the repository");

        var corePackages = ReadPackageReferences(root!, "MTM_WinUI3_Library.Workflow_Screenshots.Core");
        corePackages.Should().ContainSingle().Which.Should().Be("SkiaSharp");

        foreach (var project in new[]
        {
            "MTM_WinUI3_Library.Workflow_Screenshots.Core",
            "MTM_WinUI3_Library.Workflow_Screenshots",
            "MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests",
            "MTM_WinUI3_Library.Workflow_Screenshots.Tests",
        })
        {
            var packages = ReadPackageReferences(root!, project);
            foreach (var package in packages)
            {
                foreach (var marker in MediaPackageMarkers)
                {
                    package.ToLowerInvariant().Should().NotContain(marker, $"{project} must not add a third-party video or media package");
                }
            }
        }
    }

    [Fact]
    public async Task TheQueue_ShouldHoldAtMostFourFrames_AndTheHandOffShouldNotWaitOnTheWorker()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory
        {
            Configure = sink => sink.WriteGate = new ManualResetEventSlim(false),
        };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        await encoder.AppendFrameAsync(png);

        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].WriteEntered.IsSet,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue("the sink sits inside the first write");

        var sink = factory.Created[0];
        var handOff = System.Diagnostics.Stopwatch.StartNew();
        for (var index = 0; index < 11; index++)
        {
            await encoder.AppendFrameAsync(png);
        }

        handOff.Stop();
        handOff.Elapsed.Should().BeLessThan(TimeSpan.FromMilliseconds(100));

        sink.WriteGate!.Set();
        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        sink.Samples.Should().HaveCount(5, "the sample in flight plus the four the queue holds");
        result.DroppedFrames.Should().Be(7);
        (sink.Samples.Count - result.DuplicatedFrames + result.DroppedFrames).Should().Be(12);
    }

    [Fact]
    public async Task TheProducerCopy_ShouldBeTheOnlyBytesTheSinkReceives_WhenTheCallerReusesItsArray()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48, new SKColor(0xFF, 0x00, 0x00, 0xFF));
        await encoder.AppendFrameAsync(png);
        Array.Fill(png, (byte)0x00);

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue("the encoder copied the frame before the hand-off returned");
        var sink = factory.Created.Should().ContainSingle().Subject;
        var sample = sink.Samples.Should().ContainSingle().Subject;
        sample.Pixels[2].Should().Be(0xFF, "the red channel of the frame the caller reused");
        sample.Pixels[0].Should().Be(0x00);
        sample.Pixels[3].Should().Be(0xFF);
    }

    [Fact]
    public async Task AResizeBetweenTwoFrames_ShouldKeepEverySampleOnTheFirstFramesEvenCanvas()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(65, 49, new SKColor(0xFF, 0x00, 0x00, 0xFF)));
        clock.Advance(TimeSpan.FromMilliseconds(1_000.0 / 30));
        await encoder.AppendFrameAsync(CreateFramePng(120, 40, new SKColor(0x00, 0xFF, 0x00, 0xFF)));

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        result.Width.Should().Be(66);
        result.Height.Should().Be(50);
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.Opens[0].Width.Should().Be(66);
        sink.Opens[0].Height.Should().Be(50);
        sink.Samples.Should().HaveCount(2);
        sink.Samples.Should().OnlyContain(sample => sample.Length == 4 * 66 * 50);

        var last = sink.Samples[^1].Pixels;
        new SKColor(last[2], last[1], last[0], last[3]).Should().Be(Helper_WorkflowScreenshotVideoCanvas.PaddingFill);
    }

    [Fact]
    public async Task SampleTimestamps_ShouldFollowTheSlotIndex_AndCreditASilenceAtMostTwoFramePeriods()
    {
        const long framePeriod = 10_000_000 / 30;
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        await encoder.AppendFrameAsync(png);
        clock.Advance(TimeSpan.FromMilliseconds(1_000.0 / 30));
        await encoder.AppendFrameAsync(png);
        clock.Advance(TimeSpan.FromMinutes(5));
        await encoder.AppendFrameAsync(png);

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.Samples.Select(sample => sample.Timestamp100Ns).Should().Equal(
            0,
            framePeriod,
            2 * framePeriod,
            3 * framePeriod);
        sink.Samples.Should().OnlyContain(sample => sample.Duration100Ns == framePeriod);
        result.DuplicatedFrames.Should().Be(1);
        result.DurationMs.Should().Be((long)Math.Round(4 * (framePeriod / 10_000.0)));
    }

    [Fact]
    public async Task SampleTimestamps_ShouldMoveOneSlotForward_WhenTheClockStallsOrMovesBackwards()
    {
        const long framePeriod = 10_000_000 / 30;
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        await encoder.AppendFrameAsync(png);
        await encoder.AppendFrameAsync(png);
        clock.Advance(TimeSpan.FromMilliseconds(-200));
        await encoder.AppendFrameAsync(png);
        clock.Advance(TimeSpan.FromMilliseconds(1_000.0 / 30));
        await encoder.AppendFrameAsync(png);

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.Samples.Select(sample => sample.Timestamp100Ns).Should().Equal(
            0,
            framePeriod,
            2 * framePeriod,
            3 * framePeriod);
        result.DuplicatedFrames.Should().Be(0);
    }

    [Fact]
    public async Task APausedInterval_ShouldAddNoSamplesForThePause_AndAtMostTwoFramePeriods()
    {
        const long framePeriod = 10_000_000 / 30;
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        for (var index = 0; index < 30; index++)
        {
            await encoder.AppendFrameAsync(png);
            SpinWait.SpinUntil(
                    () => factory.Created.Count > 0 && factory.Created[0].Samples.Count == index + 1,
                    TimeSpan.FromSeconds(10))
                .Should().BeTrue("the encoder keeps up with one frame per frame period");
            clock.Advance(TimeSpan.FromMilliseconds(1_000.0 / 30));
        }

        clock.Advance(TimeSpan.FromMinutes(5));
        await encoder.AppendFrameAsync(png);

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.Samples.Should().HaveCount(32, "thirty recorded frames, one duplicate for the pause and the resumed frame");
        sink.Samples[^1].Timestamp100Ns.Should().Be(31 * framePeriod, "nothing is written for the paused interval");
        result.DurationMs.Should().BeInRange(1066, 1068);
        result.DuplicatedFrames.Should().Be(1);
        result.DroppedFrames.Should().Be(0);
    }

    [Fact]
    public async Task AGapBetweenTwoFrames_ShouldBeFilledWithCopiesOfThePreviousFrame_AndCountedAsDuplicated()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48, new SKColor(0xFF, 0x00, 0x00, 0xFF)));
        clock.Advance(TimeSpan.FromMilliseconds(100));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48, new SKColor(0x00, 0x00, 0xFF, 0xFF)));

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.Samples.Should().HaveCount(3);
        result.DuplicatedFrames.Should().Be(1);
        result.DroppedFrames.Should().Be(0);
        sink.Samples[0].Pixels[2].Should().Be(0xFF);
        sink.Samples[1].Pixels[2].Should().Be(0xFF, "the skipped slot repeats the previous frame");
        sink.Samples[1].Pixels[0].Should().Be(0x00);
        sink.Samples[2].Pixels[0].Should().Be(0xFF);
        sink.Samples[2].Pixels[2].Should().Be(0x00);
        (2 - result.DroppedFrames).Should().Be(
            sink.Samples.Count - result.DuplicatedFrames,
            "frames appended equal encoded samples plus dropped frames");
    }

    [Fact]
    public async Task ASlowSink_ShouldDropAndCountEveryFrameBeyondTheFourEntryDepth_WithoutBlockingTheHandOff()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory
        {
            Configure = sink => sink.WriteGate = new ManualResetEventSlim(false),
        };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        await encoder.AppendFrameAsync(png);
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].WriteEntered.IsSet,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        var sink = factory.Created[0];
        var slowest = TimeSpan.Zero;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        for (var index = 0; index < 9; index++)
        {
            var before = stopwatch.Elapsed;
            await encoder.AppendFrameAsync(png);
            var elapsed = stopwatch.Elapsed - before;
            if (elapsed > slowest)
            {
                slowest = elapsed;
            }
        }

        stopwatch.Stop();
        slowest.Should().BeLessThan(TimeSpan.FromMilliseconds(100));

        sink.WriteGate!.Set();
        var result = await encoder.CompleteAsync();

        result.DroppedFrames.Should().Be(5);
        sink.Samples.Should().HaveCount(5, "the sample in flight plus the four the queue holds");
        (10 - result.DroppedFrames).Should().Be(sink.Samples.Count - result.DuplicatedFrames);
    }

    [Fact]
    public async Task SixtySecondsOfActiveTimeAcrossTwoPauses_ShouldProduceSixtySecondsWithinHalfASecond()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(32, 24);
        var expectedSamples = 0;
        for (var index = 0; index < 1800; index++)
        {
            if (index == 600 || index == 1200)
            {
                clock.Advance(TimeSpan.FromMinutes(3));
                expectedSamples++;
            }

            await encoder.AppendFrameAsync(png);
            expectedSamples++;
            var target = expectedSamples;
            SpinWait.SpinUntil(
                    () => factory.Created.Count > 0 && factory.Created[0].Samples.Count >= target,
                    TimeSpan.FromSeconds(10))
                .Should().BeTrue("the encoder keeps up with one frame per frame period");
            clock.Advance(TimeSpan.FromMilliseconds(1_000.0 / 30));
        }

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        result.DroppedFrames.Should().Be(0);
        result.DuplicatedFrames.Should().Be(2, "each of the two pauses credits at most two frame periods");
        result.DurationMs.Should().BeCloseTo(60_000, 500);
    }

    [Fact]
    public Task ASinkThatRefusesToOpen_ShouldEndTheTakeWithItsError_AndReleaseTheSinkOnce() =>
        AssertSinkFailureAsync(
            sink => sink.OnOpen = _ => throw new InvalidOperationException("the sink refused to open"),
            "the sink refused to open");

    [Fact]
    public Task ASinkThatFailsOnWrite_ShouldEndTheTakeWithItsError_AndReleaseTheSinkOnce() =>
        AssertSinkFailureAsync(
            sink => sink.OnWrite = (_, _) => throw new InvalidOperationException("the sink refused the write"),
            "the sink refused the write");

    [Fact]
    public Task ASinkThatFailsOnFinalize_ShouldEndTheTakeWithItsError_AndReleaseTheSinkOnce() =>
        AssertSinkFailureAsync(
            sink => sink.OnFinalize = _ => throw new InvalidOperationException("the sink refused to finalize"),
            "the sink refused to finalize");

    [Fact]
    public async Task AnEmptyAbort_ShouldLeaveNothingBehind_AndNeverCreateASink()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AbortAsync();

        factory.Created.Should().BeEmpty("a take with no frame never opens a sink");
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task ACancelledComplete_ShouldThrow_AndReleaseTheSinkExactlyOnce_WithoutAFile()
    {
        using var take = new TakeFolder();
        var gate = new ManualResetEventSlim(false);
        var factory = new RecordingSinkFactory { Configure = sink => sink.WriteGate = gate };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].WriteEntered.IsSet,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        using var cancellation = new CancellationTokenSource();
        var complete = encoder.CompleteAsync(cancellation.Token).AsTask();
        await cancellation.CancelAsync();
        gate.Set();
        await FluentActions.Awaiting(() => complete).Should().ThrowAsync<OperationCanceledException>();

        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.DisposeCount.Should().Be(1);
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task ACancelledCompleteAfterTheWorkerStopped_ShouldStillThrow_AndPublishNoFile()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory
        {
            Configure = sink => sink.OnWrite = (_, _) => throw new InvalidOperationException("the sink refused the write"),
        };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].DisposeCount == 1,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue("the worker has already stopped when the cancelled complete arrives");

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await FluentActions.Awaiting(() => encoder.CompleteAsync(cancellation.Token).AsTask())
            .Should().ThrowAsync<OperationCanceledException>();

        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task TwoTakesInOneProcess_ShouldEachOwnTheirSink_AndBothComplete()
    {
        using var firstTake = new TakeFolder();
        using var secondTake = new TakeFolder();
        var firstFactory = new RecordingSinkFactory();
        var secondFactory = new RecordingSinkFactory();
        await using var first = new Service_WorkflowScreenshotVideoEncoder(firstFactory.Create, new FakeVideoClock());
        await using var second = new Service_WorkflowScreenshotVideoEncoder(secondFactory.Create, new FakeVideoClock());

        await first.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(firstTake.OutputPath, 30));
        await second.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(secondTake.OutputPath, 30));
        await first.AppendFrameAsync(CreateFramePng(64, 48));
        await second.AppendFrameAsync(CreateFramePng(32, 24));

        var firstResult = await first.CompleteAsync();
        await second.AppendFrameAsync(CreateFramePng(32, 24));
        var secondResult = await second.CompleteAsync();

        firstResult.Succeeded.Should().BeTrue();
        secondResult.Succeeded.Should().BeTrue();
        firstFactory.Created.Should().ContainSingle();
        secondFactory.Created.Should().ContainSingle();
        firstFactory.Created[0].Should().NotBeSameAs(secondFactory.Created[0]);
        firstResult.Width.Should().Be(64);
        secondResult.Width.Should().Be(32);
        File.Exists(firstTake.OutputPath).Should().BeTrue();
        File.Exists(secondTake.OutputPath).Should().BeTrue();
    }

    [Fact]
    public async Task AnAbortWhileRecording_ShouldRemoveTheStagedFile_AndNeverTouchTheFinalPath()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].Opens.Count > 0,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory, "*.partial").Should().ContainSingle("the staged file stays private while recording");

        await encoder.AbortAsync();

        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.DisposeCount.Should().Be(1);
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task Disposal_ShouldReleaseTheSinkExactlyOnce_AndLeaveNothingAtTheFinalPath()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].Opens.Count > 0,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory, "*.partial").Should().ContainSingle();

        await encoder.DisposeAsync();

        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.DisposeCount.Should().Be(1);
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedTake_ShouldStillReportItsDroppedAndDuplicatedSamples()
    {
        using var take = new TakeFolder();
        var gate = new ManualResetEventSlim(false);
        var factory = new RecordingSinkFactory
        {
            Configure = sink =>
            {
                sink.WriteGate = gate;
                sink.OnFinalize = _ => throw new InvalidOperationException("finalize refused after the last write");
            },
        };
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        await encoder.AppendFrameAsync(png);
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].WriteEntered.IsSet,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        clock.Advance(TimeSpan.FromMilliseconds(100));
        for (var index = 0; index < 5; index++)
        {
            await encoder.AppendFrameAsync(png);
        }

        gate.Set();
        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Contain("finalize refused after the last write");
        result.DroppedFrames.Should().Be(1);
        result.DuplicatedFrames.Should().Be(1);
        var sink = factory.Created.Should().ContainSingle().Subject;
        (6 - result.DroppedFrames).Should().Be(sink.Samples.Count - result.DuplicatedFrames);
    }

    [Fact]
    public Task TheNextFrameAfterASinkFailure_ShouldThrowTheSinkError_AndCompleteShouldReportIt() =>
        AssertFailureSurfaceAsync(
            sink => sink.OnOpen = _ => throw new InvalidOperationException("the sink refused to open"),
            "the sink refused to open");

    [Fact]
    public Task TheNextFrameAfterAWriteFailure_ShouldThrowTheSinkError_AndCompleteShouldReportIt() =>
        AssertFailureSurfaceAsync(
            sink => sink.OnWrite = (_, _) => throw new InvalidOperationException("the sink refused the write"),
            "the sink refused the write");

    [Fact]
    public async Task AFinalizeFailure_ShouldBeReportedByComplete_WithNoFileAtTheFinalPath()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory
        {
            Configure = sink => sink.OnFinalize = _ => throw new InvalidOperationException("the sink refused to finalize"),
        };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Contain("the sink refused to finalize");
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
        factory.Created.Should().ContainSingle().Subject.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task TheInjectablePerturbations_ShouldReportTheirOutcomeWithoutThrowing()
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory();
        var clock = new FakeVideoClock();
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, clock);

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        var png = CreateFramePng(64, 48);
        await encoder.AppendFrameAsync(png);
        clock.Advance(TimeSpan.FromMinutes(3));
        await encoder.AppendFrameAsync(png);
        clock.Advance(TimeSpan.FromHours(2));
        await encoder.AppendFrameAsync(CreateFramePng(100, 30));
        clock.Advance(TimeSpan.FromMilliseconds(-500));
        await encoder.AppendFrameAsync(png);

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeTrue();
        result.Width.Should().Be(64);
        result.Height.Should().Be(48);
        result.DroppedFrames.Should().Be(0);
        result.DuplicatedFrames.Should().Be(2);
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.Samples.Should().HaveCount(6);
        sink.Samples.Should().OnlyContain(sample => sample.Length == 4 * 64 * 48);
        sink.Samples.Select(sample => sample.Timestamp100Ns).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task DisposingWhileTheSinkIsInsideAWrite_ShouldReturnAfterTheSinkWasReleasedAndTheWorkerStopped()
    {
        using var take = new TakeFolder();
        var gate = new ManualResetEventSlim(false);
        var factory = new RecordingSinkFactory { Configure = sink => sink.WriteGate = gate };
        var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].WriteEntered.IsSet,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        var sink = factory.Created[0];
        var disposal = Task.Run(async () => await encoder.DisposeAsync());
        SpinWait.SpinUntil(() => disposal.IsCompleted, TimeSpan.FromMilliseconds(150))
            .Should().BeFalse("disposal waits for the write in flight");
        sink.DisposeCount.Should().Be(0);

        gate.Set();
        await disposal.WaitAsync(TimeSpan.FromSeconds(10));

        sink.DisposeCount.Should().Be(1);
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    [Fact]
    public async Task ADisposedEncoder_ShouldRefuseANewTake_EvenWhenDisposalRacedAComplete()
    {
        using var take = new TakeFolder();
        var gate = new ManualResetEventSlim(false);
        var factory = new RecordingSinkFactory { Configure = sink => sink.WriteGate = gate };
        var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].WriteEntered.IsSet,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue();

        var complete = Task.Run(async () =>
        {
            try
            {
                await encoder.CompleteAsync();
            }
            catch (ObjectDisposedException)
            {
                // The disposal won the race; the encoder is expected to refuse the take either way.
            }
        });
        var disposal = encoder.DisposeAsync().AsTask();
        gate.Set();
        await Task.WhenAll(complete, disposal);

        await FluentActions.Awaiting(() => encoder.InitializeAsync(
                new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30)).AsTask())
            .Should().ThrowAsync<ObjectDisposedException>();
        Directory.GetFiles(take.TakeDirectory, "*.partial").Should().BeEmpty();
    }

    [Fact]
    public void TheTests_ShouldExerciseTheAdapterThroughTheFakeSink_AndNameNoMediaFoundationEncoder()
    {
        var sinkType = typeof(ServiceCollectionExtensions).Assembly.GetType(
            "MTM_WinUI3_Library.Workflow_Screenshots.Services.Service_WorkflowScreenshotVideoMfSink");
        sinkType.Should().NotBeNull();

        const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var type in typeof(Service_WorkflowScreenshotVideoEncoderTests).GetNestedTypes(declared))
        {
            type.Should().NotBe(sinkType);
            type.GetFields(declared).Should().OnlyContain(field => field.FieldType != sinkType);
            type.GetMethods(declared).Should().OnlyContain(method =>
                method.ReturnType != sinkType &&
                method.GetParameters().All(parameter => parameter.ParameterType != sinkType));
        }

        foreach (var field in typeof(Service_WorkflowScreenshotVideoEncoderTests).GetFields(declared))
        {
            field.FieldType.Should().NotBe(sinkType, "the tests drive the internal sink seam with a fake");
        }

        foreach (var method in typeof(Service_WorkflowScreenshotVideoEncoderTests).GetMethods(declared))
        {
            method.ReturnType.Should().NotBe(sinkType);
            method.GetParameters().Should().OnlyContain(parameter => parameter.ParameterType != sinkType);
        }
    }

    private static async Task AssertFailureSurfaceAsync(Action<FakeVideoSink> configure, string expectedError)
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory { Configure = configure };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));
        SpinWait.SpinUntil(
                () => factory.Created.Count > 0 && factory.Created[0].DisposeCount == 1,
                TimeSpan.FromSeconds(10))
            .Should().BeTrue("the worker ends the take and releases its sink");

        await FluentActions.Awaiting(() => encoder.AppendFrameAsync(CreateFramePng(64, 48)).AsTask())
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{expectedError}*");

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Contain(expectedError);
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    private static async Task AssertSinkFailureAsync(Action<FakeVideoSink> configure, string expectedError)
    {
        using var take = new TakeFolder();
        var factory = new RecordingSinkFactory { Configure = configure };
        await using var encoder = new Service_WorkflowScreenshotVideoEncoder(factory.Create, new FakeVideoClock());

        await encoder.InitializeAsync(new Model_WorkflowScreenshotVideoEncoderRequest(take.OutputPath, 30));
        await encoder.AppendFrameAsync(CreateFramePng(64, 48));

        var result = await encoder.CompleteAsync();

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Contain(expectedError);
        var sink = factory.Created.Should().ContainSingle().Subject;
        sink.DisposeCount.Should().Be(1);
        File.Exists(take.OutputPath).Should().BeFalse();
        Directory.GetFiles(take.TakeDirectory).Should().BeEmpty();
    }

    private static string[] ReadPackageReferences(string root, string project)
    {
        var path = Path.Combine(root, project, project + ".csproj");
        File.Exists(path).Should().BeTrue($"the project file {path} exists");
        return XDocument.Load(path)
            .Descendants("PackageReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToArray();
    }

    private static byte[] CreateFramePng(int width, int height, SKColor? color = null)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color ?? new SKColor(0x40, 0x80, 0xC0, 0xFF));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private sealed class TakeFolder : IDisposable
    {
        public const string WorkflowName = "Daily demo";

        public TakeFolder()
        {
            Root = Path.Combine(Path.GetTempPath(), "MTM_WinUI3_Library", "Workflow_Screenshots_VideoEncoderTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string TakeDirectory => Path.Combine(Root, WorkflowName);

        public string OutputPath => Path.Combine(TakeDirectory, WorkflowName + ".mp4");

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, recursive: true);
                }
            }
            catch (IOException)
            {
                // A leftover temporary folder never fails a test.
            }
        }
    }

    private sealed class FakeVideoClock : TimeProvider
    {
        public const long Frequency = 10_000_000;

        private long _timestamp;

        public override long TimestampFrequency => Frequency;

        public override long GetTimestamp() => Interlocked.Read(ref _timestamp);

        public void Advance(TimeSpan delta) =>
            Interlocked.Add(ref _timestamp, (long)Math.Round(delta.TotalSeconds * Frequency));
    }

    private sealed record OpenRecord(string StagedPath, int Width, int Height, int FrameRate);

    private sealed record SampleRecord(byte[] Pixels, long Timestamp100Ns, long Duration100Ns)
    {
        public int Length => Pixels.Length;
    }

    private sealed class FakeVideoSink : IService_WorkflowScreenshotVideoSink
    {
        private readonly object _sync = new();
        private readonly List<OpenRecord> _opens = [];
        private readonly List<SampleRecord> _samples = [];

        public Action<FakeVideoSink>? OnOpen { get; set; }

        public Action<FakeVideoSink, SampleRecord>? OnWrite { get; set; }

        public Action<FakeVideoSink>? OnFinalize { get; set; }

        public bool CreateStagedFile { get; set; } = true;

        public ManualResetEventSlim? WriteGate { get; set; }

        public ManualResetEventSlim WriteEntered { get; } = new(false);

        public IReadOnlyList<OpenRecord> Opens
        {
            get
            {
                lock (_sync)
                {
                    return _opens.ToArray();
                }
            }
        }

        public IReadOnlyList<SampleRecord> Samples
        {
            get
            {
                lock (_sync)
                {
                    return _samples.ToArray();
                }
            }
        }

        public int FinalizeCount { get; private set; }

        public int DisposeCount { get; private set; }

        public void Open(string stagedPath, int width, int height, int frameRate)
        {
            OnOpen?.Invoke(this);
            if (CreateStagedFile)
            {
                File.WriteAllBytes(stagedPath, [0x01, 0x02, 0x03, 0x04]);
            }

            lock (_sync)
            {
                _opens.Add(new OpenRecord(stagedPath, width, height, frameRate));
            }
        }

        public void WriteSample(ReadOnlySpan<byte> rgb32TopDown, long timestamp100Ns, long duration100Ns)
        {
            var record = new SampleRecord(rgb32TopDown.ToArray(), timestamp100Ns, duration100Ns);
            WriteEntered.Set();
            WriteGate?.Wait();
            OnWrite?.Invoke(this, record);
            lock (_sync)
            {
                _samples.Add(record);
            }
        }

        void IService_WorkflowScreenshotVideoSink.Finalize()
        {
            OnFinalize?.Invoke(this);
            FinalizeCount++;
        }

        public void Dispose()
        {
            lock (_sync)
            {
                DisposeCount++;
            }
        }
    }

    private sealed class RecordingSinkFactory
    {
        private readonly object _sync = new();
        private readonly List<FakeVideoSink> _created = [];

        public Action<FakeVideoSink>? Configure { get; set; }

        public IReadOnlyList<FakeVideoSink> Created
        {
            get
            {
                lock (_sync)
                {
                    return _created.ToArray();
                }
            }
        }

        public IService_WorkflowScreenshotVideoSink Create()
        {
            var sink = new FakeVideoSink();
            Configure?.Invoke(sink);
            lock (_sync)
            {
                _created.Add(sink);
            }

            return sink;
        }
    }

    private sealed class RecordingServiceCollection : IServiceCollection
    {
        private readonly List<ServiceDescriptor> _descriptors = [];

        public ServiceDescriptor this[int index]
        {
            get => _descriptors[index];
            set => _descriptors[index] = value;
        }

        public int Count => _descriptors.Count;

        public bool IsReadOnly => false;

        public void Add(ServiceDescriptor item) => _descriptors.Add(item);

        public void Clear() => _descriptors.Clear();

        public bool Contains(ServiceDescriptor item) => _descriptors.Contains(item);

        public void CopyTo(ServiceDescriptor[] array, int arrayIndex) => _descriptors.CopyTo(array, arrayIndex);

        public IEnumerator<ServiceDescriptor> GetEnumerator() => _descriptors.GetEnumerator();

        public int IndexOf(ServiceDescriptor item) => _descriptors.IndexOf(item);

        public void Insert(int index, ServiceDescriptor item) => _descriptors.Insert(index, item);

        public bool Remove(ServiceDescriptor item) => _descriptors.Remove(item);

        public void RemoveAt(int index) => _descriptors.RemoveAt(index);

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class MinimalServiceProvider(RecordingServiceCollection services) : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            var descriptor = services.LastOrDefault(candidate => candidate.ServiceType == serviceType);
            if (descriptor is null)
            {
                return null;
            }

            if (descriptor.ImplementationInstance is not null)
            {
                return descriptor.ImplementationInstance;
            }

            if (descriptor.ImplementationFactory is not null)
            {
                return descriptor.ImplementationFactory(this);
            }

            return descriptor.ImplementationType is null ? null : Activator.CreateInstance(descriptor.ImplementationType);
        }
    }
}
