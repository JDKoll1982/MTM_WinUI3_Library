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

public sealed class Model_WorkflowScreenshotManifest
{
    public int SchemaVersion { get; set; } = 1;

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

    public List<Model_WorkflowScreenshotStep> Steps { get; set; } = [];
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
