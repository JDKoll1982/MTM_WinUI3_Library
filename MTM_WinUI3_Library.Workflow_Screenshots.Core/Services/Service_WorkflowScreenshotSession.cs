using System.Text.Json;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Owns one screenshot capture session: folder creation, numbered PNG files, manifest, activity log
/// and the controls companion referenced by semantic interaction events.
/// </summary>
public sealed class Service_WorkflowScreenshotSession
{
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly IService_WorkflowScreenshotManifestStore _manifestStore;
    private readonly Service_WorkflowScreenshotWorkflowDeletion _deletion;
    private readonly TimeProvider _timeProvider;
    private readonly object _activitySync = new();
    private int _stepPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding;
    private Model_WorkflowScreenshotActivityLog? _activityLog;
    private Service_WorkflowScreenshotControlRegistry? _controlRegistry;
    private Service_WorkflowScreenshotActivityWriter? _activityWriter;
    private long _activityGeneration;

    public Service_WorkflowScreenshotSession(
        Service_WorkflowScreenshotWorkspace workspace,
        IService_WorkflowScreenshotManifestStore manifestStore,
        TimeProvider? timeProvider = null,
        Service_WorkflowScreenshotWorkflowDeletion? deletion = null)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _manifestStore = manifestStore ?? throw new ArgumentNullException(nameof(manifestStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _deletion = deletion ?? new Service_WorkflowScreenshotWorkflowDeletion(_timeProvider);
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

    /// <summary>The most recent activity-log write failure, kept separate from manifest diagnostics.</summary>
    public string? LastActivityError { get; private set; }

    /// <summary>The most recent controls companion write failure.</summary>
    public string? LastControlsError { get; private set; }

    public bool IsActive => Manifest is not null && Paths is not null;

    public string? WorkflowName => Manifest?.WorkflowName;

    public int StepCount => Manifest?.Steps.Count ?? 0;

    /// <summary>
    /// Test-only fault hook invoked with the target path and bytes before each atomic session write.
    /// </summary>
    internal Action<string, byte[]>? WriteFaultInjector { get; set; }

    /// <summary>The ordered activity writer for the active session generation, used by measurement tests.</summary>
    internal Service_WorkflowScreenshotActivityWriter? ActivityWriterForTests => _activityWriter;

    public Model_WorkflowScreenshotSessionStartResult Start(
        string repoRoot,
        string appName,
        string? requestedWorkflowName,
        string? outputFolderRelativePath = null,
        int stepNumberPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding,
        bool startOver = false,
        Model_WorkflowScreenshotDestructiveRequest? confirmation = null,
        Func<bool>? isSessionActive = null)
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
        var outputRoot = Path.GetDirectoryName(paths.WorkflowDirectory)!;
        var recovery = _deletion.Recover(outputRoot);
        if (!recovery.Success)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(recovery.ErrorCode, recovery.ErrorMessage) with
            {
                CleanupNotice = recovery.CleanupNotice,
                LeftoverPath = recovery.LeftoverPath,
            };
        }

        Model_WorkflowScreenshotDeletionStage? stage = null;
        if (Directory.Exists(paths.WorkflowDirectory))
        {
            if (!startOver)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    $"A workflow named \"{workflowName}\" already exists. Choose a different name or use Start Over.");
            }

