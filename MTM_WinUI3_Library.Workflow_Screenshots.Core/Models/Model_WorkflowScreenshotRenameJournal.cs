using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Enum_WorkflowScreenshotRenameRole>))]
public enum Enum_WorkflowScreenshotRenameRole
{
    [JsonStringEnumMemberName("manifest")]
    Manifest,

    [JsonStringEnumMemberName("activity")]
    Activity,

    [JsonStringEnumMemberName("controls")]
    Controls,

    [JsonStringEnumMemberName("review")]
    Review,

    [JsonStringEnumMemberName("annotation")]
    Annotation,

    [JsonStringEnumMemberName("video")]
    Video,

    [JsonStringEnumMemberName("raw")]
    Raw,

    [JsonStringEnumMemberName("rendered")]
    Rendered,
}

/// <summary>
/// Durable record of one pending workflow rename: the planned file moves and the original text of
/// every metadata file the rename rewrites, so a failed or interrupted operation can be rolled back.
/// </summary>
public sealed class Model_WorkflowScreenshotRenameJournal
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string OperationId { get; set; } = string.Empty;

    public string OldName { get; set; } = string.Empty;

    public string NewName { get; set; } = string.Empty;

    public string StagingName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public List<Model_WorkflowScreenshotRenameEntry> Entries { get; set; } = [];

    public List<Model_WorkflowScreenshotRenameRewrite> Rewrites { get; set; } = [];
}

/// <summary>
/// One file move inside the staged workflow folder: original path, new path and the unique
/// temporary path the file travels through. Paths are relative to the workflow folder.
/// </summary>
public sealed class Model_WorkflowScreenshotRenameEntry
{
    public string From { get; set; } = string.Empty;

    public string To { get; set; } = string.Empty;

    public string Temp { get; set; } = string.Empty;

    public Enum_WorkflowScreenshotRenameRole Role { get; set; }
}

/// <summary>
/// One metadata file whose structured reference fields change, keeping the exact original text
/// for rollback and the exact new text written during the staging phase.
/// </summary>
public sealed class Model_WorkflowScreenshotRenameRewrite
{
    public string From { get; set; } = string.Empty;

    public string To { get; set; } = string.Empty;

    public Enum_WorkflowScreenshotRenameRole Role { get; set; }

    public string OriginalContent { get; set; } = string.Empty;

    public string NewContent { get; set; } = string.Empty;
}
