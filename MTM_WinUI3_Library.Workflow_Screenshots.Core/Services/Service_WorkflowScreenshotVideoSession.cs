using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

/// <summary>
/// Owns the video capture session lifecycle: arms a valid named Video take, waits for the first
/// eligible host UI Automation action after Capture Now or its hotkey, records through an injected
/// encoder, measures active recording time with an injected monotonic clock, and finalizes one MP4
/// at the workflow root with its manifest metadata.
/// </summary>
public sealed class Service_WorkflowScreenshotVideoSession
{
    public const double FrameRate = 30;

    public const string EmptyTakeError = "No frames were recorded; no video file was created.";

    private readonly IService_WorkflowScreenshotVideoEncoder _encoder;
    private readonly TimeProvider _timeProvider;
    private readonly Service_WorkflowScreenshotWorkspace _workspace = new();
    private readonly Service_WorkflowScreenshotManifestStore _manifestStore = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _sync = new();

    private Enum_WorkflowScreenshotVideoSessionState _state = Enum_WorkflowScreenshotVideoSessionState.Idle;
    private long _generation;
    private Model_WorkflowScreenshotWorkflowPaths? _paths;
    private Model_WorkflowScreenshotManifest? _manifest;
    private string? _workflowName;
    private bool _encoderInitialized;
    private int _frameCount;
    private bool _intervalOpen;
    private long _intervalStartTimestamp;
    private double _activeMs;
    private DateTimeOffset? _recordingStartedUtc;
    private Model_WorkflowScreenshotVideoFinalizeResult? _lastFinalizeResult;

    public Service_WorkflowScreenshotVideoSession(
        IService_WorkflowScreenshotVideoEncoder encoder,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(encoder);
        _encoder = encoder;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Enum_WorkflowScreenshotVideoSessionState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    public long Generation
    {
        get
        {
            lock (_sync)
            {
                return _generation;
            }
        }
    }

    public bool IsActive
    {
        get
        {
            lock (_sync)
            {
                return _state != Enum_WorkflowScreenshotVideoSessionState.Idle;
            }
        }
    }

    /// <summary>Active recording time in milliseconds, excluding any paused interval.</summary>
    public long ActiveDurationMs
    {
        get
        {
            lock (_sync)
            {
                return (long)Math.Round(CurrentActiveMsLocked());
            }
        }
    }

    /// <summary>The result of the last finalization, or null before the first one.</summary>
    public Model_WorkflowScreenshotVideoFinalizeResult? LastFinalizeResult
    {
        get
        {
            lock (_sync)
            {
                return _lastFinalizeResult;
            }
        }
    }

    /// <summary>Returns the next free "Name - Take N" for Start new take, or null when none is free.</summary>
    public string? GetSuggestedTakeName(
        string repoRoot,
        string? requestedWorkflowName,
        string? outputFolderRelativePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);
        return _workspace.SuggestAvailableWorkflowName(repoRoot, requestedWorkflowName, outputFolderRelativePath);
    }

    /// <summary>Arms a valid named Video take without initializing the encoder.</summary>
    public async Task<Model_WorkflowScreenshotVideoArmResult> ArmAsync(
        string repoRoot,
        string? requestedWorkflowName,
        string appName = "",
        string? outputFolderRelativePath = null,
        bool startOver = false,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State != Enum_WorkflowScreenshotVideoSessionState.Idle)
            {
                return Model_WorkflowScreenshotVideoArmResult.Rejected(
                    "A video take is already active. Stop it before arming another.");
            }

            if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
            {
                return Model_WorkflowScreenshotVideoArmResult.Rejected(
                    "The repository root could not be found. Set it in Workflow Screenshots settings.");
            }

            if (!Helper_WorkflowScreenshotName.TryNormalize(requestedWorkflowName, out var workflowName, out var nameError))
            {
                return Model_WorkflowScreenshotVideoArmResult.Rejected(nameError);
            }

