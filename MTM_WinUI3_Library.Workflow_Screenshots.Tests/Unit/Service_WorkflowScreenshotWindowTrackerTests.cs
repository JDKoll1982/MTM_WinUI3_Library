using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotWindowTrackerTests
{
    private static readonly IntPtr Host = new(10);
    private static readonly IntPtr Dialog = new(20);
    private const double PollThresholdPercent = 0.2;
    private const double SaveThresholdPercent = 1.5;

    private static Service_WorkflowScreenshotWindowTracker CreateTracker()
    {
        var tracker = new Service_WorkflowScreenshotWindowTracker(new Service_WorkflowScreenshotImageDiff());
        tracker.Reset(Host);
        return tracker;
    }

    private static byte[] White() => TestImages.CreatePng(60, 40, SKColors.White);

    private static byte[] HalfBlack() => TestImages.CreatePng(60, 40, SKColors.White, canvas =>
    {
        using var paint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill };
        canvas.DrawRect(30, 0, 30, 40, paint);
    });

    [Fact]
    public void Observe_ShouldNotTriggerForFirstHostObservation()
    {
        var tracker = CreateTracker();

        tracker.Observe(Host, White(), PollThresholdPercent).Should().BeFalse();
    }

    [Fact]
    public void Observe_ShouldTriggerWhenSecondaryWindowIsFirstObserved()
    {
        var tracker = CreateTracker();

        tracker.Observe(Dialog, White(), PollThresholdPercent).Should().BeTrue();
    }

    [Fact]
    public void Observe_ShouldTriggerWhenWindowChangesAboveThreshold()
    {
        var tracker = CreateTracker();
        tracker.Observe(Host, White(), PollThresholdPercent);

        tracker.Observe(Host, HalfBlack(), PollThresholdPercent).Should().BeTrue();
    }

    [Fact]
    public void Observe_ShouldNotTriggerWhenWindowChangeIsBelowThreshold()
    {
        var tracker = CreateTracker();
        tracker.Observe(Host, White(), PollThresholdPercent);

        tracker.Observe(Host, White(), PollThresholdPercent).Should().BeFalse();
    }

    [Fact]
    public void Observe_ShouldTrackWindowsIndependently()
    {
        var tracker = CreateTracker();
        tracker.Observe(Host, White(), PollThresholdPercent);
        tracker.Observe(Dialog, White(), PollThresholdPercent);

        tracker.Observe(Dialog, HalfBlack(), PollThresholdPercent).Should().BeTrue();
        tracker.Observe(Host, White(), PollThresholdPercent).Should().BeFalse();
    }

    [Fact]
    public void RequiresSave_ShouldReturnTrueForUncapturedWindowAndFalseForUnchangedCapture()
    {
        var tracker = CreateTracker();
        var frame = White();

        tracker.RequiresSave(Dialog, frame, SaveThresholdPercent).Should().BeTrue();

        tracker.MarkCaptured(Dialog, frame);
        tracker.RequiresSave(Dialog, White(), SaveThresholdPercent).Should().BeFalse();
    }

    [Fact]
    public void RequiresSave_ShouldReturnTrueWhenCaptureChangesAboveMinimum()
    {
        var tracker = CreateTracker();
        tracker.MarkCaptured(Host, White());

        tracker.RequiresSave(Host, HalfBlack(), SaveThresholdPercent).Should().BeTrue();
    }

    [Fact]
    public void Prune_ShouldForgetClosedWindowsSoHandleReuseIsTreatedAsNew()
    {
        var tracker = CreateTracker();
        var frame = White();
        tracker.MarkCaptured(Dialog, frame);

        tracker.Prune(window => window == Host);

        tracker.RequiresSave(Dialog, frame, SaveThresholdPercent).Should().BeTrue();
    }

    [Fact]
    public void Reset_ShouldForgetSnapshotsAndRecordNewHost()
    {
        var tracker = CreateTracker();
        var frame = White();
        tracker.MarkCaptured(Dialog, frame);
        var newHost = new IntPtr(30);

        tracker.Reset(newHost);

        tracker.Observe(newHost, frame, PollThresholdPercent).Should().BeFalse();
        tracker.Observe(Dialog, frame, PollThresholdPercent).Should().BeTrue();
        tracker.RequiresSave(Dialog, frame, SaveThresholdPercent).Should().BeTrue();
    }
}
