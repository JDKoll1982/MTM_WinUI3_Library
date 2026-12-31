using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// The single management command layer over <see cref="IService_WorkflowScreenshotService"/>.
/// The toolbar context menu and the workflow management window both dispatch through it, and
/// every command rechecks the active-session interlock immediately before it calls the service.
/// </summary>
public sealed class Service_WorkflowScreenshotManagementCommands
{
    public const string SessionActiveMessage =
        "A capture or recording session is active. Stop it before managing workflows.";

    private readonly IService_WorkflowScreenshotService _service;

    public Service_WorkflowScreenshotManagementCommands(IService_WorkflowScreenshotService service)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
    }

    /// <summary>Resumes an existing screenshot workflow in its folder.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> ResumeCaptureAsync(string workflowName) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture,
            workflowName,
            name => _service.ResumeWorkflowAsync(name));

    /// <summary>Opens the review window for a screenshot workflow.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> OpenReviewAsync(string workflowName) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview,
            workflowName,
            name => _service.OpenReviewAsync(name));

    /// <summary>Renames a workflow folder and its embedded file names.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> RenameAsync(string workflowName, string newName) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.Rename,
            workflowName,
            name => _service.RenameWorkflowAsync(name, newName));

    /// <summary>Lists the numbered screenshot steps of a workflow.</summary>
    public Task<Model_WorkflowScreenshotStepListResult> ListStepsAsync(string workflowName) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps,
            workflowName,
            name => _service.ListWorkflowStepsAsync(name),
            failure => Model_WorkflowScreenshotStepListResult.Fail(failure.ErrorCode, failure.ErrorMessage));

    /// <summary>Renames, deletes or reorders one screenshot step of a workflow.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> EditStepsAsync(
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps,
            workflowName,
            name => _service.EditWorkflowStepsAsync(name, request));

    /// <summary>Edits the workflow display name, notes and completion status.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> EditDetailsAsync(
        string workflowName,
        string? newName,
        string? notes,
        Enum_WorkflowScreenshotWorkflowCompletion? completion) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails,
            workflowName,
            name => _service.EditWorkflowDetailsAsync(name, newName, notes, completion));

    /// <summary>Deletes a workflow only with the confirmed identity of the workflow and folder.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> DeleteAsync(
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest confirmation) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.Delete,
            workflowName,
            name => _service.DeleteWorkflowAsync(name, confirmation));

    /// <summary>Opens File Explorer at the verified workflow folder.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> OpenFolderAsync(string workflowName) =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder,
            workflowName,
            name => _service.OpenWorkflowFolderAsync(name));

    /// <summary>Calls the shared service's workflow management entry point.</summary>
    public Task<Model_WorkflowScreenshotManagementResult> ManageWorkflowsAsync() =>
        ExecuteAsync(
            Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows,
            workflowName: null,
            _ => Task.FromResult(_service.OpenManagementWindow()));

    private Task<Model_WorkflowScreenshotManagementResult> ExecuteAsync(
        Enum_WorkflowScreenshotToolbarMenuCommand command,
        string? workflowName,
        Func<string, Task<Model_WorkflowScreenshotManagementResult>> execute) =>
        ExecuteAsync(command, workflowName, execute, failure => failure);

    private async Task<T> ExecuteAsync<T>(
        Enum_WorkflowScreenshotToolbarMenuCommand command,
        string? workflowName,
        Func<string, Task<T>> execute,
        Func<Model_WorkflowScreenshotManagementResult, T> fail)
    {
        if (_service.IsCapturing)
        {
            return fail(Model_WorkflowScreenshotManagementResult.Fail("SessionActive", SessionActiveMessage));
        }

        var name = string.Empty;
        if (workflowName is not null)
        {
            var match = _service.ListWorkflows().Workflows
                .FirstOrDefault(workflow => string.Equals(workflow.Name, workflowName, StringComparison.Ordinal));
            if (match is null)
            {
                return fail(Model_WorkflowScreenshotManagementResult.Fail(
                    "TargetMissing",
                    $"The workflow \"{workflowName}\" was not found."));
            }

            name = match.Name;
            if (match.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
            {
                var refusal = RefuseVideo(command);
                if (refusal is not null)
                {
                    return fail(refusal);
                }
            }
        }

        return await execute(name).ConfigureAwait(true);
    }

    private static Model_WorkflowScreenshotManagementResult? RefuseVideo(
        Enum_WorkflowScreenshotToolbarMenuCommand command) =>
        command switch
        {
            Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture => Model_WorkflowScreenshotManagementResult.Fail(
                "VideoResumeUnsupported",
                "Resume capture is available for screenshot workflows only."),
            Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview => Model_WorkflowScreenshotManagementResult.Fail(
                "VideoReviewUnsupported",
                "Review is available for screenshot workflows only."),
            Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps => Model_WorkflowScreenshotManagementResult.Fail(
                "VideoStepsUnsupported",
                "Edit steps is not available for video workflows, which have no steps."),
            _ => null,
        };
}
