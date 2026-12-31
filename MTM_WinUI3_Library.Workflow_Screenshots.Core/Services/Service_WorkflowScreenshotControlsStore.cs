using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Raised when the controls companion file is invalid or declares an unsupported schema version.
/// </summary>
public sealed class WorkflowScreenshotControlsException : JsonException
{
    public WorkflowScreenshotControlsException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Loads and atomically saves the <c>{WorkflowName}.controls.json</c> companion file.
/// </summary>
public sealed class Service_WorkflowScreenshotControlsStore
{
    public Model_WorkflowScreenshotControlsFile? Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            return null;
        }

        var json = File.ReadAllText(filePath);
        var file = JsonSerializer.Deserialize<Model_WorkflowScreenshotControlsFile>(
            json,
            WorkflowScreenshotJson.Options);
        if (file is null)
        {
            return null;
        }

        if (file.SchemaVersion != Model_WorkflowScreenshotControlsFile.CurrentSchemaVersion)
        {
            throw new WorkflowScreenshotControlsException(
                $"Unsupported controls schemaVersion {file.SchemaVersion}. "
                + $"Only schemaVersion {Model_WorkflowScreenshotControlsFile.CurrentSchemaVersion} is supported.");
        }

        var controls = new Dictionary<string, Model_WorkflowScreenshotControlDescriptor>(StringComparer.Ordinal);
        if (file.Controls is not null)
        {
            foreach (var pair in file.Controls)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key) && pair.Value is not null)
                {
                    controls[pair.Key] = pair.Value;
                }
            }
        }

        file.Controls = controls;
        return file;
    }

    public void Save(string filePath, Model_WorkflowScreenshotControlsFile file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(file);
        if (file.SchemaVersion != Model_WorkflowScreenshotControlsFile.CurrentSchemaVersion)
        {
            throw new WorkflowScreenshotControlsException(
                $"Unsupported controls schemaVersion {file.SchemaVersion}. "
                + $"Only schemaVersion {Model_WorkflowScreenshotControlsFile.CurrentSchemaVersion} is supported.");
        }

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(file, WorkflowScreenshotJson.Options);
        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup of a partially written temporary file.
            }
        }
    }
}
