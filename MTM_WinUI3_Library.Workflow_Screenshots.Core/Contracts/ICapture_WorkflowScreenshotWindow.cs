using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;

/// <summary>
/// Host-neutral window capture contract implemented by the WinUI 3 library.
/// </summary>
public interface ICapture_WorkflowScreenshotWindow
{
    Task<byte[]> CapturePngAsync(IntPtr windowHandle, CancellationToken cancellationToken = default);

    string? GetWindowTitle(IntPtr windowHandle);

    bool IsWindowCapturable(IntPtr windowHandle);
}

public sealed record Model_WorkflowScreenshotCaptureOutcome(
    bool Success,
    byte[]? PngBytes,
    string? WindowTitle,
    string? Error);
