using FluentAssertions;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Tests.TestSupport;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class Service_WorkflowScreenshotTriggerDetectionTests
{
    private const string SampleConfig = """
        {
          "schemaVersion": 1,
          "workflows": [
            {
              "name": "Receiving Guided",
              "triggers": [
                { "kind": "windowTitle", "value": "Receiving*" },
                { "kind": "pageNavigation", "value": "ReceivingPage" },
                { "kind": "hostCall", "value": "Receiving.Start" }
              ]
            },
            {
              "name": "Shipping Guide",
              "triggers": [
                { "kind": "uiChange" },
                { "kind": "hotkey" }
              ]
            }
          ]
        }
        """;

    private static string WriteConfig(TempDirectory temp, string json = SampleConfig)
    {
        var directory = temp.Combine("docs", "Tutorial Screenshots");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, Model_WorkflowScreenshotTriggerConfig.FileName), json);
        return temp.Path;
    }

    [Fact]
    public void Load_ShouldDeserializeWorkflowsAndTriggers_FromOutputFolder()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var store = new Service_WorkflowScreenshotTriggerConfigStore();

        var result = store.Load(repoRoot);

        result.Exists.Should().BeTrue();
        result.Error.Should().BeNull();
        result.ConfigPath.Should().Be(
            Path.Combine(repoRoot, "docs", "Tutorial Screenshots", "workflow-triggers.json"));
        result.Config.Workflows.Should().HaveCount(2);
        result.Config.Workflows[0].Name.Should().Be("Receiving Guided");
        result.Config.Workflows[0].Triggers.Select(t => t.Kind).Should().Contain([
            Enum_WorkflowScreenshotTriggerKind.WindowTitle,
            Enum_WorkflowScreenshotTriggerKind.PageNavigation,
            Enum_WorkflowScreenshotTriggerKind.HostCall,
        ]);
        result.Config.Workflows[1].Triggers.Select(t => t.Kind).Should().Contain([
            Enum_WorkflowScreenshotTriggerKind.UiChange,
            Enum_WorkflowScreenshotTriggerKind.Hotkey,
        ]);
    }

    [Fact]
    public void Load_ShouldReportMissingFile_WhenConfigDoesNotExist()
    {
        using var temp = new TempDirectory();
        var store = new Service_WorkflowScreenshotTriggerConfigStore();

        var result = store.Load(temp.Path);

        result.Exists.Should().BeFalse();
        result.Error.Should().BeNull();
        result.Config.Workflows.Should().BeEmpty();
        result.ConfigPath.Should().EndWith("workflow-triggers.json");
    }

    [Fact]
    public void Load_ShouldReportError_WhenConfigIsInvalidJson()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp, "{ not valid json");
        var store = new Service_WorkflowScreenshotTriggerConfigStore();

        var result = store.Load(repoRoot);

        result.Exists.Should().BeTrue();
        result.Error.Should().NotBeNullOrWhiteSpace();
        result.Config.Workflows.Should().BeEmpty();
    }

    [Fact]
    public void Match_ShouldMatchWindowTitleWildcard_CaseInsensitively()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);

        var match = detector.Match(
            repoRoot,
            config,
            new Model_WorkflowScreenshotTriggerSignal(
                Enum_WorkflowScreenshotTriggerKind.WindowTitle,
                "receiving - enter PO"));

        match.Should().NotBeNull();
        match!.WorkflowName.Should().Be("Receiving Guided");
        match.Trigger.Kind.Should().Be(Enum_WorkflowScreenshotTriggerKind.WindowTitle);
    }

    [Fact]
    public void Match_ShouldMatchPageNavigationAndHostCall()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);

        var pageMatch = detector.Match(
            repoRoot,
            config,
            new Model_WorkflowScreenshotTriggerSignal(
                Enum_WorkflowScreenshotTriggerKind.PageNavigation,
                "ReceivingPage"));
        var callMatch = detector.Match(
            repoRoot,
            config,
            new Model_WorkflowScreenshotTriggerSignal(
                Enum_WorkflowScreenshotTriggerKind.HostCall,
                "Receiving.Start"));

        pageMatch!.WorkflowName.Should().Be("Receiving Guided");
        callMatch!.WorkflowName.Should().Be("Receiving Guided");
    }

    [Fact]
    public void Match_ShouldMatchUiChangeAndHotkey_WhenTriggerHasNoValue()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);

        var uiMatch = detector.Match(
            repoRoot,
            config,
            new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.UiChange));
        var hotkeyMatch = detector.Match(
            repoRoot,
            config,
            new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.Hotkey));

        uiMatch!.WorkflowName.Should().Be("Shipping Guide");
        hotkeyMatch!.WorkflowName.Should().Be("Shipping Guide");
    }

    [Fact]
    public void Match_ShouldSkipExistingWorkflow_AndReturnNextMatchingWorkflow()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp, """
            {
              "workflows": [
                {
                  "name": "Receiving Guided",
                  "triggers": [ { "kind": "hostCall", "value": "Start" } ]
                },
                {
                  "name": "Receiving Guided Two",
                  "triggers": [ { "kind": "hostCall", "value": "Start" } ]
                }
              ]
            }
            """);
        var workspace = new Service_WorkflowScreenshotWorkspace();
        Directory.CreateDirectory(workspace.GetPaths(repoRoot, "Receiving Guided").WorkflowDirectory);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);
        var signal = new Model_WorkflowScreenshotTriggerSignal(
            Enum_WorkflowScreenshotTriggerKind.HostCall,
            "Start");

        var match = detector.Match(repoRoot, config, signal);

        match.Should().NotBeNull();
        match!.WorkflowName.Should().Be("Receiving Guided Two");
    }

    [Fact]
    public void Match_ShouldReturnNull_WhenAllMatchingWorkflowsAlreadyExist()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var workspace = new Service_WorkflowScreenshotWorkspace();
        Directory.CreateDirectory(workspace.GetPaths(repoRoot, "Shipping Guide").WorkflowDirectory);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);

        var match = detector.Match(
            repoRoot,
            config,
            new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.Hotkey));

        match.Should().BeNull();
    }

    [Fact]
    public void SelectInitialWorkflow_ShouldSkipExistingFolders()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var workspace = new Service_WorkflowScreenshotWorkspace();
        Directory.CreateDirectory(workspace.GetPaths(repoRoot, "Receiving Guided").WorkflowDirectory);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);

        var selected = detector.SelectInitialWorkflow(repoRoot, config);

        selected.Should().Be("Shipping Guide");
    }

    [Fact]
    public void IsConfiguredWorkflowAvailable_ShouldReflectConfigAndFolderState()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp);
        var workspace = new Service_WorkflowScreenshotWorkspace();
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);

        detector.IsConfiguredWorkflowAvailable(repoRoot, config, "Receiving Guided").Should().BeTrue();
        detector.IsConfiguredWorkflowAvailable(repoRoot, config, "Not Configured").Should().BeFalse();

        Directory.CreateDirectory(workspace.GetPaths(repoRoot, "Receiving Guided").WorkflowDirectory);
        detector.IsConfiguredWorkflowAvailable(repoRoot, config, "Receiving Guided").Should().BeFalse();
    }

    [Fact]
    public void MatchRecent_ShouldPreferNewestMatchingSignal()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp, """
            {
              "workflows": [
                {
                  "name": "First Flow",
                  "triggers": [ { "kind": "hostCall", "value": "First.*" } ]
                },
                {
                  "name": "Second Flow",
                  "triggers": [ { "kind": "hostCall", "value": "Second.*" } ]
                }
              ]
            }
            """);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);
        Model_WorkflowScreenshotTriggerSignal[] recentSignals =
        [
            new(Enum_WorkflowScreenshotTriggerKind.HostCall, "First.Start"),
            new(Enum_WorkflowScreenshotTriggerKind.HostCall, "Second.Start"),
        ];

        var match = detector.MatchRecent(repoRoot, config, recentSignals);

        match.Should().NotBeNull();
        match!.WorkflowName.Should().Be("Second Flow");
    }

    [Fact]
    public void MatchRecent_ShouldFallBackToOlderMatchingSignal_WhenNewestSignalDoesNotMatch()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp, """
            {
              "workflows": [
                {
                  "name": "First Flow",
                  "triggers": [ { "kind": "hostCall", "value": "First.*" } ]
                }
              ]
            }
            """);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);
        Model_WorkflowScreenshotTriggerSignal[] recentSignals =
        [
            new(Enum_WorkflowScreenshotTriggerKind.HostCall, "First.Start"),
            new(Enum_WorkflowScreenshotTriggerKind.HostCall, "Unrelated.Signal"),
        ];

        var match = detector.MatchRecent(repoRoot, config, recentSignals);

        match.Should().NotBeNull();
        match!.WorkflowName.Should().Be("First Flow");
    }

    [Fact]
    public void MatchRecent_ShouldReturnNull_WhenNoRecentSignalMatches()
    {
        using var temp = new TempDirectory();
        var repoRoot = WriteConfig(temp, """
            {
              "workflows": [
                {
                  "name": "First Flow",
                  "triggers": [ { "kind": "pageNavigation", "value": "FirstPage" } ]
                }
              ]
            }
            """);
        var detector = CreateDetector();
        var config = Load(temp, repoRoot);
        Model_WorkflowScreenshotTriggerSignal[] recentSignals =
        [
            new(Enum_WorkflowScreenshotTriggerKind.PageNavigation, "OtherPage"),
        ];

        var match = detector.MatchRecent(repoRoot, config, recentSignals);

        match.Should().BeNull();
    }

    [Fact]
    public void History_ShouldRecordOnlyContextSignals_AndKeepNewestWithinCapacity()
    {
        var history = new Service_WorkflowScreenshotTriggerSignalHistory(capacity: 3);

        history.Record(new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.WindowTitle, "Title A"));
        history.Record(new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.UiChange));
        history.Record(new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.Hotkey));
        history.Record(new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.PageNavigation, "Page"));
        history.Record(new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.HostCall, "Step"));
        history.Record(new Model_WorkflowScreenshotTriggerSignal(Enum_WorkflowScreenshotTriggerKind.WindowTitle, "Title B"));

        var snapshot = history.Snapshot();

        snapshot.Should().HaveCount(3);
        snapshot[0].Kind.Should().Be(Enum_WorkflowScreenshotTriggerKind.PageNavigation);
        snapshot[1].Kind.Should().Be(Enum_WorkflowScreenshotTriggerKind.HostCall);
        snapshot[2].Kind.Should().Be(Enum_WorkflowScreenshotTriggerKind.WindowTitle);
        snapshot[2].Value.Should().Be("Title B");
        Service_WorkflowScreenshotTriggerSignalHistory.IsReplayable(Enum_WorkflowScreenshotTriggerKind.UiChange).Should().BeFalse();
        Service_WorkflowScreenshotTriggerSignalHistory.IsReplayable(Enum_WorkflowScreenshotTriggerKind.Hotkey).Should().BeFalse();
        Service_WorkflowScreenshotTriggerSignalHistory.IsReplayable(Enum_WorkflowScreenshotTriggerKind.PageNavigation).Should().BeTrue();
    }

    [Theory]
    [InlineData("Receiving*", "Receiving Guided", true)]
    [InlineData("Receiving*", "receiving", true)]
    [InlineData("Receiving?", "Receiving1", true)]
    [InlineData("Receiving?", "Receiving12", false)]
    [InlineData("*Start", "Receiving.Start", true)]
    [InlineData("Receiving.Start", "Receiving.Stop", false)]
    public void MatchesWildcard_ShouldApplyCaseInsensitiveWildcards(
        string pattern,
        string value,
        bool expected)
    {
        Service_WorkflowScreenshotTriggerDetector.MatchesWildcard(pattern, value).Should().Be(expected);
    }

    private static Service_WorkflowScreenshotTriggerDetector CreateDetector() =>
        new(new Service_WorkflowScreenshotWorkspace());

    private static Model_WorkflowScreenshotTriggerConfig Load(TempDirectory temp, string repoRoot)
    {
        var result = new Service_WorkflowScreenshotTriggerConfigStore().Load(repoRoot);
        result.Error.Should().BeNull();
        return result.Config;
    }
}
