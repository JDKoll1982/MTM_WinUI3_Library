using System.ComponentModel;
using System.Reflection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;
using MTM_WinUI3_Library.Workflow_Screenshots.Windows;
using Windows.Graphics;
using WinRT.Interop;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Services;

public sealed class Service_WorkflowScreenshots : IService_WorkflowScreenshotService, IDisposable
{
    private static readonly TimeSpan InitialCaptureDelay = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan WorkflowStepSettleDelay = TimeSpan.FromMilliseconds(350);
    private const int UiPollIntervalMs = 500;
    private const double UiPollChangeThresholdPercent = 0.2;
    private const double InteractiveCaptureMinimumChangePercent = 0.0001;
    private const string UnavailableWindowMessage = "The application window is minimized or not visible.";

    private readonly IService_WorkflowScreenshotSettingsStore _settingsStore;
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly Service_WorkflowScreenshotSession _session;
    private readonly ICapture_WorkflowScreenshotWindow _windowCapture;
    private readonly IService_WorkflowScreenshotImageDiff _imageDiff;
    private readonly Service_WorkflowScreenshotWindowHooks _hooks;
    private readonly Service_WorkflowScreenshotUiObserver _uiObserver;
    private readonly Service_WorkflowScreenshotInputHooks _inputHooks = new();
    private readonly Model_WorkflowScreenshotLibraryOptions _options;
    private readonly Service_WorkflowScreenshotWindowTracker _windowTracker;
    private readonly Service_WorkflowScreenshotWorkflowCommands _workflowCommands;
    private readonly Action<string> _openFolder;
    private readonly IService_WorkflowScreenshotManagementWindow? _managementWindow;
    private Service_WorkflowScreenshotSemanticCapture? _semanticCapture;
    private Window_WorkflowScreenshots_Review? _reviewWindow;
    private readonly SemaphoreSlim _captureGate = new(1, 1);
    private readonly object _autoCaptureSync = new();
    private readonly Dictionary<IntPtr, SettlingRunState> _settlingRuns = new();
    private readonly PointerEventHandler _pointerReleasedHandler;
    private readonly KeyEventHandler _keyUpHandler;

    private Model_WorkflowScreenshotSettings _settings;
    private Window? _hostWindow;
    private IntPtr _hwnd;
    private Window_WorkflowScreenshots_Initialize? _initializeWindow;
    private Service_WorkflowScreenshotSettledFramePolicy? _settlingPolicy;
    private bool _suppressObserver;
    private bool _initialCapturePending;
    private int _sessionGeneration;
    private bool _rootHandlersAttached;
    private Enum_WorkflowScreenshotCaptureOutcome? _lastStepOutcome;
    private bool _hasPendingWorkflowCompletion;
    private string? _pendingWorkflowCompletionStepName;
    private Model_WorkflowScreenshotCaptureResult? _lastSavedCapture;

    public Service_WorkflowScreenshots(
        IService_WorkflowScreenshotSettingsStore settingsStore,
        Service_WorkflowScreenshotWorkspace workspace,
        Service_WorkflowScreenshotSession session,
        ICapture_WorkflowScreenshotWindow windowCapture,
        IService_WorkflowScreenshotImageDiff imageDiff,
        Service_WorkflowScreenshotWindowHooks hooks,
        Service_WorkflowScreenshotUiObserver uiObserver,
        Model_WorkflowScreenshotLibraryOptions options,
        Action<string>? openFolder = null,
        IService_WorkflowScreenshotManagementWindow? managementWindow = null)
    {
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _windowCapture = windowCapture ?? throw new ArgumentNullException(nameof(windowCapture));
        _imageDiff = imageDiff ?? throw new ArgumentNullException(nameof(imageDiff));
        _hooks = hooks ?? throw new ArgumentNullException(nameof(hooks));
        _uiObserver = uiObserver ?? throw new ArgumentNullException(nameof(uiObserver));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _windowTracker = new Service_WorkflowScreenshotWindowTracker(_imageDiff);
        _workflowCommands = new Service_WorkflowScreenshotWorkflowCommands(_workspace);
        _openFolder = openFolder ?? Helper_WorkflowScreenshotExplorer.OpenFolder;
        _managementWindow = managementWindow;

        _settings = _settingsStore.Load();
        _settings.Normalize();

        _pointerReleasedHandler = OnRootPointerReleased;
        _keyUpHandler = OnRootKeyUp;

        _hooks.CaptureNowPressed += (_, _) => _ = CaptureNowAsync();
        _hooks.ToggleSessionPressed += (_, _) => OnToggleHotkey();
        _hooks.UserInputDetected += (_, _) => OnInteractiveActivityDetected();
        _uiObserver.UiActivityDetected += (_, _) => OnUiActivityDetected();
        _uiObserver.InteractiveActivityDetected += (_, _) => OnInteractiveActivityDetected();
        _uiObserver.PopupActivityDetected += (_, e) => OnPopupActivityDetected(e.PopupWindowHandle);
        _inputHooks.MouseInput += (_, e) => RecordMouseInput(e);
        _inputHooks.KeyboardInput += (_, e) => RecordKeyboardInput(e);
    }

    public event EventHandler? StateChanged;

    public bool IsCapturing => _session.IsActive;

    public bool IsSettling
    {
        get
        {
            lock (_autoCaptureSync)
            {
                return _settlingRuns.Count > 0;
            }
        }
    }

    public string? ActiveWorkflowName => _session.WorkflowName;

    public int ActiveStepCount => _session.StepCount;

    public string? LastError { get; private set; }

    public Enum_WorkflowScreenshotCaptureOutcome? LastStepOutcome => _lastStepOutcome;

    public bool HasPendingWorkflowCompletion => _hasPendingWorkflowCompletion;

    public string? PendingWorkflowCompletionStepName => _pendingWorkflowCompletionStepName;

    public Model_WorkflowScreenshotCaptureResult? LastSavedCapture => _lastSavedCapture;

    public Model_WorkflowScreenshotSettings CurrentSettings => _settings;

    /// <summary>Time source of the settled-frame policy; tests set a fake clock before the first run.</summary>
    internal TimeProvider SettlingTimeProvider { get; set; } = TimeProvider.System;

    /// <summary>Wait the settling loop awaits between samples instead of Task.Delay.</summary>
    internal Func<TimeSpan, CancellationToken, Task> SettlingDelayAsync { get; set; } =
        static (delay, token) => Task.Delay(delay, token);

