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

    /// <summary>
    /// Returns the capturable top-level windows that belong to the host application (the host window
    /// plus secondary windows and dialogs), in z-order, top-most first.
    /// </summary>
    IReadOnlyList<IntPtr> EnumerateAppWindows(IntPtr hostWindowHandle) =>
        hostWindowHandle == IntPtr.Zero ? [] : [hostWindowHandle];

    /// <summary>
    /// Returns the visible transient popup windows (ComboBox dropdowns, flyouts, menus) associated
    /// with <paramref name="hostWindowHandle"/>, in z-order, top-most first. Popups are composited
    /// into their owner window capture rather than saved as separate screenshots.
    /// </summary>
    IReadOnlyList<IntPtr> EnumeratePopupWindows(IntPtr hostWindowHandle) => [];

    /// <summary>
    /// Returns the current foreground window handle, or <see cref="IntPtr.Zero"/> when unavailable.
    /// </summary>
    IntPtr GetForegroundWindowHandle() => IntPtr.Zero;
}

public sealed record Model_WorkflowScreenshotCaptureOutcome(
    bool Success,
    byte[]? PngBytes,
    string? WindowTitle,
    string? Error);
