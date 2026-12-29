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
    private bool _isRefreshing;

    public ViewModel_WorkflowScreenshots_Initialize(
        IService_WorkflowScreenshotService service,
        IService_WorkflowScreenshotSettingsStore settingsStore,
        Service_WorkflowScreenshotWorkspace workspace)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));

        _service.StateChanged += OnServiceStateChanged;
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

            var state = _service.GetWorkspaceState(isCapturing ? _service.ActiveWorkflowName : WorkflowName);
            var settings = _settingsStore.Load();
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
    }

    partial void OnWorkflowNameChanged(string value) => Refresh();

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
