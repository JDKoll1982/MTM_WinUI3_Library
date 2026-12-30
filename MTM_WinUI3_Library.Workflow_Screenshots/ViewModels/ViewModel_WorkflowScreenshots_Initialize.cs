using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

public partial class ViewModel_WorkflowScreenshots_Initialize : ObservableObject, IDisposable
{
    private readonly IService_WorkflowScreenshotService _service;
    private readonly IService_WorkflowScreenshotSettingsStore _settingsStore;
    private readonly Service_WorkflowScreenshotWorkspace _workspace;
    private readonly Service_WorkflowScreenshotTriggerConfigStore _triggerConfigStore = new();
    private readonly Service_WorkflowScreenshotTriggerDetector _triggerDetector;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;
    private bool _isRefreshing;
    private bool _isSyncingAutoDetect;
    private string? _detectedWorkflowName;
    private int _detectedSignalPriority;

    public ViewModel_WorkflowScreenshots_Initialize(
        IService_WorkflowScreenshotService service,
        IService_WorkflowScreenshotSettingsStore settingsStore,
        Service_WorkflowScreenshotWorkspace workspace)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _triggerDetector = new Service_WorkflowScreenshotTriggerDetector(_workspace);
        _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        _service.StateChanged += OnServiceStateChanged;
        _service.WorkflowTriggerSignal += OnWorkflowTriggerSignal;
        if (_service.IsCapturing && !string.IsNullOrWhiteSpace(_service.ActiveWorkflowName))
        {
            WorkflowName = _service.ActiveWorkflowName!;
        }

