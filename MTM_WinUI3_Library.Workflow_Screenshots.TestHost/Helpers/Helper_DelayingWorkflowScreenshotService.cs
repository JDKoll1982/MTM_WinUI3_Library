using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.TestHost;

/// <summary>
/// Synthetic capture-lab decorator: forwards every call to the real library service unchanged and
/// only widens the details save by the fixture delay, so the operator can watch the disabled Save
/// state while the operation runs. The delay is off unless MTM_TESTHOST_MANAGEMENT_SAVE_DELAY_MS is set.
/// </summary>
public sealed class Helper_DelayingWorkflowScreenshotService(
    IService_WorkflowScreenshotService inner,
    TestHostFixture fixture) : IService_WorkflowScreenshotService
{
    public bool IsCapturing => inner.IsCapturing;

    public bool IsSettling => inner.IsSettling;

    public string? ActiveWorkflowName => inner.ActiveWorkflowName;

    public int ActiveStepCount => inner.ActiveStepCount;

    public string? LastError => inner.LastError;

    public Enum_WorkflowScreenshotCaptureOutcome? LastStepOutcome => inner.LastStepOutcome;

    public bool HasPendingWorkflowCompletion => inner.HasPendingWorkflowCompletion;

    public string? PendingWorkflowCompletionStepName => inner.PendingWorkflowCompletionStepName;

    public Model_WorkflowScreenshotCaptureResult? LastSavedCapture => inner.LastSavedCapture;

    public string HotkeyStatus => inner.HotkeyStatus;

    public Model_WorkflowScreenshotSettings CurrentSettings => inner.CurrentSettings;

    public event EventHandler? StateChanged
    {
        add => inner.StateChanged += value;
        remove => inner.StateChanged -= value;
    }

    public void Attach(Window hostWindow) => inner.Attach(hostWindow);

    public void OpenInitializeWindow() => inner.OpenInitializeWindow();

    public void ApplySettings() => inner.ApplySettings();

    public Task<Model_WorkflowScreenshotSessionStartResult> StartSessionAsync(
        string workflowName,
        bool startOver = false,
        Model_WorkflowScreenshotDestructiveRequest? confirmation = null) =>
        inner.StartSessionAsync(workflowName, startOver, confirmation);

    public Task StopSessionAsync() => inner.StopSessionAsync();

    public Task<bool> CaptureNowAsync(string? stepName = null) => inner.CaptureNowAsync(stepName);

    public Task NotifyWorkflowStepAsync(string stepName, bool isWorkflowComplete = false) =>
        inner.NotifyWorkflowStepAsync(stepName, isWorkflowComplete);

    public Task<Model_WorkflowScreenshotStepOutcome> RetryFinalStepAsync() => inner.RetryFinalStepAsync();

    public Task FinishWorkflowIncompleteAsync() => inner.FinishWorkflowIncompleteAsync();

    public void RecordAppLogEvent(
        string severity,
        string message,
        string? context = null,
        IReadOnlyDictionary<string, object?>? properties = null,
        Exception? exception = null) =>
        inner.RecordAppLogEvent(severity, message, context, properties, exception);

    public Model_WorkflowScreenshotWorkspaceState GetWorkspaceState(string? workflowName) =>
        inner.GetWorkspaceState(workflowName);

    public Model_WorkflowScreenshotRepoRootResolution ResolveRepoRoot() => inner.ResolveRepoRoot();

    public Model_WorkflowScreenshotWorkflowListResult ListWorkflows() => inner.ListWorkflows();

    public Task<Model_WorkflowScreenshotManagementResult> ResumeWorkflowAsync(string workflowName) =>
        inner.ResumeWorkflowAsync(workflowName);

    public Task<Model_WorkflowScreenshotManagementResult> RenameWorkflowAsync(
        string workflowName,
        string newName) =>
        inner.RenameWorkflowAsync(workflowName, newName);

    public Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(string workflowName) =>
        inner.DeleteWorkflowAsync(workflowName);

    public Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? confirmation) =>
        inner.DeleteWorkflowAsync(workflowName, confirmation);

    public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowStepsAsync(
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request) =>
        inner.EditWorkflowStepsAsync(workflowName, request);

    public Task<Model_WorkflowScreenshotStepListResult> ListWorkflowStepsAsync(string workflowName) =>
        inner.ListWorkflowStepsAsync(workflowName);

    public async Task<Model_WorkflowScreenshotManagementResult> EditWorkflowDetailsAsync(
        string workflowName,
        string? newName,
        string? notes,
        Enum_WorkflowScreenshotWorkflowCompletion? completion)
    {
        if (fixture.ManagementSaveDelay > TimeSpan.Zero)
        {
            await Task.Delay(fixture.ManagementSaveDelay).ConfigureAwait(true);
        }

        return await inner.EditWorkflowDetailsAsync(workflowName, newName, notes, completion);
    }

    public Task<Model_WorkflowScreenshotManagementResult> OpenReviewAsync(string workflowName) =>
        inner.OpenReviewAsync(workflowName);

    public Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName) =>
        inner.OpenWorkflowFolderAsync(workflowName);

    public Model_WorkflowScreenshotManagementResult OpenManagementWindow() =>
        inner.OpenManagementWindow();
}
