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
    public string Name { get; set; } = string.Empty;

    public List<Model_WorkflowScreenshotTrigger> Triggers { get; set; } = [];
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
