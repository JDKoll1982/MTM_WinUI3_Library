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
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(signal);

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

            if (_workspace.WorkflowExists(repoRoot, normalized, outputFolderRelativePath))
            {
                continue;
            }

            return new Model_WorkflowScreenshotTriggerMatch(normalized, matchedTrigger);
        }

        return null;
    }

    /// <summary>
    /// Resolves the most recent matching signal from the remembered context signals.
    /// Signals are supplied oldest first; existing workflow folders are still skipped.
    /// </summary>
    public Model_WorkflowScreenshotTriggerMatch? MatchRecent(
        string repoRoot,
        Model_WorkflowScreenshotTriggerConfig config,
        IEnumerable<Model_WorkflowScreenshotTriggerSignal> recentSignals,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(recentSignals);

        foreach (var signal in recentSignals.Reverse())
        {
            if (signal is null)
            {
                continue;
            }

            var match = Match(repoRoot, config, signal, outputFolderRelativePath);
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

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

            if (!_workspace.WorkflowExists(repoRoot, normalized, outputFolderRelativePath))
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

        var configured = (config.Workflows ?? []).Any(workflow =>
            workflow is not null
            && Helper_WorkflowScreenshotName.TryNormalize(workflow.Name, out var candidate, out _)
            && string.Equals(candidate, normalized, StringComparison.Ordinal));
        if (!configured)
        {
            return false;
        }

        return !_workspace.WorkflowExists(repoRoot, normalized, outputFolderRelativePath);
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
