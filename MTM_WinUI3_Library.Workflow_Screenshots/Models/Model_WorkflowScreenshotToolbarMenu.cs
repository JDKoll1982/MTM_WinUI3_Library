using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Models;

/// <summary>
/// The management command a toolbar menu item dispatches. The seven per-workflow values follow
/// the required menu order; <see cref="ManageWorkflows"/> is the separate top-level command.
/// </summary>
public enum Enum_WorkflowScreenshotToolbarMenuCommand
{
    ResumeCapture,
    OpenReview,
    Rename,
    EditSteps,
    EditDetails,
    Delete,
    OpenFolder,
    ManageWorkflows,
}

/// <summary>
/// One immutable node of the toolbar context menu: a submenu, a command item, or a disabled
/// message item. <see cref="Command"/> is null for headers and message items.
/// </summary>
public sealed record Model_WorkflowScreenshotToolbarMenuItem
{
    public Enum_WorkflowScreenshotToolbarMenuCommand? Command { get; init; }

    public string Label { get; init; } = string.Empty;

    public string AutomationName { get; init; } = string.Empty;

    public bool IsEnabled { get; init; } = true;

    public bool IsSubmenu { get; init; }

    public string? WorkflowName { get; init; }

    public string? FolderPath { get; init; }

    public Enum_WorkflowScreenshotCaptureMode? CaptureMode { get; init; }

    public IReadOnlyList<Model_WorkflowScreenshotToolbarMenuItem> Children { get; init; } = [];

    public IReadOnlyList<string> Messages { get; init; } = [];
}

/// <summary>
/// The whole toolbar context menu built from one fresh workflow list: the
/// <c>Existing workflows</c> header submenu, its workflow entries, the list-level messages and
/// the separate <c>Manage workflows…</c> command.
/// </summary>
public sealed record Model_WorkflowScreenshotToolbarMenu
{
    public Model_WorkflowScreenshotToolbarMenuItem ExistingWorkflowsHeader { get; init; } = new();

    public IReadOnlyList<Model_WorkflowScreenshotToolbarMenuItem> Workflows { get; init; } = [];

    public IReadOnlyList<Model_WorkflowScreenshotToolbarMenuItem> Messages { get; init; } = [];

    public Model_WorkflowScreenshotToolbarMenuItem ManageWorkflows { get; init; } = new();

    public bool HasWorkflows { get; init; }
}
