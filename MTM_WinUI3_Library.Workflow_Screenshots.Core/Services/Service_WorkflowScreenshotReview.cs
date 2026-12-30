using System.Security.Cryptography;
using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Loads a workflow folder for editorial review and keeps choices in a source-hash-keyed sidecar.
/// </summary>
public sealed class Service_WorkflowScreenshotReview
{
    public const int SupportedSidecarSchemaVersion = 1;

    public string GetSidecarPath(string workflowDirectory)
    {
        var fullDirectory = Path.GetFullPath(workflowDirectory);
        var workflowName = ResolveWorkflowName(fullDirectory);
        return Path.Combine(fullDirectory, Helper_WorkflowScreenshotName.GetReviewSidecarFileName(workflowName));
    }

    public Model_WorkflowScreenshotReviewState Load(string workflowDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowDirectory);
        var fullDirectory = Path.GetFullPath(workflowDirectory);
        if (!Directory.Exists(fullDirectory))
        {
            throw new DirectoryNotFoundException($"Workflow folder not found: {fullDirectory}");
        }

        new Service_WorkflowScreenshotWorkspace().ReconcileRawFilesInDirectory(fullDirectory);
        var workflowName = ResolveWorkflowName(fullDirectory);
        var manifestPath = Path.Combine(fullDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(workflowName));
        var manifest = LoadManifest(manifestPath);
        var rawDirectory = Path.Combine(fullDirectory, "raw");
        var annotatedDirectory = Path.Combine(fullDirectory, "annotated");
        var sidecarPath = Path.Combine(fullDirectory, Helper_WorkflowScreenshotName.GetReviewSidecarFileName(workflowName));
        var sidecar = LoadSidecar(sidecarPath) ?? new Model_WorkflowScreenshotReviewSidecar
        {
            WorkflowName = workflowName,
        };
        sidecar.WorkflowName = workflowName;
        sidecar.Frames ??= [];
        sidecar.BlockingIssues ??= [];

        var steps = new Dictionary<string, Model_WorkflowScreenshotStep>(StringComparer.OrdinalIgnoreCase);
        foreach (var step in manifest?.Steps ?? [])
        {
            steps.TryAdd(step.FileName, step);
        }

        var rawFiles = Directory.Exists(rawDirectory)
            ? Directory.GetFiles(rawDirectory, "*.png", SearchOption.TopDirectoryOnly)
                .OrderBy(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [];
        var frames = new List<Model_WorkflowScreenshotReviewFrame>();
        var blocking = new List<string>(sidecar.BlockingIssues);
        var warnings = new List<string>();
        var rawNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawFile in rawFiles)
        {
            var sourceFileName = Path.GetFileName(rawFile);
            rawNames.Add(sourceFileName);
            var hash = ComputeSha256(rawFile);
            var choice = sidecar.Frames.FirstOrDefault(frame =>
                string.Equals(frame.SourceSha256, hash, StringComparison.OrdinalIgnoreCase));
            if (choice is null)
            {
                choice = new Model_WorkflowScreenshotReviewFrameChoice
                {
                    Source = sourceFileName,
                    SourceSha256 = hash,
                };
                sidecar.Frames.Add(choice);
            }
            else
            {
                choice.Source = sourceFileName;
            }

            steps.TryGetValue(sourceFileName, out var step);
            var outputName = string.IsNullOrWhiteSpace(choice.Output) ? sourceFileName : choice.Output.Trim();
            var renderedPath = Path.Combine(annotatedDirectory, outputName);
            var frameIssues = new List<string>();
            if (choice.Selected && string.IsNullOrWhiteSpace(choice.AltText))
            {
                frameIssues.Add($"Selected frame '{sourceFileName}' has no alt text.");
            }

            if (choice.Blocking)
            {
                frameIssues.Add(string.IsNullOrWhiteSpace(choice.Issue)
                    ? $"Frame '{sourceFileName}' is flagged as blocking."
                    : $"Frame '{sourceFileName}': {choice.Issue}");
            }

            blocking.AddRange(frameIssues);
            frames.Add(new Model_WorkflowScreenshotReviewFrame(
                sourceFileName,
                hash,
                step?.StepNumber,
                step?.StepName,
                step?.Trigger,
                step?.CapturedAtUtc,
                rawFile,
                File.Exists(renderedPath) ? renderedPath : null,
                choice,
                frameIssues));
        }

