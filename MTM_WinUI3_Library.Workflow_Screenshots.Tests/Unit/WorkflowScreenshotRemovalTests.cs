using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Tests.Unit;

public sealed class WorkflowScreenshotRemovalTests
{
    private static readonly Regex RemovedPattern = new(
        "workflow-triggers\\.json|WorkflowScreenshotTrigger(?:ConfigStore|Detector|SignalHistory|Kind)"
        + "|WorkflowTriggerSignal|NotifyWorkflowTrigger|AutoDetectWorkflowsByRepo|IsAutoDetectEnabled"
        + "|SetAutoDetectForRepo|AutoDetectedWorkflowName|IsAutoWorkflowActive|AutoActiveDot"
        + "|AutoDetectStatusMessage|auto mode active|use wildcard match|why this name\\?|auto-detect workflow",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [Fact]
    public void Production_sources_should_not_contain_removed_auto_detection_symbols()
    {
        var root = FindRepositoryRoot();
        var sources = new[] { "MTM_WinUI3_Library.Workflow_Screenshots.Core", "MTM_WinUI3_Library.Workflow_Screenshots", "MTM_WinUI3_Library.Workflow_Screenshots.Cli" }
            .Select(name => new DirectoryInfo(Path.Combine(root, name)))
            .SelectMany(directory => directory.EnumerateFiles("*.*", SearchOption.AllDirectories))
            .Where(file => file.Extension is ".cs" or ".xaml")
            .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToList();

        sources.Should().NotBeEmpty();
        var offenders = sources
            .SelectMany(file => File.ReadLines(file.FullName)
                .Select((line, index) => (file.FullName, Line: index + 1, Text: line))
                .Where(item => RemovedPattern.IsMatch(item.Text)))
            .Select(item => $"{item.FullName}:{item.Line}")
            .ToList();
        offenders.Should().BeEmpty();
    }

    [Fact]
    public void Production_sources_should_keep_explicit_capture_paths_and_automatic_ui_capture()
    {
        var root = FindRepositoryRoot();
        var combined = string.Join(
            "\n",
            new[] { "MTM_WinUI3_Library.Workflow_Screenshots.Core", "MTM_WinUI3_Library.Workflow_Screenshots" }
                .Select(name => new DirectoryInfo(Path.Combine(root, name)))
                .SelectMany(directory => directory.EnumerateFiles("*.cs", SearchOption.AllDirectories))
                .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                    && !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                .Select(file => File.ReadAllText(file.FullName)));

        foreach (var required in new[]
                 {
                     "NotifyWorkflowStepAsync", "CaptureNowAsync", "AutoCaptureSettleDelayMs",
                     "AutoCaptureMinimumChangePercent", "UiChange", "SessionStart", "WorkflowStep", "Manual",
                 })
        {
            combined.Should().Contain(required);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MTM_WinUI3_Library.Workflow_Screenshots.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root from test base directory.");
    }
}
