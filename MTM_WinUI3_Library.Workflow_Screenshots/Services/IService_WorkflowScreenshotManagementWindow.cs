using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Single management-window host for the shared workflow screenshot service. It opens or
/// activates the one library-owned management window and owns no window reference itself.
/// </summary>
public interface IService_WorkflowScreenshotManagementWindow
{
    /// <summary>
    /// Opens the library-owned management window, or activates the one already open and reloads
    /// its list, and returns the window support's result unchanged, including a refusal when the
    /// window cannot be shown.
    /// </summary>
    Model_WorkflowScreenshotManagementResult OpenOrActivate();
}
