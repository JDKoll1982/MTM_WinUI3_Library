using System.Globalization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;

/// <summary>
/// Validates workflow names as file/folder-safe names and builds the standard file names.
/// </summary>
public static class Helper_WorkflowScreenshotName
{
    public const int MaxWorkflowNameLength = 80;

    private static readonly HashSet<string> s_reservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON",
        "PRN",
        "AUX",
        "NUL",
        "COM1",
        "COM2",
        "COM3",
        "COM4",
        "COM5",
        "COM6",
        "COM7",
        "COM8",
        "COM9",
        "LPT1",
        "LPT2",
        "LPT3",
        "LPT4",
        "LPT5",
        "LPT6",
        "LPT7",
        "LPT8",
        "LPT9",
    };

    public static bool TryNormalize(string? input, out string normalized, out string error)
    {
        normalized = (input ?? string.Empty).Trim();
        error = string.Empty;

        if (normalized.Length == 0)
        {
            error = "Enter a workflow name.";
            return false;
        }

        if (normalized.Length > MaxWorkflowNameLength)
        {
            error = $"Workflow name must be {MaxWorkflowNameLength} characters or fewer.";
            return false;
        }

        if (normalized is "." or "..")
        {
            error = "Workflow name cannot be '.' or '..'.";
            return false;
        }

        if (normalized.EndsWith('.') || normalized.EndsWith(' '))
        {
            error = "Workflow name cannot end with a period or a space.";
            return false;
        }

        if (normalized.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "Workflow name cannot contain any of these characters: \\ / : * ? \" < > |";
            return false;
        }

        var stem = normalized.Split('.')[0];
        if (s_reservedDeviceNames.Contains(stem))
        {
            error = "That name is reserved by Windows. Choose another workflow name.";
            return false;
        }

        return true;
    }

    public static bool IsValid(string? input) => TryNormalize(input, out _, out _);

    public static string GetStepFileName(string workflowName, int stepNumber, int padding = 3)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowName);
        ArgumentOutOfRangeException.ThrowIfLessThan(stepNumber, 1);
        padding = Math.Clamp(padding, 1, 6);
        return $"{workflowName}-{stepNumber.ToString($"D{padding}", CultureInfo.InvariantCulture)}.png";
    }

    public static string GetManifestFileName(string workflowName) => $"{workflowName}.json";

    public static string GetAnnotationSpecFileName(string workflowName) => $"{workflowName}.annotations.json";
}
