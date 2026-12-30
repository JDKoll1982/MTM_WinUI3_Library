using System.Reflection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Contracts;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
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

    private readonly IService_WorkflowScreenshotSettingsStore _settingsStore;
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly Service_WorkflowScreenshotSession _session;
    private readonly ICapture_WorkflowScreenshotWindow _windowCapture;
    private readonly IService_WorkflowScreenshotImageDiff _imageDiff;
    private readonly Service_WorkflowScreenshotWindowHooks _hooks;
    private readonly Service_WorkflowScreenshotUiObserver _uiObserver;
    private readonly Service_WorkflowScreenshotInputHooks _inputHooks = new();
    private readonly Model_WorkflowScreenshotLibraryOptions _options;
    private readonly Service_WorkflowScreenshotTriggerSignalHistory _triggerSignalHistory = new();
    private readonly Service_WorkflowScreenshotTriggerConfigStore _triggerConfigStore = new();
    private readonly Service_WorkflowScreenshotTriggerDetector _triggerDetector;
    private readonly Service_WorkflowScreenshotWindowTracker _windowTracker;
    private const int ContextSignalPriority = 3;
    private readonly SemaphoreSlim _captureGate = new(1, 1);
    private readonly object _debounceSync = new();
    private readonly HashSet<IntPtr> _pendingAutoCaptureWindows = new();
    private readonly PointerEventHandler _pointerReleasedHandler;
    private readonly KeyEventHandler _keyUpHandler;

    private Model_WorkflowScreenshotSettings _settings;
    private Window? _hostWindow;
    private IntPtr _hwnd;
    private Window_WorkflowScreenshots_Initialize? _initializeWindow;
    private CancellationTokenSource? _autoCaptureCts;
    private IntPtr _preferredAutoCaptureWindow;
    private bool _forceNextAutoCapture;
    private bool _suppressObserver;
    private bool _initialCapturePending;
    private int _sessionGeneration;
    private bool _rootHandlersAttached;
    private string? _lastSignaledWindowTitle;
    private Enum_WorkflowScreenshotCaptureOutcome? _lastStepOutcome;
    private bool _hasPendingWorkflowCompletion;
    private string? _pendingWorkflowCompletionStepName;
    private Model_WorkflowScreenshotCaptureResult? _lastSavedCapture;
    private string? _autoDetectedWorkflowName;
    private int _autoDetectedSignalPriority;

    public Service_WorkflowScreenshots(
        IService_WorkflowScreenshotSettingsStore settingsStore,
        Service_WorkflowScreenshotWorkspace workspace,
        Service_WorkflowScreenshotSession session,
        ICapture_WorkflowScreenshotWindow windowCapture,
        IService_WorkflowScreenshotImageDiff imageDiff,
        Service_WorkflowScreenshotWindowHooks hooks,
        Service_WorkflowScreenshotUiObserver uiObserver,
        Model_WorkflowScreenshotLibraryOptions options)
    {
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _windowCapture = windowCapture ?? throw new ArgumentNullException(nameof(windowCapture));
        _imageDiff = imageDiff ?? throw new ArgumentNullException(nameof(imageDiff));
        _hooks = hooks ?? throw new ArgumentNullException(nameof(hooks));
        _uiObserver = uiObserver ?? throw new ArgumentNullException(nameof(uiObserver));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _triggerDetector = new Service_WorkflowScreenshotTriggerDetector(_workspace);
        _windowTracker = new Service_WorkflowScreenshotWindowTracker(_imageDiff);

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

    public event EventHandler<Model_WorkflowScreenshotTriggerSignal>? WorkflowTriggerSignal;

    public bool IsCapturing => _session.IsActive;

    public bool IsAutoDetectEnabled { get; private set; }

    public string? AutoDetectedWorkflowName => _autoDetectedWorkflowName;

    public bool IsAutoWorkflowActive =>
        IsAutoDetectEnabled
        && (_session.IsActive || !string.IsNullOrWhiteSpace(_autoDetectedWorkflowName));

    public string? ActiveWorkflowName => _session.WorkflowName;

    public int ActiveStepCount => _session.StepCount;

    public string? LastError { get; private set; }

    public Enum_WorkflowScreenshotCaptureOutcome? LastStepOutcome => _lastStepOutcome;

    public bool HasPendingWorkflowCompletion => _hasPendingWorkflowCompletion;

    public string? PendingWorkflowCompletionStepName => _pendingWorkflowCompletionStepName;

    public Model_WorkflowScreenshotCaptureResult? LastSavedCapture => _lastSavedCapture;

    public Model_WorkflowScreenshotSettings CurrentSettings => _settings;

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

        UpdateAutoWorkflowState();
        RaiseStateChanged();
    }

    public Model_WorkflowScreenshotRepoRootResolution ResolveRepoRoot() =>
        Helper_WorkflowScreenshotRepoRoot.Resolve(
            _settings.RepoRootOverride,
            AppContext.BaseDirectory,
            Environment.CurrentDirectory);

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
        bool startOver = false)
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
        var result = _session.Start(
            resolution.RepoRoot,
            ResolveAppName(),
            workflowName,
            _settings.OutputFolderRelativePath,
            _settings.StepNumberPadding,
            startOver);
        if (!result.Success)
        {
            _suppressObserver = false;
            return result;
        }

        _windowTracker.Reset(_hwnd);
        _inputHooks.Start();
        LastError = null;
        _lastStepOutcome = null;
        _lastSavedCapture = null;
        _hasPendingWorkflowCompletion = false;
        _pendingWorkflowCompletionStepName = null;
        _initialCapturePending = true;
        UpdateAutoWorkflowState();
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
        _session.Stop();
        _windowTracker.Reset();
        _suppressObserver = _initializeWindow is not null;
        UpdateAutoWorkflowState();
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
        CancelPendingAutoCapture();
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
        NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind.HostCall, stepName);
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

    public void NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind kind, string? value = null)
    {
        var signal = new Model_WorkflowScreenshotTriggerSignal(kind, value);
        _triggerSignalHistory.Record(signal);
        if (_session.IsActive)
        {
            _session.AddActivityEvent(
                Enum_WorkflowScreenshotActivityCategory.App,
                "workflowTrigger",
                configure: activityEvent =>
                {
                    activityEvent.Properties = new Dictionary<string, object?>
                    {
                        ["kind"] = kind.ToString(),
                        ["value"] = value,
                    };
                });
        }

        var autoStateChanged = UpdateAutoWorkflowState(signal);
        RaiseWorkflowTriggerSignal(signal);
        if (autoStateChanged)
        {
            RaiseStateChanged();
        }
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
                activityEvent.Severity = severity;
                activityEvent.Message = message;
                activityEvent.Context = context;
                if (exception is not null)
                {
                    activityEvent.ExceptionType = exception.GetType().FullName;
                    activityEvent.ExceptionMessage = exception.Message;
                }

                if (properties is { Count: > 0 })
                {
                    var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (var property in properties)
                    {
                        copy[property.Key] = NormalizePropertyValue(property.Value);
                    }

                    activityEvent.Properties = copy;
                }
            });
    }

    private void RecordMouseInput(Model_WorkflowScreenshotMouseInputEventArgs input)
    {
        _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Mouse,
            input.Action,
            input.TimestampUtc,
            activityEvent =>
            {
                activityEvent.WindowTitle = input.WindowTitle;
                activityEvent.ScreenX = input.ScreenX;
                activityEvent.ScreenY = input.ScreenY;
                activityEvent.ClientX = input.ClientX;
                activityEvent.ClientY = input.ClientY;
                activityEvent.Button = input.Button;
                activityEvent.WheelDelta = input.WheelDelta;
            });
    }

    private void RecordKeyboardInput(Model_WorkflowScreenshotKeyboardInputEventArgs input)
    {
        _session.AddActivityEvent(
            Enum_WorkflowScreenshotActivityCategory.Keyboard,
            input.Action,
            input.TimestampUtc,
            activityEvent =>
            {
                activityEvent.WindowTitle = input.WindowTitle;
                activityEvent.VirtualKey = input.VirtualKey;
                activityEvent.Key = input.Key;
                activityEvent.Modifiers = string.IsNullOrEmpty(input.Modifiers)
                    ? null
                    : input.Modifiers;
            });
    }

    private static object? NormalizePropertyValue(object? value) =>
        value switch
        {
            null => null,
            string or bool or byte or sbyte or short or ushort or int or uint or long or ulong
                or float or double or decimal or DateTime or DateTimeOffset or Guid => value,
            Enum enumValue => enumValue.ToString(),
            _ => value.ToString(),
        };

    public IReadOnlyList<Model_WorkflowScreenshotTriggerSignal> GetRecentWorkflowTriggerSignals() =>
        _triggerSignalHistory.Snapshot();

    public void ApplySettings()
    {
        _settings = _settingsStore.Load();
        _settings.Normalize();
        CancelPendingAutoCapture();
        if (_hooks.IsAttached)
        {
            RegisterHotkeys();
        }

        UpdateAutoWorkflowState();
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
        _suppressObserver = true;
        window.Closed += (_, _) =>
        {
            _lastSignaledWindowTitle = null;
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
        _lastSignaledWindowTitle = null;
        _ = SignalHostWindowTitle();
    }

    public void Dispose()
    {
        CancelPendingAutoCapture();
        _inputHooks.Dispose();
        _hooks.Dispose();
        _uiObserver.Dispose();
        _captureGate.Dispose();
    }

    private async Task RunInitialCaptureAsync(int generation)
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
                _suppressObserver = _initializeWindow is not null;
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
                || _initializeWindow is not null
                || _hwnd == IntPtr.Zero)
            {
                continue;
            }

            if (!await _captureGate.WaitAsync(0))
            {
                continue;
            }

            try
            {
                if (generation != _sessionGeneration
                    || !_session.IsActive)
                {
                    return;
                }

                if (_suppressObserver)
                {
                    continue;
                }

                _windowTracker.Prune(hwnd => Helper_WorkflowScreenshotWin32.IsWindow(hwnd));
                var candidates = GetCaptureCandidates();
                foreach (var window in candidates)
                {
                    if (generation != _sessionGeneration || !_session.IsActive)
                    {
                        return;
                    }

                    if (_suppressObserver)
                    {
                        break;
                    }

                    if (!_windowCapture.IsWindowCapturable(window))
                    {
                        continue;
                    }

                    try
                    {
                        var observed = await _windowCapture.CapturePngAsync(window);
                        if (_windowTracker.Observe(window, observed, UiPollChangeThresholdPercent))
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
                return;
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
                var unavailable = "The application window is minimized or not visible.";
                LastError = unavailable;
                _lastStepOutcome = Enum_WorkflowScreenshotCaptureOutcome.Unavailable;
                RaiseStateChanged();
                return new Model_WorkflowScreenshotStepOutcome(
                    Enum_WorkflowScreenshotCaptureOutcome.Unavailable,
                    null,
                    unavailable);
            }

            var png = await _windowCapture.CapturePngAsync(targetWindow, cancellationToken);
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

    private void OnToggleHotkey()
    {
        if (_session.IsActive)
        {
            _ = StopSessionAsync();
            return;
        }

        OpenInitializeWindow();
        NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind.Hotkey);
    }

    private void OnInteractiveActivityDetected()
    {
        MarkInteractiveCapture();
        OnUiActivityDetected();
    }

    private void OnPopupActivityDetected(IntPtr popupWindow)
    {
        MarkInteractiveCapture();
        OnUiActivityDetected(ResolvePopupOwner(popupWindow));
    }

    private void MarkInteractiveCapture()
    {
        if (!_session.IsActive
            || _suppressObserver
            || !_settings.AutoCaptureOnUiChange
            || _hostWindow is null
            || _initializeWindow is not null)
        {
            return;
        }

        lock (_debounceSync)
        {
            _forceNextAutoCapture = true;
        }
    }

    private void OnUiActivityDetected(IntPtr preferredWindow = default)
    {
        if (!_session.IsActive)
        {
            if (_initializeWindow is not null && !SignalHostWindowTitle())
            {
                NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind.UiChange);
            }

            return;
        }

        if (_suppressObserver
            || !_settings.AutoCaptureOnUiChange
            || _hostWindow is null
            || _initializeWindow is not null)
        {
            return;
        }

        preferredWindow = ResolvePopupOwner(preferredWindow);
        CancellationToken token;
        lock (_debounceSync)
        {
            if (preferredWindow != IntPtr.Zero)
            {
                _pendingAutoCaptureWindows.Add(preferredWindow);
                _preferredAutoCaptureWindow = preferredWindow;
            }

            _autoCaptureCts?.Cancel();
            _autoCaptureCts?.Dispose();
            _autoCaptureCts = new CancellationTokenSource();
            token = _autoCaptureCts.Token;
        }

        _ = RunDebouncedAutoCaptureAsync(token, _sessionGeneration);
    }

    private async Task RunDebouncedAutoCaptureAsync(CancellationToken token, int generation)
    {
        try
        {
            await Task.Delay(Math.Clamp(_settings.AutoCaptureSettleDelayMs, 100, 5000), token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested
            || generation != _sessionGeneration
            || !_session.IsActive
            || _suppressObserver
            || !_settings.AutoCaptureOnUiChange)
        {
            return;
        }

        List<IntPtr> targets;
        bool forceInteractiveCapture;
        lock (_debounceSync)
        {
            forceInteractiveCapture = _forceNextAutoCapture;
            _forceNextAutoCapture = false;
            if (_pendingAutoCaptureWindows.Count == 0)
            {
                targets = [IntPtr.Zero];
            }
            else
            {
                var preferred = _preferredAutoCaptureWindow;
                targets = _pendingAutoCaptureWindows
                    .OrderBy(window => window == preferred ? 0 : 1)
                    .ToList();
                _pendingAutoCaptureWindows.Clear();
                _preferredAutoCaptureWindow = IntPtr.Zero;
            }
        }

        foreach (var target in targets)
        {
            if (token.IsCancellationRequested
                || generation != _sessionGeneration
                || !_session.IsActive
                || _suppressObserver
                || !_settings.AutoCaptureOnUiChange)
            {
                return;
            }

            if (target != IntPtr.Zero && !GetCaptureCandidates().Contains(target))
            {
                continue;
            }

            await CaptureStepAsync(
                Enum_WorkflowScreenshotCaptureTrigger.UiChange,
                "Screen change",
                requireSignificantChange: true,
                generation,
                token,
                preferredWindow: target,
                minimumChangePercentOverride: forceInteractiveCapture
                    ? InteractiveCaptureMinimumChangePercent
                    : null);
        }
    }

    private void CancelPendingAutoCapture()
    {
        lock (_debounceSync)
        {
            _autoCaptureCts?.Cancel();
            _autoCaptureCts?.Dispose();
            _autoCaptureCts = null;
            _pendingAutoCaptureWindows.Clear();
            _preferredAutoCaptureWindow = IntPtr.Zero;
            _forceNextAutoCapture = false;
        }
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

    private bool SignalHostWindowTitle()
    {
        if (_initializeWindow is null || _hwnd == IntPtr.Zero)
        {
            return false;
        }

        var title = _windowCapture.GetWindowTitle(_hwnd);
        if (string.IsNullOrWhiteSpace(title)
            || string.Equals(title, _lastSignaledWindowTitle, StringComparison.Ordinal))
        {
            return false;
        }

        _lastSignaledWindowTitle = title;
        NotifyWorkflowTrigger(Enum_WorkflowScreenshotTriggerKind.WindowTitle, title);
        return true;
    }

    private void RaiseWorkflowTriggerSignal(Model_WorkflowScreenshotTriggerSignal signal) =>
        WorkflowTriggerSignal?.Invoke(this, signal);

    private void OnRootPointerReleased(object sender, PointerRoutedEventArgs e) => OnInteractiveActivityDetected();

    private void OnRootKeyUp(object sender, KeyRoutedEventArgs e) => OnInteractiveActivityDetected();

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

    private bool UpdateAutoWorkflowState(Model_WorkflowScreenshotTriggerSignal? signal = null)
    {
        var previousEnabled = IsAutoDetectEnabled;
        var previousName = _autoDetectedWorkflowName;

        var resolution = ResolveRepoRoot();
        var repoRoot = resolution.IsResolved ? resolution.RepoRoot : null;
        IsAutoDetectEnabled = repoRoot is not null && _settings.IsAutoDetectEnabledForRepo(repoRoot);
        if (!IsAutoDetectEnabled || repoRoot is null)
        {
            ClearAutoDetectedWorkflow();
            return previousEnabled != IsAutoDetectEnabled
                || !string.Equals(previousName, _autoDetectedWorkflowName, StringComparison.Ordinal);
        }

        var load = _triggerConfigStore.Load(repoRoot, _settings.OutputFolderRelativePath);
        if (!load.Exists || load.Error is not null)
        {
            ClearAutoDetectedWorkflow();
            return previousEnabled != IsAutoDetectEnabled
                || !string.Equals(previousName, _autoDetectedWorkflowName, StringComparison.Ordinal);
        }

        if (_autoDetectedWorkflowName is not null
            && !_triggerDetector.IsConfiguredWorkflowAvailable(
                repoRoot,
                load.Config,
                _autoDetectedWorkflowName,
                _settings.OutputFolderRelativePath))
        {
            ClearAutoDetectedWorkflow();
        }

        if (signal is null)
        {
            if (_autoDetectedWorkflowName is null)
            {
                var recent = _triggerDetector.MatchRecent(
                    repoRoot,
                    load.Config,
                    _triggerSignalHistory.Snapshot(),
                    _settings.OutputFolderRelativePath);
                if (recent is not null)
                {
                    _autoDetectedWorkflowName = recent.WorkflowName;
                    _autoDetectedSignalPriority = ContextSignalPriority;
                }
            }
        }
        else
        {
            var explanation = _triggerDetector.ExplainMatch(
                repoRoot,
                load.Config,
                signal,
                _settings.OutputFolderRelativePath);
            if (explanation.Match is not null)
            {
                var priority = GetAutoDetectSignalPriority(signal.Kind);
                if (_autoDetectedWorkflowName is null || priority >= _autoDetectedSignalPriority)
                {
                    _autoDetectedWorkflowName = explanation.Match.WorkflowName;
                    _autoDetectedSignalPriority = priority;
                }
            }
            else if (signal.Kind == Enum_WorkflowScreenshotTriggerKind.PageNavigation)
            {
                ClearAutoDetectedWorkflow();
            }
        }

        return previousEnabled != IsAutoDetectEnabled
            || !string.Equals(previousName, _autoDetectedWorkflowName, StringComparison.Ordinal);
    }

    private void ClearAutoDetectedWorkflow()
    {
        _autoDetectedWorkflowName = null;
        _autoDetectedSignalPriority = 0;
    }

    private static int GetAutoDetectSignalPriority(Enum_WorkflowScreenshotTriggerKind kind) => kind switch
    {
        Enum_WorkflowScreenshotTriggerKind.WindowTitle
            or Enum_WorkflowScreenshotTriggerKind.PageNavigation
            or Enum_WorkflowScreenshotTriggerKind.HostCall => ContextSignalPriority,
        Enum_WorkflowScreenshotTriggerKind.Hotkey => 2,
        _ => 1,
    };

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
