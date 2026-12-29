using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

public interface IService_WorkflowScreenshotManifestStore
{
    void Save(string filePath, Model_WorkflowScreenshotManifest manifest);
}

public sealed class Service_WorkflowScreenshotManifestStore : IService_WorkflowScreenshotManifestStore
{
    public void Save(string filePath, Model_WorkflowScreenshotManifest manifest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(manifest);

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(manifest, WorkflowScreenshotJson.Options);
        var tempPath = filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, filePath, overwrite: true);
    }

    public Model_WorkflowScreenshotManifest? Load(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            json,
            WorkflowScreenshotJson.Options);
    }
}
