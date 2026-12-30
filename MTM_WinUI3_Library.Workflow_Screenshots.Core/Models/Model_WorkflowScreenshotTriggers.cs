using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotTriggerKind>))]
public enum Enum_WorkflowScreenshotTriggerKind
{
    WindowTitle,
    PageNavigation,
    UiChange,
    HostCall,
    Hotkey,
}

/// <summary>
/// Repo-local workflow auto-detection configuration stored beside the screenshots output folder.
/// </summary>
public sealed class Model_WorkflowScreenshotTriggerConfig
{
    public const string FileName = "workflow-triggers.json";

    public int SchemaVersion { get; set; } = 1;

    public List<Model_WorkflowScreenshotWorkflowTrigger> Workflows { get; set; } = [];
}

public sealed class Model_WorkflowScreenshotWorkflowTrigger
{
    /// <summary>Workflow folder and display name. New takes append " - Take N" to this name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional stable workflow identifier, separate from the display name.</summary>
    public string? Id { get; set; }

    /// <summary>Optional historical names that still count as this workflow's folder when present.</summary>
    public List<string> Aliases { get; set; } = [];

    public List<Model_WorkflowScreenshotTrigger> Triggers { get; set; } = [];
}

public sealed record Model_WorkflowScreenshotSkippedWorkflow(
    string WorkflowName,
    string? WorkflowId,
    Model_WorkflowScreenshotTrigger Trigger,
    bool FolderExists);

public sealed record Model_WorkflowScreenshotMatchExplanation(
    Model_WorkflowScreenshotTriggerMatch? Match,
    string? WorkflowId,
    string Origin,
    string? SignalValue,
    string? Pattern,
    IReadOnlyList<Model_WorkflowScreenshotSkippedWorkflow> Skipped,
    string? FallbackReason)
{
    public bool IsWildcard =>
        string.IsNullOrEmpty(Pattern)
        || Pattern.IndexOfAny(['*', '?']) >= 0;

    public bool IsExact => !IsWildcard;
}

public sealed class Model_WorkflowScreenshotTrigger
{
    public Enum_WorkflowScreenshotTriggerKind Kind { get; set; }

    /// <summary>
    /// Wildcard pattern (<c>*</c> and <c>?</c> supported) matched against the signal value.
    /// Leave empty to match any signal of this kind.
    /// </summary>
    public string? Value { get; set; }
}

public sealed record Model_WorkflowScreenshotTriggerSignal(
    Enum_WorkflowScreenshotTriggerKind Kind,
    string? Value = null);

public sealed record Model_WorkflowScreenshotTriggerMatch(
    string WorkflowName,
    Model_WorkflowScreenshotTrigger Trigger);

public sealed record Model_WorkflowScreenshotTriggerConfigLoadResult(
    bool Exists,
    string ConfigPath,
    Model_WorkflowScreenshotTriggerConfig Config,
    string? Error);
