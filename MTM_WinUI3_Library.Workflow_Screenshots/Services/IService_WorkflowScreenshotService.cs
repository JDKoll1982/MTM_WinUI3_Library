using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Host-facing workflow screenshot service.
/// </summary>
public interface IService_WorkflowScreenshotService
{
    bool IsCapturing { get; }

    /// <summary>
    /// True while any window's settled-frame automatic capture run is still waiting its settle delay
    /// or sampling frames; false while idle and once every run has ended. The default reports idle
    /// for an implementation that runs no settling capture.
    /// </summary>
    bool IsSettling => false;

    string? ActiveWorkflowName { get; }

    int ActiveStepCount { get; }

    string? LastError { get; }

    Enum_WorkflowScreenshotCaptureOutcome? LastStepOutcome { get; }

    bool HasPendingWorkflowCompletion { get; }

    string? PendingWorkflowCompletionStepName { get; }

    Model_WorkflowScreenshotCaptureResult? LastSavedCapture { get; }

    string HotkeyStatus { get; }

    Model_WorkflowScreenshotSettings CurrentSettings { get; }

    event EventHandler? StateChanged;

    /// <summary>Attaches the service to the host window (call once on the UI thread after the window content is set).</summary>
    void Attach(Window hostWindow);

    /// <summary>Opens (or activates) the workflow capture initialize window.</summary>
    void OpenInitializeWindow();

    /// <summary>Reloads saved settings and re-registers global hotkeys.</summary>
    void ApplySettings();

    /// <summary>
    /// Starts a capture session; Start Over of an existing folder needs the confirmed request that
    /// names the exact workflow and folder the operator saw.
    /// </summary>
    Task<Model_WorkflowScreenshotSessionStartResult> StartSessionAsync(
        string workflowName,
        bool startOver = false,
        Model_WorkflowScreenshotDestructiveRequest? confirmation = null);

    Task StopSessionAsync();

    Task<bool> CaptureNowAsync(string? stepName = null);

    /// <summary>Explicit step hook for host workflows; pass <c>true</c> for the final step to auto-stop.</summary>
    Task NotifyWorkflowStepAsync(string stepName, bool isWorkflowComplete = false);

    /// <summary>
    /// Retries a final workflow step whose capture failed, was unavailable, or was below threshold.
    /// </summary>
    Task<Model_WorkflowScreenshotStepOutcome> RetryFinalStepAsync();

    /// <summary>
    /// Ends an active session without marking the workflow complete; EndedAtUtc is still recorded.
    /// </summary>
    Task FinishWorkflowIncompleteAsync();

    /// <summary>
    /// Adds a host application log event to the active workflow activity log. No-op while idle.
    /// </summary>
    void RecordAppLogEvent(
        string severity,
        string message,
        string? context = null,
        IReadOnlyDictionary<string, object?>? properties = null,
        Exception? exception = null);

    Model_WorkflowScreenshotWorkspaceState GetWorkspaceState(string? workflowName);

    Model_WorkflowScreenshotRepoRootResolution ResolveRepoRoot();

    /// <summary>
    /// Lists workflow folders under the resolved output root, sorted by name, with modes, status,
    /// counts, last activity, notes, paths, sidecar file names and visible diagnostics.
    /// </summary>
    Model_WorkflowScreenshotWorkflowListResult ListWorkflows();

    /// <summary>Resumes an existing screenshot workflow in its folder (video workflows are refused).</summary>
    Task<Model_WorkflowScreenshotManagementResult> ResumeWorkflowAsync(string workflowName);

    /// <summary>Renames a workflow folder and its embedded file names after validation.</summary>
    Task<Model_WorkflowScreenshotManagementResult> RenameWorkflowAsync(string workflowName, string newName);

    /// <summary>
    /// Deletes a workflow folder through the shared staged deletion primitive. The request must be
    /// the confirmed identity of the workflow name and folder the operator saw; an unconfirmed
    /// call is refused with ConfirmationRequired and changes nothing.
    /// </summary>
    Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(string workflowName);

    /// <summary>
    /// Deletes a workflow through the shared staged deletion primitive. The request must be the
    /// confirmed identity of the workflow name and folder the operator saw.
    /// </summary>
    Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? confirmation);

    /// <summary>Renames, deletes or reorders one screenshot step and keeps files and references consistent.</summary>
    Task<Model_WorkflowScreenshotManagementResult> EditWorkflowStepsAsync(
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request);

    /// <summary>Lists the numbered screenshot steps of a workflow with file name, step name, trigger and timestamp.</summary>
    Task<Model_WorkflowScreenshotStepListResult> ListWorkflowStepsAsync(string workflowName);

    /// <summary>Edits the workflow display name, notes and completion status with timestamps maintained.</summary>
    Task<Model_WorkflowScreenshotManagementResult> EditWorkflowDetailsAsync(
        string workflowName,
        string? newName,
        string? notes,
        Enum_WorkflowScreenshotWorkflowCompletion? completion);

    /// <summary>Opens the review window for a screenshot workflow.</summary>
    Task<Model_WorkflowScreenshotManagementResult> OpenReviewAsync(string workflowName);

    /// <summary>
    /// Opens File Explorer at the folder of an existing owned workflow inside the resolved output
    /// root, verified at dispatch time; returns the refusal unchanged and opens nothing when the
    /// verification fails.
    /// </summary>
    Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName);

    /// <summary>
    /// Opens or activates the one library-owned workflow management window instead of reporting
    /// management as unavailable, and returns the existing refusal unchanged when the window
    /// cannot be shown.
    /// </summary>
    Model_WorkflowScreenshotManagementResult OpenManagementWindow();
}