            var paths = _workspace.GetPathsForMode(
                repoRoot,
                workflowName,
                Enum_WorkflowScreenshotCaptureMode.Video,
                outputFolderRelativePath);
            if (Directory.Exists(paths.WorkflowDirectory))
            {
                if (!startOver)
                {
                    return Model_WorkflowScreenshotVideoArmResult.Rejected(
                        $"A workflow named \"{workflowName}\" already exists. Choose a different name or use Start Over.");
                }

                try
                {
                    _workspace.DeleteWorkflow(repoRoot, workflowName, outputFolderRelativePath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return Model_WorkflowScreenshotVideoArmResult.Rejected(
                        $"Could not delete the existing workflow folder: {ex.Message}");
                }
            }

            try
            {
                Directory.CreateDirectory(paths.WorkflowDirectory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Model_WorkflowScreenshotVideoArmResult.Rejected(
                    $"Could not create the workflow folder: {ex.Message}");
            }

            var manifest = new Model_WorkflowScreenshotManifest
            {
                WorkflowName = workflowName,
                AppName = appName ?? string.Empty,
                StartedAtUtc = _timeProvider.GetUtcNow(),
                RepoRoot = paths.RepoRoot,
                OutputFolderRelativePath = Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(
                    outputFolderRelativePath),
                CaptureMode = Enum_WorkflowScreenshotCaptureMode.Video,
            };
            try
            {
                _manifestStore.Save(paths.ManifestFilePath, manifest);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkflowScreenshotManifestException)
            {
                TryDeleteFolder(paths.WorkflowDirectory);
                return Model_WorkflowScreenshotVideoArmResult.Rejected(
                    $"Could not write the workflow manifest: {ex.Message}");
            }

            lock (_sync)
            {
                _generation++;
                _workflowName = workflowName;
                _paths = paths;
                _manifest = manifest;
                ResetRecordingStateLocked();
                _lastFinalizeResult = null;
                _state = Enum_WorkflowScreenshotVideoSessionState.Armed;
                return Model_WorkflowScreenshotVideoArmResult.Armed(workflowName, paths, _generation);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Capture Now and its hotkey both call this: Armed becomes WaitingForHostAction.</summary>
    public async Task<Model_WorkflowScreenshotVideoEventResult> CaptureNowAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                if (_state != Enum_WorkflowScreenshotVideoSessionState.Armed)
                {
                    return Rejected($"Capture Now applies only to an armed video take; the session is {_state}.");
                }

                _state = Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction;
                return new Model_WorkflowScreenshotVideoEventResult(
                    Enum_WorkflowScreenshotVideoTransition.WaitingForHostAction,
                    _state);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Reports a host action; only the first HostUiAutomation action for the current generation while
    /// waiting initializes the encoder and starts recording.
    /// </summary>
    public async Task<Model_WorkflowScreenshotVideoEventResult> NotifyHostActionAsync(
        Model_WorkflowScreenshotHostAction action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                if (_state != Enum_WorkflowScreenshotVideoSessionState.WaitingForHostAction)
                {
                    return Rejected($"The video session is {_state} and does not accept a host action as a start.");
                }

                if (action.Kind != Enum_WorkflowScreenshotHostActionKind.HostUiAutomation)
                {
                    return Rejected($"A {action.Kind} event is not an eligible host UI Automation action.");
                }

                if (action.Generation != _generation)
                {
                    return Rejected("The host action belongs to an earlier video session generation.");
                }
            }

            try
            {
                await _encoder.InitializeAsync(
                    new Model_WorkflowScreenshotVideoEncoderRequest(_paths!.VideoFilePath, FrameRate),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return await FinalizeLockedAsync(
                    Enum_WorkflowScreenshotVideoStopReason.EncoderFailed,
                    $"The video encoder could not start: {ex.Message}",
                    cancellationToken).ConfigureAwait(false);
            }

            lock (_sync)
            {
                _encoderInitialized = true;
                _frameCount = 0;
                _activeMs = 0;
                _recordingStartedUtc = _timeProvider.GetUtcNow();
                _intervalStartTimestamp = _timeProvider.GetTimestamp();
                _intervalOpen = true;
                _state = Enum_WorkflowScreenshotVideoSessionState.Recording;
                return new Model_WorkflowScreenshotVideoEventResult(
                    Enum_WorkflowScreenshotVideoTransition.RecordingStarted,
                    _state);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Model_WorkflowScreenshotVideoEventResult> PauseAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                if (_state != Enum_WorkflowScreenshotVideoSessionState.Recording)
                {
                    return Rejected($"Pause applies only while recording; the session is {_state}.");
                }

                CloseIntervalLocked();
                _state = Enum_WorkflowScreenshotVideoSessionState.Paused;
                return new Model_WorkflowScreenshotVideoEventResult(
                    Enum_WorkflowScreenshotVideoTransition.Paused,
                    _state);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Model_WorkflowScreenshotVideoEventResult> ResumeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                if (_state != Enum_WorkflowScreenshotVideoSessionState.Paused)
                {
                    return Rejected($"Resume applies only while paused; the session is {_state}.");
                }

                _intervalStartTimestamp = _timeProvider.GetTimestamp();
                _intervalOpen = true;
                _state = Enum_WorkflowScreenshotVideoSessionState.Recording;
                return new Model_WorkflowScreenshotVideoEventResult(
                    Enum_WorkflowScreenshotVideoTransition.Resumed,
                    _state);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forwards one frame to the encoder only while Recording; false when it was not taken.</summary>
    public async Task<bool> AppendFrameAsync(byte[] framePng, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(framePng);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                if (_state != Enum_WorkflowScreenshotVideoSessionState.Recording)
                {
                    return false;
                }
            }

            try
            {
                await _encoder.AppendFrameAsync(framePng, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await FinalizeLockedAsync(
                    Enum_WorkflowScreenshotVideoStopReason.EncoderFailed,
                    $"The video encoder failed while recording: {ex.Message}",
                    cancellationToken).ConfigureAwait(false);
                return false;
            }

            lock (_sync)
            {
                _frameCount++;
            }

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<Model_WorkflowScreenshotVideoEventResult> CompleteWorkflowAsync(
        CancellationToken cancellationToken = default) =>
        StopAsync(Enum_WorkflowScreenshotVideoStopReason.WorkflowCompleted, null, cancellationToken);

    /// <summary>
    /// Finalizes the take once from any active state. Rejected when idle or already finalizing.
    /// </summary>
    public async Task<Model_WorkflowScreenshotVideoEventResult> StopAsync(
        Enum_WorkflowScreenshotVideoStopReason reason,
        string? failureMessage = null,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            lock (_sync)
            {
                if (_state == Enum_WorkflowScreenshotVideoSessionState.Idle)
                {
                    return Rejected("No video take is active.");
                }

                if (_state == Enum_WorkflowScreenshotVideoSessionState.Finalizing)
                {
                    return Rejected("The video take is already finalizing.");
                }
            }

            return await FinalizeLockedAsync(reason, failureMessage, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Model_WorkflowScreenshotVideoEventResult> FinalizeLockedAsync(
        Enum_WorkflowScreenshotVideoStopReason reason,
        string? failureMessage,
        CancellationToken cancellationToken)
    {
        int frameCount;
        bool encoderInitialized;
        string? workflowName;
        Model_WorkflowScreenshotWorkflowPaths? paths;
        Model_WorkflowScreenshotManifest? manifest;
        DateTimeOffset? recordingStartedUtc;
        long activeMs;
        lock (_sync)
        {
            _state = Enum_WorkflowScreenshotVideoSessionState.Finalizing;
            CloseIntervalLocked();
            frameCount = _frameCount;
            encoderInitialized = _encoderInitialized;
            workflowName = _workflowName;
            paths = _paths;
            manifest = _manifest;
            recordingStartedUtc = _recordingStartedUtc;
            activeMs = (long)Math.Round(_activeMs);
        }

        var hasFrames = encoderInitialized && frameCount > 0;
        Model_WorkflowScreenshotVideoEncodeResult? encoded = null;
        var error = failureMessage;
        if (hasFrames)
        {
            try
            {
                encoded = await _encoder.CompleteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // A throwing or cancelled complete must still end the session instead of leaving it
                // in Finalizing.
                encoded = new Model_WorkflowScreenshotVideoEncodeResult(false, 0, 0, FrameRate, activeMs, ex.Message);
            }

            if (!encoded.Succeeded)
            {
                error ??= encoded.Error ?? "The video encoder failed to finalize the recording.";
                await TryAbortEncoderAsync().ConfigureAwait(false);
            }
        }
        else
        {
            await TryAbortEncoderAsync().ConfigureAwait(false);
            error ??= EmptyTakeError;
        }

        var hasVideoFile = hasFrames && encoded is { Succeeded: true };
        var completion = !hasVideoFile
            || reason is Enum_WorkflowScreenshotVideoStopReason.EncoderFailed
                or Enum_WorkflowScreenshotVideoStopReason.RecordedWindowLost
            || !string.IsNullOrEmpty(error)
            ? Enum_WorkflowScreenshotWorkflowCompletion.Incomplete
            : Enum_WorkflowScreenshotWorkflowCompletion.Completed;

        if (manifest is not null && paths is not null)
        {
            var endedAtUtc = _timeProvider.GetUtcNow();
            manifest.EndedAtUtc = endedAtUtc;
            manifest.Completion = completion;
            manifest.WorkflowCompletedAtUtc = completion == Enum_WorkflowScreenshotWorkflowCompletion.Completed
                ? endedAtUtc
                : null;
            manifest.Steps.Clear();
            manifest.Video = hasVideoFile
                ? new Model_WorkflowScreenshotVideoMetadata
                {
                    FileName = Helper_WorkflowScreenshotName.GetVideoFileName(workflowName!),
                    StartedAtUtc = recordingStartedUtc ?? manifest.StartedAtUtc,
                    EndedAtUtc = endedAtUtc,
                    Width = encoded!.Width,
                    Height = encoded.Height,
                    FrameRate = encoded.FrameRate > 0 ? encoded.FrameRate : FrameRate,
                    DurationMs = activeMs,
                }
                : null;

            try
            {
                _manifestStore.Save(paths.ManifestFilePath, manifest);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WorkflowScreenshotManifestException)
            {
                error ??= $"Could not write the workflow manifest: {ex.Message}";
                completion = Enum_WorkflowScreenshotWorkflowCompletion.Incomplete;
            }
        }

        var result = new Model_WorkflowScreenshotVideoFinalizeResult(
            completion,
            hasVideoFile,
            workflowName,
            hasVideoFile ? Helper_WorkflowScreenshotName.GetVideoFileName(workflowName!) : null,
            hasVideoFile ? paths?.VideoFilePath : null,
            activeMs,
            frameCount,
            error);

        lock (_sync)
        {
            _lastFinalizeResult = result;
            _encoderInitialized = false;
            _intervalOpen = false;
            _state = Enum_WorkflowScreenshotVideoSessionState.Idle;
        }

        return new Model_WorkflowScreenshotVideoEventResult(
            Enum_WorkflowScreenshotVideoTransition.Finalized,
            Enum_WorkflowScreenshotVideoSessionState.Idle,
            error);
    }

    private async Task TryAbortEncoderAsync()
    {
        try
        {
            await _encoder.AbortAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A failing abort cannot change the finalized outcome.
        }
    }

    private void ResetRecordingStateLocked()
    {
        _encoderInitialized = false;
        _frameCount = 0;
        _activeMs = 0;
        _intervalOpen = false;
        _intervalStartTimestamp = 0;
        _recordingStartedUtc = null;
    }

    private void CloseIntervalLocked()
    {
        if (!_intervalOpen)
        {
            return;
        }

        _activeMs += _timeProvider.GetElapsedTime(_intervalStartTimestamp).TotalMilliseconds;
        _intervalOpen = false;
    }

    private double CurrentActiveMsLocked() =>
        _activeMs + (_intervalOpen
            ? _timeProvider.GetElapsedTime(_intervalStartTimestamp).TotalMilliseconds
            : 0);

    private Model_WorkflowScreenshotVideoEventResult Rejected(string error)
    {
        lock (_sync)
        {
            return new Model_WorkflowScreenshotVideoEventResult(
                Enum_WorkflowScreenshotVideoTransition.Rejected,
                _state,
                error);
        }
    }

    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A folder that cannot be removed is left for the next attempt.
        }
    }
}