    /// <summary>The host window handle Attach otherwise sets; tests set it to drive the loop windowless.</summary>
    internal IntPtr HostWindowHandle
    {
        get => _hwnd;
        set => _hwnd = value;
    }

    /// <summary>The one settled-frame policy the service owns, so the earlier card's rules are reused.</summary>
    internal Service_WorkflowScreenshotSettledFramePolicy SettlingPolicy =>
        _settlingPolicy ??= new Service_WorkflowScreenshotSettledFramePolicy(timeProvider: SettlingTimeProvider);

    /// <summary>The session generation a test starts its settling run with.</summary>
    internal int CurrentSessionGeneration => _sessionGeneration;

    /// <summary>Windowless seam: reports the session window as open so the host-only activity rule can be tested.</summary>
    internal bool SessionWindowOpenForTests { get; set; }

    private bool IsSessionWindowOpen => _initializeWindow is not null || SessionWindowOpenForTests;

    public string HotkeyStatus
    {
        get
        {
            if (!_hooks.IsAttached)
            {
                return "Hotkeys are registered when the service attaches to a host window.";
            }

            if (!string.IsNullOrWhiteSpace(_hooks.RegistrationError))
            {
                return _hooks.RegistrationError!;
            }

            return "Hotkeys registered with Windows.";
        }
    }

    public void Attach(Window hostWindow)
    {
        ArgumentNullException.ThrowIfNull(hostWindow);
        _hostWindow = hostWindow;
        _hwnd = WindowNative.GetWindowHandle(hostWindow);

        _hooks.Attach(_hwnd);
        _uiObserver.Attach();
        RegisterHotkeys();

        if (!_rootHandlersAttached && hostWindow.Content is UIElement root)
        {
            root.AddHandler(UIElement.PointerReleasedEvent, _pointerReleasedHandler, handledEventsToo: true);
            root.AddHandler(UIElement.KeyUpEvent, _keyUpHandler, handledEventsToo: true);
            _rootHandlersAttached = true;
        }

        RaiseStateChanged();
    }

    public Model_WorkflowScreenshotRepoRootResolution ResolveRepoRoot() =>
        Helper_WorkflowScreenshotRepoRoot.Resolve(
            _settings.RepoRootOverride,
            AppContext.BaseDirectory,
            Environment.CurrentDirectory);

    private bool IsManagementBusy =>
        _session.IsActive || _hasPendingWorkflowCompletion || _initialCapturePending;

    public Model_WorkflowScreenshotWorkflowListResult ListWorkflows()
    {
        var resolution = ResolveRepoRoot();
        if (!resolution.IsResolved || resolution.RepoRoot is null)
        {
            return new Model_WorkflowScreenshotWorkflowListResult
            {
                Diagnostics = new List<string> { resolution.Detail },
            };
        }

        return _workflowCommands.List(resolution.RepoRoot, _settings.OutputFolderRelativePath);
    }

