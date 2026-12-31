using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

/// <summary>
/// Projects one workflow list result into the complete toolbar context menu tree: labels, order,
/// enable rules, automation names and the empty and diagnostic messages.
/// </summary>
public static class Helper_WorkflowScreenshotToolbarMenu
{
    public const string ExistingWorkflowsLabel = "Existing workflows";

    public const string ManageWorkflowsLabel = "Manage workflows…";

    public const string NoWorkflowsMessage = "No workflows found in the output folder.";

    private static readonly Enum_WorkflowScreenshotToolbarMenuCommand[] PerWorkflowCommands =
    [
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture,
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview,
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename,
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps,
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails,
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete,
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder,
    ];

    /// <summary>Builds the whole menu tree from one workflow list result.</summary>
    public static Model_WorkflowScreenshotToolbarMenu Build(Model_WorkflowScreenshotWorkflowListResult listResult)
    {
        ArgumentNullException.ThrowIfNull(listResult);

        var messages = new List<Model_WorkflowScreenshotToolbarMenuItem>();
        foreach (var diagnostic in listResult.Diagnostics)
        {
            messages.Add(MessageItem(diagnostic));
        }

        var hasWorkflows = listResult.Workflows.Count > 0;
        if (!hasWorkflows && listResult.Diagnostics.Count == 0)
        {
            messages.Add(MessageItem(NoWorkflowsMessage));
        }

        var workflows = listResult.Workflows.Select(BuildWorkflow).ToList();
        var headerChildren = new List<Model_WorkflowScreenshotToolbarMenuItem>(messages);
        headerChildren.AddRange(workflows);

        var header = new Model_WorkflowScreenshotToolbarMenuItem
        {
            Label = ExistingWorkflowsLabel,
            AutomationName = ExistingWorkflowsLabel,
            IsEnabled = true,
            IsSubmenu = true,
            Children = headerChildren,
            Messages = listResult.Diagnostics,
        };

        return new Model_WorkflowScreenshotToolbarMenu
        {
            ExistingWorkflowsHeader = header,
            Workflows = workflows,
            Messages = messages,
            ManageWorkflows = new Model_WorkflowScreenshotToolbarMenuItem
            {
                Command = Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows,
                Label = ManageWorkflowsLabel,
                AutomationName = "Manage workflows",
                IsEnabled = true,
            },
            HasWorkflows = hasWorkflows,
        };
    }

    /// <summary>
    /// Builds the Delete confirmation identity from the workflow menu item the operator saw: the
    /// exact workflow name and folder path, confirmed only after the operator confirms.
    /// </summary>
    public static Model_WorkflowScreenshotDestructiveRequest CreateDeleteConfirmation(
        Model_WorkflowScreenshotToolbarMenuItem item,
        bool confirmed)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new Model_WorkflowScreenshotDestructiveRequest(
            Model_WorkflowScreenshotDestructiveRequest.DeleteAction,
            item.WorkflowName ?? string.Empty,
            item.FolderPath ?? string.Empty,
            confirmed);
    }

    private static Model_WorkflowScreenshotToolbarMenuItem BuildWorkflow(
        Model_WorkflowScreenshotWorkflowSummary workflow)
    {
        var children = new List<Model_WorkflowScreenshotToolbarMenuItem>();
        foreach (var diagnostic in workflow.Diagnostics)
        {
            children.Add(MessageItem(diagnostic));
        }

        var manifestReady = workflow.HasManifest && workflow.Diagnostics.Count == 0;
        var isVideo = workflow.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video;
        foreach (var command in PerWorkflowCommands)
        {
            children.Add(new Model_WorkflowScreenshotToolbarMenuItem
            {
                Command = command,
                Label = LabelFor(command),
                AutomationName = $"{AutomationLabelFor(command)}, {workflow.Name}",
                IsEnabled = IsCommandEnabled(command, manifestReady, isVideo),
                WorkflowName = workflow.Name,
                FolderPath = workflow.DirectoryPath,
                CaptureMode = workflow.CaptureMode,
            });
        }

        return new Model_WorkflowScreenshotToolbarMenuItem
        {
            Label = workflow.Name,
            AutomationName = $"Actions for {workflow.Name}",
            IsEnabled = true,
            IsSubmenu = true,
            WorkflowName = workflow.Name,
            FolderPath = workflow.DirectoryPath,
            CaptureMode = workflow.CaptureMode,
            Children = children,
            Messages = workflow.Diagnostics,
        };
    }

    private static bool IsCommandEnabled(
        Enum_WorkflowScreenshotToolbarMenuCommand command,
        bool manifestReady,
        bool isVideo)
    {
        if (command == Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder)
        {
            return true;
        }

        if (!manifestReady)
        {
            return false;
        }

        if (!isVideo)
        {
            return true;
        }

        return command is not (Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture
            or Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview
            or Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps);
    }

    private static Model_WorkflowScreenshotToolbarMenuItem MessageItem(string message) =>
        new()
        {
            Label = message,
            AutomationName = message,
            IsEnabled = false,
        };

    private static string LabelFor(Enum_WorkflowScreenshotToolbarMenuCommand command) => command switch
    {
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture => "Resume capture",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview => "Open review",
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename => "Rename…",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps => "Edit steps…",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails => "Edit details…",
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete => "Delete…",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder => "Open folder",
        Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows => ManageWorkflowsLabel,
        _ => string.Empty,
    };

    private static string AutomationLabelFor(Enum_WorkflowScreenshotToolbarMenuCommand command) => command switch
    {
        Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture => "Resume capture",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview => "Open review",
        Enum_WorkflowScreenshotToolbarMenuCommand.Rename => "Rename",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps => "Edit steps",
        Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails => "Edit details",
        Enum_WorkflowScreenshotToolbarMenuCommand.Delete => "Delete",
        Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder => "Open folder",
        Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows => "Manage workflows",
        _ => string.Empty,
    };
}
