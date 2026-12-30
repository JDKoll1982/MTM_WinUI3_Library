namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

public sealed class Model_WorkflowScreenshotPopupActivityEventArgs(IntPtr popupWindowHandle) : EventArgs
{
    public IntPtr PopupWindowHandle { get; } = popupWindowHandle;
}
