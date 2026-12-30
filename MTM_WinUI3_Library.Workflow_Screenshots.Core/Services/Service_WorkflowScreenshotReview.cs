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

        // Review is observational. Recovery belongs to an explicit maintenance operation.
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
        // Consume each saved decision at most once. A new copy must never steal
        // a choice from an existing file with identical pixels.
        var available = sidecar.Frames.ToList();
        var existingNames = rawFiles.Select(file => Path.GetFileName(file))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var rawFile in rawFiles)
        {
            var sourceFileName = Path.GetFileName(rawFile);
            var hash = ComputeSha256(rawFile);
            var candidates = available.Where(item =>
                string.Equals(item.SourceSha256, hash, StringComparison.OrdinalIgnoreCase)).ToList();
            var choice = candidates.FirstOrDefault(item =>
                string.Equals(item.Source, sourceFileName, StringComparison.OrdinalIgnoreCase));
            if (choice is null && candidates.Count == 1 && !existingNames.Contains(candidates[0].Source))
            {
                choice = candidates[0];
            }
            if (choice is not null)
            {
                available.Remove(choice);
            }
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
            var renderedPath = IsPngLeaf(outputName) ? Path.Combine(annotatedDirectory, outputName) : null;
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
                []));
        }

        var ordered = frames.OrderBy(frame => frame.StepNumber ?? int.MaxValue)
            .ThenBy(frame => frame.SourceFileName, StringComparer.OrdinalIgnoreCase).ToList();
        return Evaluate(new Model_WorkflowScreenshotReviewState(
            fullDirectory, workflowName, manifest, sidecarPath, sidecar, ordered, [], []));
    }

    private static bool IsPngLeaf(string name) =>
        !string.IsNullOrWhiteSpace(name)
        && name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && name.IndexOfAny(['/', '\\', ':']) < 0;

    // Rebuild only the editorial checks. Preserve the snapshot of disk and manifest data.
    public static Model_WorkflowScreenshotReviewState Evaluate(Model_WorkflowScreenshotReviewState state)
    {
        var blocking = new List<string>(state.Sidecar.BlockingIssues);
        var warnings = new List<string>();
        var names = state.Frames.Select(frame => frame.SourceFileName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var missing in state.Manifest?.Steps ?? [])
        {
            if (!names.Contains(missing.FileName))
            {
                warnings.Add($"Manifest step '{missing.FileName}' has no raw PNG in the workflow folder.");
            }
        }
        if (state.Manifest is null)
        {
            warnings.Add("Manifest missing or unreadable. Frames are ordered by file name.");
        }
        else
        {
            var listed = state.Manifest.Steps.Select(step => step.FileName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var extra in names.Where(name => !listed.Contains(name)))
            {
                warnings.Add($"Unlisted capture '{extra}' is shown after the recorded steps.");
            }
        }
        if (state.Manifest?.Completion != Enum_WorkflowScreenshotWorkflowCompletion.Completed)
        {
            warnings.Add("Workflow completion is not recorded. Treat this as an excerpt.");
            if (state.Sidecar.ClaimsFullWorkflow)
            {
                blocking.Add("A full-workflow claim is blocked until completion evidence is recorded.");
            }
        }
        if (!state.Frames.Any(frame => frame.Choice.Selected))
        {
            warnings.Add("No frames are selected for review.");
        }

        var checkedFrames = new List<Model_WorkflowScreenshotReviewFrame>();
        foreach (var frame in state.Frames)
        {
            var item = frame.Choice;
            var issues = new List<string>();
            if (item.Selected && string.IsNullOrWhiteSpace(item.AltText))
            {
                issues.Add($"Selected frame '{frame.SourceFileName}' has no alt text.");
            }
            if (item.Blocking)
            {
                issues.Add(string.IsNullOrWhiteSpace(item.Issue)
                    ? $"Frame '{frame.SourceFileName}' is flagged as blocking."
                    : $"Frame '{frame.SourceFileName}': {item.Issue}");
            }
            if (item.Selected && frame.RenderedPath is null)
            {
                warnings.Add($"{frame.StepLabel} needs an annotated image.");
            }
            if (item.Selected && string.IsNullOrWhiteSpace(item.PrivacyDisposition))
            {
                warnings.Add($"{frame.StepLabel} needs a privacy note.");
            }
            if (item.Selected && item.Decision == Enum_WorkflowScreenshotReviewDecision.Undecided)
            {
                warnings.Add($"{frame.StepLabel} needs a decision.");
            }
            blocking.AddRange(issues);
            checkedFrames.Add(frame with { Issues = issues });
        }
        return state with
        {
            Frames = checkedFrames,
            BlockingIssues = blocking.Distinct(StringComparer.Ordinal).ToList(),
            Warnings = warnings.Distinct(StringComparer.Ordinal).ToList(),
        };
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
                if (!string.IsNullOrWhiteSpace(manifest?.WorkflowName)
                    && Helper_WorkflowScreenshotName.TryNormalize(manifest.WorkflowName, out _, out _))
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
