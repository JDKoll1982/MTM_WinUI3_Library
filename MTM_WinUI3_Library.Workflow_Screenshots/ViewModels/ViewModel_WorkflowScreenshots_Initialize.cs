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
    private string? _operatorChosenWorkflowName;
    private string? _broaderMatchWorkflowName;
    private string? _previousRunFolder;
    private Model_WorkflowScreenshotMatchExplanation? _matchExplanation;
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
    public partial string WorkspaceSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RepoIssueMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool AutoDetectEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsWorkflowNameReadOnly { get; set; }

    [ObservableProperty]
    public partial string AutoDetectStatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MatchOriginLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MatchOriginValue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MatchPatternText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MatchSkippedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MatchDetailsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewTakeName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ExactNameExistsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BroaderMatchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviousRunText { get; set; } = string.Empty;

    private string? _rulesNotice;

    public string NamingHint => !AutoDetectEnabled
        ? "Enter a name for this capture."
        : _rulesNotice ?? (IsWorkflowNameReadOnly
            ? _matchExplanation?.Match is null
                ? "First available name suggested. Turn off auto-detect to edit it."
                : "Name suggested from recent activity. Turn off auto-detect to edit it."
            : "Enter a name for this capture.");

    public string OutputLabel { get; private set; } = string.Empty;

    public string CaptureDetails => string.Join(Environment.NewLine + Environment.NewLine,
        new[] { WorkspaceSummary, AutoDetectStatusMessage, MatchDetailsText }
            .Where(value => !string.IsNullOrWhiteSpace(value)));

    public Visibility OutputVisibility => string.IsNullOrWhiteSpace(OutputLabel)
        ? Visibility.Collapsed : Visibility.Visible;

    public Visibility DetailsVisibility => string.IsNullOrWhiteSpace(CaptureDetails)
        ? Visibility.Collapsed : Visibility.Visible;

    public Visibility StatusVisibility => string.IsNullOrWhiteSpace(StatusMessage)
        ? Visibility.Collapsed : Visibility.Visible;

    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(StatusVisibility));

    partial void OnAutoDetectStatusMessageChanged(string value)
    {
        OnPropertyChanged(nameof(CaptureDetails));
        OnPropertyChanged(nameof(DetailsVisibility));
    }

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

    public Visibility BroaderMatchVisibility =>
        string.IsNullOrWhiteSpace(BroaderMatchText) ? Visibility.Collapsed : Visibility.Visible;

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

    public Task RetryFinalStepAsync() => _service.RetryFinalStepAsync();

    public Task FinishIncompleteAsync() => _service.FinishWorkflowIncompleteAsync();

    public Task<bool> CaptureNowAsync() => _service.CaptureNowAsync();

    public void UseNewTake()
    {
        if (string.IsNullOrWhiteSpace(NewTakeName))
        {
            return;
        }

        _operatorChosenWorkflowName = NewTakeName;
        _detectedWorkflowName = null;
        _detectedSignalPriority = 0;
        IsWorkflowNameReadOnly = false;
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

    public void UseBroaderMatch()
    {
        if (string.IsNullOrWhiteSpace(_broaderMatchWorkflowName))
        {
            return;
        }

        _operatorChosenWorkflowName = _broaderMatchWorkflowName;
        _detectedWorkflowName = null;
        _detectedSignalPriority = 0;
        IsWorkflowNameReadOnly = false;
        WorkflowName = _broaderMatchWorkflowName;
        Refresh();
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
            if (!isCapturing)
            {
                _rulesNotice = null;
                ApplyAutoDetectState(settings, state);
                state = _service.GetWorkspaceState(WorkflowName);
            }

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
            WorkspaceSummary = state.RepoRootResolved
                ? $"Output folder: {outputDirectory}"
                : string.Empty;

            if (isCapturing)
            {
                ActiveSummary = $"Capturing \"{_service.ActiveWorkflowName}\" • Saved steps: {_service.ActiveStepCount}";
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
                StatusMessage = state.RepoRootResolved && state.NameValid && state.WorkflowExists
                    ? "This name is in use. Choose a different name or review the previous run."
                    : string.Empty;
                UpdateMatchSummary(settings, state);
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
            StatusMessage = "Could not save auto-detect settings. Check Capture details.";
            AutoDetectStatusMessage = $"Could not save the auto-detect setting: {ex.Message}";
            return;
        }

        _detectedWorkflowName = null;
        _operatorChosenWorkflowName = null;
        _detectedSignalPriority = 0;
        _matchExplanation = null;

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
            _matchExplanation = null;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage = string.Empty;
            return;
        }

        if (!enabled)
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            _matchExplanation = null;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage =
                $"Auto-detect is off for this repo. Turn it on to detect workflows from {_triggerConfigStore.GetConfigPath(repoRoot, settings.OutputFolderRelativePath)}.";
            return;
        }

        if (!string.IsNullOrWhiteSpace(_operatorChosenWorkflowName)
            && string.Equals(WorkflowName, _operatorChosenWorkflowName, StringComparison.Ordinal))
        {
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage = $"Keeping \"{WorkflowName}\" for this take.";
            return;
        }

        var load = _triggerConfigStore.Load(repoRoot, settings.OutputFolderRelativePath);
        if (!load.Exists)
        {
            _rulesNotice = "Rules file unavailable. Enter a workflow name manually.";
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            _matchExplanation = null;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage =
                $"No {Model_WorkflowScreenshotTriggerConfig.FileName} found at {load.ConfigPath}. Enter a workflow name manually.";
            return;
        }

        if (load.Error is not null)
        {
            _rulesNotice = "Could not read the rules. Enter a workflow name manually.";
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            _matchExplanation = null;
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
            var explanation = _triggerDetector.MatchRecentWithExplanation(
                repoRoot,
                load.Config,
                _service.GetRecentWorkflowTriggerSignals(),
                settings.OutputFolderRelativePath);
            _matchExplanation = explanation;
            if (explanation.Match is not null)
            {
                selected = explanation.Match.WorkflowName;
                fromRecentSignal = true;
            }
        }

        var fallbackSelected = false;
        if (selected is null)
        {
            selected = _triggerDetector.SelectInitialWorkflow(
                repoRoot,
                load.Config,
                settings.OutputFolderRelativePath);
            fallbackSelected = selected is not null;
        }

        if (selected is null)
        {
            _rulesNotice = "No unused workflow names remain. Enter a new name.";
            _detectedWorkflowName = null;
            _detectedSignalPriority = 0;
            IsWorkflowNameReadOnly = false;
            AutoDetectStatusMessage =
                $"No remaining workflows in {Model_WorkflowScreenshotTriggerConfig.FileName} (existing workflows are skipped). Enter a new workflow name manually.";
            return;
        }

        if (fallbackSelected)
        {
            var reason = string.IsNullOrWhiteSpace(_matchExplanation?.FallbackReason)
                ? $"No trigger matched; proposing first available workflow \"{selected}\"."
                : $"{_matchExplanation!.FallbackReason} Proposing first available workflow \"{selected}\".";
            _matchExplanation = new Model_WorkflowScreenshotMatchExplanation(
                null,
                null,
                _matchExplanation?.Origin ?? "Fallback",
                _matchExplanation?.SignalValue,
                null,
                _matchExplanation?.Skipped ?? [],
                reason);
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
        _operatorChosenWorkflowName = null;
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

        var explanation = _triggerDetector.ExplainMatch(
            resolution.RepoRoot,
            load.Config,
            signal,
            settings.OutputFolderRelativePath);
        var match = explanation.Match;
        if (match is null)
        {
            _matchExplanation = explanation;
            if (signal.Kind == Enum_WorkflowScreenshotTriggerKind.PageNavigation)
            {
                _detectedWorkflowName = null;
                _detectedSignalPriority = 0;
                Refresh();
            }

            return;
        }

        _matchExplanation = explanation;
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

    private void UpdateMatchSummary(
        Model_WorkflowScreenshotSettings settings,
        Model_WorkflowScreenshotWorkspaceState state)
    {
        var explanation = _matchExplanation;
        MatchOriginLabel = DescribeOriginLabel(explanation?.Origin);
        MatchOriginValue = !string.IsNullOrWhiteSpace(explanation?.SignalValue)
            ? explanation!.SignalValue!
            : AutoDetectEnabled && !string.IsNullOrWhiteSpace(WorkflowName)
                ? WorkflowName
                : string.Empty;

        MatchPatternText = explanation switch
        {
            null => string.Empty,
            { Match: null } => "No available workflow match",
            { IsWildcard: true, Pattern: { } pattern } => $"Wildcard pattern: {pattern}",
            { Pattern: { } pattern } => $"Exact match: {pattern}",
            _ => string.Empty,
        };

        var skipped = explanation?.Skipped ?? [];
        MatchSkippedText = skipped.Count == 0
            ? string.Empty
            : "Skipped occupied names: " + string.Join(
                ", ",
                skipped.Select(item => item.WorkflowName).Distinct(StringComparer.OrdinalIgnoreCase));

        var details = new List<string>();
        if (explanation is not null)
        {
            if (!string.IsNullOrWhiteSpace(explanation.SignalValue))
            {
                details.Add($"Signal: {DescribeSignal(explanation.Origin, explanation.SignalValue!)}");
            }

            if (!string.IsNullOrWhiteSpace(explanation.Pattern))
            {
                details.Add(
                    $"Pattern: {explanation.Pattern} ({(explanation.IsWildcard ? "wildcard" : "exact")})");
            }

            if (skipped.Count > 0)
            {
                details.Add(
                    "Existing workflow folders skipped: "
                    + string.Join(", ", skipped.Select(item => item.WorkflowName).Distinct(StringComparer.OrdinalIgnoreCase)));
            }

            if (!string.IsNullOrWhiteSpace(explanation.FallbackReason))
            {
                details.Add("Fallback: " + explanation.FallbackReason);
            }
        }

        if (!AutoDetectEnabled && !string.IsNullOrWhiteSpace(WorkflowName))
        {
            details.Add("Manual naming is active.");
        }

        MatchDetailsText = string.Join("\n", details);

        var repoRoot = state.RepoRootResolved ? state.RepoRoot : null;
        NewTakeName = string.Empty;
        ExactNameExistsText = string.Empty;
        BroaderMatchText = string.Empty;
        _broaderMatchWorkflowName = null;
        _previousRunFolder = null;
        PreviousRunText = string.Empty;
        if (repoRoot is null)
        {
            return;
        }

        var occupiedExact = skipped
            .FirstOrDefault(item => !IsWildcardTrigger(item.Trigger));
        var occupied = occupiedExact ?? skipped.FirstOrDefault();
        if (occupied is not null)
        {
            ExactNameExistsText = occupied.WorkflowName;
        }

        if (explanation?.Match is not null && explanation.IsWildcard)
        {
            _broaderMatchWorkflowName = explanation.Match.WorkflowName;
            BroaderMatchText = $"Wildcard alternative: {explanation.Match.WorkflowName}";
        }

        string? existingName = null;
        if (state.WorkflowExists && state.NameValid)
        {
            existingName = state.ProposedWorkflowName;
        }
        else if (occupied is not null)
        {
            existingName = occupied.WorkflowName;
        }

        if (string.IsNullOrWhiteSpace(existingName))
        {
            return;
        }

        var candidate = _workspace.SuggestAvailableWorkflowName(
            repoRoot,
            existingName,
            settings.OutputFolderRelativePath);
        if (!string.IsNullOrWhiteSpace(candidate)
            && !string.Equals(candidate, WorkflowName, StringComparison.Ordinal))
        {
            NewTakeName = candidate;
        }

        var previousFolder = _workspace.GetPaths(
            repoRoot,
            existingName!,
            settings.OutputFolderRelativePath).WorkflowDirectory;
        if (Directory.Exists(previousFolder))
        {
            _previousRunFolder = previousFolder;
            var rawFolder = Path.Combine(previousFolder, "raw");
            var count = Directory.Exists(rawFolder)
                ? Directory.GetFiles(rawFolder, "*.png", SearchOption.TopDirectoryOnly).Length
                : 0;
            PreviousRunText = $"Previous run • Screenshots saved: {count}";
        }
    }

    private static string DescribeOriginLabel(string? origin) => origin switch
    {
        nameof(Enum_WorkflowScreenshotTriggerKind.HostCall) => "Host reported",
        nameof(Enum_WorkflowScreenshotTriggerKind.PageNavigation) => "Page navigation",
        nameof(Enum_WorkflowScreenshotTriggerKind.WindowTitle) => "Window title",
        nameof(Enum_WorkflowScreenshotTriggerKind.Hotkey) => "Hotkey",
        nameof(Enum_WorkflowScreenshotTriggerKind.UiChange) => "UI activity",
        "RecentActivity" => "Recent activity",
        "Fallback" => "Fallback",
        _ => "Detected",
    };

    private static string DescribeSignal(string origin, string value) => origin switch
    {
        nameof(Enum_WorkflowScreenshotTriggerKind.HostCall) => $"host call \"{value}\"",
        nameof(Enum_WorkflowScreenshotTriggerKind.PageNavigation) => $"page navigation \"{value}\"",
        nameof(Enum_WorkflowScreenshotTriggerKind.WindowTitle) => $"window title \"{value}\"",
        nameof(Enum_WorkflowScreenshotTriggerKind.Hotkey) => "hotkey",
        nameof(Enum_WorkflowScreenshotTriggerKind.UiChange) => "UI activity",
        _ => $"\"{value}\"",
    };

    private static bool IsWildcardTrigger(Model_WorkflowScreenshotTrigger trigger) =>
        trigger.Kind is Enum_WorkflowScreenshotTriggerKind.UiChange or Enum_WorkflowScreenshotTriggerKind.Hotkey
        || string.IsNullOrWhiteSpace(trigger.Value)
        || trigger.Value.IndexOfAny(['*', '?']) >= 0;

    private const int ContextSignalPriority = 3;

    private static int GetSignalPriority(Enum_WorkflowScreenshotTriggerKind kind) => kind switch
    {
        Enum_WorkflowScreenshotTriggerKind.WindowTitle
            or Enum_WorkflowScreenshotTriggerKind.PageNavigation
            or Enum_WorkflowScreenshotTriggerKind.HostCall => ContextSignalPriority,
        Enum_WorkflowScreenshotTriggerKind.Hotkey => 2,
        _ => 1,
    };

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
        OnPropertyChanged(nameof(OutputLabel));
        OnPropertyChanged(nameof(NamingHint));
        OnPropertyChanged(nameof(CaptureDetails));
        OnPropertyChanged(nameof(OutputVisibility));
        OnPropertyChanged(nameof(DetailsVisibility));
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
        OnPropertyChanged(nameof(BroaderMatchVisibility));
        OnPropertyChanged(nameof(ExactNameExistsVisibility));
        OnPropertyChanged(nameof(OpenPreviousRunVisibility));
        OnPropertyChanged(nameof(PendingCompletionVisibility));
        OnPropertyChanged(nameof(PendingCompletionMessage));
    }
}