        Refresh();
    }

    public event EventHandler? SessionStarted;

    [ObservableProperty]
    public partial string WorkflowName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NameErrorMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActivePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WorkspaceSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RepoIssueMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool AutoDetectEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsWorkflowNameReadOnly { get; set; }

    [ObservableProperty]
    public partial string AutoDetectStatusMessage { get; set; } = string.Empty;

    public bool IsCapturing => _service.IsCapturing;

    public Visibility IdleVisibility => IsCapturing ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ActiveVisibility => IsCapturing ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NameErrorVisibility =>
        string.IsNullOrWhiteSpace(NameErrorMessage) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility RepoIssueVisibility =>
        string.IsNullOrWhiteSpace(RepoIssueMessage) ? Visibility.Collapsed : Visibility.Visible;

    public bool CanStart { get; private set; }

    public bool CanStartOver { get; private set; }

    public Visibility StartOverVisibility => CanStartOver ? Visibility.Visible : Visibility.Collapsed;

    public async Task<bool> StartAsync()
    {
        var result = await _service.StartSessionAsync(WorkflowName, startOver: false);
        if (!result.Success)
        {
            NameErrorMessage = result.Error;
            OnPropertyChanged(nameof(NameErrorVisibility));
            return false;
        }

        SessionStarted?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public async Task<bool> StartOverAsync()
    {
        var targetName = GetStartOverTargetName();
        var result = await _service.StartSessionAsync(targetName, startOver: true);
        if (!result.Success)
        {
            NameErrorMessage = result.Error;
            OnPropertyChanged(nameof(NameErrorVisibility));
            return false;
        }

        SessionStarted?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public Task StopAsync() => _service.StopSessionAsync();

    public Task<bool> CaptureNowAsync() => _service.CaptureNowAsync();

    public string GetStartOverTargetName() =>
        IsCapturing && !string.IsNullOrWhiteSpace(_service.ActiveWorkflowName)
            ? _service.ActiveWorkflowName!
            : WorkflowName.Trim();

    public void Refresh()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            var isCapturing = _service.IsCapturing;
            if (isCapturing && !string.IsNullOrWhiteSpace(_service.ActiveWorkflowName))
            {
                WorkflowName = _service.ActiveWorkflowName!;
            }

            var settings = _settingsStore.Load();
            var state = _service.GetWorkspaceState(isCapturing ? _service.ActiveWorkflowName : WorkflowName);
            if (!isCapturing)
            {
                ApplyAutoDetectState(settings, state);
                state = _service.GetWorkspaceState(WorkflowName);
            }

            var outputDirectory = state.RepoRoot is null
                ? string.Empty
                : Path.Combine(
                    state.RepoRoot,
                    Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(settings.OutputFolderRelativePath));

            NameErrorMessage = state.NameValid ? string.Empty : state.NameError;
            RepoIssueMessage = state.RepoRootResolved ? string.Empty : state.RepoRootDetail;
            WorkspaceSummary = state.RepoRootResolved
                ? $"Output folder: {outputDirectory}"
                : string.Empty;

            if (isCapturing)
            {
                ActiveSummary = $"Capturing \"{_service.ActiveWorkflowName}\" — {_service.ActiveStepCount} step(s) saved.";
                ActivePath = string.IsNullOrEmpty(outputDirectory)
                    ? string.Empty
                    : $"Raw screenshots: {Path.Combine(outputDirectory, _service.ActiveWorkflowName ?? string.Empty, "raw")}";
                CanStart = false;
                CanStartOver = state.NameValid && state.RepoRootResolved;
                StatusMessage = string.IsNullOrWhiteSpace(_service.LastError)
                    ? $"Global hotkeys — {_service.HotkeyStatus}"
                    : $"Last capture error: {_service.LastError}";
            }
            else
            {
                ActiveSummary = string.Empty;
                ActivePath = string.Empty;
                CanStart = state.NameValid && state.RepoRootResolved && !state.WorkflowExists;
                CanStartOver = state.NameValid && state.RepoRootResolved && state.WorkflowExists;
                StatusMessage = !state.RepoRootResolved
                    ? state.RepoRootDetail
                    : !state.NameValid
                        ? string.Empty
                        : state.WorkflowExists
                            ? $"A workflow named \"{state.ProposedWorkflowName}\" already exists. Choose another name or use Start Over (deletes the existing folder)."
                            : state.WorkflowDirectory is null
                                ? string.Empty
                                : $"Screenshots will be saved to: {Path.Combine(state.WorkflowDirectory, "raw")}";
            }

            RaiseDerivedProperties();
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    public void Dispose()
    {
        _service.StateChanged -= OnServiceStateChanged;
        _service.WorkflowTriggerSignal -= OnWorkflowTriggerSignal;
    }

    partial void OnWorkflowNameChanged(string value) => Refresh();

    partial void OnAutoDetectEnabledChanged(bool value)
    {
        if (_isRefreshing || _isSyncingAutoDetect)
        {
            return;
        }

        var resolution = _service.ResolveRepoRoot();
        if (!resolution.IsResolved || resolution.RepoRoot is null)
        {
            return;
        }

        var settings = _settingsStore.Load();
        settings.SetAutoDetectForRepo(resolution.RepoRoot, value);
        try
        {
            _settingsStore.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AutoDetectStatusMessage = $"Could not save the auto-detect setting: {ex.Message}";
            return;
        }

        if (!value)
        {
            _detectedWorkflowName = null;
        }

        _service.ApplySettings();
        Refresh();
    }

    private void ApplyAutoDetectState(
        Model_WorkflowScreenshotSettings settings,
        Model_WorkflowScreenshotWorkspaceState state)
    {
        var repoRoot = state.RepoRootResolved ? state.RepoRoot : null;
        var enabled = repoRoot is not null && settings.IsAutoDetectEnabledForRepo(repoRoot);
        if (AutoDetectEnabled != enabled)
        {
            _isSyncingAutoDetect = true;
            try
            {
                AutoDetectEnabled = enabled;
            }
            finally
            {
                _isSyncingAutoDetect = false;
            }
        }

        if (repoRoot is null)
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage = string.Empty;
            return;
        }

        if (!enabled)
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage =
                $"Auto-detect is off for this repo. Turn it on to detect workflows from {_triggerConfigStore.GetConfigPath(repoRoot, settings.OutputFolderRelativePath)}.";
            return;
        }

        var load = _triggerConfigStore.Load(repoRoot, settings.OutputFolderRelativePath);
        if (!load.Exists)
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage =
                $"No {Model_WorkflowScreenshotTriggerConfig.FileName} found at {load.ConfigPath}. Enter a workflow name manually.";
            return;
        }

        if (load.Error is not null)
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage = $"Could not read {load.ConfigPath}: {load.Error}";
            return;
        }

        string? selected = null;
        var fromRecentSignal = false;
        if (_detectedWorkflowName is not null
            && _triggerDetector.IsConfiguredWorkflowAvailable(
                repoRoot,
                load.Config,
                _detectedWorkflowName,
                settings.OutputFolderRelativePath))
        {
            selected = _detectedWorkflowName;
        }

        if (selected is null)
        {
            var recentMatch = _triggerDetector.MatchRecent(
                repoRoot,
                load.Config,
                _service.GetRecentWorkflowTriggerSignals(),
                settings.OutputFolderRelativePath);
            if (recentMatch is not null)
            {
                selected = recentMatch.WorkflowName;
                fromRecentSignal = true;
            }
        }

        selected ??= _triggerDetector.SelectInitialWorkflow(
            repoRoot,
            load.Config,
            settings.OutputFolderRelativePath);
        if (selected is null)
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage =
                $"No remaining workflows in {Model_WorkflowScreenshotTriggerConfig.FileName} (existing workflows are skipped). Enter a new workflow name manually.";
            return;
        }

        var changed = !string.Equals(_detectedWorkflowName, selected, StringComparison.Ordinal);
        if (changed)
        {
            _detectedSignalPriority = 0;
        }

        SelectDetectedWorkflow(selected);
        if (fromRecentSignal)
        {
            _detectedSignalPriority = ContextSignalPriority;
            AutoDetectStatusMessage =
                $"Detected \"{selected}\" from {Model_WorkflowScreenshotTriggerConfig.FileName} (recent activity).";
        }
        else if (changed || string.IsNullOrWhiteSpace(AutoDetectStatusMessage))
        {
            AutoDetectStatusMessage =
                $"Auto-detected \"{selected}\" from {Model_WorkflowScreenshotTriggerConfig.FileName}.";
        }
    }

    private void SelectDetectedWorkflow(string name)
    {
        _detectedWorkflowName = name;
        if (!IsWorkflowNameReadOnly)
        {
            IsWorkflowNameReadOnly = true;
        }

        if (!string.Equals(WorkflowName, name, StringComparison.Ordinal))
        {
            WorkflowName = name;
        }
    }

    private void OnWorkflowTriggerSignal(object? sender, Model_WorkflowScreenshotTriggerSignal signal)
    {
        if (_dispatcher is not null && !_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueue(() => HandleWorkflowTriggerSignal(signal));
            return;
        }

        HandleWorkflowTriggerSignal(signal);
    }

    private void HandleWorkflowTriggerSignal(Model_WorkflowScreenshotTriggerSignal signal)
    {
        if (_service.IsCapturing || !AutoDetectEnabled)
        {
            return;
        }

        var resolution = _service.ResolveRepoRoot();
        if (!resolution.IsResolved || resolution.RepoRoot is null)
        {
            return;
        }

        var settings = _settingsStore.Load();
        if (!settings.IsAutoDetectEnabledForRepo(resolution.RepoRoot))
        {
            return;
        }

        var load = _triggerConfigStore.Load(resolution.RepoRoot, settings.OutputFolderRelativePath);
        if (!load.Exists || load.Error is not null)
        {
            return;
        }

        var match = _triggerDetector.Match(
            resolution.RepoRoot,
            load.Config,
            signal,
            settings.OutputFolderRelativePath);
        if (match is null)
        {
            return;
        }

        if (string.Equals(_detectedWorkflowName, match.WorkflowName, StringComparison.Ordinal)
            && string.Equals(WorkflowName, match.WorkflowName, StringComparison.Ordinal)
            && IsWorkflowNameReadOnly)
        {
            return;
        }

        var priority = GetSignalPriority(signal.Kind);
        if (_detectedWorkflowName is not null && priority < _detectedSignalPriority)
        {
            return;
        }

        SelectDetectedWorkflow(match.WorkflowName);
        _detectedSignalPriority = priority;
        AutoDetectStatusMessage =
            $"Detected \"{match.WorkflowName}\" from {Model_WorkflowScreenshotTriggerConfig.FileName} ({DescribeSignal(signal)}).";
        Refresh();
    }

    private const int ContextSignalPriority = 3;

    private static int GetSignalPriority(Enum_WorkflowScreenshotTriggerKind kind) => kind switch
    {
        Enum_WorkflowScreenshotTriggerKind.WindowTitle
            or Enum_WorkflowScreenshotTriggerKind.PageNavigation
            or Enum_WorkflowScreenshotTriggerKind.HostCall => ContextSignalPriority,
        Enum_WorkflowScreenshotTriggerKind.Hotkey => 2,
        _ => 1,
    };

    private static string DescribeSignal(Model_WorkflowScreenshotTriggerSignal signal) => signal.Kind switch
    {
        Enum_WorkflowScreenshotTriggerKind.WindowTitle => "window title",
        Enum_WorkflowScreenshotTriggerKind.PageNavigation => "page navigation",
        Enum_WorkflowScreenshotTriggerKind.UiChange => "UI change",
        Enum_WorkflowScreenshotTriggerKind.HostCall => "host call",
        Enum_WorkflowScreenshotTriggerKind.Hotkey => "hotkey",
        _ => "trigger signal",
    };

    private void OnServiceStateChanged(object? sender, EventArgs e)
    {
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (dispatcher is not null && !dispatcher.HasThreadAccess)
        {
            dispatcher.TryEnqueue(Refresh);
        }
        else
        {
            Refresh();
        }
    }

    private void RaiseDerivedProperties()
    {
        OnPropertyChanged(nameof(IsCapturing));
        OnPropertyChanged(nameof(IdleVisibility));
        OnPropertyChanged(nameof(ActiveVisibility));
        OnPropertyChanged(nameof(NameErrorVisibility));
        OnPropertyChanged(nameof(RepoIssueVisibility));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanStartOver));
        OnPropertyChanged(nameof(StartOverVisibility));
    }
}
