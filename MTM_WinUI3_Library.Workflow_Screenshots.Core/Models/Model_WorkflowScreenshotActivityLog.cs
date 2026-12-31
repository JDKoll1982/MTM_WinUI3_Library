using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotActivityCategory>))]
public enum Enum_WorkflowScreenshotActivityCategory
{
    Mouse,
    Keyboard,
    App,
    Interaction,
}

/// <summary>
/// Chronological sidecar for one capture session: lifecycle events, sanitized host log events and
/// interaction records referencing descriptors in the companion controls file.
/// </summary>
public sealed class Model_WorkflowScreenshotActivityLog
{
    public const int LegacySchemaVersion = 1;
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string WorkflowName { get; set; } = string.Empty;

    public string AppName { get; set; } = string.Empty;

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset? EndedAtUtc { get; set; }

    public Enum_WorkflowScreenshotWorkflowCompletion Completion { get; set; } =
        Enum_WorkflowScreenshotWorkflowCompletion.InProgress;

    public List<Model_WorkflowScreenshotActivityEvent> Events { get; set; } = [];
}

public sealed class Model_WorkflowScreenshotActivityEvent
{
    public long Sequence { get; set; }

    public DateTimeOffset TimestampUtc { get; set; }

    public double ElapsedMs { get; set; }

    public Enum_WorkflowScreenshotActivityCategory Category { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? ControlId { get; set; }

    public bool? Redacted { get; set; }

    public string? Value { get; set; }

    public bool? DoubleClick { get; set; }

    public string? WindowTitle { get; set; }

    public int? ScreenX { get; set; }

    public int? ScreenY { get; set; }

    public int? ClientX { get; set; }

    public int? ClientY { get; set; }

    public string? Button { get; set; }

    public int? WheelDelta { get; set; }

    public int? VirtualKey { get; set; }

    public string? Key { get; set; }

    public string? Modifiers { get; set; }

    public string? Severity { get; set; }

    public string? Context { get; set; }

    public string? Message { get; set; }

    public string? ExceptionType { get; set; }

    public string? ExceptionMessage { get; set; }

    public Dictionary<string, object?>? Properties { get; set; }
}
