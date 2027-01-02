using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using FluentAssertions;
using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;
using SkiaSharp;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.WinUI.Tests.Unit;

/// <summary>
/// Pins the settled-frame integration of automatic capture on UI change: the per-window settling
/// loop, the final-candidate filter and interactive exception, the timeout warning, the generation
/// and Stop guards, the untouched single-sample triggers and the live session settling state.
/// </summary>
public sealed class Service_WorkflowScreenshots_SettledAutoCaptureTests : IDisposable
{
    private const string OutputFolder = "captures";
    private const string WorkflowName = "Settled Flow";
    private const string WindowTitle = "Test Window";
    private const int FrameSize = 100;

    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "MTM_WinUI3_Library",
        "Workflow_Screenshots_WinUI_Tests",
        Guid.NewGuid().ToString("N"));

    private readonly MutableSettingsStore _settings = new();
    private readonly Service_WorkflowScreenshotWorkspace _workspace = new();
    private readonly Service_WorkflowScreenshotSession _session;
    private readonly SyntheticCapture _capture = new();
    private readonly FakeSettlingClock _clock = new();
    private readonly SettleWaits _waits;
    private readonly Service_WorkflowScreenshots _service;
    private readonly string _rawDirectory;
    private readonly string _manifestPath;
    private readonly string _activityLogPath;

    private static readonly IntPtr HostWindow = new(0x1001);
    private static readonly IntPtr SecondWindow = new(0x2002);

    private readonly byte[] _frame = Frame(0);

    public Service_WorkflowScreenshots_SettledAutoCaptureTests()
    {
        Directory.CreateDirectory(_root);
        _settings.Settings.RepoRootOverride = _root;
        _settings.Settings.OutputFolderRelativePath = OutputFolder;
        _session = new Service_WorkflowScreenshotSession(_workspace, new Service_WorkflowScreenshotManifestStore());
        var started = _session.Start(_root, "TestApp", WorkflowName, OutputFolder);
        started.Success.Should().BeTrue(started.Error);
        var paths = _session.Paths;
        paths.Should().NotBeNull();
        _rawDirectory = paths!.RawDirectory;
        _manifestPath = paths.ManifestFilePath;
        _activityLogPath = paths.ActivityLogFilePath;
        _capture.Windows = [HostWindow];
        _capture.Titles[HostWindow] = WindowTitle;
        _waits = new SettleWaits(_clock);
        _service = new Service_WorkflowScreenshots(
            _settings,
            _workspace,
            _session,
            _capture,
            new Service_WorkflowScreenshotImageDiff(),
            new Service_WorkflowScreenshotWindowHooks(),
            new Service_WorkflowScreenshotUiObserver(),
            new Model_WorkflowScreenshotLibraryOptions { AppName = "TestApp" });
        _service.HostWindowHandle = HostWindow;
        _service.SettlingTimeProvider = _clock;
        _service.SettlingDelayAsync = _waits.Wait;
    }

    [Fact]
    public void UiActivity_ShouldSaveNothingBeforeTheFifthMatchingSample_AndOneCaptureAt3500Ms()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        var atEachSample = new List<SampleSnapshot>();
        _capture.OnSettlingSample = (_, sample) => atEachSample.Add(Snapshot(sample));

        _service.OnUiActivityDetected(HostWindow);

        atEachSample.Should().HaveCount(5);
        atEachSample.Should().OnlyContain(snapshot =>
            snapshot.Steps == 0 && snapshot.DiskSteps == 0 && snapshot.Files == 0 && snapshot.SavedEvents == 0);
        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);
        DiskSteps().Should().Be(1);
        RawFileCount().Should().Be(1);
        SavedEventCount().Should().Be(1);
        _session.Manifest!.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.UiChange);
        _waits.Delays.Should().Equal(Enumerable.Repeat(TimeSpan.FromMilliseconds(700), 5));
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(3500));
    }

    [Fact]
    public void SettlingLoop_ShouldSpaceEachSampleByTheSettleDelay_AndSaveOneFrameOnTheFifthSample()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        var times = new List<TimeSpan>();
        _capture.SettlingFrame = (_, _) => _frame;
        _capture.OnSettlingSample = (_, sample) => times.Add(_clock.Elapsed);

        _service.OnUiActivityDetected(HostWindow);

        times.Should().Equal(
            TimeSpan.FromMilliseconds(700),
            TimeSpan.FromMilliseconds(1400),
            TimeSpan.FromMilliseconds(2100),
            TimeSpan.FromMilliseconds(2800),
            TimeSpan.FromMilliseconds(3500));
        _session.StepCount.Should().Be(1);
    }

    [Fact]
    public void SettlingLoop_ShouldClampTheSettleDelayTo100Ms_ForASettingBelowTheRange()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 50);
        var times = new List<TimeSpan>();
        _capture.SettlingFrame = (_, _) => _frame;
        _capture.OnSettlingSample = (_, _) => times.Add(_clock.Elapsed);

        _service.OnUiActivityDetected(HostWindow);

        _waits.Delays.Should().Equal(Enumerable.Repeat(TimeSpan.FromMilliseconds(100), 5));
        times.Should().Equal(
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(200),
            TimeSpan.FromMilliseconds(300),
            TimeSpan.FromMilliseconds(400),
            TimeSpan.FromMilliseconds(500));
        _session.StepCount.Should().Be(1);
    }

    [Fact]
    public void SettlingLoop_ShouldClampTheSettleDelayTo5000Ms_ForASettingAboveTheRange()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 9000);
        _capture.SettlingFrame = (_, _) => _frame;

        _service.OnUiActivityDetected(HostWindow);

        _waits.Delays.Should().Equal(
            TimeSpan.FromMilliseconds(5000),
            TimeSpan.FromMilliseconds(5000));
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(10000));
        WarningEventCount().Should().Be(1);
        _session.StepCount.Should().Be(1);
    }

    [Fact]
    public void SettlingLoop_ShouldWriteNothingWhileFramesChange_AndSaveOnceOnTheFifthMatchingSample()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, sample) => sample <= 3 ? Frame(sample * 16) : Frame(64);
        var snapshots = new List<SampleSnapshot>();
        _capture.OnSettlingSample = (_, sample) => snapshots.Add(Snapshot(sample));

        _service.OnUiActivityDetected(HostWindow);

        snapshots.Should().HaveCount(8);
        snapshots.Take(7).Should().OnlyContain(snapshot =>
            snapshot.Steps == 0 && snapshot.DiskSteps == 0 && snapshot.Files == 0 && snapshot.SavedEvents == 0);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(5600));
        _session.StepCount.Should().Be(1);
        RawFileCount().Should().Be(1);
        SavedEventCount().Should().Be(1);
    }

    [Fact]
    public void SettlingLoop_ShouldRestartTheMatchCountOnAnEmptyOrUnreadableSample_AndNeverSaveIt()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, sample) => sample switch
        {
            3 => null,
            6 => null,
            _ => _frame,
        };
        _capture.SettlingError = (_, sample) => sample == 6
            ? new InvalidOperationException("Synthetic unreadable capture.")
            : null;

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(11);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(7700));
        _session.StepCount.Should().Be(1);
        var saved = Directory.GetFiles(_rawDirectory, "*.png").Should().ContainSingle().Subject;
        File.ReadAllBytes(saved).Should().Equal(_frame);
    }

    [Fact]
    public void SettlingLoop_ShouldTreatAResizedFrameAsADifference()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, sample) => sample <= 3 ? Frame(0) : Frame(0, size: 80);

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(8);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(5600));
        _session.StepCount.Should().Be(1);
    }

    [Fact]
    public async Task PollTick_ShouldNotRestartOrExtendASettlingRun_ButKeepItsBaseline()
    {
        var desktop = GetDesktopWindow();
        desktop.Should().NotBe(IntPtr.Zero);
        _capture.Windows = [desktop];
        _capture.Titles[desktop] = WindowTitle;
        _service.HostWindowHandle = desktop;
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _capture.OtherFrame = (_, sample) => Frame(sample * 3);
        _waits.Pause = true;

        _service.OnUiActivityDetected(desktop);
        _waits.ReleaseSamples(3);
        _capture.SettlingSampleCount(desktop).Should().Be(3);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2100));
        var generation = _service.CurrentSessionGeneration;

        await _service.RunUiPollTickAsync(generation);
        await _service.RunUiPollTickAsync(generation);

        _capture.OtherSampleCount(desktop).Should().Be(2);
        _capture.SettlingSampleCount(desktop).Should().Be(3);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2100));
        _waits.Delays.Should().HaveCount(4);
        _waits.PendingCount.Should().Be(1);
        _service.IsSettling.Should().BeTrue();

        _waits.ReleaseSamples(2);

        _capture.SettlingSampleCount(desktop).Should().Be(5);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(3500));
        _waits.Delays.Should().HaveCount(5);
        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);
        SavedEventCount().Should().Be(1);
    }

    [Fact]
    public async Task SettledCandidate_ShouldEndBelowThreshold_AndLeaveTheSavedFrameSnapshotUnchanged()
    {
        UseSettings(settings => settings.AutoCaptureMinimumChangePercent = 1.5);
        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        _session.StepCount.Should().Be(1);
        _capture.SettlingFrame = (_, _) => Frame(3);

        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold);
        _session.StepCount.Should().Be(1);
        RawFileCount().Should().Be(1);
        SavedEventCount().Should().Be(1);

        _capture.SettlingFrame = (_, _) => Frame(12);
        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.Saved);
        _session.StepCount.Should().Be(2);
        SavedEventCount().Should().Be(2);
    }

    [Fact]
    public async Task SettledCandidate_ShouldSaveAndUpdateTheSnapshot_WhenItClearsTheMinimumChange()
    {
        UseSettings(settings => settings.AutoCaptureMinimumChangePercent = 1.5);
        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        var candidate = Frame(19);
        _capture.SettlingFrame = (_, _) => candidate;

        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.Saved);
        _session.StepCount.Should().Be(2);
        var saved = Directory.GetFiles(_rawDirectory, "*.png").OrderBy(path => path).Last();
        File.ReadAllBytes(saved).Should().Equal(candidate);

        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold);
        _session.StepCount.Should().Be(2);
        RawFileCount().Should().Be(2);
    }

    [Fact]
    public async Task SettledCandidate_ShouldSaveSmallInteractiveChanges_AndOnlyForAnInteractiveActivity()
    {
        UseSettings(settings => settings.AutoCaptureMinimumChangePercent = 1.5);
        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        _capture.SettlingFrame = (_, _) => Frame(1);

        _service.OnInteractiveActivityDetected();

        _session.StepCount.Should().Be(2);

        _capture.SettlingFrame = (_, _) => Frame(2);
        _service.OnPopupActivityDetected(IntPtr.Zero);

        _session.StepCount.Should().Be(3);

        _capture.SettlingFrame = (_, _) => Frame(3);
        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold);
        _session.StepCount.Should().Be(3);
    }

    [Fact]
    public async Task SettledCapture_ShouldOnlySaveTheFinalCandidate_AndNeverAnIntermediateFrame()
    {
        UseSettings(settings => settings.AutoCaptureMinimumChangePercent = 1.5);
        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        var candidate = Frame(75);
        _capture.SettlingFrame = (_, sample) => sample switch
        {
            1 => Frame(30),
            2 => Frame(45),
            3 => Frame(60),
            _ => candidate,
        };

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(8);
        _session.StepCount.Should().Be(2);
        RawFileCount().Should().Be(2);
        SavedEventCount().Should().Be(2);
        var saved = Directory.GetFiles(_rawDirectory, "*.png").OrderBy(path => path).Last();
        File.ReadAllBytes(saved).Should().Equal(candidate);
    }

    [Fact]
    public void Timeout_ShouldRecordOneWarning_AndSubmitTheLastValidCandidate_AtTheTwentiethAttempt()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 100);
        _capture.SettlingFrame = (_, sample) => sample % 2 == 0 ? Frame(10) : Frame(60);

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(20);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2000));
        WarningEventCount().Should().Be(1);
        var warning = WarningEvents().Should().ContainSingle().Subject;
        warning.Category.Should().Be(Enum_WorkflowScreenshotActivityCategory.App);
        warning.Action.Should().Be("log");
        warning.Message.Should().Contain(WindowTitle).And.Contain("20");
        _service.IsCapturing.Should().BeTrue();
        _session.IsActive.Should().BeTrue();
        _session.StepCount.Should().Be(1);
        SavedEventCount().Should().Be(1);
    }

    [Fact]
    public void Timeout_ShouldEndAtTheTenSecondLimit_WithA700MsDelay()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, sample) => sample % 2 == 0 ? Frame(10) : Frame(60);

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(14);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(9800));
        WarningEvents().Should().ContainSingle().Subject.Message.Should().Contain("14");
        _session.StepCount.Should().Be(1);
        SavedEventCount().Should().Be(1);
    }

    [Fact]
    public void Timeout_ShouldSubmitTheEarlierValidFrame_WhenOnlyEmptyCapturesFollow()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 100);
        var earlier = Frame(20);
        _capture.SettlingFrame = (_, sample) => sample == 1 ? earlier : null;

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(20);
        WarningEvents().Should().ContainSingle().Subject.Message.Should().Contain("20");
        _session.StepCount.Should().Be(1);
        var saved = Directory.GetFiles(_rawDirectory, "*.png").Should().ContainSingle().Subject;
        File.ReadAllBytes(saved).Should().Equal(earlier);
    }

    [Fact]
    public void Timeout_ShouldSaveNothingAndPersistTheWarning_WhenNoValidFrameWasCaptured()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 100);
        _capture.SettlingFrame = (_, _) => null;

        _service.OnUiActivityDetected(HostWindow);

        RawFileCount().Should().Be(0);
        DiskSteps().Should().Be(0);
        _session.StepCount.Should().Be(0);
        SavedEventCount().Should().Be(0);
        var warning = WarningEvents().Should().ContainSingle().Subject;
        warning.Message.Should().Contain(WindowTitle).And.Contain("20");

        var persisted = PersistedActivityLog();
        persisted.GetProperty("schemaVersion").GetInt32().Should().Be(2);
        var record = persisted.GetProperty("events").EnumerateArray()
            .Should().ContainSingle(entry =>
                entry.GetProperty("action").GetString() == "log"
                && entry.GetProperty("category").GetString() == "App"
                && entry.GetProperty("severity").GetString() == "Warning").Subject;
        record.GetProperty("message").GetString().Should().Contain(WindowTitle).And.Contain("20");
        _service.IsCapturing.Should().BeTrue();
    }

    [Fact]
    public void TwoWindows_ShouldSettleIndependently_EachSavingItsOwnFrame()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.Windows = [HostWindow, SecondWindow];
        _capture.Titles[SecondWindow] = "Second Window";
        _capture.SettlingFrame = (window, _) => window == HostWindow ? Frame(20) : Frame(60);
        _waits.Pause = true;

        _service.OnUiActivityDetected(HostWindow);
        _service.OnUiActivityDetected(SecondWindow);
        _waits.Drain();

        _capture.SettlingSampleCount(HostWindow).Should().Be(5);
        _capture.SettlingSampleCount(SecondWindow).Should().Be(5);
        _waits.Delays.Should().HaveCount(10);
        WarningEventCount().Should().Be(0);
        _session.StepCount.Should().Be(2);
        _service.IsSettling.Should().BeFalse();
        Directory.GetFiles(_rawDirectory, "*.png")
            .Select(File.ReadAllBytes)
            .Should().Contain(bytes => bytes.SequenceEqual(Frame(20)))
            .And.Contain(bytes => bytes.SequenceEqual(Frame(60)));
    }

    [Fact]
    public void NewActivityForOneWindow_ShouldRestartOnlyThatWindow()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.Windows = [HostWindow, SecondWindow];
        _capture.Titles[SecondWindow] = "Second Window";
        _capture.SettlingFrame = (window, _) => window == HostWindow ? Frame(20) : Frame(60);
        _waits.Pause = true;

        _service.OnUiActivityDetected(HostWindow);
        _service.OnUiActivityDetected(SecondWindow);
        _waits.ReleaseSamples(3);
        _capture.SettlingSampleCount(HostWindow).Should().Be(2);
        _capture.SettlingSampleCount(SecondWindow).Should().Be(1);

        _service.OnUiActivityDetected(HostWindow);

        _capture.SettlingSampleCount(HostWindow).Should().Be(2);
        _capture.SettlingSampleCount(SecondWindow).Should().Be(1);
        _service.SettlingPolicy.IsRunning(HostWindow).Should().BeTrue();
        _service.SettlingPolicy.IsRunning(SecondWindow).Should().BeTrue();

        _waits.Drain();

        _capture.SettlingSampleCount(HostWindow).Should().Be(7);
        _capture.SettlingSampleCount(SecondWindow).Should().Be(5);
        WarningEventCount().Should().Be(0);
        _session.StepCount.Should().Be(2);
        _service.IsSettling.Should().BeFalse();
    }

    [Fact]
    public void StaleGeneration_ShouldBeIgnored_WithoutSavingOrLogging()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;
        _waits.IgnoreCancellation = true;

        _service.OnUiActivityDetected(HostWindow);
        _waits.Release();
        _capture.SettlingSampleCount(HostWindow).Should().Be(1);

        _service.OnUiActivityDetected(HostWindow);
        _waits.Release();

        _capture.SettlingSampleCount(HostWindow).Should().Be(1);
        _session.StepCount.Should().Be(0);
        SavedEventCount().Should().Be(0);
        WarningEventCount().Should().Be(0);
        _service.IsSettling.Should().BeTrue();
        _service.SettlingPolicy.Observe(HostWindow, 1, _frame).Outcome
            .Should().Be(Enum_WorkflowScreenshotSettleOutcome.Superseded);

        _waits.Drain();

        _capture.SettlingSampleCount(HostWindow).Should().Be(6);
        _session.StepCount.Should().Be(1);
        SavedEventCount().Should().Be(1);
    }

    [Fact]
    public async Task CaptureGate_ShouldStayFreeWhileASettleDelayIsWaited()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _capture.OtherFrame = (_, sample) => sample == 1 ? Frame(0) : Frame(30);
        _waits.Pause = true;
        _service.OnUiActivityDetected(HostWindow);

        var manual = _service.CaptureNowAsync();
        (await Task.WhenAny(manual, Task.Delay(5000))).Should().BeSameAs(manual);
        (await manual).Should().BeTrue();
        _session.StepCount.Should().Be(1);
        _session.Manifest!.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.Manual);
        _capture.SettlingSampleCount(HostWindow).Should().Be(0);

        var step = _service.NotifyWorkflowStepAsync("Step one");
        (await Task.WhenAny(step, Task.Delay(5000))).Should().BeSameAs(step);
        await step;
        _session.StepCount.Should().Be(2);
        _session.Manifest!.Steps[1].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep);
        _capture.SettlingSampleCount(HostWindow).Should().Be(0);

        _waits.Drain();

        _service.IsSettling.Should().BeFalse();
        _waits.Delays.Should().HaveCountGreaterThanOrEqualTo(1);
        WarningEventCount().Should().Be(0);
    }

    [Fact]
    public async Task StopSession_ShouldEndRunsInFlight_WithoutSavingLoggingOrAnnouncing()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;
        _service.OnUiActivityDetected(HostWindow);
        _waits.ReleaseSamples(2);
        _capture.SettlingSampleCount(HostWindow).Should().Be(2);

        await _service.StopSessionAsync();
        _waits.Drain();

        _service.IsSettling.Should().BeFalse();
        _service.IsCapturing.Should().BeFalse();
        _service.LastSavedCapture.Should().BeNull();
        _service.LastStepOutcome.Should().NotBe(Enum_WorkflowScreenshotCaptureOutcome.Saved);
        RawFileCount().Should().Be(0);
        DiskSteps().Should().Be(0);
        PersistedSavedEvents().Should().Be(0);
        _capture.SettlingSampleCount(HostWindow).Should().Be(2);
    }

    [Fact]
    public async Task ClosedWindow_ShouldHaveItsRunForgotten_SoAReusedHandleStartsFresh()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;
        _service.OnUiActivityDetected(HostWindow);
        _waits.ReleaseSamples(2);
        _capture.SettlingSampleCount(HostWindow).Should().Be(2);

        _capture.Windows = [];
        await _service.RunUiPollTickAsync(_service.CurrentSessionGeneration);

        _service.IsSettling.Should().BeFalse();
        _service.SettlingPolicy.IsRunning(HostWindow).Should().BeFalse();
        WarningEventCount().Should().Be(0);
        _session.StepCount.Should().Be(0);

        _capture.Windows = [HostWindow];
        _service.OnUiActivityDetected(HostWindow);
        _waits.Drain();

        _capture.SettlingSampleCount(HostWindow).Should().Be(7);
        _session.StepCount.Should().Be(1);
        WarningEventCount().Should().Be(0);
        _service.IsSettling.Should().BeFalse();
    }

    [Fact]
    public void SwitchingAutomaticCaptureOff_ShouldEndARunInFlight_WithoutSaving()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;
        _service.OnUiActivityDetected(HostWindow);
        _waits.ReleaseSamples(2);
        _capture.SettlingSampleCount(HostWindow).Should().Be(2);

        UseSettings(settings => settings.AutoCaptureOnUiChange = false);
        _waits.Drain();

        _service.IsSettling.Should().BeFalse();
        _waits.PendingCount.Should().Be(0);
        RawFileCount().Should().Be(0);
        _session.StepCount.Should().Be(0);
        WarningEventCount().Should().Be(0);

        _service.OnUiActivityDetected(HostWindow);

        _service.IsSettling.Should().BeFalse();
        _waits.PendingCount.Should().Be(0);
        _capture.SettlingSampleCount(HostWindow).Should().Be(2);
    }

    [Fact]
    public async Task SessionStart_ShouldTakeOneSampleAndSaveWithItsTrigger_WithoutStartingASettlingRun()
    {
        _capture.SettlingFrame = (_, sample) => Frame(sample * 10);
        _capture.OtherFrame = (_, _) => Frame(0);

        await _service.RunInitialCaptureAsync(_service.CurrentSessionGeneration);

        _capture.OtherSampleCount(HostWindow).Should().Be(1);
        _capture.SettlingSampleCount(HostWindow).Should().Be(0);
        _waits.Delays.Should().BeEmpty();
        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);
        _session.Manifest!.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.SessionStart);
        await _service.StopSessionAsync();
    }

    [Fact]
    public async Task WorkflowStep_ShouldTakeOneSampleAndSaveWithItsTrigger()
    {
        _capture.SettlingFrame = (_, sample) => Frame(sample * 10);
        _capture.OtherFrame = (_, _) => Frame(0);

        await _service.NotifyWorkflowStepAsync("Step one");

        _capture.OtherSampleCount(HostWindow).Should().Be(1);
        _capture.SettlingSampleCount(HostWindow).Should().Be(0);
        _waits.Delays.Should().BeEmpty();
        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);
        _session.Manifest!.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep);
    }

    [Fact]
    public async Task ManualCapture_ShouldTakeOneSampleAndSaveWithItsTrigger_AndLeaveASettlingRunAlone()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 100);
        _capture.SettlingFrame = (_, sample) => sample % 2 == 0 ? Frame(10) : Frame(60);
        _capture.OtherFrame = (_, _) => Frame(0);
        _waits.Pause = true;
        _service.OnUiActivityDetected(HostWindow);

        (await _service.CaptureNowAsync()).Should().BeTrue();

        _capture.OtherSampleCount(HostWindow).Should().Be(1);
        _capture.SettlingSampleCount(HostWindow).Should().Be(0);
        _session.StepCount.Should().Be(1);
        _session.Manifest!.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.Manual);
        _service.IsSettling.Should().BeTrue();
        _waits.PendingCount.Should().Be(1);

        _waits.Drain();

        _capture.SettlingSampleCount(HostWindow).Should().Be(20);
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2000));
        WarningEventCount().Should().Be(1);
        _session.StepCount.Should().Be(2);
    }

    [Fact]
    public void UiActivity_ShouldStartNoSettlingRun_WhenAutomaticCaptureIsOff()
    {
        UseSettings(settings => settings.AutoCaptureOnUiChange = false);
        _capture.SettlingFrame = (_, _) => _frame;

        _service.OnUiActivityDetected(HostWindow);

        _service.IsSettling.Should().BeFalse();
        _waits.Delays.Should().BeEmpty();
        _capture.SettlingSampleCount(HostWindow).Should().Be(0);
        _session.StepCount.Should().Be(0);
    }

    [Fact]
    public void SettlingState_ShouldShowBesideAnUnchangedSavedStepCount_AndClearWhenTheRunSettles()
    {
        for (var index = 0; index < 4; index++)
        {
            _session.SaveCapture(_frame, Enum_WorkflowScreenshotCaptureTrigger.Manual, $"Step {index + 1}", WindowTitle)
                .Should().NotBeNull();
        }

        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        using var viewModel = new ViewModel_WorkflowScreenshots_Initialize(_service, _settings, _workspace);
        viewModel.ActiveSummary.Should().Contain("Saved steps: 4");
        var activePath = viewModel.ActivePath;
        var stateChanges = 0;
        _service.StateChanged += (_, _) => stateChanges++;
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;

        _service.OnUiActivityDetected(HostWindow);

        _service.IsSettling.Should().BeTrue();
        stateChanges.Should().Be(1);
        viewModel.SettlingVisibility.Should().Be(Visibility.Visible);
        viewModel.SettlingSummary.Should().NotBeNullOrWhiteSpace();
        var settlingSummary = viewModel.SettlingSummary;

        _waits.ReleaseSamples(3);

        stateChanges.Should().Be(1);
        viewModel.SettlingSummary.Should().Be(settlingSummary);
        viewModel.SettlingVisibility.Should().Be(Visibility.Visible);
        viewModel.ActiveSummary.Should().Contain("Saved steps: 4");
        viewModel.ActivePath.Should().Be(activePath);

        _waits.ReleaseSamples(2);

        _service.IsSettling.Should().BeFalse();
        viewModel.SettlingVisibility.Should().Be(Visibility.Collapsed);
        viewModel.ActiveSummary.Should().Contain("Saved steps: 5");
        viewModel.ActivePath.Should().Be(activePath);
        SavedEventCount().Should().Be(5);
    }

    [Fact]
    public void ActiveSummary_ShouldChangeOnceAtTheCommittedCapture_AndNeverWhileFramesAreSampled()
    {
        for (var index = 0; index < 4; index++)
        {
            _session.SaveCapture(_frame, Enum_WorkflowScreenshotCaptureTrigger.Manual, $"Step {index + 1}", WindowTitle)
                .Should().NotBeNull();
        }

        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        using var viewModel = new ViewModel_WorkflowScreenshots_Initialize(_service, _settings, _workspace);
        var summaryChanges = new List<string>();
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ViewModel_WorkflowScreenshots_Initialize.ActiveSummary))
            {
                summaryChanges.Add(viewModel.ActiveSummary);
            }
        };
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;

        _service.OnUiActivityDetected(HostWindow);
        viewModel.SettlingVisibility.Should().Be(Visibility.Visible);
        summaryChanges.Should().BeEmpty();

        _waits.ReleaseSamples(3);
        summaryChanges.Should().BeEmpty();
        viewModel.ActiveSummary.Should().Contain("Saved steps: 4");

        _waits.ReleaseSamples(2);

        summaryChanges.Should().ContainSingle().Which.Should().Contain("Saved steps: 5");
        viewModel.SettlingVisibility.Should().Be(Visibility.Collapsed);
    }

    [Fact]
    public async Task SettlingState_ShouldNotAnnounce_WhenATimedOutCandidateIsFilteredOut()
    {
        for (var index = 0; index < 3; index++)
        {
            _session.SaveCapture(_frame, Enum_WorkflowScreenshotCaptureTrigger.Manual, $"Step {index + 1}", WindowTitle)
                .Should().NotBeNull();
        }

        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        _session.StepCount.Should().Be(4);
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 100);
        using var viewModel = new ViewModel_WorkflowScreenshots_Initialize(_service, _settings, _workspace);
        _capture.SettlingFrame = (_, sample) => sample % 2 == 0 ? Frame(3) : Frame(6);

        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold);
        _service.LastSavedCapture!.Step.StepNumber.Should().Be(4);
        _session.StepCount.Should().Be(4);
        SavedEventCount().Should().Be(4);
        WarningEventCount().Should().Be(1);
        viewModel.ActiveSummary.Should().Contain("Saved steps: 4");
        viewModel.SettlingVisibility.Should().Be(Visibility.Collapsed);
        _service.IsSettling.Should().BeFalse();
    }

    [Fact]
    public async Task StoppingTheSession_ShouldClearTheSettlingState()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        using var viewModel = new ViewModel_WorkflowScreenshots_Initialize(_service, _settings, _workspace);
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;
        _service.OnUiActivityDetected(HostWindow);
        _waits.ReleaseSamples(2);
        viewModel.Refresh();
        viewModel.SettlingVisibility.Should().Be(Visibility.Visible);

        await _service.StopSessionAsync();

        _service.IsSettling.Should().BeFalse();
        viewModel.SettlingVisibility.Should().Be(Visibility.Collapsed);
        viewModel.IdleVisibility.Should().Be(Visibility.Visible);
    }

    [Fact]
    public void SessionWindowOpen_ShouldIgnoreEventsWithoutAWindow_AndSettleHostNamedActivity()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 700);
        _capture.SettlingFrame = (_, _) => _frame;
        _waits.Pause = true;
        _service.SessionWindowOpenForTests = true;

        _service.OnUiActivityDetected();
        _service.OnInteractiveActivityDetected();

        _service.IsSettling.Should().BeFalse();
        _waits.Delays.Should().BeEmpty();
        _session.StepCount.Should().Be(0);

        _service.OnUiActivityDetected(HostWindow);

        _service.IsSettling.Should().BeTrue();
        _waits.Delays.Should().Equal(TimeSpan.FromMilliseconds(700));

        _waits.ReleaseSamples(5);

        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);
        _session.Manifest!.Steps[0].Trigger.Should().Be(Enum_WorkflowScreenshotCaptureTrigger.UiChange);
    }

    [Fact]
    public async Task SessionWindowOpen_ShouldKeepTheInteractiveException_ForAHostPopup_AndNotForProcessWideInteractiveEvents()
    {
        UseSettings(settings => settings.AutoCaptureMinimumChangePercent = 1.5);
        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        _service.SessionWindowOpenForTests = true;
        _capture.SettlingFrame = (_, _) => Frame(1);

        _service.OnInteractiveActivityDetected();

        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);

        _service.OnPopupActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.Saved);
        _session.StepCount.Should().Be(2);
        _service.IsSettling.Should().BeFalse();
    }

    [Fact]
    public async Task SessionWindowOpen_ShouldNotLetAnIgnoredPopupArmTheInteractiveExceptionForTheNextRun()
    {
        UseSettings(settings => settings.AutoCaptureMinimumChangePercent = 1.5);
        _capture.OtherFrame = (_, _) => _frame;
        (await _service.CaptureNowAsync()).Should().BeTrue();
        _service.SessionWindowOpenForTests = true;
        _capture.SettlingFrame = (_, _) => Frame(1);

        _service.OnPopupActivityDetected(IntPtr.Zero);

        _service.IsSettling.Should().BeFalse();
        _session.StepCount.Should().Be(1);

        _service.OnUiActivityDetected(HostWindow);

        _service.LastStepOutcome.Should().Be(Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold);
        _session.StepCount.Should().Be(1);
    }

    [Fact]
    public void WaitSeam_ShouldRecordEverySettlingWait_AndTheAttemptLimitShouldMoveOnlyWithTheFakeClock()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 100);
        _capture.SettlingFrame = (_, sample) => sample % 2 == 0 ? Frame(10) : Frame(60);
        var stopwatch = Stopwatch.StartNew();

        _service.OnUiActivityDetected(HostWindow);

        stopwatch.Stop();
        _waits.Delays.Should().Equal(Enumerable.Repeat(TimeSpan.FromMilliseconds(100), 20));
        _clock.Elapsed.Should().Be(TimeSpan.FromMilliseconds(2000));
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromMilliseconds(1500));
    }

    [Fact]
    public void SettlingLoop_ShouldNotSleepOnAConfiguredSettleDelay()
    {
        UseSettings(settings => settings.AutoCaptureSettleDelayMs = 2000);
        _capture.SettlingFrame = (_, _) => _frame;
        var stopwatch = Stopwatch.StartNew();

        _service.OnUiActivityDetected(HostWindow);

        stopwatch.Stop();
        _waits.Delays.Should().Equal(Enumerable.Repeat(TimeSpan.FromMilliseconds(2000), 5));
        _clock.Elapsed.Should().Be(TimeSpan.FromSeconds(10));
        _session.StepCount.Should().Be(1);
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromMilliseconds(1500));
    }

    [Fact]
    public void Service_ShouldHoldOneCoreSettledFramePolicy_AndDeclareNoSecondRule()
    {
        var policy = _service.SettlingPolicy;

        _service.SettlingPolicy.Should().BeSameAs(policy);
        policy.Should().BeOfType<Service_WorkflowScreenshotSettledFramePolicy>();
        typeof(Service_WorkflowScreenshotSettledFramePolicy).Assembly
            .GetTypes()
            .Should().Contain(type => type == typeof(Service_WorkflowScreenshotSettledFrameComparer));
        typeof(Service_WorkflowScreenshots).Assembly
            .GetTypes()
            .Should().NotContain(type => type.Name.Contains("SettledFrame", StringComparison.Ordinal));
        Service_WorkflowScreenshotSettledFramePolicy.RequiredMatchingFrames.Should().Be(5);
        Service_WorkflowScreenshotSettledFramePolicy.MaxAttempts.Should().Be(20);
        Service_WorkflowScreenshotSettledFramePolicy.TimeLimit.Should().Be(TimeSpan.FromSeconds(10));
        Service_WorkflowScreenshotSettledFramePolicy.TolerancePercent.Should().Be(0.05);
        Service_WorkflowScreenshotSettledFramePolicy.MinimumDelayMs.Should().Be(100);
        Service_WorkflowScreenshotSettledFramePolicy.MaximumDelayMs.Should().Be(5000);
        new Service_WorkflowScreenshotSettledFrameComparer()
            .CompareChangedPercent(Frame(0), Frame(3)).Should().BeApproximately(0.48, 0.0001);
    }

    public void Dispose()
    {
        _service.Dispose();
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of the private temporary test root.
        }
    }

    private sealed record SampleSnapshot(int Sample, int Steps, int DiskSteps, int Files, int SavedEvents, int Warnings);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    private SampleSnapshot Snapshot(int sample) => new(
        sample,
        _session.StepCount,
        DiskSteps(),
        RawFileCount(),
        SavedEventCount(),
        WarningEventCount());

    private void UseSettings(Action<Model_WorkflowScreenshotSettings> configure)
    {
        configure(_settings.Settings);
        _service.ApplySettings();
    }

    private int RawFileCount() =>
        Directory.Exists(_rawDirectory) ? Directory.GetFiles(_rawDirectory, "*.png").Length : 0;

    private int DiskSteps()
    {
        if (!File.Exists(_manifestPath))
        {
            return 0;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(_manifestPath));
        return document.RootElement.TryGetProperty("steps", out var steps) ? steps.GetArrayLength() : 0;
    }

    private int SavedEventCount() => ActivityEvents("captureSaved").Count;

    private int WarningEventCount() => WarningEvents().Count;

    private List<Model_WorkflowScreenshotActivityEvent> WarningEvents() => ActivityEvents("log")
        .Where(activityEvent => string.Equals(activityEvent.Severity, "Warning", StringComparison.OrdinalIgnoreCase))
        .ToList();

    private List<Model_WorkflowScreenshotActivityEvent> ActivityEvents(string action) =>
        _session.ActivityLog is { } log
            ? log.Events.Where(activityEvent => string.Equals(activityEvent.Action, action, StringComparison.Ordinal)).ToList()
            : [];

    private JsonElement PersistedActivityLog()
    {
        File.Exists(_activityLogPath).Should().BeTrue("the activity log is written next to the manifest");
        using var document = JsonDocument.Parse(File.ReadAllText(_activityLogPath));
        return document.RootElement.Clone();
    }

    private int PersistedSavedEvents() => PersistedActivityLog().GetProperty("events").EnumerateArray()
        .Count(entry => entry.TryGetProperty("action", out var action) && action.GetString() == "captureSaved");

    /// <summary>Builds a 100x100 white PNG with the first sample points painted black.</summary>
    private static byte[] Frame(int changedSamplePoints, int size = FrameSize)
    {
        using var bitmap = new SKBitmap(size, size);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Black };
            var painted = 0;
            for (var y = 0; y < size && painted < changedSamplePoints; y += 4)
            {
                for (var x = 0; x < size && painted < changedSamplePoints; x += 4)
                {
                    canvas.DrawRect(x, y, 4, 4, paint);
                    painted++;
                }
            }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private sealed class FakeSettlingClock : TimeProvider
    {
        private static readonly DateTimeOffset Start = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        private DateTimeOffset _now = Start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;

        public TimeSpan Elapsed => _now - Start;
    }

    /// <summary>
    /// Stands in for Task.Delay in the settling loop: records every delay it is asked for, advances
    /// the fake clock by that delay and either completes at once or holds the loop until released.
    /// </summary>
    private sealed class SettleWaits(FakeSettlingClock clock)
    {
        private readonly Queue<(TaskCompletionSource Gate, TimeSpan Delay)> _pending = new();

        public List<TimeSpan> Delays { get; } = [];

        public bool Pause { get; set; }

        public bool IgnoreCancellation { get; set; }

        public int PendingCount => _pending.Count(pending => !pending.Gate.Task.IsCompleted);

        public TimeSpan PendingDelay
        {
            get
            {
                var pending = _pending.FirstOrDefault(item => !item.Gate.Task.IsCompleted);
                return pending.Delay;
            }
        }

        public Task Wait(TimeSpan delay, CancellationToken token)
        {
            Delays.Add(delay);
            if (token.IsCancellationRequested)
            {
                return Task.FromCanceled(token);
            }

            if (!Pause)
            {
                clock.Advance(delay);
                return Task.CompletedTask;
            }

            var gate = new TaskCompletionSource(TaskCreationOptions.None);
            _pending.Enqueue((gate, delay));
            if (!IgnoreCancellation)
            {
                token.Register(() => gate.TrySetCanceled(token));
            }

            return gate.Task;
        }

        public void Release()
        {
            while (_pending.Count > 0)
            {
                var pending = _pending.Dequeue();
                if (!pending.Gate.Task.IsCompleted)
                {
                    clock.Advance(pending.Delay);
                    pending.Gate.TrySetResult();
                    return;
                }
            }
        }

        public void ReleaseSamples(int count)
        {
            for (var index = 0; index < count; index++)
            {
                Release();
            }
        }

        public void Drain(int maxReleases = 200)
        {
            var released = 0;
            while (PendingCount > 0 && released < maxReleases)
            {
                Release();
                released++;
            }
        }
    }

    private sealed class SyntheticCapture : ICapture_WorkflowScreenshotWindow
    {
        private readonly Dictionary<IntPtr, int> _settlingSamples = new();
        private readonly Dictionary<IntPtr, int> _otherSamples = new();

        public List<IntPtr> Windows { get; set; } = [];

        public Dictionary<IntPtr, string?> Titles { get; } = new();

        public Func<IntPtr, int, byte[]?> SettlingFrame { get; set; } = (_, _) => null;

        public Func<IntPtr, int, Exception?>? SettlingError { get; set; }

        public Func<IntPtr, int, byte[]?> OtherFrame { get; set; } = (_, _) => null;

        public Action<IntPtr, int>? OnSettlingSample { get; set; }

        public List<(IntPtr Window, int Sample, bool Settling)> Samples { get; } = [];

        public int SettlingSampleCount(IntPtr window) =>
            _settlingSamples.TryGetValue(window, out var count) ? count : 0;

        public int OtherSampleCount(IntPtr window) =>
            _otherSamples.TryGetValue(window, out var count) ? count : 0;

        public Task<byte[]> CapturePngAsync(IntPtr windowHandle, CancellationToken cancellationToken = default)
        {
            if (cancellationToken == default)
            {
                var other = _otherSamples.TryGetValue(windowHandle, out var otherCount) ? otherCount + 1 : 1;
                _otherSamples[windowHandle] = other;
                Samples.Add((windowHandle, other, false));
                return Task.FromResult(OtherFrame(windowHandle, other) ?? Array.Empty<byte>());
            }

            var sample = _settlingSamples.TryGetValue(windowHandle, out var count) ? count + 1 : 1;
            _settlingSamples[windowHandle] = sample;
            Samples.Add((windowHandle, sample, true));
            OnSettlingSample?.Invoke(windowHandle, sample);
            var error = SettlingError?.Invoke(windowHandle, sample);
            if (error is not null)
            {
                return Task.FromException<byte[]>(error);
            }

            return Task.FromResult(SettlingFrame(windowHandle, sample) ?? Array.Empty<byte>());
        }

        public string? GetWindowTitle(IntPtr windowHandle) =>
            Titles.TryGetValue(windowHandle, out var title) ? title : null;

        public bool IsWindowCapturable(IntPtr windowHandle) => Windows.Contains(windowHandle);

        public IReadOnlyList<IntPtr> EnumerateAppWindows(IntPtr hostWindowHandle) => Windows;

        public IntPtr GetForegroundWindowHandle() => Windows.Count > 0 ? Windows[0] : IntPtr.Zero;
    }

    private sealed class MutableSettingsStore : IService_WorkflowScreenshotSettingsStore
    {
        public string SettingsFilePath { get; } = Path.Combine(Path.GetTempPath(), "mtm-settled-auto-capture-settings.json");

        public Model_WorkflowScreenshotSettings Settings { get; } = new();

        public Model_WorkflowScreenshotSettings Load() => Settings.Clone();

        public void Save(Model_WorkflowScreenshotSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
        }
    }
}
