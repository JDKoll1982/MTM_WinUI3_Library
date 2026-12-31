using System.Text.Json.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>
/// Companion controls file beside the manifest: short stable IDs mapped to deduplicated,
/// sanitized UI Automation descriptors referenced from the activity log.
/// </summary>
public sealed class Model_WorkflowScreenshotControlsFile
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public Dictionary<string, Model_WorkflowScreenshotControlDescriptor> Controls { get; set; } =
        new(StringComparer.Ordinal);
}

/// <summary>
/// Short-keyed UI Automation control descriptor: t = control type, n = safe name,
/// id = automation ID, c = class name, r = screen rectangle [x, y, width, height],
/// w = safe window label.
/// </summary>
public sealed class Model_WorkflowScreenshotControlDescriptor
{
    [JsonPropertyName("t")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("n")]
    public string? Name { get; set; }

    [JsonPropertyName("id")]
    public string? AutomationId { get; set; }

    [JsonPropertyName("c")]
    public string? ClassName { get; set; }

    [JsonPropertyName("r")]
    public int[] Bounds { get; set; } = [0, 0, 0, 0];

    [JsonPropertyName("w")]
    public string? WindowLabel { get; set; }
}
