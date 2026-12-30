using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Loads the repo-local <c>workflow-triggers.json</c> file from the screenshots output folder.
/// </summary>
public sealed class Service_WorkflowScreenshotTriggerConfigStore
{
    private readonly object _cacheSync = new();
    private readonly Dictionary<string, CachedEntry> _cache = new(StringComparer.OrdinalIgnoreCase);

    public string GetConfigPath(string repoRoot, string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        var relative = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath);
        return Path.Combine(Path.GetFullPath(repoRoot), relative, Model_WorkflowScreenshotTriggerConfig.FileName);
    }

    /// <summary>Clears the cached config so the next load rereads from disk.</summary>
    public void Refresh()
    {
        lock (_cacheSync)
        {
            _cache.Clear();
        }
    }

    public Model_WorkflowScreenshotTriggerConfigLoadResult Load(
        string? repoRoot,
        string? outputFolderRelativePath = null,
        bool forceRefresh = false)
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

        var stamp = GetFileStamp(path);
        if (!forceRefresh)
        {
            lock (_cacheSync)
            {
                if (_cache.TryGetValue(path, out var cached) && cached.Stamp == stamp)
                {
                    return cached.Result;
                }
            }
        }

        var result = LoadFromDisk(path);
        lock (_cacheSync)
        {
            _cache[path] = new CachedEntry(stamp, result);
        }

        return result;
    }

    private static string GetFileStamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists
                ? $"{info.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{info.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
                : "missing";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "missing";
        }
    }

    private static Model_WorkflowScreenshotTriggerConfigLoadResult LoadFromDisk(string path)
    {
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

    private sealed record CachedEntry(string Stamp, Model_WorkflowScreenshotTriggerConfigLoadResult Result);
}
