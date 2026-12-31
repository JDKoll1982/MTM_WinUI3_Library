using System.Diagnostics;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

/// <summary>
/// Opens File Explorer at a folder that the caller has already verified.
/// </summary>
public static class Helper_WorkflowScreenshotExplorer
{
    /// <summary>Starts File Explorer at <paramref name="folderPath"/>.</summary>
    public static void OpenFolder(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{folderPath}\"",
            UseShellExecute = true,
        });
    }
}
