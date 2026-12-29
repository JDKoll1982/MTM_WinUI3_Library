using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

/// <summary>
/// Locates the host repository root: settings override, then environment variable, then walking up to .git.
/// </summary>
public static class Helper_WorkflowScreenshotRepoRoot
{
    public const string EnvironmentVariableName = "MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT";

    public static Model_WorkflowScreenshotRepoRootResolution Resolve(
        string? settingsOverride = null,
        string? appBaseDirectory = null,
        string? currentDirectory = null,
        Func<string, string?>? getEnvironmentVariable = null,
        Func<string, bool>? directoryExists = null,
        Func<string, bool>? fileExists = null)
    {
        directoryExists ??= Directory.Exists;
        fileExists ??= File.Exists;
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

        if (!string.IsNullOrWhiteSpace(settingsOverride))
        {
            var candidate = settingsOverride.Trim();
            if (directoryExists(candidate))
            {
                return new Model_WorkflowScreenshotRepoRootResolution(
                    Path.GetFullPath(candidate),
                    "Settings override",
                    candidate);
            }

            return new Model_WorkflowScreenshotRepoRootResolution(
                null,
                "Settings override",
                $"The configured repo root \"{candidate}\" does not exist. Fix it in Workflow Screenshots settings or clear the override.");
        }

        var environmentValue = getEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(environmentValue))
        {
            var candidate = environmentValue.Trim();
            if (directoryExists(candidate))
            {
                return new Model_WorkflowScreenshotRepoRootResolution(
                    Path.GetFullPath(candidate),
                    "Environment variable",
                    candidate);
            }

            return new Model_WorkflowScreenshotRepoRootResolution(
                null,
                "Environment variable",
                $"{EnvironmentVariableName} points at \"{candidate}\", which does not exist.");
        }

        if (!string.IsNullOrWhiteSpace(appBaseDirectory))
        {
            var found = FindGitRoot(appBaseDirectory, directoryExists, fileExists);
            if (found is not null)
            {
                return new Model_WorkflowScreenshotRepoRootResolution(
                    found,
                    "Auto-detected from application folder",
                    found);
            }
        }

        if (!string.IsNullOrWhiteSpace(currentDirectory))
        {
            var found = FindGitRoot(currentDirectory, directoryExists, fileExists);
            if (found is not null)
            {
                return new Model_WorkflowScreenshotRepoRootResolution(
                    found,
                    "Auto-detected from working directory",
                    found);
            }
        }

        return new Model_WorkflowScreenshotRepoRootResolution(
            null,
            "Not found",
            $"No .git folder was found above the application folder or the working directory. Set the repo root in Workflow Screenshots settings or set the {EnvironmentVariableName} environment variable.");
    }

    public static string? FindGitRoot(
        string startDirectory,
        Func<string, bool>? directoryExists = null,
        Func<string, bool>? fileExists = null)
    {
        directoryExists ??= Directory.Exists;
        fileExists ??= File.Exists;

        try
        {
            var current = new DirectoryInfo(Path.GetFullPath(startDirectory));
            while (current is not null)
            {
                var gitMarker = Path.Combine(current.FullName, ".git");
                if (directoryExists(gitMarker) || fileExists(gitMarker))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }

        return null;
    }
}
