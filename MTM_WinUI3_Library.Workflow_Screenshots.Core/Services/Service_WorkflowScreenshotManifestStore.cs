using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

public interface IService_WorkflowScreenshotManifestStore
{
    void Save(string filePath, Model_WorkflowScreenshotManifest manifest);
}

/// <summary>
/// Raised when a manifest cannot be upgraded, is invalid, or declares an unsupported schema version.
/// </summary>
public sealed class WorkflowScreenshotManifestException : JsonException
{
    public WorkflowScreenshotManifestException(string message)
        : base(message)
    {
    }
}

public sealed class Service_WorkflowScreenshotManifestStore : IService_WorkflowScreenshotManifestStore
{
    public void Save(string filePath, Model_WorkflowScreenshotManifest manifest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(manifest);

        EnsureWritableSchemaVersion(manifest);
        Validate(manifest);

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(manifest, WorkflowScreenshotJson.Options);
        var tempPath = filePath + ".tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch
        {
            try
            {
                // File.Delete ignores a missing temp file, so a failed write leaves nothing beside the manifest.
                File.Delete(tempPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The original failure matters more than a temp file that cannot be removed.
            }

            throw;
        }
    }

    public Model_WorkflowScreenshotManifest? Load(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        var json = File.ReadAllText(filePath);
        var manifest = JsonSerializer.Deserialize<Model_WorkflowScreenshotManifest>(
            json,
            WorkflowScreenshotJson.Options);
        if (manifest is null)
        {
            return null;
        }

        if (manifest.SchemaVersion > Model_WorkflowScreenshotManifest.CurrentSchemaVersion)
        {
            throw new WorkflowScreenshotManifestException(
                $"Unsupported manifest schemaVersion {manifest.SchemaVersion}. "
                + $"Supported versions are {Model_WorkflowScreenshotManifest.LegacySchemaVersion} and "
                + $"{Model_WorkflowScreenshotManifest.CurrentSchemaVersion}.");
        }

        if (manifest.SchemaVersion < Model_WorkflowScreenshotManifest.LegacySchemaVersion)
        {
            throw new WorkflowScreenshotManifestException(
                $"Unsupported manifest schemaVersion {manifest.SchemaVersion}. "
                + $"Supported versions are {Model_WorkflowScreenshotManifest.LegacySchemaVersion} and "
                + $"{Model_WorkflowScreenshotManifest.CurrentSchemaVersion}.");
        }

        Validate(manifest);
        return manifest;
    }

    public static void Validate(Model_WorkflowScreenshotManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        if (manifest.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video && manifest.Steps.Count > 0)
        {
            throw new WorkflowScreenshotManifestException(
                "A video manifest cannot contain screenshot steps.");
        }

        if (manifest.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Screenshots && manifest.Video is not null)
        {
            throw new WorkflowScreenshotManifestException(
                "A screenshots manifest cannot contain video metadata.");
        }

        if (manifest.Video is { } video)
        {
            if (string.IsNullOrWhiteSpace(video.FileName))
            {
                throw new WorkflowScreenshotManifestException("Video metadata requires a file name.");
            }

            if (video.Width <= 0 || video.Height <= 0)
            {
                throw new WorkflowScreenshotManifestException("Video width and height must be positive.");
            }

            if (video.FrameRate <= 0)
            {
                throw new WorkflowScreenshotManifestException("Video frame rate must be positive.");
            }

            if (video.DurationMs < 0)
            {
                throw new WorkflowScreenshotManifestException("Video duration cannot be negative.");
            }

            if (video.EndedAtUtc is { } endedAtUtc && endedAtUtc < video.StartedAtUtc)
            {
                throw new WorkflowScreenshotManifestException(
                    "Video end timestamp cannot be earlier than its start timestamp.");
            }
        }
    }

    private static void EnsureWritableSchemaVersion(Model_WorkflowScreenshotManifest manifest)
    {
        if (manifest.SchemaVersion > Model_WorkflowScreenshotManifest.CurrentSchemaVersion)
        {
            throw new WorkflowScreenshotManifestException(
                $"Unsupported manifest schemaVersion {manifest.SchemaVersion}. "
                + $"Supported versions are {Model_WorkflowScreenshotManifest.LegacySchemaVersion} and "
                + $"{Model_WorkflowScreenshotManifest.CurrentSchemaVersion}.");
        }

        if (manifest.SchemaVersion < Model_WorkflowScreenshotManifest.LegacySchemaVersion)
        {
            throw new WorkflowScreenshotManifestException(
                $"Unsupported manifest schemaVersion {manifest.SchemaVersion}. "
                + $"Supported versions are {Model_WorkflowScreenshotManifest.LegacySchemaVersion} and "
                + $"{Model_WorkflowScreenshotManifest.CurrentSchemaVersion}.");
        }

        // A v1 manifest opened read-only is upgraded only when it is explicitly written back.
        manifest.SchemaVersion = Model_WorkflowScreenshotManifest.CurrentSchemaVersion;
    }
}
