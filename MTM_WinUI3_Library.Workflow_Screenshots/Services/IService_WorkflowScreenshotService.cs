using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

/// <summary>
/// Host-facing workflow screenshot service.
/// </summary>
public interface IService_WorkflowScreenshotService
{
    bool IsCapturing { get; }

    /// <summary>Whether repo-local workflow auto-detection is enabled for the resolved repository.</summary>
    bool IsAutoDetectEnabled { get; }

    /// <summary>The configured workflow matched by the latest trigger signal while auto-detect is enabled.</summary>
    string? AutoDetectedWorkflowName { get; }

    /// <summary>
    /// True when auto-detect is enabled and a configured workflow is triggered or a capture session is
    /// running. The title-bar button uses this to show its green auto-active dot.
    /// </summary>
    bool IsAutoWorkflowActive { get; }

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

    /// <summary>
    /// Raised when a workflow-start signal occurs (window title, page navigation, UI change, host call, hotkey).
    /// </summary>
    event EventHandler<Model_WorkflowScreenshotTriggerSignal>? WorkflowTriggerSignal;

    /// <summary>Attaches the service to the host window (call once on the UI thread after the window content is set).</summary>
    void Attach(Window hostWindow);

    /// <summary>Opens (or activates) the workflow capture initialize window.</summary>
    void OpenInitializeWindow();

    /// <summary>Reloads saved settings and re-registers global hotkeys.</summary>
    void ApplySettings();

    Task<Model_WorkflowScreenshotSessionStartResult> StartSessionAsync(
        string workflowName,
        bool startOver = false);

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
    /// Reports a workflow-start signal so the initialize window can auto-detect the workflow from
    /// the repo's <c>workflow-triggers.json</c>. Also raised while no capture session is active.
    /// </summary>
    void NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind kind, string? value = null);

    /// <summary>
    /// Adds a host application log event to the active workflow activity log. No-op while idle.
    /// </summary>
    void RecordAppLogEvent(
        string severity,
        string message,
        string? context = null,
        IReadOnlyDictionary<string, object?>? properties = null,
        Exception? exception = null);

    /// <summary>
    /// Returns the recent contextual signals (<c>WindowTitle</c>, <c>PageNavigation</c>,
    /// <c>HostCall</c>) recorded by the service in chronological order, newest last.
    /// </summary>
    IReadOnlyList<Model_WorkflowScreenshotTriggerSignal> GetRecentWorkflowTriggerSignals();

    Model_WorkflowScreenshotWorkspaceState GetWorkspaceState(string? workflowName);

    Model_WorkflowScreenshotRepoRootResolution ResolveRepoRoot();
}