    public async Task<Model_WorkflowScreenshotManagementResult> ResumeWorkflowAsync(string workflowName)
    {
        if (!TryResolveRepoRoot(out var repoRoot, out var failure))
        {
            return failure;
        }

        // Intentional double validation: this pre-check returns the management facade error codes
        // before the session owns the operation, while Service_WorkflowScreenshotSession.ResumeAsync
        // re-checks the output lock and manifest under its lock. Decision recorded in
        // specs/015-resume-screenshot-run/mtm-verification.md.
        var validation = await _workflowCommands.ValidateResumeAsync(
            repoRoot,
            _settings.OutputFolderRelativePath,
            workflowName,
            () => IsManagementBusy).ConfigureAwait(true);
        if (!validation.Success)
        {
            return validation;
        }

        var resumed = await _session.ResumeAsync(
            repoRoot,
            workflowName,
            _settings.OutputFolderRelativePath,
            _settings.StepNumberPadding,
            () => IsManagementBusy).ConfigureAwait(true);
        if (!resumed.Success)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                string.IsNullOrWhiteSpace(resumed.ErrorCode) ? "ResumeFailed" : resumed.ErrorCode,
                resumed.Error);
        }

        var generation = ++_sessionGeneration;
        _windowTracker.Reset(_hwnd);
        _semanticCapture = new Service_WorkflowScreenshotSemanticCapture(_session);
        _inputHooks.Start();
        LastError = null;
        _lastStepOutcome = null;
        _lastSavedCapture = null;
        _hasPendingWorkflowCompletion = false;
        _pendingWorkflowCompletionStepName = null;
        _initialCapturePending = false;
        _suppressObserver = _initializeWindow is not null;
        RaiseStateChanged();
        _ = RunUiPollLoopAsync(generation);
        return Model_WorkflowScreenshotManagementResult.Ok(resumed.WorkflowName ?? workflowName);
    }

    public Task<Model_WorkflowScreenshotManagementResult> RenameWorkflowAsync(string workflowName, string newName) =>
        RunWorkflowCommandAsync((repoRoot, output) =>
            _workflowCommands.RenameAsync(repoRoot, output, workflowName, newName, () => IsManagementBusy));

    public Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(string workflowName) =>
        DeleteWorkflowAsync(workflowName, confirmation: null);

    public Task<Model_WorkflowScreenshotManagementResult> DeleteWorkflowAsync(
        string workflowName,
        Model_WorkflowScreenshotDestructiveRequest? confirmation) =>
        RunWorkflowCommandAsync((repoRoot, output) =>
            _workflowCommands.DeleteAsync(repoRoot, output, workflowName, confirmation, () => IsManagementBusy));

    public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowDetailsAsync(
        string workflowName,
        string? newName,
        string? notes,
        Enum_WorkflowScreenshotWorkflowCompletion? completion) =>
        RunWorkflowCommandAsync((repoRoot, output) =>
            _workflowCommands.EditDetailsAsync(
                repoRoot,
                output,
                workflowName,
                newName,
                notes,
                completion,
                () => IsManagementBusy));

    public Task<Model_WorkflowScreenshotManagementResult> EditWorkflowStepsAsync(
        string workflowName,
        Model_WorkflowScreenshotStepEditRequest request) =>
        RunWorkflowCommandAsync((repoRoot, output) =>
            _workflowCommands.EditStepsAsync(repoRoot, output, workflowName, request, () => IsManagementBusy));

    public async Task<Model_WorkflowScreenshotStepListResult> ListWorkflowStepsAsync(string workflowName)
    {
        if (!TryResolveRepoRoot(out var repoRoot, out var failure))
        {
            return Model_WorkflowScreenshotStepListResult.Fail(failure.ErrorCode, failure.ErrorMessage);
        }

        try
        {
            return await _workflowCommands.ListStepsAsync(
                repoRoot,
                _settings.OutputFolderRelativePath,
                workflowName,
                () => IsManagementBusy).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return Model_WorkflowScreenshotStepListResult.Fail("OperationFailed", ex.Message);
        }
    }

    public async Task<Model_WorkflowScreenshotManagementResult> OpenReviewAsync(string workflowName)
    {
        if (!TryResolveRepoRoot(out var repoRoot, out var failure))
        {
            return failure;
        }

        var validation = await _workflowCommands.ValidateReadOperationAsync(
            repoRoot,
            _settings.OutputFolderRelativePath,
            workflowName,
            () => IsManagementBusy).ConfigureAwait(true);
        if (!validation.Result.Success || validation.Directory is null)
        {
            return validation.Result;
        }

        var manifestPath = Path.Combine(
            validation.Directory,
            Core.Helpers.Helper_WorkflowScreenshotName.GetManifestFileName(validation.Result.WorkflowName!));
        var manifest = LoadManifestSafe(manifestPath);
        if (manifest?.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "VideoReviewUnsupported",
                "Review is available for screenshot workflows only.");
        }

        void OpenWindow()
        {
            if (_reviewWindow is not null)
            {
                _reviewWindow.Activate();
                return;
            }

            var viewModel = new ViewModel_WorkflowScreenshots_Review(
                new Service_WorkflowScreenshotReview(),
                validation.Directory);
            var window = new Window_WorkflowScreenshots_Review(viewModel);
            _reviewWindow = window;
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_reviewWindow, window))
                {
                    _reviewWindow = null;
                }
            };
            window.Activate();
        }

        if (_hostWindow is not null && !_hostWindow.DispatcherQueue.HasThreadAccess)
        {
            _hostWindow.DispatcherQueue.TryEnqueue(OpenWindow);
        }
        else
        {
            OpenWindow();
        }

        return Model_WorkflowScreenshotManagementResult.Ok(workflowName);
    }

    public async Task<Model_WorkflowScreenshotManagementResult> OpenWorkflowFolderAsync(string workflowName)
    {
        if (!TryResolveRepoRoot(out var repoRoot, out var failure))
        {
            return failure;
        }

        var validation = await _workflowCommands.ValidateReadOperationAsync(
            repoRoot,
            _settings.OutputFolderRelativePath,
            workflowName,
            () => IsManagementBusy).ConfigureAwait(true);
        if (!validation.Result.Success || validation.Directory is null)
        {
            return validation.Result;
        }

        if (!Directory.Exists(validation.Directory))
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "TargetMissing",
                $"The workflow \"{validation.Result.WorkflowName}\" was not found.");
        }

        try
        {
            _openFolder(validation.Directory);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("OperationFailed", ex.Message);
        }

        return Model_WorkflowScreenshotManagementResult.Ok(validation.Result.WorkflowName);
    }

    public Model_WorkflowScreenshotManagementResult OpenManagementWindow()
    {
        if (_managementWindow is null)
        {
            return Model_WorkflowScreenshotManagementResult.Fail(
                "NotAvailable",
                "Workflow management is not available yet.");
        }

        var host = _hostWindow;
        if (TryEnqueueThroughHostDispatcher(
                hostAttached: host is not null,
                hostHasThreadAccess: host?.DispatcherQueue.HasThreadAccess ?? false,
                enqueueToHost: action => host!.DispatcherQueue.TryEnqueue(() => action()),
                callback: () => _managementWindow.OpenOrActivate()))
        {
            return Model_WorkflowScreenshotManagementResult.Ok();
        }

        return _managementWindow.OpenOrActivate();
    }

    /// <summary>
    /// Decides whether a window call has to be marshalled to the attached host window's dispatcher,
    /// the same rule <see cref="OpenInitializeWindow"/> applies: only when a host window is attached
    /// and the caller is not on its UI thread. Returns false when the caller should invoke directly.
    /// </summary>
    internal static bool TryEnqueueThroughHostDispatcher(
        bool hostAttached,
        bool hostHasThreadAccess,
        Action<Action> enqueueToHost,
        Action callback)
    {
        if (!hostAttached || hostHasThreadAccess)
        {
            return false;
        }

        enqueueToHost(callback);
        return true;
    }

    private bool TryResolveRepoRoot(out string repoRoot, out Model_WorkflowScreenshotManagementResult failure)
    {
        var resolution = ResolveRepoRoot();
        repoRoot = resolution.RepoRoot ?? string.Empty;
        if (!resolution.IsResolved || string.IsNullOrWhiteSpace(repoRoot))
        {
            failure = Model_WorkflowScreenshotManagementResult.Fail("RepoRootMissing", resolution.Detail);
            return false;
        }

        failure = Model_WorkflowScreenshotManagementResult.Ok();
        return true;
    }

    private async Task<Model_WorkflowScreenshotManagementResult> RunWorkflowCommandAsync(
        Func<string, string, Task<Model_WorkflowScreenshotManagementResult>> command)
    {
        if (!TryResolveRepoRoot(out var repoRoot, out var failure))
        {
            return failure;
        }

        try
        {
            return await command(repoRoot, _settings.OutputFolderRelativePath).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return Model_WorkflowScreenshotManagementResult.Fail("OperationFailed", ex.Message);
        }
    }

    private static Model_WorkflowScreenshotManifest? LoadManifestSafe(string manifestPath)
    {
        try
        {
            return new Service_WorkflowScreenshotManifestStore().Load(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public Model_WorkflowScreenshotWorkspaceState GetWorkspaceState(string? workflowName)
    {
        var resolution = ResolveRepoRoot();
        var proposed = (workflowName ?? string.Empty).Trim();
        var isValid = Helper_WorkflowScreenshotName.TryNormalize(proposed, out var normalized, out var nameError);
        string? workflowDirectory = null;
        var exists = false;

        if (isValid && resolution.IsResolved && resolution.RepoRoot is not null)
        {
            var paths = _workspace.GetPaths(
                resolution.RepoRoot,
                normalized,
                _settings.OutputFolderRelativePath);
            workflowDirectory = paths.WorkflowDirectory;
            exists = Directory.Exists(paths.WorkflowDirectory);
        }

        return new Model_WorkflowScreenshotWorkspaceState(
            resolution.IsResolved,
            resolution.RepoRoot,
            resolution.Source,
            resolution.Detail,
            proposed,
            isValid,
            nameError,
            workflowDirectory,
            exists);
    }

    public async Task<Model_WorkflowScreenshotSessionStartResult> StartSessionAsync(
        string workflowName,
        bool startOver = false,
        Model_WorkflowScreenshotDestructiveRequest? confirmation = null)
    {
        if (_hostWindow is null || _hwnd == IntPtr.Zero)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "The workflow screenshot service is not attached to a host window.");
        }

        var resolution = ResolveRepoRoot();
        if (!resolution.IsResolved || resolution.RepoRoot is null)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(resolution.Detail);
        }

        if (_session.IsActive && !startOver)
        {
            return Model_WorkflowScreenshotSessionStartResult.Failed(
                "A workflow screenshot session is already running. Stop it before starting another.");
        }

        var generation = ++_sessionGeneration;
        if (_session.IsActive)
        {
            _inputHooks.Stop();
            _session.Stop();
        }

        CancelPendingAutoCapture();
        _suppressObserver = true;
        Model_WorkflowScreenshotSessionStartResult result;
        try
        {
            using var outputGate = await Service_WorkflowScreenshotOutputLock.AcquireAsync(
                resolution.RepoRoot,
                _settings.OutputFolderRelativePath).ConfigureAwait(true);
            result = _session.Start(
                resolution.RepoRoot,
                ResolveAppName(),
                workflowName,
                _settings.OutputFolderRelativePath,
                _settings.StepNumberPadding,
                startOver,
                confirmation,
                () => _session.IsActive);
        }
        catch (WorkflowScreenshotOutputLockedException ex)
        {
            _suppressObserver = false;
            return Model_WorkflowScreenshotSessionStartResult.Failed(ex.Message);
        }

        if (!result.Success)
        {
            _suppressObserver = false;
            return result;
        }

        _windowTracker.Reset(_hwnd);
        _semanticCapture = new Service_WorkflowScreenshotSemanticCapture(_session);
        _inputHooks.Start();
        LastError = null;
        _lastStepOutcome = null;
        _lastSavedCapture = null;
        _hasPendingWorkflowCompletion = false;
        _pendingWorkflowCompletionStepName = null;
        _initialCapturePending = true;
        RaiseStateChanged();
        _ = RunInitialCaptureAsync(generation);
        await Task.CompletedTask;
        return result;
    }

    public Task StopSessionAsync()
    {
        _sessionGeneration++;
        _inputHooks.Stop();
        CancelPendingAutoCapture();
        _initialCapturePending = false;
        _suppressObserver = true;
        _hasPendingWorkflowCompletion = false;
        _pendingWorkflowCompletionStepName = null;
        _semanticCapture = null;
        _session.Stop();
        _windowTracker.Reset();
        _suppressObserver = _initializeWindow is not null;
        RaiseStateChanged();
        return Task.CompletedTask;
    }

    public async Task<bool> CaptureNowAsync(string? stepName = null)
    {
        if (!_session.IsActive)
        {
            return false;
        }

        var generation = _sessionGeneration;
        var outcome = await CaptureStepAsync(
            Enum_WorkflowScreenshotCaptureTrigger.Manual,
            string.IsNullOrWhiteSpace(stepName) ? "Manual capture" : stepName,
            requireSignificantChange: false,
            generation,
            CancellationToken.None);
        return outcome.IsSaved;
    }

    public async Task NotifyWorkflowStepAsync(string stepName, bool isWorkflowComplete = false)
    {
        if (!_session.IsActive)
        {
            return;
        }

        _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.App,
            "workflowStep",
            configure: activityEvent =>
            {
                activityEvent.Message = stepName;
                activityEvent.Properties = new Dictionary<string, object?>
                {
                    ["stepName"] = stepName,
                    ["isWorkflowComplete"] = isWorkflowComplete,
                };
            });
        await ExecuteWorkflowStepAsync(stepName, isWorkflowComplete);
    }

    public Task<Model_WorkflowScreenshotStepOutcome> RetryFinalStepAsync()
    {
        if (!_session.IsActive
            || !_hasPendingWorkflowCompletion
            || string.IsNullOrWhiteSpace(_pendingWorkflowCompletionStepName))
        {
            return Task.FromResult(new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Inactive,
                null,
                null));
        }

        return ExecuteWorkflowStepAsync(_pendingWorkflowCompletionStepName!, isWorkflowComplete: true);
    }

    public Task FinishWorkflowIncompleteAsync()
    {
        if (!_session.IsActive)
        {
            return Task.CompletedTask;
        }

        try
        {
            _session.MarkWorkflowIncomplete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = ex.Message;
        }

        return StopSessionAsync();
    }

    private async Task<Model_WorkflowScreenshotStepOutcome> ExecuteWorkflowStepAsync(
        string stepName,
        bool isWorkflowComplete)
    {
        var generation = _sessionGeneration;
        if (!_session.IsActive)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Inactive,
                null,
                null);
        }

        CancelPendingAutoCapture();
        Model_WorkflowScreenshotStepOutcome outcome;
        try
        {
            await _captureGate.WaitAsync();
        }
        catch (OperationCanceledException)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Canceled,
                null,
                null);
        }

        try
        {
            if (generation != _sessionGeneration || !_session.IsActive)
            {
                return new Model_WorkflowScreenshotStepOutcome(
                    Enum_WorkflowScreenshotCaptureOutcome.Superseded,
                    null,
                    null);
            }

            await Task.Delay(WorkflowStepSettleDelay);
            if (generation != _sessionGeneration || !_session.IsActive)
            {
                return new Model_WorkflowScreenshotStepOutcome(
                    Enum_WorkflowScreenshotCaptureOutcome.Superseded,
                    null,
                    null);
            }

            outcome = await CaptureStepCoreAsync(
                Enum_WorkflowScreenshotCaptureTrigger.WorkflowStep,
                string.IsNullOrWhiteSpace(stepName) ? "Workflow step" : stepName,
                requireSignificantChange: !isWorkflowComplete,
                generation,
                CancellationToken.None);
        }
        finally
        {
            _captureGate.Release();
        }

        if (!isWorkflowComplete || generation != _sessionGeneration)
        {
            return outcome;
        }

        if (outcome.IsSaved)
        {
            try
            {
                _session.MarkWorkflowCompleted();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LastError = ex.Message;
                outcome = new Model_WorkflowScreenshotStepOutcome(
                    Enum_WorkflowScreenshotCaptureOutcome.Failed,
                    outcome.Capture,
                    ex.Message);
                _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Failed;
            }

            if (outcome.IsSaved)
            {
                _hasPendingWorkflowCompletion = false;
                _pendingWorkflowCompletionStepName = null;
                await StopSessionAsync();
                return outcome;
            }
        }

        if (_session.IsActive && generation == _sessionGeneration)
        {
            _hasPendingWorkflowCompletion = true;
            _pendingWorkflowCompletionStepName = stepName;
            LastError = outcome.Error
                ?? "The final workflow step could not be captured. Retry it or finish incomplete.";
            RaiseStateChanged();
        }

        return outcome;
    }

    public void RecordAppLogEvent(
        string severity,
        string message,
        string? context = null,
        IReadOnlyDictionary<string, object?>? properties = null,
        Exception? exception = null)
    {
        if (!_session.IsActive)
        {
            return;
        }

        _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.App,
            "log",
            configure: activityEvent =>
            {
                activityEvent.Severity = Helper_WorkflowScreenshotEventSanitizer.SanitizeSeverity(severity);
                activityEvent.Message = Helper_WorkflowScreenshotEventSanitizer.SanitizeText(message);
                activityEvent.Context = Helper_WorkflowScreenshotEventSanitizer.SanitizeLabel(context);
                if (exception is not null)
                {
                    activityEvent.ExceptionType = Helper_WorkflowScreenshotEventSanitizer.SanitizeExceptionType(exception);
                    activityEvent.ExceptionMessage = Helper_WorkflowScreenshotEventSanitizer.SanitizeExceptionMessage(exception);
                }

                if (properties is { Count: > 0 })
                {
                    var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (var property in properties)
                    {
                        var key = Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyKey(property.Key);
                        if (key is not null)
                        {
                            copy[key] = Helper_WorkflowScreenshotEventSanitizer.SanitizePropertyValue(key, property.Value);
                        }
                    }

                    if (copy.Count > 0)
                    {
                        activityEvent.Properties = copy;
                    }
                }
            });
    }

    private void RecordMouseInput(Model_WorkflowScreenshotMouseInputEventArgs input)
    {
        var semanticCapture = _semanticCapture;
        if (semanticCapture is null)
        {
            return;
        }

        if (input.Action is "wheel" or "horizontalWheel")
        {
            if (input.WheelDelta is { } delta)
            {
                semanticCapture.ObserveMouseWheel(delta, target: null, focused: null, input.WindowTitle);
            }

            return;
        }

        var button = input.Action switch
        {
            "leftButtonDown" or "leftDoubleClick" => "left",
            "rightButtonDown" or "rightDoubleClick" => "right",
            "middleButtonDown" or "middleDoubleClick" => "middle",
            _ => null,
        };
        if (button is null)
        {
            return;
        }

        semanticCapture.ObserveMouseClick(
            button,
            input.Action.EndsWith("DoubleClick", StringComparison.Ordinal),
            target: null,
            focused: null,
            input.WindowTitle);
    }

    private void RecordKeyboardInput(Model_WorkflowScreenshotKeyboardInputEventArgs input)
    {
        _semanticCapture?.ObserveKeyPress(
            input.Key,
            string.IsNullOrEmpty(input.Modifiers) ? null : input.Modifiers,
            focused: null,
            input.WindowTitle);
    }

    public void ApplySettings()
    {
        _settings = _settingsStore.Load();
        _settings.Normalize();
        CancelPendingAutoCapture();
        if (_hooks.IsAttached)
        {
            RegisterHotkeys();
        }

        RaiseStateChanged();
    }

    public void OpenInitializeWindow()
    {
        if (_hostWindow is null)
        {
            return;
        }

        if (!_hostWindow.DispatcherQueue.HasThreadAccess)
        {
            _hostWindow.DispatcherQueue.TryEnqueue(OpenInitializeWindow);
            return;
        }

        if (_initializeWindow is not null)
        {
            _initializeWindow.Activate();
            return;
        }

        CancelPendingAutoCapture();
        var viewModel = new ViewModel_WorkflowScreenshots_Initialize(this, _settingsStore, _workspace);
        var window = new Window_WorkflowScreenshots_Initialize(viewModel);
        _initializeWindow = window;
        // An active session keeps observing while its window is open, so the window can report the
        // settling state; only the session window's own UI Automation events are ignored.
        _suppressObserver = !_session.IsActive;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_initializeWindow, window))
            {
                _initializeWindow = null;
            }

            // While a session is waiting for its first capture, keep the observer quiet until it finishes.
            if (!_initialCapturePending && _session.IsActive)
            {
                _suppressObserver = false;
            }
            else if (!_session.IsActive)
            {
                _suppressObserver = false;
            }
        };

        PositionInitializeWindow(window);
        window.Activate();
    }

    public void Dispose()
    {
        CancelPendingAutoCapture();
        _inputHooks.Dispose();
        _hooks.Dispose();
        _uiObserver.Dispose();
        _captureGate.Dispose();
    }

    internal async Task RunInitialCaptureAsync(int generation)
    {
        var gateAcquired = false;
        try
        {
            await _captureGate.WaitAsync();
            gateAcquired = true;
            await Task.Delay(InitialCaptureDelay);
            if (generation != _sessionGeneration || !_session.IsActive)
            {
                return;
            }

            await CaptureStepCoreAsync(
                Enum_WorkflowScreenshotCaptureTrigger.SessionStart,
                "Session start",
                requireSignificantChange: false,
                generation,
                CancellationToken.None,
                preferredWindow: _hwnd);
        }
        catch (OperationCanceledException)
        {
            // A canceled initial capture leaves the session active; the operator can capture manually.
        }
        finally
        {
            if (gateAcquired)
            {
                _captureGate.Release();
            }

            if (generation == _sessionGeneration)
            {
                _initialCapturePending = false;
                _suppressObserver = false;
                if (_session.IsActive)
                {
                    _ = RunUiPollLoopAsync(generation);
                }
            }
        }
    }

    private async Task RunUiPollLoopAsync(int generation)
    {
        while (generation == _sessionGeneration && _session.IsActive)
        {
            try
            {
                await Task.Delay(UiPollIntervalMs);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (generation != _sessionGeneration
                || !_session.IsActive
                || _suppressObserver
                || !_settings.AutoCaptureOnUiChange
                || _hwnd == IntPtr.Zero)
            {
                continue;
            }

            await RunUiPollTickAsync(generation);
        }
    }

    /// <summary>
    /// One poll tick: the tracker observes every candidate window so its poll baseline stays current,
    /// a window that is already settling is never restarted by its own animation, and the run of a
    /// window that closed is forgotten.
    /// </summary>
    internal async Task RunUiPollTickAsync(int generation)
    {
        try
        {
            if (!await _captureGate.WaitAsync(0))
            {
                return;
            }
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        try
        {
            if (generation != _sessionGeneration || !_session.IsActive || _suppressObserver)
            {
                return;
            }

            _windowTracker.Prune(hwnd => Helper_WorkflowScreenshotWin32.IsWindow(hwnd));
            var candidates = GetCaptureCandidates();
            ForgetClosedWindowRuns(candidates);
            foreach (var window in candidates)
            {
                if (generation != _sessionGeneration || !_session.IsActive)
                {
                    return;
                }

                if (_suppressObserver)
                {
                    return;
                }

                if (!_windowCapture.IsWindowCapturable(window))
                {
                    continue;
                }

                try
                {
                    var observed = await _windowCapture.CapturePngAsync(window);
                    if (_windowTracker.Observe(window, observed, UiPollChangeThresholdPercent)
                        && !SettlingPolicy.IsRunning(window))
                    {
                        OnUiActivityDetected(window);
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    // A window can close or reject PrintWindow between enumeration and capture.
                }
            }
        }
        catch (OperationCanceledException)
        {
            // A cancelled tick ends the loop that owns it.
        }
        catch
        {
            // A polling tick must never surface as an application error.
        }
        finally
        {
            _captureGate.Release();
        }
    }

    private async Task<Model_WorkflowScreenshotStepOutcome> CaptureStepAsync(
        Enum_WorkflowScreenshotCaptureTrigger trigger,
        string? stepName,
        bool requireSignificantChange,
        int generation,
        CancellationToken cancellationToken,
        IntPtr preferredWindow = default,
        double? minimumChangePercentOverride = null)
    {
        try
        {
            await _captureGate.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Canceled,
                null,
                null);
        }

        try
        {
            return await CaptureStepCoreAsync(
                trigger,
                stepName,
                requireSignificantChange,
                generation,
                cancellationToken,
                preferredWindow,
                minimumChangePercentOverride);
        }
        finally
        {
            _captureGate.Release();
        }
    }

    private async Task<Model_WorkflowScreenshotStepOutcome> CaptureStepCoreAsync(
        Enum_WorkflowScreenshotCaptureTrigger trigger,
        string? stepName,
        bool requireSignificantChange,
        int generation,
        CancellationToken cancellationToken,
        IntPtr preferredWindow = default,
        double? minimumChangePercentOverride = null)
    {
        if (generation != _sessionGeneration || !_session.IsActive)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Superseded,
                null,
                null);
        }

        try
        {
            var targetWindow = ResolveCaptureTarget(preferredWindow);
            if (targetWindow == IntPtr.Zero || !_windowCapture.IsWindowCapturable(targetWindow))
            {
                LastError = UnavailableWindowMessage;
                _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Unavailable;
                RaiseStateChanged();
                return new Model_WorkflowScreenshotStepOutcome(
                    Enum_WorkflowScreenshotCaptureOutcome.Unavailable,
                    null,
                    UnavailableWindowMessage);
            }

            var png = await _windowCapture.CapturePngAsync(targetWindow, cancellationToken);
            if (generation != _sessionGeneration || !_session.IsActive)
            {
                return new Model_WorkflowScreenshotStepOutcome(
                    Enum_WorkflowScreenshotCaptureOutcome.Superseded,
                    null,
                    null);
            }

            return SubmitCapture(
                targetWindow,
                png,
                trigger,
                stepName,
                requireSignificantChange,
                minimumChangePercentOverride,
                generation);
        }
        catch (OperationCanceledException)
        {
            _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Canceled;
            RaiseStateChanged();
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Canceled,
                null,
                null);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Failed;
            RaiseStateChanged();
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Failed,
                null,
                ex.Message);
        }
    }

    /// <summary>
    /// The one submit path: the saved-frame minimum-change filter, duplicate suppression, the save,
    /// the tracker snapshot and the outcome bookkeeping every trigger and the settling loop share.
    /// The caller holds the capture gate.
    /// </summary>
    private Model_WorkflowScreenshotStepOutcome SubmitCapture(
        IntPtr targetWindow,
        byte[] png,
        Enum_WorkflowScreenshotCaptureTrigger trigger,
        string? stepName,
        bool requireSignificantChange,
        double? minimumChangePercentOverride,
        int generation)
    {
        if (generation != _sessionGeneration || !_session.IsActive)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Superseded,
                null,
                null);
        }

        var minimumChangePercent = minimumChangePercentOverride
            ?? _settings.AutoCaptureMinimumChangePercent;
        if (requireSignificantChange
            && !_windowTracker.RequiresSave(targetWindow, png, minimumChangePercent))
        {
            _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold;
            RaiseStateChanged();
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold,
                null,
                null);
        }

        if (generation != _sessionGeneration)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Superseded,
                null,
                null);
        }

        var saved = _session.SaveCapture(
            png,
            trigger,
            stepName,
            _windowCapture.GetWindowTitle(targetWindow));
        if (saved is null)
        {
            return new Model_WorkflowScreenshotStepOutcome(
                Enum_WorkflowScreenshotCaptureOutcome.Inactive,
                null,
                null);
        }

        _windowTracker.MarkCaptured(targetWindow, png);
        _lastSavedCapture = saved;
        _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Saved;
        LastError = null;
        RaiseStateChanged();
        return new Model_WorkflowScreenshotStepOutcome(
            Enum_WorkflowScreenshotCaptureOutcome.Saved,
            saved,
            null);
    }

    private void OnToggleHotkey()
    {
        if (_session.IsActive)
        {
            _ = StopSessionAsync();
            return;
        }

        OpenInitializeWindow();
    }

    internal void OnInteractiveActivityDetected() => OnUiActivityDetected(interactive: true);

    internal void OnPopupActivityDetected(IntPtr popupWindow) =>
        OnUiActivityDetected(ResolvePopupOwner(popupWindow), interactive: true);

    internal void OnUiActivityDetected(IntPtr preferredWindow = default, bool interactive = false)
    {
        if (!_session.IsActive)
        {
            return;
        }

        if (_suppressObserver
            || !_settings.AutoCaptureOnUiChange
            || _hwnd == IntPtr.Zero)
        {
            return;
        }

        if (IsSessionWindowOpen && preferredWindow == IntPtr.Zero)
        {
            // While the session window is open only activity that names its window counts: the
            // poll tick's frame change, a host popup and host pointer or key input. Process-wide
            // interactive events and popups owned by the session window name no host window.
            return;
        }

        var target = ResolveCaptureTarget(ResolvePopupOwner(preferredWindow));
        if (target == IntPtr.Zero || !_windowCapture.IsWindowCapturable(target))
        {
            LastError = UnavailableWindowMessage;
            _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Unavailable;
            RaiseStateChanged();
            return;
        }

        SettlingRunState run;
        lock (_autoCaptureSync)
        {
            if (_settlingRuns.TryGetValue(target, out var previous))
            {
                CancelQuietly(previous.Cancellation);
            }

            run = new SettlingRunState(
                target,
                SettlingPolicy.Begin(target, _settings.AutoCaptureSettleDelayMs),
                interactive);
            _settlingRuns[target] = run;
        }

        RaiseStateChanged();
        _ = RunDebouncedAutoCaptureAsync(run, _sessionGeneration);
    }

    /// <summary>
    /// The per-window settling loop: wait the clamped settle delay outside the capture gate, take one
    /// frame under the gate and let the Core policy decide; only the run's final candidate is submitted.
    /// </summary>
    private async Task RunDebouncedAutoCaptureAsync(SettlingRunState run, int generation)
    {
        try
        {
            var nextDelay = ClampSettleDelay(_settings.AutoCaptureSettleDelayMs);
            while (true)
            {
                try
                {
                    await SettlingDelayAsync(nextDelay, run.Cancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (!IsRunCurrent(run, generation))
                {
                    return;
                }

                byte[]? frame;
                try
                {
                    await _captureGate.WaitAsync(run.Cancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                try
                {
                    if (!IsRunCurrent(run, generation))
                    {
                        return;
                    }

                    frame = await _windowCapture.CapturePngAsync(run.Window, run.Cancellation.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    // A sample that cannot be read is observed as an empty frame, which resets the run.
                    frame = null;
                }
                finally
                {
                    ReleaseCaptureGate();
                }

                if (!IsRunCurrent(run, generation))
                {
                    return;
                }

                var decision = SettlingPolicy.Observe(run.Window, run.Generation, frame);
                if (decision.Outcome == Enum_WorkflowScreenshotSettleOutcome.Continue)
                {
                    nextDelay = decision.NextDelay;
                    continue;
                }

                if (decision.Outcome == Enum_WorkflowScreenshotSettleOutcome.Superseded)
                {
                    return;
                }

                if (!EndRun(run))
                {
                    // Cancelled or superseded just before the end: nothing is logged and nothing is saved.
                    return;
                }

                if (decision.Outcome == Enum_WorkflowScreenshotSettleOutcome.TimedOut)
                {
                    RecordSettleTimeout(run.Window, decision, generation);
                }

                if (decision.HasCandidate)
                {
                    await SubmitSettledCandidateAsync(run, decision.Candidate!, generation);
                }

                return;
            }
        }
        finally
        {
            EndRun(run);
            run.Cancellation.Dispose();
        }
    }

    private void RecordSettleTimeout(IntPtr window, Model_WorkflowScreenshotSettleDecision decision, int generation)
    {
        if (generation != _sessionGeneration || !_session.IsActive || !decision.Warning)
        {
            return;
        }

        var title = _windowCapture.GetWindowTitle(window);
        var windowName = string.IsNullOrWhiteSpace(title) ? "The application window" : title!;
        var outcome = decision.HasCandidate
            ? "The last valid frame was passed to the capture filter."
            : "No valid frame was captured, so nothing was saved.";
        RecordAppLogEvent(
            "Warning",
            $"{windowName} stopped settling and {decision.FrameCount} captures were compared. {outcome}");
        _session.SaveActivityLog();
    }

    private async Task SubmitSettledCandidateAsync(SettlingRunState run, byte[] candidate, int generation)
    {
        if (generation != _sessionGeneration
            || !_session.IsActive
            || run.Cancellation.IsCancellationRequested
            || !_settings.AutoCaptureOnUiChange)
        {
            return;
        }

        try
        {
            await _captureGate.WaitAsync();
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        try
        {
            // The run has left the dictionary by now, so switching automatic capture off while this
            // candidate waits for the capture gate is checked here as well as through cancellation.
            if (generation != _sessionGeneration
                || !_session.IsActive
                || run.Cancellation.IsCancellationRequested
                || !_settings.AutoCaptureOnUiChange)
            {
                return;
            }

            SubmitCapture(
                run.Window,
                candidate,
                Enum_WorkflowScreenshotCaptureTrigger.UiChange,
                "Screen change",
                requireSignificantChange: true,
                run.Interactive ? InteractiveCaptureMinimumChangePercent : null,
                generation);
        }
        finally
        {
            ReleaseCaptureGate();
        }
    }

    private void ReleaseCaptureGate()
    {
        try
        {
            _captureGate.Release();
        }
        catch (ObjectDisposedException)
        {
            // The service was disposed while this run held the gate.
        }
    }

    private bool IsRunCurrent(SettlingRunState run, int generation)
    {
        if (run.Cancellation.IsCancellationRequested
            || generation != _sessionGeneration
            || !_session.IsActive)
        {
            return false;
        }

        lock (_autoCaptureSync)
        {
            return _settlingRuns.TryGetValue(run.Window, out var current) && ReferenceEquals(current, run);
        }
    }

    private bool EndRun(SettlingRunState run)
    {
        lock (_autoCaptureSync)
        {
            if (!_settlingRuns.TryGetValue(run.Window, out var current) || !ReferenceEquals(current, run))
            {
                return false;
            }

            _settlingRuns.Remove(run.Window);
        }

        RaiseStateChanged();
        return true;
    }

    private static TimeSpan ClampSettleDelay(int settleDelayMs) =>
        TimeSpan.FromMilliseconds(Math.Clamp(
            settleDelayMs,
            Service_WorkflowScreenshotSettledFramePolicy.MinimumDelayMs,
            Service_WorkflowScreenshotSettledFramePolicy.MaximumDelayMs));

    private static void CancelQuietly(CancellationTokenSource cancellation)
    {
        try
        {
            cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The run already ended and disposed its own source.
        }
    }

    private void CancelPendingAutoCapture()
    {
        List<SettlingRunState> runs;
        lock (_autoCaptureSync)
        {
            runs = _settlingRuns.Values.ToList();
            _settlingRuns.Clear();
            // The policy is reset in the same critical section that empties the dictionary so a run
            // begun on another thread cannot have its entries wiped by a stale reset.
            _settlingPolicy?.Reset();
        }

        foreach (var run in runs)
        {
            CancelQuietly(run.Cancellation);
        }

        if (runs.Count > 0)
        {
            RaiseStateChanged();
        }
    }

    private void ForgetClosedWindowRuns(IReadOnlyList<IntPtr> candidates)
    {
        List<SettlingRunState> closed;
        lock (_autoCaptureSync)
        {
            closed = _settlingRuns.Values.Where(run => !candidates.Contains(run.Window)).ToList();
            foreach (var run in closed)
            {
                _settlingRuns.Remove(run.Window);
            }
        }

        if (closed.Count == 0)
        {
            return;
        }

        foreach (var run in closed)
        {
            CancelQuietly(run.Cancellation);
            SettlingPolicy.Forget(run.Window);
        }

        RaiseStateChanged();
    }

    private sealed class SettlingRunState(IntPtr window, long generation, bool interactive)
    {
        public IntPtr Window { get; } = window;

        public long Generation { get; } = generation;

        public bool Interactive { get; } = interactive;

        public CancellationTokenSource Cancellation { get; } = new();
    }

    private List<IntPtr> GetCaptureCandidates()
    {
        var candidates = new List<IntPtr>();
        if (_hwnd == IntPtr.Zero)
        {
            return candidates;
        }

        foreach (var window in _windowCapture.EnumerateAppWindows(_hwnd))
        {
            if (window == IntPtr.Zero
                || Helper_WorkflowScreenshotInternalWindows.Contains(window)
                || candidates.Contains(window))
            {
                continue;
            }

            candidates.Add(window);
        }

        return candidates;
    }

    private IntPtr ResolvePopupOwner(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var candidates = GetCaptureCandidates();
        if (candidates.Contains(window))
        {
            return window;
        }

        return Helper_WorkflowScreenshotWindowClassification.FindOwningAppWindow(window, candidates);
    }

    private IntPtr ResolveCaptureTarget(IntPtr preferredWindow)
    {
        var candidates = GetCaptureCandidates();
        if (preferredWindow != IntPtr.Zero)
        {
            if (candidates.Contains(preferredWindow))
            {
                return preferredWindow;
            }

            var preferredOwner = Helper_WorkflowScreenshotWindowClassification.FindOwningAppWindow(
                preferredWindow,
                candidates);
            return preferredOwner != IntPtr.Zero ? preferredOwner : IntPtr.Zero;
        }

        var foreground = _windowCapture.GetForegroundWindowHandle();
        if (foreground != IntPtr.Zero)
        {
            if (candidates.Contains(foreground))
            {
                return foreground;
            }

            var foregroundOwner = Helper_WorkflowScreenshotWindowClassification.FindOwningAppWindow(
                foreground,
                candidates);
            if (foregroundOwner != IntPtr.Zero)
            {
                return foregroundOwner;
            }
        }

        if (candidates.Contains(_hwnd))
        {
            return _hwnd;
        }

        return candidates.Count > 0 ? candidates[0] : IntPtr.Zero;
    }

    private void RegisterHotkeys()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        _hooks.RegisterHotkeys(_settings.CaptureNowHotkey, _settings.ToggleSessionHotkey);
    }

    private void OnRootPointerReleased(object sender, PointerRoutedEventArgs e) => OnHostInputActivity();

    private void OnRootKeyUp(object sender, KeyRoutedEventArgs e) => OnHostInputActivity();

    /// <summary>
    /// Pointer or key input on the host window's own content: genuine host activity that names the
    /// host window, so it still settles while the session window is open.
    /// </summary>
    private void OnHostInputActivity() => OnUiActivityDetected(_hwnd, interactive: true);

    private string ResolveAppName()
    {
        if (!string.IsNullOrWhiteSpace(_options.AppName))
        {
            return _options.AppName!;
        }

        var title = _hostWindow?.Title;
        if (!string.IsNullOrWhiteSpace(title))
        {
            return title;
        }

        return Assembly.GetEntryAssembly()?.GetName().Name ?? "WinUI3 Application";
    }

    private void PositionInitializeWindow(Window window)
    {

        try
        {
            var hostWindowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hwnd);
            var hostAppWindow = AppWindow.GetFromWindowId(hostWindowId);
            var dialogAppWindow = window.AppWindow;
            var scale = _hostWindow?.Content?.XamlRoot?.RasterizationScale ?? 1.0;
            var area = DisplayArea.GetFromWindowId(hostWindowId, DisplayAreaFallback.Nearest).WorkArea;
            var width = Math.Min((int)Math.Round(680 * scale), area.Width);
            var height = Math.Min((int)Math.Round(570 * scale), area.Height);
            dialogAppWindow.Resize(new SizeInt32(width, height));
            var hostPosition = hostAppWindow.Position;
            var hostSize = hostAppWindow.Size;
            dialogAppWindow.Move(new PointInt32(
                Math.Clamp(hostPosition.X + Math.Max(0, (hostSize.Width - width) / 2), area.X, area.X + area.Width - width),
                Math.Clamp(hostPosition.Y + Math.Max(0, (hostSize.Height - height) / 2), area.Y, area.Y + area.Height - height)));
        }
        catch
        {
            // Positioning is best effort; the window still opens at the OS default location.
        }
    }

    private void RaiseStateChanged()
    {
        var handler = StateChanged;
        if (handler is null)
        {
            return;
        }

        if (_hostWindow is not null && !_hostWindow.DispatcherQueue.HasThreadAccess)
        {
            _hostWindow.DispatcherQueue.TryEnqueue(() => handler(this, EventArgs.Empty));
        }
        else
        {
            handler(this, EventArgs.Empty);
        }
    }
}
