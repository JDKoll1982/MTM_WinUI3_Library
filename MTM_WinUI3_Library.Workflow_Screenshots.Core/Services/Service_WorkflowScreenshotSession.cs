using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Owns one screenshot capture session: folder creation, numbered PNG files, manifest and activity log.
/// </summary>
public sealed class Service_WorkflowScreenshotSession
{
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly IService_WorkflowScreenshotManifestStore _manifestStore;
    private readonly TimeProvider _timeProvider;
    private readonly object _activitySync = new();
    private int _stepPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding;
    private Model_WorkflowScreenshotActivityLog? _activityLog;

    public Service_WorkflowScreenshotSession(
        Service_WorkflowScreenshotWorkspace workspace,
        IService_WorkflowScreenshotManifestStore manifestStore,
        TimeProvider? timeProvider = null)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _manifestStore = manifestStore ?? throw new ArgumentNullException(nameof(manifestStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Model_WorkflowScreenshotManifest? Manifest { get; private set; }

    public Model_WorkflowScreenshotWorkflowPaths? Paths { get; private set; }

    public Model_WorkflowScreenshotActivityLog? ActivityLog
    {
        get
        {
            lock (_activitySync)
            {
                return _activityLog;
            }
        }
    }

    public bool IsActive => Manifest is not null && Paths is not null;

    public string? WorkflowName => Manifest?.WorkflowName;

    public int StepCount => Manifest?.Steps.Count ?? 0;

    public Model_WorkflowScreenshotSessionStartResult Start(
        string repoRoot,
        string appName,
        string? requestedWorkflowName,
        string? outputFolderRelativePath = null,
        int stepNumberPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding,
        bool startOver = false)
    {
        if (IsActive)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "A workflow screenshot session is already running. Stop it before starting another.");
        }

        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "The repository root could not be found. Set it in Workflow Screenshots settings.");
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(requestedWorkflowName, out var workflowName, out var nameError))
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(nameError);
        }

        var paths = _workspace.GetPaths(repoRoot, workflowName, outputFolderRelativePath);
        if (Directory.Exists(paths.WorkflowDirectory))
        {
            if (!startOver)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    $"A workflow named \"{workflowName}\" already exists. Choose a different name or use Start Over.");
            }

            try
            {
                _workspace.DeleteWorkflow(repoRoot, workflowName, outputFolderRelativePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    $"Could not delete the existing workflow folder: {ex.Message}");
            }
        }

        try
        {
            Directory.CreateDirectory(paths.RawDirectory);
            Directory.CreateDirectory(paths.AnnotatedDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                $"Could not create the workflow folders: {ex.Message}");
        }

        _stepPadding = Math.Clamp(stepNumberPadding, 1, 6);
        Paths = paths;
        var startedAtUtc = _timeProvider.GetUtcNow();
        Manifest = new Model_WorkflowScreenshotManifest
        {
            WorkflowName = workflowName,
            AppName = appName ?? string.Empty,
            StartedAtUtc = startedAtUtc,
            RepoRoot = paths.RepoRoot,
            OutputFolderRelativePath = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(outputFolderRelativePath),
            ActivityFileName = Path.GetFileName(paths.ActivityLogFilePath),
        };

        try
        {
            SaveManifest();
            lock (_activitySync)
            {
                _activityLog = new Model_WorkflowScreenshotActivityLog
                {
                    WorkflowName = workflowName,
                    AppName = appName ?? string.Empty,
                    StartedAtUtc = startedAtUtc,
                    Events =
                    [
                        new Model_WorkflowScreenshotActivityEvent
                        {
                            Sequence = 1,
                            TimestampUtc = startedAtUtc,
                            ElapsedMs = 0,
                            Category = Enum_WorkflowScreenshotActivityCategory.App,
                            Action = "sessionStarted",
                        },
                    ],
                };
                SaveActivityLogCore();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Manifest = null;
            Paths = null;
            lock (_activitySync)
            {
                _activityLog = null;
            }

            return Model_WorkflowScreenshotSessionStartResult.Failed(
                $"Could not write the workflow manifest: {ex.Message}");
        }

        return Model_WorkflowScreenshotSessionStartResult.Succeeded(paths, workflowName);
    }

    public Model_WorkflowScreenshotCaptureResult? SaveCapture(
        byte[] pngBytes,
        Enum_WorkflowScreenshotCaptureTrigger trigger,
        string? stepName = null,
        string? windowTitle = null)
    {
        ArgumentNullException.ThrowIfNull(pngBytes);
        if (Manifest is null || Paths is null)
        {
            return null;
        }

        var stepNumber = Manifest.Steps.Count + 1;
        var fileName = Helper_WorkflowScreenshotName.GetStepFileName(
            Manifest.WorkflowName,
            stepNumber,
            _stepPadding);
        var filePath = Path.Combine(Paths.RawDirectory, fileName);
        WriteFileAtomically(filePath, pngBytes);

        var step = new Model_WorkflowScreenshotStep
        {
            StepNumber = stepNumber,
            FileName = fileName,
            CapturedAtUtc = _timeProvider.GetUtcNow(),
            Trigger = trigger,
            StepName = string.IsNullOrWhiteSpace(stepName) ? null : stepName.Trim(),
            WindowTitle = string.IsNullOrWhiteSpace(windowTitle) ? null : windowTitle.Trim(),
        };

        Manifest.Steps.Add(step);
        SaveManifest();
        AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.App,
            "captureSaved",
            step.CapturedAtUtc,
            activityEvent =>
            {
                activityEvent.Properties = new Dictionary<string, object?>
                {
                    ["stepNumber"] = step.StepNumber,
                    ["fileName"] = step.FileName,
                    ["trigger"] = step.Trigger.ToString(),
                    ["stepName"] = step.StepName,
                    ["windowTitle"] = step.WindowTitle,
                };
            });
        SaveActivityLog();
        return new Model_WorkflowScreenshotCaptureResult(step, filePath);
    }

    /// <summary>
    /// Adds one mouse, keyboard or application event to the active session activity log.
    /// </summary>
    public Model_WorkflowScreenshotActivityEvent? AddActivityEvent(
        Enum_WorkflowScreenshotActivityCategory category,
        string action,
        DateTimeOffset? timestampUtc = null,
        Action<Model_WorkflowScreenshotActivityEvent>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        lock (_activitySync)
        {
            if (_activityLog is null)
            {
                return null;
            }

            var timestamp = timestampUtc ?? _timeProvider.GetUtcNow();
            var activityEvent = new Model_WorkflowScreenshotActivityEvent
            {
                Sequence = _activityLog.Events.Count + 1,
                TimestampUtc = timestamp,
                ElapsedMs = Math.Max(0, (timestamp - _activityLog.StartedAtUtc).TotalMilliseconds),
                Category = category,
                Action = action,
            };
            configure?.Invoke(activityEvent);
            _activityLog.Events.Add(activityEvent);
            return activityEvent;
        }
    }

    public void SaveActivityLog()
    {
        string? filePath;
        Model_WorkflowScreenshotActivityLog? snapshot;
        lock (_activitySync)
        {
            if (_activityLog is null || Paths is null)
            {
                return;
            }

            filePath = Paths.ActivityLogFilePath;
            snapshot = new Model_WorkflowScreenshotActivityLog
            {
                SchemaVersion = _activityLog.SchemaVersion,
                WorkflowName = _activityLog.WorkflowName,
                AppName = _activityLog.AppName,
                StartedAtUtc = _activityLog.StartedAtUtc,
                EndedAtUtc = _activityLog.EndedAtUtc,
                Completion = _activityLog.Completion,
                Events = [.. _activityLog.Events],
            };
        }

        if (filePath is null || snapshot is null)
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(snapshot, WorkflowScreenshotJson.Options);
            WriteFileAtomically(filePath, System.Text.Encoding.UTF8.GetBytes(json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Activity logging must never break capture or the host application.
        }
    }

    /// <summary>
    /// Records workflow completion independently from the session end timestamp.
    /// </summary>
    public void MarkWorkflowCompleted()
    {
        if (Manifest is null)
        {
            return;
        }

        Manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed;
        Manifest.WorkflowCompletedAtUtc = _timeProvider.GetUtcNow();
        SaveManifest();
        lock (_activitySync)
        {
            if (_activityLog is not null)
            {
                _activityLog.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Completed;
            }
        }

        AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.App, "workflowCompleted");
        SaveActivityLog();
    }

    public void MarkWorkflowIncomplete()
    {
        if (Manifest is null)
        {
            return;
        }

        Manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete;
        SaveManifest();
        lock (_activitySync)
        {
            if (_activityLog is not null)
            {
                _activityLog.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete;
            }
        }

        AddActivityEvent(Enum_WorkflowScreenshotActivityCategory.App, "workflowIncomplete");
        SaveActivityLog();
    }

    public void Stop()
    {
        if (Manifest is null)
        {
            return;
        }

        if (Manifest.Completion == Enum_WorkflowScreenshotWorkflowCompletion.InProgress)
        {
            Manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete;
        }

        var endedAtUtc = _timeProvider.GetUtcNow();
        Manifest.EndedAtUtc = endedAtUtc;
        try
        {
            SaveManifest();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A failed final manifest write must not crash the host application.
        }

        lock (_activitySync)
        {
            if (_activityLog is not null)
            {
                _activityLog.Completion = Manifest.Completion;
                _activityLog.EndedAtUtc = endedAtUtc;
                var stopEvent = new Model_WorkflowScreenshotActivityEvent
                {
                    Sequence = _activityLog.Events.Count + 1,
                    TimestampUtc = endedAtUtc,
                    ElapsedMs = Math.Max(0, (endedAtUtc - _activityLog.StartedAtUtc).TotalMilliseconds),
                    Category = Enum_WorkflowScreenshotActivityCategory.App,
                    Action = "sessionStopped",
                };
                _activityLog.Events.Add(stopEvent);
                try
                {
                    SaveActivityLogCore();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Activity logging must never break capture or the host application.
                }
            }

            _activityLog = null;
        }

        Manifest = null;
        Paths = null;
    }

    private static void WriteFileAtomically(string filePath, byte[] bytes)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best-effort cleanup of a partially written temporary file.
            }
        }
    }

    private void SaveManifest()
    {
        if (Manifest is not null && Paths is not null)
        {
            _manifestStore.Save(Paths.ManifestFilePath, Manifest);
        }
    }

    private void SaveActivityLogCore()
    {
        if (_activityLog is not null && Paths is not null)
        {
            var json = JsonSerializer.Serialize(_activityLog, WorkflowScreenshotJson.Options);
            WriteFileAtomically(Paths.ActivityLogFilePath, System.Text.Encoding.UTF8.GetBytes(json));
        }
    }
}