        foreach (var missing in steps.Keys.Where(name => !rawNames.Contains(name)))
        {
            warnings.Add($"Manifest step '{missing}' has no raw PNG in the workflow folder.");
        }

        if (manifest is null)
        {
            warnings.Add("Manifest not found; frame order falls back to raw file names.");
        }

        var completionRecorded = manifest?.Completion == Enum_WorkflowScreenshotWorkflowCompletion.Completed;
        if (!completionRecorded)
        {
            warnings.Add("Workflow completion is not recorded; this review covers an excerpt.");
            if (sidecar.ClaimsFullWorkflow)
            {
                blocking.Add("A full-workflow claim is blocked until completion evidence is recorded.");
            }
        }

        if (!frames.Any(frame => frame.Choice.Selected))
        {
            warnings.Add("No frames are selected for review.");
        }

        return new Model_WorkflowScreenshotReviewState(
            fullDirectory,
            workflowName,
            manifest,
            sidecarPath,
            sidecar,
            frames,
            blocking.Distinct(StringComparer.Ordinal).ToList(),
            warnings.Distinct(StringComparer.Ordinal).ToList());
    }

    public void SaveSidecar(string workflowDirectory, Model_WorkflowScreenshotReviewSidecar sidecar)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowDirectory);
        ArgumentNullException.ThrowIfNull(sidecar);

        sidecar.SchemaVersion = SupportedSidecarSchemaVersion;
        sidecar.Frames ??= [];
        sidecar.BlockingIssues ??= [];
        var sidecarPath = GetSidecarPath(workflowDirectory);
        var directory = Path.GetDirectoryName(sidecarPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(sidecar, WorkflowScreenshotJson.Options);
        var tempPath = sidecarPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, sidecarPath, overwrite: true);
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
                // Best-effort cleanup of a partial sidecar write.
            }
        }
    }

    public static string ComputeSha256(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static Model_WorkflowScreenshotReviewSidecar? LoadSidecar(string sidecarPath)
    {
        if (!File.Exists(sidecarPath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(sidecarPath);
            var sidecar = JsonSerializer.Deserialize<Model_WorkflowScreenshotReviewSidecar>(
                json,
                WorkflowScreenshotJson.Options);
            if (sidecar is not null && sidecar.SchemaVersion != SupportedSidecarSchemaVersion)
            {
                throw new InvalidOperationException(
                    $"Unsupported review sidecar schemaVersion {sidecar.SchemaVersion}. Only schemaVersion {SupportedSidecarSchemaVersion} is supported.");
            }

            return sidecar;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"The review sidecar could not be read: {ex.Message}", ex);
        }
    }

    private static Model_WorkflowScreenshotManifest? LoadManifest(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            return null;
        }

        try
        {
            return new Service_WorkflowScreenshotManifestStore().Load(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static string ResolveWorkflowName(string workflowDirectory)
    {
        var folderName = Path.GetFileName(workflowDirectory.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar));
        var manifestPath = Path.Combine(workflowDirectory, Helper_WorkflowScreenshotName.GetManifestFileName(folderName));
        try
        {
            if (File.Exists(manifestPath))
            {
                var manifest = new Service_WorkflowScreenshotManifestStore().Load(manifestPath);
                if (!string.IsNullOrWhiteSpace(manifest?.WorkflowName))
                {
                    return manifest.WorkflowName;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Fall back to the folder name when the manifest cannot be read.
        }

        return folderName;
    }
}
