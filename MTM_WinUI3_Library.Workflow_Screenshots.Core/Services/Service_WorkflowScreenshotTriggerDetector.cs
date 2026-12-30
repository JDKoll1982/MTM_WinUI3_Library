using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Matches workflow-start signals against the repo-local trigger configuration.
/// Existing workflow folders are skipped so auto-detection never targets a finished workflow.
/// </summary>
public sealed class Service_WorkflowScreenshotTriggerDetector
{
    private readonly Service_WorkflowScreenshotWorkspace _workspace;

    public Service_WorkflowScreenshotTriggerDetector(Service_WorkflowScreenshotWorkspace workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
    }

    public Model_WorkflowScreenshotTriggerMatch? Match(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        Model_WorkflowScreenshotTriggerSignal signal,
        string? outputFolderRelativePath = null) =>
        ExplainMatch(repoRoot, config, signal, outputFolderRelativePath).Match;

    /// <summary>
    /// Matches a signal and explains the origin, pattern, skipped occupied workflow names, and
    /// fallback reason when no available workflow matched.
    /// </summary>
    public Model_WorkflowScreenshotMatchExplanation ExplainMatch(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        Model_WorkflowScreenshotTriggerSignal signal,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(signal);

        var skipped = new List<Model_WorkflowScreenshotSkippedWorkflow>();
        var origin = signal.Kind.ToString();
        foreach (var workflow in config.Workflows ?? [])
        {
            if (workflow is null
                || !Helper_WorkflowScreenshotName.TryNormalize(workflow.Name, out var normalized, out _))
            {
                continue;
            }

            var matchedTrigger = (workflow.Triggers ?? [])
                .FirstOrDefault(trigger => MatchesTrigger(trigger, signal));
            if (matchedTrigger is null)
            {
                continue;
            }

            if (IsWorkflowOccupied(repoRoot, workflow, outputFolderRelativePath))
            {
                skipped.Add(new Model_WorkflowScreenshotSkippedWorkflow(
                    normalized,
                    workflow.Id,
                    matchedTrigger,
                    FolderExists: true));
                continue;
            }

            return new Model_WorkflowScreenshotMatchExplanation(
                new Model_WorkflowScreenshotTriggerMatch(normalized, matchedTrigger),
                workflow.Id,
                origin,
                signal.Value,
                DescribePattern(matchedTrigger, signal),
                skipped,
                null);
        }

        return new Model_WorkflowScreenshotMatchExplanation(
            null,
            null,
            origin,
            signal.Value,
            null,
            skipped,
            skipped.Count > 0
                ? "All matching workflows already exist."
                : "No workflow trigger matched the signal.");
    }

    /// <summary>
    /// Resolves the most recent matching signal from the remembered context signals.
    /// Signals are supplied oldest first; existing workflow folders are still skipped.
    /// </summary>
    public Model_WorkflowScreenshotTriggerMatch? MatchRecent(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        IEnumerable<Model_WorkflowScreenshotTriggerSignal> recentSignals,
        string? outputFolderRelativePath = null) =>
        MatchRecentWithExplanation(repoRoot, config, recentSignals, outputFolderRelativePath).Match;

    public Model_WorkflowScreenshotMatchExplanation MatchRecentWithExplanation(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        IEnumerable<Model_WorkflowScreenshotTriggerSignal> recentSignals,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(recentSignals);

        var skipped = new List<Model_WorkflowScreenshotSkippedWorkflow>();
        string? unmatchedPageNavigation = null;
        foreach (var signal in recentSignals.Reverse())
        {
            if (signal is null)
            {
                continue;
            }

            var explanation = ExplainMatch(repoRoot, config, signal, outputFolderRelativePath);
            skipped.AddRange(explanation.Skipped);
            if (explanation.Match is not null)
            {
                if (unmatchedPageNavigation is not null)
                {
                    return new Model_WorkflowScreenshotMatchExplanation(
                        null,
                        null,
                        Enum_WorkflowScreenshotTriggerKind.PageNavigation.ToString(),
                        unmatchedPageNavigation,
                        null,
                        skipped,
                        $"The most recent page navigation '{unmatchedPageNavigation}' is not mapped to a workflow.");
                }

                return explanation with { Skipped = skipped };
            }

            if (signal.Kind == Enum_WorkflowScreenshotTriggerKind.PageNavigation)
            {
                unmatchedPageNavigation = signal.Value;
            }
        }

        return new Model_WorkflowScreenshotMatchExplanation(
            null,
            null,
            "RecentActivity",
            null,
            null,
            skipped,
            skipped.Count > 0
                ? "All matching workflows already exist."
                : "No recent signal matched a workflow trigger.");
    }

