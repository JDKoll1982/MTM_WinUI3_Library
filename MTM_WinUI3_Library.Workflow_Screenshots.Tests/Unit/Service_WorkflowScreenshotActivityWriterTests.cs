using System.Diagnostics;
using System.Text.Json;
using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotActivityWriterTests
{
    private static Model_WorkflowScreenshotActivityLog Snapshot(int count, string workflowName = "Writer Flow", bool terminal = false)
    {
        var started = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        var events = Enumerable.Range(1, count).Select(index => new Model_WorkflowScreenshotActivityEvent
        {
            Sequence = index,
            TimestampUtc = started.AddSeconds(index),
            ElapsedMs = index * 1000,
            Category = Enum_WorkflowScreenshotActivityCategory.Interaction,
            Action = index == count && terminal ? "sessionStopped" : "invoke",
            Key = "Tab",
        }).ToList();
        return new Model_WorkflowScreenshotActivityLog
        {
            SchemaVersion = 2,
            WorkflowName = workflowName,
            AppName = "TestApp",
            StartedAtUtc = started,
            Completion = terminal ? Enum_WorkflowScreenshotWorkflowCompletion.Incomplete : Enum_WorkflowScreenshotWorkflowCompletion.InProgress,
            Events = events,
        };
    }

    private static Model_WorkflowScreenshotControlsFile Controls(string controlId) => new()
    {
        Controls =
        {
            [controlId] = new Model_WorkflowScreenshotControlDescriptor
            {
                Type = "Button",
                Name = "Preview",
                AutomationId = "Training.Preview",
                ClassName = "Button",
                Bounds = [1, 2, 3, 4],
                WindowLabel = "Training",
            },
        },
    };

    private static Model_WorkflowScreenshotActivityLog Read(string path) =>
        JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            File.ReadAllText(path),
            WorkflowScreenshotJson.Options)!;

    [Fact]
    public async Task Writer_ShouldCoalescePendingSnapshots_AndKeepQueueBounded()
    {
        using var temp = new TempDirectory();
        var activityPath = temp.Combine("Coalesce.activity.json");
        var controlsPath = temp.Combine("Coalesce.controls.json");
        using var writer = new Service_WorkflowScreenshotActivityWriter { WriteDelay = TimeSpan.FromMilliseconds(5) };
        var tasks = new List<Task>();
        for (var generation = 1; generation <= 40; generation++)
        {
            tasks.Add(writer.EnqueueAsync(
                Snapshot(generation),
                Controls("c1"),
                activityPath,
                controlsPath,
                generation,
                terminal: false));
        }

        await Task.WhenAll(tasks);
        var finalGeneration = writer.EnqueueAsync(
            Snapshot(40, terminal: true),
            Controls("c1"),
            activityPath,
            controlsPath,
            generation: 41,
            terminal: true);
        await finalGeneration;

        writer.PeakPendingSnapshots.Should().BeLessThanOrEqualTo(2);
        writer.CoalescedSnapshots.Should().BeGreaterThan(0);
        writer.StaleSnapshotsSkipped.Should().Be(0);
        writer.SnapshotsWritten.Should().BeLessThan(41);
        writer.BytesWritten.Should().BeGreaterThan(0);
        var final = Read(activityPath);
        final.Events.Should().HaveCount(40);
        final.Events.Select(item => item.Sequence).Should().Equal(Enumerable.Range(1, 40).Select(value => (long)value));
        final.Events[^1].Action.Should().Be("sessionStopped");
        Directory.GetFiles(temp.Path, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public async Task Writer_ShouldRejectStaleGenerations_AndAnyWriteAfterTerminal()
    {
        using var temp = new TempDirectory();
        var activityPath = temp.Combine("Stale.activity.json");
        var controlsPath = temp.Combine("Stale.controls.json");
        using var writer = new Service_WorkflowScreenshotActivityWriter();

        await writer.EnqueueAsync(Snapshot(2), Controls("c1"), activityPath, controlsPath, generation: 5, terminal: false);
        await writer.EnqueueAsync(Snapshot(1), Controls("c1"), activityPath, controlsPath, generation: 4, terminal: false);
        writer.StaleSnapshotsSkipped.Should().Be(1);
        Read(activityPath).Events.Should().HaveCount(2);

        await writer.EnqueueAsync(Snapshot(3, terminal: true), Controls("c1"), activityPath, controlsPath, generation: 6, terminal: true);
        await writer.EnqueueAsync(Snapshot(4), Controls("c1"), activityPath, controlsPath, generation: 7, terminal: false);
        writer.StaleSnapshotsSkipped.Should().Be(2);
        var final = Read(activityPath);
        final.Events.Should().HaveCount(3);
        final.Events[^1].Action.Should().Be("sessionStopped");
    }

    [Fact]
    public async Task Writer_ShouldPublishControlsFirst_AndSurfaceFailuresWithoutStoppingLaterSnapshots()
    {
        using var temp = new TempDirectory();
        var activityPath = temp.Combine("Fault.activity.json");
        var controlsPath = temp.Combine("Fault.controls.json");
        var failStage = "controls";
        using var writer = new Service_WorkflowScreenshotActivityWriter((path, _) =>
        {
            if (failStage == "controls" && path.EndsWith(".controls.json", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Simulated controls failure.");
            }

            if (failStage == "activity" && path.EndsWith(".activity.json", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Simulated activity failure.");
            }
        });

        writer.Invoking(item => item.EnqueueAsync(Snapshot(1), Controls("c1"), activityPath, controlsPath, 1, false).GetAwaiter().GetResult())
            .Should().Throw<IOException>();
        File.Exists(activityPath).Should().BeFalse();
        writer.FailedSnapshots.Should().Be(1);
        writer.LastErrorStage.Should().Be("controls");
        writer.LastError.Should().Contain("Simulated controls failure");

        failStage = "activity";
        writer.Invoking(item => item.EnqueueAsync(Snapshot(2), Controls("c1"), activityPath, controlsPath, 2, false).GetAwaiter().GetResult())
            .Should().Throw<IOException>();
        File.Exists(controlsPath).Should().BeTrue();
        File.Exists(activityPath).Should().BeFalse();
        writer.FailedSnapshots.Should().Be(2);
        writer.LastErrorStage.Should().Be("activity");

        failStage = "none";
        await writer.EnqueueAsync(Snapshot(3), Controls("c1"), activityPath, controlsPath, 3, false);
        Read(activityPath).Events.Should().HaveCount(3);
        writer.SnapshotsWritten.Should().Be(1);
        writer.BytesWritten.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task DelayedWriteAcrossStop_ShouldKeepFinalTerminalSnapshotLast_AndNotLeakIntoNextSession()
    {
        using var temp = new TempDirectory();
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var session = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
        session.Start(temp.Path, "TestApp", "Delayed Stop Flow");
        session.RegisterControl(new Model_WorkflowScreenshotControlDescriptor
        {
            Type = "Button",
            Name = "Preview",
            AutomationId = "Training.Preview",
            ClassName = "Button",
            Bounds = [1, 2, 3, 4],
            WindowLabel = "Training",
        });
        session.AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.Interaction, "invoke", configure: item => item.ControlId = "c1");
        session.AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.Interaction, "invoke", configure: item => item.ControlId = "c1");

        using var firstWriteStarted = new ManualResetEventSlim(false);
        using var releaseFirstWrite = new ManualResetEventSlim(false);
        var blockFirst = 1;
        session.WriteFaultInjector = (path, _) =>
        {
            if (path.EndsWith(".activity.json", StringComparison.OrdinalIgnoreCase)
                && Interlocked.Exchange(ref blockFirst, 0) == 1)
            {
                firstWriteStarted.Set();
                releaseFirstWrite.Wait(TimeSpan.FromSeconds(10));
            }
        };

        var saveTask = Task.Run(session.SaveActivityLog);
        firstWriteStarted.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
        var stopTask = Task.Run(session.Stop);
        Thread.Sleep(100);
        releaseFirstWrite.Set();
        await Task.WhenAll(saveTask, stopTask).WaitAsync(TimeSpan.FromSeconds(10));

        var paths = workspace.GetPaths(temp.Path, "Delayed Stop Flow");
        var final = Read(paths.ActivityLogFilePath);
        final.Events.Select(item => item.Sequence).Should().Equal(Enumerable.Range(1, final.Events.Count).Select(value => (long)value));
        final.Events[^1].Action.Should().Be("sessionStopped");
        final.Completion.Should().Be(Enum_WorkflowScreenshotWorkflowCompletion.Incomplete);
        final.Events.Count(item => item.Action == "sessionStopped").Should().Be(1);

        var nextSession = new Service_WorkflowScreenshotSession(workspace, new Service_WorkflowScreenshotManifestStore());
        nextSession.Start(temp.Path, "TestApp", "Next Session Flow");
        nextSession.AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.App, "sessionStartedExtra");
        nextSession.Stop();
        var nextPaths = workspace.GetPaths(temp.Path, "Next Session Flow");
        var next = Read(nextPaths.ActivityLogFilePath);
        next.Events.Select(item => item.Sequence).Should().Equal([1L, 2L, 3L]);
        next.Events[0].Action.Should().Be("sessionStarted");
        next.Events[^1].Action.Should().Be("sessionStopped");
        File.ReadAllText(nextPaths.ActivityLogFilePath).Should().NotContain("Delayed Stop Flow");
        File.ReadAllText(nextPaths.ControlsFilePath).Should().NotContain("Training.Preview");
        Read(paths.ActivityLogFilePath).Should().BeEquivalentTo(final);
    }

    [Fact]
    public async Task ThirtyMinuteSyntheticRun_ShouldKeepQueueBounded_AndReportMeasurements()
    {
        using var temp = new TempDirectory();
        var started = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        const int totalEvents = 1800; // one semantic event per second for 30 simulated minutes
        var events = new List<Model_WorkflowScreenshotActivityEvent>(totalEvents + 1)
        {
            new()
            {
                Sequence = 1,
                TimestampUtc = started,
                ElapsedMs = 0,
                Category = Enum_WorkflowScreenshotActivityCategory.App,
                Action = "sessionStarted",
            },
        };
        var activityPath = temp.Combine("Synthetic30m.activity.json");
        var controlsPath = temp.Combine("Synthetic30m.controls.json");
        var controls = Controls("c1");

        using var writer = new Service_WorkflowScreenshotActivityWriter { WriteDelay = TimeSpan.FromMilliseconds(1) };
        var maxEnqueue = TimeSpan.Zero;
        var enqueueTotal = Stopwatch.StartNew();
        for (var second = 1; second < totalEvents; second++)
        {
            events.Add(new Model_WorkflowScreenshotActivityEvent
            {
                Sequence = events.Count + 1,
                TimestampUtc = started.AddSeconds(second),
                ElapsedMs = second * 1000,
                Category = Enum_WorkflowScreenshotActivityCategory.Interaction,
                Action = "invoke",
                ControlId = "c1",
                Key = second % 5 == 0 ? "Tab" : null,
            });
            var snapshot = new Model_WorkflowScreenshotActivityLog
            {
                SchemaVersion = 2,
                WorkflowName = "Synthetic 30m",
                AppName = "TestApp",
                StartedAtUtc = started,
                Events = [.. events],
            };
            var enqueueWatch = Stopwatch.StartNew();
            var pending = writer.EnqueueAsync(snapshot, controls, activityPath, controlsPath, second, terminal: false);
            enqueueWatch.Stop();
            if (enqueueWatch.Elapsed > maxEnqueue)
            {
                maxEnqueue = enqueueWatch.Elapsed;
            }

            _ = pending;
        }

        enqueueTotal.Stop();

        events.Add(new Model_WorkflowScreenshotActivityEvent
        {
            Sequence = events.Count + 1,
            TimestampUtc = started.AddSeconds(totalEvents),
            ElapsedMs = totalEvents * 1000,
            Category = Enum_WorkflowScreenshotActivityCategory.App,
            Action = "sessionStopped",
        });
        var terminalSnapshot = new Model_WorkflowScreenshotActivityLog
        {
            SchemaVersion = 2,
            WorkflowName = "Synthetic 30m",
            AppName = "TestApp",
            StartedAtUtc = started,
            Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete,
            Events = events,
        };
        var stopWatch = Stopwatch.StartNew();
        await writer.EnqueueAsync(terminalSnapshot, controls, activityPath, controlsPath, totalEvents + 1, terminal: true);
        stopWatch.Stop();

        var final = Read(activityPath);
        final.Events.Should().HaveCount(events.Count);
        final.Events[^1].Action.Should().Be("sessionStopped");
        final.Events.Select(item => item.Sequence).Should().Equal(Enumerable.Range(1, events.Count).Select(value => (long)value));

        // Baseline: the previous synchronous approach rewrote the full growing snapshot per event.
        const int baselineEvents = 180;
        var baselinePath = temp.Combine("Baseline.activity.json");
        var baselineEventsList = events.Take(baselineEvents).ToList();
        var baselineWatch = Stopwatch.StartNew();
        long baselineBytes = 0;
        for (var index = 1; index <= baselineEvents; index++)
        {
            var baselineSnapshot = new Model_WorkflowScreenshotActivityLog
            {
                SchemaVersion = 2,
                WorkflowName = "Synthetic 30m",
                AppName = "TestApp",
                StartedAtUtc = started,
                Events = baselineEventsList.Take(index).ToList(),
            };
            var json = JsonSerializer.Serialize(baselineSnapshot, WorkflowScreenshotJson.Options);
            File.WriteAllText(baselinePath, json);
            baselineBytes += System.Text.Encoding.UTF8.GetByteCount(json);
        }

        baselineWatch.Stop();

        writer.PeakPendingSnapshots.Should().BeLessThanOrEqualTo(2);
        writer.CoalescedSnapshots.Should().BeGreaterThan(0);
        writer.SnapshotsWritten.Should().BeLessThan(totalEvents);
        maxEnqueue.Should().BeLessThan(TimeSpan.FromMilliseconds(100));
        stopWatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
        Console.WriteLine(
            "D03.04 synthetic 30-minute run: events={0} enqueue-loop={1:F1}ms max-enqueue={2:F2}ms peak-queue={3} coalesced={4} snapshots-written={5} bytes-written={6} stop-latency={7:F1}ms; baseline(sync {8} writes)={9:F1}ms {10} bytes",
            events.Count,
            enqueueTotal.Elapsed.TotalMilliseconds,
            maxEnqueue.TotalMilliseconds,
            writer.PeakPendingSnapshots,
            writer.CoalescedSnapshots,
            writer.SnapshotsWritten,
            writer.BytesWritten,
            stopWatch.Elapsed.TotalMilliseconds,
            baselineEvents,
            baselineWatch.Elapsed.TotalMilliseconds,
            baselineBytes);
    }
}
