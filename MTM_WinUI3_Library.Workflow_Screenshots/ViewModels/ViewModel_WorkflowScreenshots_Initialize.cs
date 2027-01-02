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
    private string? _previousRunFolder;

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

    public event EventHandler<string>? ReviewRequested;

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
    public partial string SettlingSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WorkspaceSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RepoIssueMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewTakeName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ExactNameExistsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviousRunText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedModeIndex { get; set; }

    public string NamingHint => "Enter a name for this capture.";

    public Enum_WorkflowScreenshotCaptureMode SelectedCaptureMode =>
        SelectedModeIndex == 1
            ? Enum_WorkflowScreenshotCaptureMode.Video
            : Enum_WorkflowScreenshotCaptureMode.Screenshots;

    public string ModeDescription => SelectedCaptureMode == Enum_WorkflowScreenshotCaptureMode.Video
        ? "Record one silent MP4 of the workflow."
        : "Save individual frames for review and annotation.";

    partial void OnSelectedModeIndexChanged(int value)
    {
        OnPropertyChanged(nameof(SelectedCaptureMode));
        OnPropertyChanged(nameof(ModeDescription));
    }

    public string OutputLabel { get; private set; } = string.Empty;

    public Visibility OutputVisibility => string.IsNullOrWhiteSpace(OutputLabel)
        ? Visibility.Collapsed : Visibility.Visible;

    public Visibility StatusVisibility => string.IsNullOrWhiteSpace(StatusMessage)
        ? Visibility.Collapsed : Visibility.Visible;

    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(StatusVisibility));

    /// <summary>Static settling text shown while a run samples; carries no frame count and no preview.</summary>
    private const string SettlingText = "Sampling the screen until it settles…";

    public Visibility SettlingVisibility =>
        _service.IsSettling && !string.IsNullOrWhiteSpace(SettlingSummary)
            ? Visibility.Visible : Visibility.Collapsed;

    partial void OnSettlingSummaryChanged(string value) => OnPropertyChanged(nameof(SettlingVisibility));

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

    public bool CanUseNewTake =>
        !string.IsNullOrWhiteSpace(NewTakeName)
        && !string.Equals(NewTakeName, WorkflowName, StringComparison.Ordinal);

    public Visibility NewTakeVisibility => !IsCapturing && CanUseNewTake ? Visibility.Visible : Visibility.Collapsed;

    public Visibility StartCaptureVisibility =>
        !IsCapturing && !CanUseNewTake ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ExactNameExistsVisibility =>
        string.IsNullOrWhiteSpace(ExactNameExistsText) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility OpenPreviousRunVisibility =>
        !string.IsNullOrWhiteSpace(_previousRunFolder) ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PendingCompletionVisibility =>
        _service.HasPendingWorkflowCompletion ? Visibility.Visible : Visibility.Collapsed;

    public string PendingCompletionMessage => _service.HasPendingWorkflowCompletion
        ? $"The final step \"{_service.PendingWorkflowCompletionStepName}\" was not captured ({DescribeOutcome(_service.LastStepOutcome)}). Retry it or finish incomplete."
        : string.Empty;

    public async Task<bool> StartAsync()
    {
        var result = await _service.StartSessionAsync(WorkflowName, startOver: false);
        if (!result.Success)
        {
            NameErrorMessage = result.Error;
            OnPropertyChanged(nameof(NameErrorVisibility));
            return false;
        }

        PersistSelectedMode();
        SessionStarted?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>The absolute folder path Start Over would replace for the current target workflow.</summary>
    public string StartOverTargetFolderPath { get; private set; } = string.Empty;

    /// <summary>
    /// Resolves the Start Over target name and folder once, before the confirmation dialog opens.
    /// The returned request stays unconfirmed until the operator presses the destructive button.
    /// </summary>
    public Model_WorkflowScreenshotDestructiveRequest CreateStartOverRequest()
    {
        var targetName = GetStartOverTargetName();
        var state = _service.GetWorkspaceState(targetName);
        StartOverTargetFolderPath = state.WorkflowDirectory ?? string.Empty;
        OnPropertyChanged(nameof(StartOverTargetFolderPath));
        return new Model_WorkflowScreenshotDestructiveRequest(
            Model_WorkflowScreenshotDestructiveRequest.StartOverAction,
            targetName,
            StartOverTargetFolderPath,
            Confirmed: false);
    }

    public async Task<bool> StartOverAsync(Model_WorkflowScreenshotDestructiveRequest confirmation)
    {
        ArgumentNullException.ThrowIfNull(confirmation);
        var result = await _service.StartSessionAsync(confirmation.WorkflowName, startOver: true, confirmation);
        if (!result.Success)
        {
            NameErrorMessage = string.IsNullOrWhiteSpace(result.CleanupNotice)
                ? result.Error
                : $"{result.Error} {result.CleanupNotice}";
            OnPropertyChanged(nameof(NameErrorVisibility));
            return false;
        }

        if (!string.IsNullOrWhiteSpace(result.CleanupNotice))
        {
            StatusMessage = result.CleanupNotice;
        }

        PersistSelectedMode();
        SessionStarted?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public Task StopAsync() => _service.StopSessionAsync();

    public Task RetryFinalStepAsync() => _service.RetryFinalStepAsync();

    public Task FinishIncompleteAsync() => _service.FinishWorkflowIncompleteAsync();

    public Task<bool> CaptureNowAsync() => _service.CaptureNowAsync();

    public void UseNewTake()
    {
        if (string.IsNullOrWhiteSpace(NewTakeName))
        {
            return;
        }

        WorkflowName = NewTakeName;
        Refresh();
    }

    public async Task<bool> StartNewTakeAsync()
    {
        if (!CanUseNewTake)
        {
            return false;
        }

        UseNewTake();
        return await StartAsync();
    }

    public void OpenPreviousRun()
    {
        if (string.IsNullOrWhiteSpace(_previousRunFolder) || !Directory.Exists(_previousRunFolder))
        {
            return;
        }

        if (ReviewRequested is not null)
        {
            ReviewRequested.Invoke(this, _previousRunFolder);
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{_previousRunFolder}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            StatusMessage = $"Could not open the previous run folder: {ex.Message}";
        }
    }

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
            var outputDirectory = state.RepoRoot is null
                ? string.Empty
                : Path.Combine(
                    state.RepoRoot,
                    Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(settings.OutputFolderRelativePath));

            OutputLabel = state.RepoRootResolved
                ? Service_WorkflowScreenshotWorkspace.NormalizeRelativeOutputPath(settings.OutputFolderRelativePath)
                : string.Empty;
            NameErrorMessage = state.NameValid || string.IsNullOrWhiteSpace(WorkflowName) ? string.Empty : state.NameError;
            RepoIssueMessage = state.RepoRootResolved ? string.Empty : state.RepoRootDetail;
            WorkspaceSummary = state.RepoRootResolved ? $"Output folder: {outputDirectory}" : string.Empty;

            if (isCapturing)
            {
                ActiveSummary = $"Capturing \"{_service.ActiveWorkflowName}\" • Saved steps: {_service.ActiveStepCount}";
                SettlingSummary = _service.IsSettling ? SettlingText : string.Empty;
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
                SettlingSummary = string.Empty;
                ActivePath = string.Empty;
                CanStart = state.NameValid && state.RepoRootResolved && !state.WorkflowExists;
                CanStartOver = state.NameValid && state.RepoRootResolved && state.WorkflowExists;
                StatusMessage = state.RepoRootResolved && state.NameValid && state.WorkflowExists
                    ? "This name is in use. Choose a different name or review the previous run."
                    : string.Empty;
                var storedModeIndex = settings.LastCaptureMode == Enum_WorkflowScreenshotCaptureMode.Video ? 1 : 0;
                if (SelectedModeIndex != storedModeIndex)
                {
                    SelectedModeIndex = storedModeIndex;
                }

                UpdateExistingNameState(settings, state);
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

    private void UpdateExistingNameState(
        Model_WorkflowScreenshotSettings settings,
        Model_WorkflowScreenshotWorkspaceState state)
    {
        NewTakeName = string.Empty;
        ExactNameExistsText = string.Empty;
        PreviousRunText = string.Empty;
        _previousRunFolder = null;
        if (state.RepoRoot is null || !state.WorkflowExists || !state.NameValid)
        {
            return;
        }

        var existingName = state.ProposedWorkflowName;
        ExactNameExistsText = existingName;
        var candidate = _workspace.SuggestAvailableWorkflowName(
            state.RepoRoot,
            existingName,
            settings.OutputFolderRelativePath);
        if (!string.IsNullOrWhiteSpace(candidate)
            && !string.Equals(candidate, WorkflowName, StringComparison.Ordinal))
        {
            NewTakeName = candidate;
        }

        var previousFolder = _workspace.GetPaths(
            state.RepoRoot,
            existingName,
            settings.OutputFolderRelativePath).WorkflowDirectory;
        if (!Directory.Exists(previousFolder))
        {
            return;
        }

        _previousRunFolder = previousFolder;
        var rawFolder = Path.Combine(previousFolder, "raw");
        var count = Directory.Exists(rawFolder)
            ? Directory.GetFiles(rawFolder, "*.png", SearchOption.TopDirectoryOnly).Length
            : 0;
        PreviousRunText = $"Previous run • Screenshots saved: {count}";
    }

    private void PersistSelectedMode()
    {
        try
        {
            var settings = _settingsStore.Load();
            settings.LastCaptureMode = SelectedCaptureMode;
            _settingsStore.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Could not save the capture mode: {ex.Message}";
        }
    }

    private static string DescribeOutcome(Enum_WorkflowScreenshotCaptureOutcome? outcome) => outcome switch
    {
        Enum_WorkflowScreenshotCaptureOutcome.Unavailable => "the window is minimized or not visible",
        Enum_WorkflowScreenshotCaptureOutcome.Failed => "the capture failed",
        Enum_WorkflowScreenshotCaptureOutcome.Canceled => "the capture was canceled",
        Enum_WorkflowScreenshotCaptureOutcome.BelowThreshold => "the screen did not change enough",
        Enum_WorkflowScreenshotCaptureOutcome.Superseded => "the session changed",
        Enum_WorkflowScreenshotCaptureOutcome.Inactive => "the session ended",
        _ => "capture not saved",
    };

    private void OnServiceStateChanged(object? sender, EventArgs e)
    {
        Microsoft.UI.Dispatching.DispatcherQueue? dispatcher = null;
        try
        {
            dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // A host without the WinUI runtime (a unit test) has no dispatcher on the thread; refresh inline.
        }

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
        OnPropertyChanged(nameof(OutputLabel));
        OnPropertyChanged(nameof(NamingHint));
        OnPropertyChanged(nameof(SelectedCaptureMode));
        OnPropertyChanged(nameof(ModeDescription));
        OnPropertyChanged(nameof(OutputVisibility));
        OnPropertyChanged(nameof(StatusVisibility));
        OnPropertyChanged(nameof(IsCapturing));
        OnPropertyChanged(nameof(IdleVisibility));
        OnPropertyChanged(nameof(ActiveVisibility));
        OnPropertyChanged(nameof(NameErrorVisibility));
        OnPropertyChanged(nameof(RepoIssueVisibility));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanStartOver));
        OnPropertyChanged(nameof(StartOverVisibility));
        OnPropertyChanged(nameof(CanUseNewTake));
        OnPropertyChanged(nameof(NewTakeVisibility));
        OnPropertyChanged(nameof(StartCaptureVisibility));
        OnPropertyChanged(nameof(ExactNameExistsVisibility));
        OnPropertyChanged(nameof(OpenPreviousRunVisibility));
        OnPropertyChanged(nameof(PendingCompletionVisibility));
        OnPropertyChanged(nameof(PendingCompletionMessage));
    }
}
