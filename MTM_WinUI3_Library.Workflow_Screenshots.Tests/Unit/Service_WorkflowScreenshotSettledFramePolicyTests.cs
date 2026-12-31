using System.Reflection;
using System.Text.Json.Serialization;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotSettledFramePolicyTests
{
    private static readonly IntPtr Host = new(10);
    private static readonly IntPtr Dialog = new(20);
    private const int Delay700 = 700;

    private static (Service_WorkflowScreenshotSettledFramePolicy Policy, TestTimeProvider Clock) CreatePolicy()
    {
        var clock = new TestTimeProvider();
        return (new Service_WorkflowScreenshotSettledFramePolicy(timeProvider: clock), clock);
    }

    private static Model_WorkflowScreenshotSettleDecision ObserveAfterDelay(
        Service_WorkflowScreenshotSettledFramePolicy policy,
        TestTimeProvider clock,
        IntPtr window,
        long generation,
        byte[]? frame,
        int delayMs)
    {
        clock.Advance(TimeSpan.FromMilliseconds(delayMs));
        return policy.Observe(window, generation, frame);
    }

    private static byte[] SolidFrame(int width = 100, int height = 100) =>
        TestImages.CreatePng(width, height, SKColors.White);

    private static byte[] FrameWithChangedPixels(int changedPixels, int width = 100, int height = 100)
    {
        return TestImages.CreatePng(width, height, SKColors.Black, canvas =>
        {
            using var paint = new SKPaint { Color = SKColors.White, Style = SKPaintStyle.Fill };
            var remaining = changedPixels;
            for (var y = 0; y < height && remaining > 0; y++)
            {
                var row = Math.Min(width, remaining);
                canvas.DrawRect(0, y, row, 1, paint);
                remaining -= row;
            }
        });
    }

    [Fact]
    public void Observe_ShouldSettleOnFifthMatchingFrame_AndNotBefore()
    {
        var (policy, clock) = CreatePolicy();
        var frame = SolidFrame();
        var generation = policy.Begin(Host, Delay700);

        for (var count = 1; count <= 4; count++)
        {
            var decision = ObserveAfterDelay(policy, clock, Host, generation, frame, Delay700);

            decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
            decision.FrameCount.Should().Be(count);
            decision.NextDelay.Should().Be(TimeSpan.FromMilliseconds(Delay700));
            decision.Warning.Should().BeFalse();
        }

        var settled = ObserveAfterDelay(policy, clock, Host, generation, frame, Delay700);

        settled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        settled.FrameCount.Should().Be(5);
        settled.Elapsed.Should().Be(TimeSpan.FromMilliseconds(3500));
        settled.Warning.Should().BeFalse();
        settled.NextDelay.Should().Be(TimeSpan.Zero);
        settled.HasCandidate.Should().BeTrue();
        settled.Candidate.Should().Equal(frame);
    }

    [Fact]
    public void Observe_ShouldResetTheRunToItsStartOnADifference_AndSettleOnTheSeventhFrame()
    {
        var (policy, clock) = CreatePolicy();
        var baseFrame = FrameWithChangedPixels(0);
        var resetFrame = FrameWithChangedPixels(6);
        var generation = policy.Begin(Host, Delay700);

        var first = ObserveAfterDelay(policy, clock, Host, generation, baseFrame, Delay700);
        var second = ObserveAfterDelay(policy, clock, Host, generation, baseFrame, Delay700);
        var third = ObserveAfterDelay(policy, clock, Host, generation, resetFrame, Delay700);

        first.FrameCount.Should().Be(1);
        second.FrameCount.Should().Be(2);
        third.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        third.FrameCount.Should().Be(3);

        for (var frameCount = 4; frameCount <= 6; frameCount++)
        {
            var decision = ObserveAfterDelay(policy, clock, Host, generation, resetFrame, Delay700);

            decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
            decision.FrameCount.Should().Be(frameCount);
        }

        var settled = ObserveAfterDelay(policy, clock, Host, generation, resetFrame, Delay700);

        settled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        settled.FrameCount.Should().Be(7);
        settled.Elapsed.Should().Be(TimeSpan.FromMilliseconds(4900));
    }

    [Fact]
    public void Observe_ShouldResetTheRunToOne_WhenTheWindowResizes()
    {
        var (policy, clock) = CreatePolicy();
        var normal = SolidFrame(40, 30);
        var resized = SolidFrame(40, 31);
        var generation = policy.Begin(Host, Delay700);

        ObserveAfterDelay(policy, clock, Host, generation, normal, Delay700).FrameCount.Should().Be(1);
        ObserveAfterDelay(policy, clock, Host, generation, normal, Delay700).Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        var atResize = ObserveAfterDelay(policy, clock, Host, generation, resized, Delay700);

        atResize.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        atResize.FrameCount.Should().Be(3);

        for (var frameCount = 4; frameCount <= 6; frameCount++)
        {
            ObserveAfterDelay(policy, clock, Host, generation, resized, Delay700).Outcome
                .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        }

        var settled = ObserveAfterDelay(policy, clock, Host, generation, resized, Delay700);

        settled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        settled.FrameCount.Should().Be(7);
    }

    [Fact]
    public void Observe_ShouldMatchWithinTolerance_AndTreatASmallerChangeAboveItAsADifference()
    {
        var (policy, clock) = CreatePolicy();
        var within = policy.Begin(Host, Delay700);
        var baseFrame = FrameWithChangedPixels(0);
        var tinyChange = FrameWithChangedPixels(2);

        ObserveAfterDelay(policy, clock, Host, within, baseFrame, Delay700).FrameCount.Should().Be(1);
        var second = ObserveAfterDelay(policy, clock, Host, within, tinyChange, Delay700);
        second.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        second.FrameCount.Should().Be(2);
        ObserveAfterDelay(policy, clock, Host, within, tinyChange, Delay700).FrameCount.Should().Be(3);
        ObserveAfterDelay(policy, clock, Host, within, tinyChange, Delay700).FrameCount.Should().Be(4);
        var settled = ObserveAfterDelay(policy, clock, Host, within, tinyChange, Delay700);

        settled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        settled.FrameCount.Should().Be(5);

        var above = policy.Begin(Dialog, Delay700);
        var overTolerance = FrameWithChangedPixels(6);
        ObserveAfterDelay(policy, clock, Dialog, above, baseFrame, Delay700).FrameCount.Should().Be(1);
        ObserveAfterDelay(policy, clock, Dialog, above, overTolerance, Delay700).Outcome
            .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        ObserveAfterDelay(policy, clock, Dialog, above, overTolerance, Delay700).FrameCount.Should().Be(3);
        ObserveAfterDelay(policy, clock, Dialog, above, overTolerance, Delay700).FrameCount.Should().Be(4);
        ObserveAfterDelay(policy, clock, Dialog, above, overTolerance, Delay700).FrameCount.Should().Be(5);
        var afterReset = ObserveAfterDelay(policy, clock, Dialog, above, overTolerance, Delay700);

        afterReset.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        afterReset.FrameCount.Should().Be(6);
    }

    [Fact]
    public void Observe_ShouldExposeOnlyTheLatestCandidate_AndNeverSerializeCandidates()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, Delay700);
        byte[]? candidate = null;
        Model_WorkflowScreenshotSettleDecision decision = null!;
        for (var index = 0; index < 5; index++)
        {
            candidate = FrameWithChangedPixels(0);
            decision = ObserveAfterDelay(policy, clock, Host, generation, candidate, Delay700);
        }

        candidate.Should().NotBeNull();
        decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        decision.Candidate.Should().Equal(candidate);

        typeof(Model_WorkflowScreenshotSettleDecision).GetProperties()
            .Where(property => property.PropertyType == typeof(byte[]) || property.PropertyType == typeof(byte[][]))
            .Select(property => property.Name)
            .Should().Equal(nameof(Model_WorkflowScreenshotSettleDecision.Candidate));
        typeof(Model_WorkflowScreenshotSettleDecision).GetProperties()
            .SelectMany(property => property.GetCustomAttributes(inherit: false))
            .Where(IsJsonAttribute)
            .Should().BeEmpty();
        typeof(Model_WorkflowScreenshotSettleDecision).GetCustomAttributes(inherit: false)
            .Where(IsJsonAttribute)
            .Should().BeEmpty();
        typeof(Enum_WorkflowScreenshotSettleOutcome).GetCustomAttributes(inherit: false)
            .Where(IsJsonAttribute)
            .Should().BeEmpty();
        typeof(Service_WorkflowScreenshotSettledFramePolicy).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SelectMany(method => method.GetParameters())
            .Where(parameter => parameter.ParameterType == typeof(string))
            .Should().BeEmpty();
        typeof(Model_WorkflowScreenshotManifest).GetProperties()
            .Select(property => property.PropertyType)
            .Should().NotContain(typeof(Model_WorkflowScreenshotSettleDecision));
    }

    [Fact]
    public void Observe_ShouldTimeOutAtTwentyAttempts_WhenFramesNeverMatch()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, 100);
        Model_WorkflowScreenshotSettleDecision decision = null!;
        for (var frameCount = 1; frameCount <= 19; frameCount++)
        {
            decision = ObserveAfterDelay(
                policy,
                clock,
                Host,
                generation,
                frameCount % 2 == 1 ? FrameWithChangedPixels(0) : FrameWithChangedPixels(100),
                100);

            decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
            decision.FrameCount.Should().Be(frameCount);
        }

        decision = ObserveAfterDelay(policy, clock, Host, generation, FrameWithChangedPixels(0), 100);

        decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        decision.FrameCount.Should().Be(20);
        decision.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2000));
        decision.Warning.Should().BeTrue();
        decision.HasCandidate.Should().BeTrue();
        decision.Candidate.Should().Equal(FrameWithChangedPixels(0));
    }

    [Fact]
    public void Observe_ShouldTimeOutAtTheTenSecondLimit_When700msSamplesNeverMatch()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, Delay700);
        Model_WorkflowScreenshotSettleDecision decision = null!;
        for (var frameCount = 1; frameCount <= 13; frameCount++)
        {
            decision = ObserveAfterDelay(
                policy,
                clock,
                Host,
                generation,
                frameCount % 2 == 1 ? FrameWithChangedPixels(0) : FrameWithChangedPixels(100),
                Delay700);

            decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
            decision.FrameCount.Should().Be(frameCount);
        }

        decision = ObserveAfterDelay(policy, clock, Host, generation, FrameWithChangedPixels(0), Delay700);

        decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        decision.FrameCount.Should().Be(14);
        decision.Elapsed.Should().Be(TimeSpan.FromMilliseconds(10000));
        decision.Warning.Should().BeTrue();
        decision.HasCandidate.Should().BeTrue();
    }

    [Fact]
    public void Observe_ShouldTimeOutAtTheTenSecondLimit_When5000msDelayAllowsOnlyTwoSamples()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, 5000);
        var frame = FrameWithChangedPixels(0);

        var first = ObserveAfterDelay(policy, clock, Host, generation, frame, 5000);
        var second = ObserveAfterDelay(policy, clock, Host, generation, frame, 5000);

        first.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        first.FrameCount.Should().Be(1);
        first.NextDelay.Should().Be(TimeSpan.FromMilliseconds(5000));
        second.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        second.FrameCount.Should().Be(2);
        second.Elapsed.Should().Be(TimeSpan.FromMilliseconds(10000));
        second.Warning.Should().BeTrue();
        second.Candidate.Should().Equal(frame);
    }

    [Fact]
    public void Observe_ShouldSettleWithoutWarning_WhenTheFifthMatchCompletesExactlyAtTheLimit()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, 2000);
        var frame = FrameWithChangedPixels(0);
        Model_WorkflowScreenshotSettleDecision decision = null!;
        for (var frameCount = 1; frameCount <= 4; frameCount++)
        {
            decision = ObserveAfterDelay(policy, clock, Host, generation, frame, 2000);

            decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
            decision.FrameCount.Should().Be(frameCount);
        }

        decision = ObserveAfterDelay(policy, clock, Host, generation, frame, 2000);

        decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        decision.FrameCount.Should().Be(5);
        decision.Elapsed.Should().Be(TimeSpan.FromMilliseconds(10000));
        decision.Warning.Should().BeFalse();
    }

    [Fact]
    public void Observe_ShouldReturnTheLastValidCandidate_WhenTimeoutFollowsInvalidFrames()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, 100);
        var lastValid = FrameWithChangedPixels(100);
        ObserveAfterDelay(policy, clock, Host, generation, FrameWithChangedPixels(0), 100);
        ObserveAfterDelay(policy, clock, Host, generation, lastValid, 100);
        ObserveAfterDelay(policy, clock, Host, generation, FrameWithChangedPixels(0), 100);
        ObserveAfterDelay(policy, clock, Host, generation, lastValid, 100);
        ObserveAfterDelay(policy, clock, Host, generation, null, 100);
        ObserveAfterDelay(policy, clock, Host, generation, [], 100);
        for (var frameCount = 7; frameCount <= 19; frameCount++)
        {
            ObserveAfterDelay(policy, clock, Host, generation, null, 100);
        }

        var timedOut = ObserveAfterDelay(policy, clock, Host, generation, null, 100);

        timedOut.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        timedOut.FrameCount.Should().Be(20);
        timedOut.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2000));
        timedOut.Warning.Should().BeTrue();
        timedOut.HasCandidate.Should().BeTrue();
        timedOut.Candidate.Should().Equal(lastValid);
    }

    [Fact]
    public void Observe_ShouldReportNoCandidate_WhenNoValidFrameWasCaptured()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, Delay700);
        Model_WorkflowScreenshotSettleDecision decision = null!;
        for (var frameCount = 1; frameCount <= 13; frameCount++)
        {
            decision = ObserveAfterDelay(policy, clock, Host, generation, frameCount % 2 == 0 ? null : [], Delay700);

            decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
            decision.HasCandidate.Should().BeFalse();
            decision.Candidate.Should().BeNull();
        }

        decision = ObserveAfterDelay(policy, clock, Host, generation, null, Delay700);

        decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        decision.FrameCount.Should().Be(14);
        decision.Elapsed.Should().Be(TimeSpan.FromMilliseconds(10000));
        decision.Warning.Should().BeTrue();
        decision.HasCandidate.Should().BeFalse();
        decision.Candidate.Should().BeNull();
    }

    [Fact]
    public void Observe_ShouldResetTheRun_WhenAnAttemptIsInvalid()
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, Delay700);
        var frame = FrameWithChangedPixels(0);
        ObserveAfterDelay(policy, clock, Host, generation, frame, Delay700);
        ObserveAfterDelay(policy, clock, Host, generation, frame, Delay700);
        var invalid = ObserveAfterDelay(policy, clock, Host, generation, null, Delay700);

        invalid.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        invalid.FrameCount.Should().Be(3);
        invalid.HasCandidate.Should().BeTrue();

        for (var frameCount = 4; frameCount <= 7; frameCount++)
        {
            ObserveAfterDelay(policy, clock, Host, generation, frame, Delay700).Outcome
                .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        }

        var settled = ObserveAfterDelay(policy, clock, Host, generation, frame, Delay700);

        settled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        settled.FrameCount.Should().Be(8);
    }

    [Theory]
    [InlineData(5, 100)]
    [InlineData(100, 100)]
    [InlineData(700, 700)]
    [InlineData(5000, 5000)]
    [InlineData(99999, 5000)]
    public void Begin_ShouldClampTheSettleDelay_ToTheConfiguredRange(int requested, int expected)
    {
        var (policy, clock) = CreatePolicy();
        var generation = policy.Begin(Host, requested);

        var decision = ObserveAfterDelay(policy, clock, Host, generation, FrameWithChangedPixels(0), expected);

        decision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        decision.NextDelay.Should().Be(TimeSpan.FromMilliseconds(expected));
    }

    public static IEnumerable<object[]> ReferenceVectors() =>
    [
        ["five", 700, new double?[] { null, 0, 0, 0, 0 }, 5, 3500, false],
        ["equality", 100, new double?[] { null, 0.05, 0.05, 0, 0 }, 5, 500, false],
        ["break", 700, new double?[] { null, 0, 0.05001, 0, 0, 0, 0 }, 7, 4900, false],
        ["count", 100, new double?[] { null, 1 }, 20, 2000, true],
        ["deadline", 700, new double?[] { null, 1 }, 14, 10000, true],
        ["long-delay", 5000, new double?[] { null, 0 }, 2, 10000, true],
        ["tie", 2000, new double?[] { null, 0 }, 5, 10000, false],
    ];

    [Theory]
    [MemberData(nameof(ReferenceVectors))]
    public void Observe_ShouldMatchTheReferenceTimingVectors(
        string id,
        int delayMs,
        double?[] deltas,
        int expectedFrame,
        int expectedTimeMs,
        bool expectedWarning)
    {
        var (policy, clock) = CreatePolicy();
        var frames = FramesForDeltas(deltas, expectedFrame);
        var generation = policy.Begin(Host, delayMs);
        Model_WorkflowScreenshotSettleDecision decision = null!;
        for (var index = 0; index < expectedFrame; index++)
        {
            decision = ObserveAfterDelay(policy, clock, Host, generation, frames[index], delayMs);
            if (index < expectedFrame - 1)
            {
                decision.Outcome.Should().Be(
                    Enum_WorkflowScreenshotSettleOutcome.Continue,
                    "vector {0} must continue until its stopping frame",
                    id);
            }
        }

        decision.Outcome.Should().Be(
            expectedWarning ? Enum_WorkflowScreenshotSettleOutcome.TimedOut : Enum_WorkflowScreenshotSettleOutcome.Settled,
            "vector {0}",
            id);
        decision.FrameCount.Should().Be(expectedFrame, "vector {0}", id);
        decision.Elapsed.TotalMilliseconds.Should().Be(expectedTimeMs, "vector {0}", id);
        decision.Warning.Should().Be(expectedWarning, "vector {0}", id);
    }

    [Fact]
    public void Policy_ShouldKeepIndependentRunsPerWindow()
    {
        var (policy, clock) = CreatePolicy();
        var hostGeneration = policy.Begin(Host, Delay700);
        var dialogGeneration = policy.Begin(Dialog, 100);
        var frame = FrameWithChangedPixels(0);

        ObserveAfterDelay(policy, clock, Host, hostGeneration, frame, Delay700);
        ObserveAfterDelay(policy, clock, Host, hostGeneration, frame, Delay700);
        for (var index = 1; index <= 4; index++)
        {
            ObserveAfterDelay(policy, clock, Dialog, dialogGeneration, frame, 100).Outcome
                .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        }

        var dialogSettled = ObserveAfterDelay(policy, clock, Dialog, dialogGeneration, frame, 100);

        dialogSettled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        dialogSettled.FrameCount.Should().Be(5);
        var hostThird = ObserveAfterDelay(policy, clock, Host, hostGeneration, frame, Delay700);
        hostThird.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        hostThird.FrameCount.Should().Be(3);
        ObserveAfterDelay(policy, clock, Host, hostGeneration, frame, Delay700).FrameCount.Should().Be(4);
        var hostSettled = ObserveAfterDelay(policy, clock, Host, hostGeneration, frame, Delay700);

        hostSettled.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Settled);
        hostSettled.FrameCount.Should().Be(5);
    }

    [Fact]
    public void Restart_ShouldSupersedeTheOlderGeneration_WithoutTouchingTheNewRun()
    {
        var (policy, clock) = CreatePolicy();
        var frame = FrameWithChangedPixels(0);
        var oldGeneration = policy.Begin(Host, Delay700);
        ObserveAfterDelay(policy, clock, Host, oldGeneration, frame, Delay700);
        ObserveAfterDelay(policy, clock, Host, oldGeneration, frame, Delay700);

        var newGeneration = policy.Begin(Host, Delay700);
        var stale = ObserveAfterDelay(policy, clock, Host, oldGeneration, frame, Delay700);

        stale.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Superseded);
        stale.FrameCount.Should().Be(0);
        stale.Candidate.Should().BeNull();
        var fresh = ObserveAfterDelay(policy, clock, Host, newGeneration, frame, Delay700);

        fresh.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
        fresh.FrameCount.Should().Be(1);
    }

    [Fact]
    public void Cancel_ShouldSupersedeTheRun_AndLateCallbacksAfterFinishAreSuperseded()
    {
        var (policy, clock) = CreatePolicy();
        var frame = FrameWithChangedPixels(0);
        var cancelled = policy.Begin(Dialog, Delay700);
        ObserveAfterDelay(policy, clock, Dialog, cancelled, frame, Delay700);
        policy.Cancel(Dialog);

        policy.IsRunning(Dialog).Should().BeFalse();
        var afterCancel = ObserveAfterDelay(policy, clock, Dialog, cancelled, frame, Delay700);

        afterCancel.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Superseded);
        afterCancel.FrameCount.Should().Be(0);
        afterCancel.Candidate.Should().BeNull();

        var finished = policy.Begin(Host, Delay700);
        for (var index = 1; index <= 5; index++)
        {
            ObserveAfterDelay(policy, clock, Host, finished, frame, Delay700);
        }

        policy.IsRunning(Host).Should().BeFalse();
        var afterFinish = ObserveAfterDelay(policy, clock, Host, finished, frame, Delay700);

        afterFinish.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.Superseded);
        afterFinish.FrameCount.Should().Be(0);
    }

    [Fact]
    public void ForgetAndReset_ShouldDropRuns()
    {
        var (policy, clock) = CreatePolicy();
        var frame = FrameWithChangedPixels(0);
        var hostGeneration = policy.Begin(Host, Delay700);
        var dialogGeneration = policy.Begin(Dialog, Delay700);

        policy.Forget(Dialog);

        policy.IsRunning(Dialog).Should().BeFalse();
        policy.IsRunning(Host).Should().BeTrue();
        ObserveAfterDelay(policy, clock, Dialog, dialogGeneration, frame, Delay700).Outcome
            .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Superseded);

        policy.Reset();

        policy.IsRunning(Host).Should().BeFalse();
        ObserveAfterDelay(policy, clock, Host, hostGeneration, frame, Delay700).Outcome
            .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Superseded);
    }

    [Fact]
    public void Policy_ShouldEvaluateSimultaneousLimits_Independently()
    {
        var (policy, clock) = CreatePolicy();
        var hostGeneration = policy.Begin(Host, 100);
        var dialogGeneration = policy.Begin(Dialog, 100);
        Model_WorkflowScreenshotSettleDecision hostDecision = null!;
        Model_WorkflowScreenshotSettleDecision dialogDecision = null!;
        for (var frameCount = 1; frameCount <= 20; frameCount++)
        {
            var hostFrame = frameCount % 2 == 1 ? FrameWithChangedPixels(0) : FrameWithChangedPixels(100);
            var dialogFrame = frameCount % 2 == 1 ? FrameWithChangedPixels(100) : FrameWithChangedPixels(0);
            if (frameCount < 20)
            {
                ObserveAfterDelay(policy, clock, Host, hostGeneration, hostFrame, 100).Outcome
                    .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
                ObserveAfterDelay(policy, clock, Dialog, dialogGeneration, dialogFrame, 100).Outcome
                    .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Continue);
                continue;
            }

            hostDecision = ObserveAfterDelay(policy, clock, Host, hostGeneration, hostFrame, 100);
            dialogDecision = ObserveAfterDelay(policy, clock, Dialog, dialogGeneration, dialogFrame, 100);
        }

        hostDecision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        dialogDecision.Outcome.Should().Be(Enum_WorkflowScreenshotSettleOutcome.TimedOut);
        hostDecision.FrameCount.Should().Be(20);
        dialogDecision.FrameCount.Should().Be(20);
        hostDecision.Warning.Should().BeTrue();
        dialogDecision.Warning.Should().BeTrue();
        hostDecision.Candidate.Should().Equal(FrameWithChangedPixels(100));
        dialogDecision.Candidate.Should().Equal(FrameWithChangedPixels(0));
    }

    private static List<byte[]> FramesForDeltas(double?[] deltas, int frameCount)
    {
        var frames = new List<byte[]>();
        var baseFrame = TestImages.CreatePng(1000, 100, SKColors.Black);
        var onBase = true;
        for (var index = 0; index < frameCount; index++)
        {
            var delta = deltas[Math.Min(index, deltas.Length - 1)];
            if (index == 0 || delta is null)
            {
                frames.Add(baseFrame);
                onBase = true;
                continue;
            }

            if (delta == 0)
            {
                frames.Add(frames[^1]);
                continue;
            }

            var changedPixels = (int)Math.Ceiling(delta.Value / 100.0 * (1000 * 100));
            var variant = FrameWithChangedPixels(changedPixels, 1000, 100);
            frames.Add(onBase ? variant : baseFrame);
            onBase = !onBase;
        }

        return frames;
    }

    private static bool IsJsonAttribute(object attribute) =>
        attribute is JsonPropertyNameAttribute or JsonConverterAttribute or JsonSerializableAttribute;
}
