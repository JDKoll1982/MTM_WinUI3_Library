namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

/// <summary>
/// A captured transient window (ComboBox dropdown, Flyout, MenuFlyout, context menu) positioned
/// in screen coordinates relative to the base window capture.
/// </summary>
public sealed record Model_WorkflowScreenshotPopupOverlay(
    byte[] PngBytes,
    int ScreenLeft,
    int ScreenTop,
    float CornerRadius = 0);