    private bool IsWorkflowOccupied(
        string repoRoot,
        Model_WorkflowScreenshotWorkflowTrigger workflow,
        string? outputFolderRelativePath)
    {
        foreach (var folderName in GetWorkflowFolderNames(workflow))
        {
            if (_workspace.WorkflowExists(repoRoot, folderName, outputFolderRelativePath))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> GetWorkflowFolderNames(Model_WorkflowScreenshotWorkflowTrigger workflow)
    {
        if (Helper_WorkflowScreenshotName.TryNormalize(workflow.Name, out var normalized, out _))
        {
            yield return normalized;
        }

        foreach (var alias in workflow.Aliases ?? [])
        {
            if (Helper_WorkflowScreenshotName.TryNormalize(alias, out var normalizedAlias, out _))
            {
                yield return normalizedAlias;
            }
        }
    }

    private static string DescribePattern(
        Model_WorkflowScreenshotTrigger trigger,
        Model_WorkflowScreenshotTriggerSignal signal) =>
        trigger.Kind is Enum_WorkflowScreenshotTriggerKind.UiChange or Enum_WorkflowScreenshotTriggerKind.Hotkey
            ? "*"
            : string.IsNullOrWhiteSpace(trigger.Value)
                ? "*"
                : trigger.Value!.Trim();

    /// <summary>
    /// Picks the first configured workflow whose folder does not already exist.
    /// </summary>
    public string? SelectInitialWorkflow(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentNullException.ThrowIfNull(config);

        foreach (var workflow in config.Workflows ?? [])
        {
            if (workflow is null
                || !Helper_WorkflowScreenshotName.TryNormalize(workflow.Name, out var normalized, out _))
            {
                continue;
            }

            if (!IsWorkflowOccupied(repoRoot, workflow, outputFolderRelativePath))
            {
                return normalized;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns true when the workflow is configured by name and its folder does not already exist.
    /// </summary>
    public bool IsConfiguredWorkflowAvailable(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        string? workflowName,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentNullException.ThrowIfNull(config);

        if (!Helper_WorkflowScreenshotName.TryNormalize(workflowName, out var normalized, out _))
        {
            return false;
        }

        var configured = (config.Workflows ?? []).FirstOrDefault(workflow =>
            workflow is not null
            && GetWorkflowFolderNames(workflow).Any(candidate =>
                string.Equals(candidate, normalized, StringComparison.Ordinal)));
        if (configured is null)
        {
            return false;
        }

        return !IsWorkflowOccupied(repoRoot, configured, outputFolderRelativePath);
    }

    public static bool MatchesTrigger(
        Model_WorkflowScreenshotTrigger? trigger,
        Model_WorkflowScreenshotTriggerSignal? signal)
    {
        if (trigger is null || signal is null || trigger.Kind != signal.Kind)
        {
            return false;
        }

        return trigger.Kind switch
        {
            Enum_WorkflowScreenshotTriggerKind.UiChange => true,
            Enum_WorkflowScreenshotTriggerKind.Hotkey => true,
            _ => MatchesValue(trigger.Value, signal.Value),
        };
    }

    public static bool MatchesValue(string? pattern, string? value)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return true;
        }

        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        return MatchesWildcard(pattern.Trim(), value);
    }

    public static bool MatchesWildcard(string pattern, string value)
    {
        var p = 0;
        var v = 0;
        var starIndex = -1;
        var starMatchIndex = 0;

        while (v < value.Length)
        {
            if (p < pattern.Length
                && (pattern[p] == '?'
                    || char.ToUpperInvariant(pattern[p]) == char.ToUpperInvariant(value[v])))
            {
                p++;
                v++;
            }
            else if (p < pattern.Length && pattern[p] == '*')
            {
                starIndex = p++;
                starMatchIndex = v;
            }
            else if (starIndex != -1)
            {
                p = starIndex + 1;
                v = ++starMatchIndex;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
        {
            p++;
        }

        return p == pattern.Length;
    }
}
