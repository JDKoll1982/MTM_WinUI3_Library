using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotCaptureTrigger>))]
public enum Enum_WorkflowScreenshotCaptureTrigger
{
    SessionStart,
    WorkflowStep,
    UiChange,
    Manual,
}

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotCaptureMode>))]
public enum Enum_WorkflowScreenshotCaptureMode
{
    [JsonStringEnumMemberName("screenshots")]
    Screenshots,

    [JsonStringEnumMemberName("video")]
    Video,
}

public sealed class Model_WorkflowScreenshotManifest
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

    public DateTimeOffset? WorkflowCompletedAtUtc { get; set; }

    public string RepoRoot { get; set; } = string.Empty;

    public string OutputFolderRelativePath { get; set; } = string.Empty;

    public string? ActivityFileName { get; set; }

    public Enum_WorkflowScreenshotCaptureMode CaptureMode { get; set; } =
        Enum_WorkflowScreenshotCaptureMode.Screenshots;

    public string? Notes { get; set; }

    public Model_WorkflowScreenshotVideoMetadata? Video { get; set; }

    public List<Model_WorkflowScreenshotStep> Steps { get; set; } = [];
}

public sealed class Model_WorkflowScreenshotVideoMetadata
{
    public string FileName { get; set; } = string.Empty;

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset? EndedAtUtc { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public double FrameRate { get; set; } = 30;

    public long DurationMs { get; set; }
}

public sealed class Model_WorkflowScreenshotStep
{
    public int StepNumber { get; set; }

    public string FileName { get; set; } = string.Empty;

    public DateTimeOffset CapturedAtUtc { get; set; }

    public Enum_WorkflowScreenshotCaptureTrigger Trigger { get; set; }

    public string? StepName { get; set; }

    public string? WindowTitle { get; set; }
}