            if (isSessionActive?.Invoke() == true)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "SessionActive",
                    "A capture or recording session is active. Stop it before starting over.");
            }

            var staged = _deletion.Stage(
                outputRoot,
                Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
                workflowName,
                confirmation);
            if (!staged.Success)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(staged.ErrorCode, staged.ErrorMessage);
            }

            stage = staged.Stage;
        }

        Model_WorkflowScreenshotSessionStartResult FailStart(string errorCode, string message)
        {
            if (stage is null)
            {
                RollbackStart(paths);
                return Model_WorkflowScreenshotSessionStartResult.Failed(errorCode, message);
            }

            ResetSessionState();
            var restored = _deletion.Restore(stage);
            if (restored.Success)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(errorCode, message);
            }

            return Model_WorkflowScreenshotSessionStartResult.Failed(
                Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                $"{message} The previous take could not be restored ({restored.ErrorMessage}).") with
            {
                CleanupNotice = restored.CleanupNotice,
                LeftoverPath = restored.LeftoverPath,
            };
        }

        try
        {
            FolderFaultInjector?.Invoke(paths.RawDirectory);
            Directory.CreateDirectory(paths.RawDirectory);
            FolderFaultInjector?.Invoke(paths.AnnotatedDirectory);
            Directory.CreateDirectory(paths.AnnotatedDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return FailStart(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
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
        LastActivityError = null;
        LastControlsError = null;

        try
        {
            SaveManifest();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return FailStart(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"Could not write the workflow manifest: {ex.Message}");
        }

        Service_WorkflowScreenshotControlRegistry registry;
        try
        {
            var existingControls = new Service_WorkflowScreenshotControlsStore().Load(paths.ControlsFilePath);
            registry = new Service_WorkflowScreenshotControlRegistry(existingControls);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkflowScreenshotControlsException)
        {
            return FailStart(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"Could not read the workflow controls file: {ex.Message}");
        }

        try
        {
            WriteFileAtomically(
                paths.ControlsFilePath,
                SerializeControls(registry.ToFile()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastControlsError = ex.Message;
            return FailStart(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"Could not write the workflow controls file: {ex.Message}");
        }

        lock (_activitySync)
        {
            _controlRegistry = registry;
            _activityLog = new Model_WorkflowScreenshotActivityLog
            {
                SchemaVersion = Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion,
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
            _activityGeneration = 1;
        }

        try
        {
            WriteFileAtomically(
                paths.ActivityLogFilePath,
                SerializeActivityLog(SnapshotActivityLogStartingAt(startedAtUtc, workflowName, appName ?? string.Empty)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastActivityError = ex.Message;
            return FailStart(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"Could not write the workflow activity log: {ex.Message}");
        }

        try
        {
            if (!ValidateReplacement(paths, workflowName))
            {
                return FailStart(
                    Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                    "Could not validate the new workflow take.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or WorkflowScreenshotManifestException)
        {
            return FailStart(
                Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                $"Could not validate the new workflow take: {ex.Message}");
        }

        Model_WorkflowScreenshotDeletionResult? committed = null;
        if (stage is not null)
        {
            committed = _deletion.CommitReplacement(stage);
            if (!committed.Success)
            {
                var commitMessage = $"Could not commit the new workflow take: {committed.ErrorMessage}";
                ResetSessionState();
                if (string.Equals(
                    committed.ErrorCode,
                    Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                    StringComparison.Ordinal))
                {
                    return Model_WorkflowScreenshotSessionStartResult.Failed(
                        Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                        commitMessage) with
                    {
                        CleanupNotice = $"The held previous \"{stage.WorkflowName}\" take is left at \"{stage.HoldingPath}\" for the next management action.",
                        LeftoverPath = stage.HoldingPath,
                    };
                }

                var restored = _deletion.Restore(stage);
                if (restored.Success)
                {
                    return Model_WorkflowScreenshotSessionStartResult.Failed(
                        Model_WorkflowScreenshotDeletionResult.DeleteFailedCode,
                        $"{commitMessage} The previous take was restored.");
                }

                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    Model_WorkflowScreenshotDeletionResult.DeleteRecoveryRequiredCode,
                    $"{commitMessage} The previous take could not be restored ({restored.ErrorMessage}).") with
                {
                    CleanupNotice = restored.CleanupNotice,
                    LeftoverPath = restored.LeftoverPath,
                };
            }
        }

        _activityWriter = new Service_WorkflowScreenshotActivityWriter(
            (path, bytes) => WriteFaultInjector?.Invoke(path, bytes));
        var started = Model_WorkflowScreenshotSessionStartResult.Succeeded(paths, workflowName);
        return committed is not null && committed.CleanupNotice.Length > 0
            ? started with
            {
                ErrorCode = Model_WorkflowScreenshotDeletionResult.CleanupFailedCode,
                CleanupNotice = committed.CleanupNotice,
                LeftoverPath = committed.LeftoverPath,
            }
            : started;
    }

    /// <summary>
    /// Test-only fault hook invoked with a folder path before the session creates it, so a failed
    /// preparation can be injected without touching real files.
    /// </summary>
    internal Action<string>? FolderFaultInjector { get; set; }

    /// <summary>
    /// Reopens a saved screenshot workflow in its own folder so a new session can append to it.
    /// The saved run is validated read-only under the output-root writer lock, and the session
    /// stays inactive when the workflow is missing, unreadable, unowned, busy, active, damaged or a
    /// video workflow.
    /// </summary>
    public async Task<Model_WorkflowScreenshotSessionStartResult> ResumeAsync(
        string repoRoot,
        string? requestedWorkflowName,
        string? outputFolderRelativePath = null,
        int stepNumberPadding = Model_WorkflowScreenshotSettings.DefaultStepNumberPadding,
        Func<bool>? isSessionActive = null,
        CancellationToken cancellationToken = default)
    {
        if (IsActive)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "SessionActive",
                "A workflow screenshot session is already running. Stop it before resuming another.");
        }

        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "InvalidOutputRoot",
                "The repository root could not be found. Set it in Workflow Screenshots settings.");
        }

        if (!Helper_WorkflowScreenshotName.TryNormalize(requestedWorkflowName, out var workflowName, out var nameError))
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed("InvalidName", nameError);
        }

        if (isSessionActive?.Invoke() == true)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "SessionActive",
                "A capture or recording session is active. Stop it before resuming a workflow.");
        }

        IDisposable gate;
        try
        {
            gate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(
                repoRoot,
                outputFolderRelativePath,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (WorkflowScreenshotOutputLockedException ex)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed("Busy", ex.Message);
        }

        using (gate)
        {
            var paths = _workspace.GetPaths(repoRoot, workflowName, outputFolderRelativePath);
            var outputRoot = Path.GetDirectoryName(paths.WorkflowDirectory)!;
            var recovery = _deletion.Recover(outputRoot);
            if (!recovery.Success)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(recovery.ErrorCode, recovery.ErrorMessage);
            }

            if (!Directory.Exists(paths.WorkflowDirectory) || !File.Exists(paths.ManifestFilePath))
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "ManifestMissing",
                    $"The workflow \"{workflowName}\" has no workflow manifest.");
            }

            if (!Service_WorkflowScreenshotWorkflowCatalog.IsDirectChildWithoutLinks(
                outputRoot,
                paths.WorkflowDirectory,
                out var safetyError))
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "UnownedTarget",
                    $"Refused \"{workflowName}\": {safetyError}");
            }

            Model_WorkflowScreenshotManifest? manifest;
            try
            {
                manifest = new Service_WorkflowScreenshotManifestStore().Load(paths.ManifestFilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed("ManifestUnreadable", ex.Message);
            }

            if (manifest is null)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "ManifestMissing",
                    $"The workflow \"{workflowName}\" has no workflow manifest.");
            }

            if (!string.Equals(manifest.WorkflowName, workflowName, StringComparison.Ordinal))
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "UnownedTarget",
                    $"Refused \"{workflowName}\": the manifest belongs to workflow \"{manifest.WorkflowName}\".");
            }

            if (manifest.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "VideoResumeUnsupported",
                    "Resume capture is available for screenshot workflows only.");
            }

            if (FindResumeDamage(paths, manifest) is { } damage)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed("ResumeDamaged", damage);
            }

            var padding = ResolveStepPadding(manifest.Steps, stepNumberPadding);
            var nextFileName = Helper_WorkflowScreenshotName.GetStepFileName(
                workflowName,
                manifest.Steps.Count + 1,
                padding);
            if (File.Exists(Path.Combine(paths.RawDirectory, nextFileName))
                || File.Exists(Path.Combine(paths.AnnotatedDirectory, nextFileName)))
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "ResumeConflict",
                    $"The next step file name \"{nextFileName}\" already exists. Repair the workflow before resuming.");
            }

            if (FindUnlistedRawImage(paths, manifest) is { } unlisted)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed("ResumeDamaged", unlisted);
            }

            Model_WorkflowScreenshotActivityLog activityLog;
            Service_WorkflowScreenshotControlRegistry registry;
            try
            {
                activityLog = LoadResumedActivityLog(paths.ActivityLogFilePath, manifest);
                registry = new Service_WorkflowScreenshotControlRegistry(
                    new Service_WorkflowScreenshotControlsStore().Load(paths.ControlsFilePath));
            }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException
                or JsonException
                or WorkflowScreenshotControlsException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed("ResumeFailed", ex.Message);
            }

            byte[] originalManifestBytes;
            try
            {
                originalManifestBytes = File.ReadAllBytes(paths.ManifestFilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed("ResumeFailed", ex.Message);
            }

            manifest.Completion = Enum_WorkflowScreenshotWorkflowCompletion.InProgress;
            manifest.EndedAtUtc = null;
            manifest.WorkflowCompletedAtUtc = null;
            try
            {
                _manifestStore.Save(paths.ManifestFilePath, manifest);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Model_WorkflowScreenshotSessionStartResult.Failed("ResumeFailed", ex.Message);
            }

            var resumedAtUtc = _timeProvider.GetUtcNow();
            AppendResumeSessionMarker(activityLog, resumedAtUtc);
            try
            {
                WriteFileAtomically(paths.ActivityLogFilePath, SerializeActivityLog(activityLog));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                var restored = TryRestoreFile(paths.ManifestFilePath, originalManifestBytes);
                return Model_WorkflowScreenshotSessionStartResult.Failed(
                    "ResumeFailed",
                    restored
                        ? $"The activity log could not be written ({ex.Message}). The workflow manifest was restored."
                        : $"The activity log could not be written ({ex.Message}) and the workflow manifest could not be restored.");
            }

            _stepPadding = padding;
            Paths = paths;
            Manifest = manifest;
            lock (_activitySync)
            {
                _activityLog = activityLog;
                _controlRegistry = registry;
                _activityGeneration = 1;
            }

            _activityWriter = new Service_WorkflowScreenshotActivityWriter(
                (path, bytes) => WriteFaultInjector?.Invoke(path, bytes));
            LastActivityError = null;
            LastControlsError = null;
            return Model_WorkflowScreenshotSessionStartResult.Succeeded(paths, workflowName);
        }
    }

    /// <summary>
    /// Reads the workflow's activity log through a version-aware path: schema versions 1 and 2 are
    /// accepted with every legacy entry kept, and a workflow without a log starts a fresh one.
    /// </summary>
    private static Model_WorkflowScreenshotActivityLog LoadResumedActivityLog(
        string activityLogPath,
        Model_WorkflowScreenshotManifest manifest)
    {
        if (!File.Exists(activityLogPath))
        {
            return new Model_WorkflowScreenshotActivityLog
            {
                SchemaVersion = Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion,
                WorkflowName = manifest.WorkflowName,
                AppName = manifest.AppName,
                StartedAtUtc = manifest.StartedAtUtc,
            };
        }

        var json = File.ReadAllText(activityLogPath);
        var log = JsonSerializer.Deserialize<Model_WorkflowScreenshotActivityLog>(
            json,
            WorkflowScreenshotJson.Options);
        if (log is null)
        {
            return new Model_WorkflowScreenshotActivityLog
            {
                SchemaVersion = Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion,
                WorkflowName = manifest.WorkflowName,
                AppName = manifest.AppName,
                StartedAtUtc = manifest.StartedAtUtc,
            };
        }

        if (log.SchemaVersion < Model_WorkflowScreenshotActivityLog.LegacySchemaVersion
            || log.SchemaVersion > Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion)
        {
            throw new JsonException(
                $"Unsupported activity log schemaVersion {log.SchemaVersion}. Supported versions are "
                + $"{Model_WorkflowScreenshotActivityLog.LegacySchemaVersion} and "
                + $"{Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion}.");
        }

        return log;
    }

    private static void AppendResumeSessionMarker(
        Model_WorkflowScreenshotActivityLog log,
        DateTimeOffset resumedAtUtc)
    {
        log.SchemaVersion = Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion;
        log.Completion = Enum_WorkflowScreenshotWorkflowCompletion.InProgress;
        log.EndedAtUtc = null;
        var lastSequence = log.Events.Count == 0 ? 0 : log.Events[^1].Sequence;
        log.Events.Add(new Model_WorkflowScreenshotActivityEvent
        {
            Sequence = lastSequence + 1,
            TimestampUtc = resumedAtUtc,
            ElapsedMs = Math.Max(0, (resumedAtUtc - log.StartedAtUtc).TotalMilliseconds),
            Category = Enum_WorkflowScreenshotActivityCategory.App,
            Action = "sessionStarted",
        });
    }

    private static int ResolveStepPadding(IReadOnlyList<Model_WorkflowScreenshotStep> steps, int fallbackPadding)
    {
        foreach (var step in steps)
        {
            var stem = Path.GetFileNameWithoutExtension(step.FileName);
            var digits = 0;
            for (var index = stem.Length - 1; index >= 0 && char.IsDigit(stem[index]); index--)
            {
                digits++;
            }

            if (digits is >= 1 and <= 6)
            {
                return digits;
            }
        }

        return Math.Clamp(fallbackPadding, 1, 6);
    }

    private static string? FindResumeDamage(
        Model_WorkflowScreenshotWorkflowPaths paths,
        Model_WorkflowScreenshotManifest manifest)
    {
        for (var index = 0; index < manifest.Steps.Count; index++)
        {
            var step = manifest.Steps[index];
            if (step.StepNumber != index + 1)
            {
                return $"The saved steps are not numbered 1 to {manifest.Steps.Count} without a gap: "
                    + $"step {step.StepNumber} sits at position {index + 1}.";
            }

            if (string.IsNullOrWhiteSpace(step.FileName)
                || !File.Exists(Path.Combine(paths.RawDirectory, step.FileName)))
            {
                return $"The raw image \"raw/{step.FileName}\" for step {step.StepNumber} is missing.";
            }
        }

        return null;
    }

    private static string? FindUnlistedRawImage(
        Model_WorkflowScreenshotWorkflowPaths paths,
        Model_WorkflowScreenshotManifest manifest)
    {
        if (!Directory.Exists(paths.RawDirectory))
        {
            return null;
        }

        var listed = new HashSet<string>(
            manifest.Steps.Select(step => step.FileName),
            StringComparer.OrdinalIgnoreCase);
        foreach (var rawFile in Directory.GetFiles(paths.RawDirectory, "*.png", SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(rawFile);
            if (!listed.Contains(fileName))
            {
                return $"The raw image \"raw/{fileName}\" is not listed in the manifest.";
            }
        }

        return null;
    }

    private static bool ValidateReplacement(Model_WorkflowScreenshotWorkflowPaths paths, string workflowName)
    {
        if (!Directory.Exists(paths.WorkflowDirectory) || !File.Exists(paths.ManifestFilePath))
        {
            return false;
        }

        var manifest = new Service_WorkflowScreenshotManifestStore().Load(paths.ManifestFilePath);
        return manifest is not null
            && string.Equals(manifest.WorkflowName, workflowName, StringComparison.Ordinal);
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
    /// Registers a UI Automation control descriptor and returns its short stable ID, or null while
    /// no session is active. Identical descriptors and repeated automation identities keep their ID.
    /// </summary>
    public string? RegisterControl(Model_WorkflowScreenshotControlDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        lock (_activitySync)
        {
            if (_activityLog is null || _controlRegistry is null)
            {
                return null;
            }

            return _controlRegistry.Register(descriptor);
        }
    }

    /// <summary>
    /// Adds one event to the active session activity log. An event that references a control ID
    /// must reference a registered control; otherwise the event is rejected so the log never holds
    /// a dangling control reference.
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
            if (!string.IsNullOrWhiteSpace(activityEvent.ControlId))
            {
                var controlId = activityEvent.ControlId.Trim();
                if (_controlRegistry is null || !_controlRegistry.Contains(controlId))
                {
                    throw new InvalidOperationException(
                        $"Control '{controlId}' has not been published; register it before referencing it in the activity log.");
                }

                activityEvent.ControlId = controlId;
            }

            if (activityEvent.Redacted == false)
            {
                activityEvent.Redacted = null;
            }

            _activityLog.Events.Add(activityEvent);
            return activityEvent;
        }
    }

    public void SaveActivityLog()
    {
        Model_WorkflowScreenshotActivityLog? snapshot;
        Model_WorkflowScreenshotControlsFile? controlsSnapshot;
        string activityPath;
        string controlsPath;
        long generation;
        lock (_activitySync)
        {
            if (_activityLog is null || Paths is null)
            {
                return;
            }

            generation = ++_activityGeneration;
            snapshot = CloneActivityLog(_activityLog);
            controlsSnapshot = _controlRegistry?.ToFile();
            activityPath = Paths.ActivityLogFilePath;
            controlsPath = Paths.ControlsFilePath;
        }

        PersistActivitySnapshot(generation, snapshot, controlsSnapshot, activityPath, controlsPath, terminal: false);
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

        Model_WorkflowScreenshotActivityLog? finalSnapshot = null;
        Model_WorkflowScreenshotControlsFile? controlsSnapshot = null;
        string? activityPath = null;
        string? controlsPath = null;
        long generation = 0;
        lock (_activitySync)
        {
            if (_activityLog is not null && Paths is not null)
            {
                _activityLog.Completion = Manifest.Completion;
                _activityLog.EndedAtUtc = endedAtUtc;
                _activityLog.Events.Add(new Model_WorkflowScreenshotActivityEvent
                {
                    Sequence = _activityLog.Events.Count + 1,
                    TimestampUtc = endedAtUtc,
                    ElapsedMs = Math.Max(0, (endedAtUtc - _activityLog.StartedAtUtc).TotalMilliseconds),
                    Category = Enum_WorkflowScreenshotActivityCategory.App,
                    Action = "sessionStopped",
                });
                generation = ++_activityGeneration;
                finalSnapshot = CloneActivityLog(_activityLog);
                controlsSnapshot = _controlRegistry?.ToFile();
                activityPath = Paths.ActivityLogFilePath;
                controlsPath = Paths.ControlsFilePath;
            }

            _activityLog = null;
            _controlRegistry = null;
            Manifest = null;
            Paths = null;
        }

        if (finalSnapshot is not null)
        {
            PersistActivitySnapshot(generation, finalSnapshot, controlsSnapshot, activityPath!, controlsPath!, terminal: true);
        }

        var writer = _activityWriter;
        _activityWriter = null;
        writer?.Dispose();
    }

    private void PersistActivitySnapshot(
        long generation,
        Model_WorkflowScreenshotActivityLog snapshot,
        Model_WorkflowScreenshotControlsFile? controlsSnapshot,
        string activityPath,
        string controlsPath,
        bool terminal)
    {
        var writer = _activityWriter;
        if (writer is null)
        {
            return;
        }

        try
        {
            var write = writer.EnqueueAsync(snapshot, controlsSnapshot, activityPath, controlsPath, generation, terminal);
            write.GetAwaiter().GetResult();
            LastActivityError = null;
            LastControlsError = null;
        }
        catch (Exception ex) when (ex is Service_WorkflowScreenshotActivityWriter.ActivityWriteException failure)
        {
            // Activity logging must never break capture or the host application; surface the
            // failing file kind through dedicated properties instead of recursive logging.
            if (string.Equals(failure.Stage, "controls", StringComparison.Ordinal))
            {
                LastControlsError = failure.Message;
            }
            else
            {
                LastActivityError = failure.Message;
            }
        }
    }

    private void RollbackStart(Model_WorkflowScreenshotWorkflowPaths paths)
    {
        ResetSessionState();
        TryDeleteFile(paths.ManifestFilePath);
        TryDeleteFile(paths.ControlsFilePath);
        TryDeleteFile(paths.ActivityLogFilePath);
    }

    private void ResetSessionState()
    {
        Service_WorkflowScreenshotActivityWriter? writer;
        lock (_activitySync)
        {
            _activityLog = null;
            _controlRegistry = null;
            writer = _activityWriter;
            _activityWriter = null;
            Manifest = null;
            Paths = null;
        }

        writer?.Dispose();
    }

    private static void TryDeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort rollback of a partially started session.
        }
    }

    private static Model_WorkflowScreenshotActivityLog CloneActivityLog(Model_WorkflowScreenshotActivityLog source) => new()
    {
        SchemaVersion = source.SchemaVersion,
        WorkflowName = source.WorkflowName,
        AppName = source.AppName,
        StartedAtUtc = source.StartedAtUtc,
        EndedAtUtc = source.EndedAtUtc,
        Completion = source.Completion,
        Events = [.. source.Events],
    };

    private static Model_WorkflowScreenshotActivityLog SnapshotActivityLogStartingAt(
        DateTimeOffset startedAtUtc,
        string workflowName,
        string appName) => new()
        {
            SchemaVersion = Model_WorkflowScreenshotActivityLog.CurrentSchemaVersion,
            WorkflowName = workflowName,
            AppName = appName,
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

    private static byte[] SerializeActivityLog(Model_WorkflowScreenshotActivityLog snapshot) =>
        System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, WorkflowScreenshotJson.Options));

    private static byte[] SerializeControls(Model_WorkflowScreenshotControlsFile snapshot) =>
        System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, WorkflowScreenshotJson.Options));

    private void WriteFileAtomically(string filePath, byte[] bytes)
    {
        WriteFaultInjector?.Invoke(filePath, bytes);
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

    private bool TryRestoreFile(string filePath, byte[] originalBytes)
    {
        try
        {
            WriteFileAtomically(filePath, originalBytes);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void SaveManifest()
    {
        if (Manifest is not null && Paths is not null)
        {
            _manifestStore.Save(Paths.ManifestFilePath, Manifest);
        }
    }
}
