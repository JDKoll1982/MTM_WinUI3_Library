using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Loads the repo-local <c>workflow-triggers.json</c> file from the screenshots output folder.
/// </summary>
public sealed class Service_WorkflowScreenshotTriggerConfigStore
{
    public string GetConfigPath(string repoRoot, string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        var relative = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath);
        return Path.Combine(Path.GetFullPath(repoRoot), relative, Model_WorkflowScreenshotTriggerConfig.FileName);
    }

    public Model_WorkflowScreenshotTriggerConfigLoadResult Load(
        string? repoRoot,
        string? outputFolderRelativePath = null)
    {
        if (string.IsNullOrWhiteSpace(repoRoot))
        {
            return new Model_WorkflowScreenshotTriggerConfigLoadResult(
                false,
                string.Empty,
                new Model_WorkflowScreenshotTriggerConfig(),
                null);
        }

        string path;
        try
        {
            path = GetConfigPath(repoRoot, outputFolderRelativePath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return new Model_WorkflowScreenshotTriggerConfigLoadResult(
                false,
                string.Empty,
                new Model_WorkflowScreenshotTriggerConfig(),
                ex.Message);
        }

        if (!File.Exists(path))
        {
            return new Model_WorkflowScreenshotTriggerConfigLoadResult(
                false,
                path,
                new Model_WorkflowScreenshotTriggerConfig(),
                null);
        }

        try
        {
            var json = File.ReadAllText(path);
            var config = JsonSerializer.Deserialize<Model_WorkflowScreenshotTriggerConfig>(
                json,
                WorkflowScreenshotJson.Options);
            if (config is null)
            {
                return new Model_WorkflowScreenshotTriggerConfigLoadResult(
                    true,
                    path,
                    new Model_WorkflowScreenshotTriggerConfig(),
                    "The file is empty.");
            }

            config.Workflows ??= [];
            return new Model_WorkflowScreenshotTriggerConfigLoadResult(true, path, config, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Model_WorkflowScreenshotTriggerConfigLoadResult(
                true,
                path,
                new Model_WorkflowScreenshotTriggerConfig(),
                ex.Message);
        }
    }
}
