using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Helpers;
using MTM_WinUI3_Library.Workflow_Screenshots.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

/// <summary>
/// State for the library-owned workflow management window: the filtered workflow list, the
/// selected workflow and its detail, the inline notes and step drafts, the three dialog drafts,
/// the busy and paused states, and the refusal InfoBars. Every dispatch goes through the shared
/// <see cref="Service_WorkflowScreenshotManagementCommands"/> layer, and the view model holds no
/// WinUI runtime call so it can be constructed without a UI thread.
/// </summary>
public partial class ViewModel_WorkflowScreenshots_Manage : ObservableObject, IDisposable
{
    private static readonly IReadOnlyList<Model_WorkflowScreenshotManagementFile> EmptyFiles =
        Array.Empty<Model_WorkflowScreenshotManagementFile>();

    private readonly Service_WorkflowScreenshotManagementCommands _commands;
    private readonly IService_WorkflowScreenshotService _service;
    private Action<Action> _dispatch = static action => action();
    private IReadOnlyList<Model_WorkflowScreenshotManagementRow> _allRows =
        Array.Empty<Model_WorkflowScreenshotManagementRow>();
    private Model_WorkflowScreenshotWorkflowListResult _listResult = new();
    private IReadOnlyList<Model_WorkflowScreenshotManagementAction> _actions =
        Array.Empty<Model_WorkflowScreenshotManagementAction>();
    private string _savedNotes = string.Empty;
    private string? _detailWorkflowName;
    private bool _isRebuilding;
    private bool _suppressSelectionSideEffects;
    private bool _disposed;

    public ViewModel_WorkflowScreenshots_Manage(
        Service_WorkflowScreenshotManagementCommands commands,
        IService_WorkflowScreenshotService service)
    {
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _service.StateChanged += OnServiceStateChanged;
        IsPaused = _service.IsCapturing;
        RefreshActions();
    }

    public ObservableCollection<Model_WorkflowScreenshotManagementRow> Rows { get; } = new();

    public ObservableCollection<Model_WorkflowScreenshotManagementStepRow> Steps { get; } = new();

    public IReadOnlyList<Model_WorkflowScreenshotManagementAction> Actions => _actions;

    public bool CanResumeCapture => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture);

    public bool CanOpenReview => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview);

    public bool CanRename => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.Rename);

    public bool CanEditSteps => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps);

    public bool CanEditDetails => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails);

    public bool CanDelete => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.Delete);

    public bool CanOpenFolder => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder);

    public bool CanManageWorkflows => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows);

    public bool CanDeleteStep =>
        IsStepEditorOpen && SelectedStep is not null && !IsSessionLocked && !IsBusy;

    public IReadOnlyList<string> DetailsCompletionOptions { get; } = new List<string>
    {
        "In progress",
        "Completed",
        "Incomplete",
    };

    public string PausedMessage => Service_WorkflowScreenshotManagementCommands.SessionActiveMessage;

    public string StepsMessage => Helper_WorkflowScreenshotManagementView.EmptyStepListMessage;

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementRow? SelectedWorkflow { get; set; }

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementDetail? SelectedDetail { get; set; }

    [ObservableProperty]
    public partial string DraftNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementStepRow? SelectedStep { get; set; }

    [ObservableProperty]
    public partial string DraftStepName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsPaused { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsStepEditorOpen { get; set; }

    [ObservableProperty]
    public partial bool IsEditingNotes { get; set; }

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementRefusal? Error { get; set; }

    [ObservableProperty]
    public partial string StatusAnnouncement { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RenameDraft { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementRefusal? RenameError { get; set; }

    [ObservableProperty]
    public partial string DetailsDisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int DetailsCompletionIndex { get; set; }

    [ObservableProperty]
    public partial string DetailsCaptureModeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementRefusal? DetailsError { get; set; }

    [ObservableProperty]
    public partial string DetailsNameError { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsNotesError { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DeleteWorkflowName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DeleteFolderPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementRefusal? DeleteError { get; set; }

    [ObservableProperty]
    public partial Model_WorkflowScreenshotManagementRefusal? StepDeleteError { get; set; }

    public bool IsSessionLocked => IsPaused || _service.IsCapturing;

    public bool HasUnsavedNotes => !string.Equals(DraftNotes, _savedNotes, StringComparison.Ordinal);

    public string SelectedName => SelectedWorkflow?.Name ?? string.Empty;

    public string SelectedSubtitleText => SelectedWorkflow is null
        ? string.Empty
        : $"{SelectedWorkflow.CaptureModeText} / {SelectedWorkflow.CompletionText}";

    public string SelectedBreadcrumbText => SelectedSubtitleText.ToUpperInvariant();

    public string DetailNotesText => SelectedDetail?.NotesText ?? string.Empty;

    public string DetailFolderPath => SelectedDetail?.FolderPath ?? string.Empty;

    public string DetailFolderPathDisplay => ElidePathMiddle(DetailFolderPath, 78);

    public Visibility NotesDisplayVisibility => IsEditingNotes ? Visibility.Collapsed : Visibility.Visible;

    public Visibility NotesEditorVisibility => IsEditingNotes ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ListPanelVisibility => IsStepEditorOpen ? Visibility.Collapsed : Visibility.Visible;

    public Visibility WorkflowDetailCardVisibility => IsStepEditorOpen ? Visibility.Collapsed : Visibility.Visible;

    public Visibility WorkflowFooterVisibility => IsStepEditorOpen ? Visibility.Collapsed : Visibility.Visible;

    public string StepEditorTitle => IsStepEditorOpen ? $"Edit steps — {SelectedName}" : string.Empty;

    public string StepEditorSubtitle => "Update the name, order or capture details for this workflow.";

    public string StepEditorSummaryText => SelectedWorkflow is null
        ? string.Empty
        : $"{SelectedWorkflow.CaptureModeText} · {SelectedWorkflow.CountText} "
            + $"{(SelectedWorkflow.IsVideo ? "recording" : "steps")}";

    public string StepPositionText => SelectedStep is null
        ? string.Empty
        : $"Step {SelectedStep.ShortNumberText} of {Steps.Count} · {SelectedStep.StepName}";

    public IReadOnlyList<Model_WorkflowScreenshotManagementFile> DetailFiles => SelectedDetail?.Files ?? EmptyFiles;

    public string DetailDiagnosticsText => SelectedDetail is null || SelectedDetail.Diagnostics.Count == 0
        ? string.Empty
        : string.Join(Environment.NewLine, SelectedDetail.Diagnostics);

    public Visibility DetailVisibility => SelectedDetail is null ? Visibility.Collapsed : Visibility.Visible;

    public Visibility NoSelectionVisibility => SelectedDetail is null ? Visibility.Visible : Visibility.Collapsed;

    public Visibility DiagnosticsVisibility =>
        string.IsNullOrEmpty(DetailDiagnosticsText) ? Visibility.Collapsed : Visibility.Visible;

    public string ListMessage =>
        Helper_WorkflowScreenshotManagementView.GetListMessage(_allRows, Rows, _listResult.Diagnostics);

    public Visibility ListMessageVisibility =>
        string.IsNullOrEmpty(ListMessage) ? Visibility.Collapsed : Visibility.Visible;

    public string ListSummary => _allRows.Count switch
    {
        0 => string.Empty,
        1 => "1 workflow · Sorted by name",
        _ => $"{_allRows.Count.ToString(CultureInfo.InvariantCulture)} workflows · Sorted by name",
    };

    public Visibility StepEditorVisibility => IsStepEditorOpen ? Visibility.Visible : Visibility.Collapsed;

    public Visibility StepsMessageVisibility =>
        IsStepEditorOpen && Steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public bool IsErrorOpen
    {
        get => Error?.IsOpen == true;
        set
        {
            if (!value && Error is not null)
            {
                Error = null;
            }
        }
    }

    public string ErrorTitle => Error?.Title ?? Helper_WorkflowScreenshotManagementView.ErrorTitle;

    public string ErrorText => Error?.Text ?? string.Empty;

    public string ErrorDetailText
    {
        get
        {
            if (Error is null)
            {
                return string.Empty;
            }

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Error.CleanupNotice))
            {
                parts.Add(Error.CleanupNotice);
            }

            if (!string.IsNullOrWhiteSpace(Error.LeftoverPath))
            {
                parts.Add($"Leftover data: {Error.LeftoverPath}");
            }

            return string.Join(" ", parts);
        }
    }

    public Visibility ErrorDetailVisibility =>
        string.IsNullOrEmpty(ErrorDetailText) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ErrorVisibility => Error is null ? Visibility.Collapsed : Visibility.Visible;

    public Model_WorkflowScreenshotManagementRenameValidation RenameValidation =>
        Helper_WorkflowScreenshotManagementView.ValidateRename(SelectedWorkflow?.Name ?? string.Empty, RenameDraft);

    public Enum_WorkflowScreenshotWorkflowCompletion DetailsCompletion => DetailsCompletionIndex switch
    {
        1 => Enum_WorkflowScreenshotWorkflowCompletion.Completed,
        2 => Enum_WorkflowScreenshotWorkflowCompletion.Incomplete,
        _ => Enum_WorkflowScreenshotWorkflowCompletion.InProgress,
    };

    /// <summary>Hooks the window's marshaller; the default runs every callback inline.</summary>
    public void AttachDispatcher(Action<Action> dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        _dispatch = dispatcher;
    }

    /// <summary>Rebuilds the visible rows from a fresh service list and keeps the selection by exact name.</summary>
    public Task<bool> ReloadAsync() => ReloadCoreAsync(selectName: null, deletedName: null);

    /// <summary>
    /// Decides whether a window activation rebuilds the list. Loss of activation, a running
    /// operation and an edit in progress never reload so reactivating the window keeps the
    /// step editor, notes editor and unsaved notes draft intact.
    /// </summary>
    public bool ShouldReloadOnActivation(bool isActive) =>
        isActive && !IsBusy && !IsStepEditorOpen && !IsEditingNotes && !HasUnsavedNotes;

    /// <summary>Dismisses the window error InfoBar without touching any draft.</summary>
    public void DismissError() => Error = null;

    /// <summary>Closes open dialogs, unsubscribes from service state changes and makes posted callbacks no-ops.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _service.StateChanged -= OnServiceStateChanged;
    }

    /// <summary>Snapshots the selected workflow name for the Rename dialog.</summary>
    public void PrepareRename()
    {
        RenameDraft = SelectedWorkflow?.Name ?? string.Empty;
        RenameError = null;
    }

    /// <summary>Discards the Rename dialog draft and its refusal without acting.</summary>
    public void CancelRename()
    {
        RenameDraft = string.Empty;
        RenameError = null;
    }

    /// <summary>
    /// Commits the rename draft through the shared command layer once; a refusal keeps the dialog
    /// open with its InfoBar and the typed text.
    /// </summary>
    public async Task<bool> CommitRenameAsync(string newName)
    {
        var currentName = SelectedWorkflow?.Name;
        if (currentName is null)
        {
            return false;
        }

        if (TryGuardLocked(out var guard))
        {
            var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(guard);
            RenameError = projected;
            Error = null;
            return false;
        }

        IsBusy = true;
        try
        {
            var result = await _commands.RenameAsync(currentName, newName);
            if (!result.Success)
            {
                var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(result);
                RenameError = projected;
                Error = null;
                return false;
            }

            RenameError = null;
            Error = null;
            var targetName = string.IsNullOrWhiteSpace(result.WorkflowName)
                ? newName.Trim()
                : result.WorkflowName!;
            await ReloadCoreAsync(targetName, deletedName: null);
            RenameDraft = string.Empty;
            StatusAnnouncement = $"Renamed workflow to {SelectedWorkflow?.Name ?? targetName}.";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Snapshots the selected workflow for the Edit details dialog.</summary>
    public void PrepareDetails()
    {
        var summary = SelectedWorkflow is null ? null : FindSummary(SelectedWorkflow.Name);
        DetailsDisplayName = SelectedWorkflow?.Name ?? string.Empty;
        DetailsNotes = summary?.Notes ?? string.Empty;
        DetailsCompletionIndex = CompletionToIndex(
            summary?.Completion ?? Enum_WorkflowScreenshotWorkflowCompletion.InProgress);
        DetailsCaptureModeText = SelectedWorkflow?.CaptureModeText ?? string.Empty;
        DetailsError = null;
        DetailsNameError = string.Empty;
        DetailsNotesError = string.Empty;
    }

    /// <summary>Discards the Edit details dialog refusal and field marks without acting.</summary>
    public void CancelDetails()
    {
        DetailsError = null;
        DetailsNameError = string.Empty;
        DetailsNotesError = string.Empty;
    }

    /// <summary>
    /// Commits the Edit details draft as one call through the shared command layer and exposes a
    /// failed field inline when the service refuses.
    /// </summary>
    public async Task<bool> CommitDetailsAsync()
    {
        var currentName = SelectedWorkflow?.Name;
        if (currentName is null)
        {
            return false;
        }

        var displayName = DetailsDisplayName;
        var notes = DetailsNotes ?? string.Empty;
        var completion = DetailsCompletion;
        if (TryGuardLocked(out var guard))
        {
            var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(guard);
            DetailsError = projected;
            Error = null;
            DetailsNameError = string.Empty;
            DetailsNotesError = string.Empty;
            return false;
        }

        IsBusy = true;
        try
        {
            var result = await _commands.EditDetailsAsync(currentName, displayName, notes, completion);
            if (!result.Success)
            {
                var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(result);
                DetailsError = projected;
                Error = null;
                DetailsNameError = IsNameRefusal(result.ErrorCode) ? result.ErrorMessage : string.Empty;
                DetailsNotesError = string.Equals(result.ErrorCode, "SaveFailed", StringComparison.Ordinal)
                    ? result.ErrorMessage
                    : string.Empty;
                return false;
            }

            DetailsError = null;
            DetailsNameError = string.Empty;
            DetailsNotesError = string.Empty;
            Error = null;
            var targetName = string.IsNullOrWhiteSpace(result.WorkflowName)
                ? (string.IsNullOrWhiteSpace(displayName) ? currentName : displayName.Trim())
                : result.WorkflowName!;
            await ReloadCoreAsync(targetName, deletedName: null);
            StatusAnnouncement = "Workflow details saved.";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Snapshots the exact workflow name and folder path for the Delete confirmation.</summary>
    public void PrepareDelete()
    {
        DeleteWorkflowName = SelectedWorkflow?.Name ?? string.Empty;
        DeleteFolderPath = SelectedWorkflow?.DirectoryPath ?? string.Empty;
        DeleteError = null;
    }

    /// <summary>Discards the Delete confirmation without sending anything.</summary>
    public void CancelDelete()
    {
        DeleteWorkflowName = string.Empty;
        DeleteFolderPath = string.Empty;
        DeleteError = null;
    }

    /// <summary>
    /// Sends the confirmed delete with the exact workflow name and folder path the operator saw;
    /// a refusal keeps the row and the selection.
    /// </summary>
    public async Task<bool> ConfirmDeleteAsync()
    {
        var workflowName = DeleteWorkflowName;
        var folderPath = DeleteFolderPath;
        if (workflowName.Length == 0)
        {
            return false;
        }

        if (TryGuardLocked(out var guard))
        {
            var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(guard);
            DeleteError = projected;
            Error = null;
            return false;
        }

        IsBusy = true;
        try
        {
            var request = Helper_WorkflowScreenshotManagementView.CreateDeleteConfirmation(
                workflowName,
                folderPath,
                confirmed: true);
            var result = await _commands.DeleteAsync(workflowName, request);
            if (!result.Success)
            {
                var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(result);
                DeleteError = projected;
                Error = null;
                return false;
            }

            DeleteError = null;
            Error = null;
            await ReloadCoreAsync(selectName: null, deletedName: workflowName);
            StatusAnnouncement = $"Deleted workflow {workflowName}.";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Prepares the step editor delete confirmation for the selected step.</summary>
    public void PrepareDeleteStep() => StepDeleteError = null;

    /// <summary>Discards the step editor delete confirmation without sending anything.</summary>
    public void CancelDeleteStep() => StepDeleteError = null;

    /// <summary>
    /// Sends the confirmed step delete request through the shared command layer, after the step
    /// editor asked for confirmation, and keeps the selection when the service refuses.
    /// </summary>
    public async Task<bool> ConfirmDeleteStepAsync()
    {
        var row = SelectedWorkflow;
        var step = SelectedStep;
        if (row is null || step is null)
        {
            return false;
        }

        if (TryGuardLocked(out var guard))
        {
            var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(guard);
            StepDeleteError = projected;
            Error = null;
            return false;
        }

        IsBusy = true;
        try
        {
            var request = new Model_WorkflowScreenshotStepEditRequest(
                step.StepIndex,
                Model_WorkflowScreenshotStepEditRequest.DeleteOperation,
                NewStepName: null,
                Confirmed: true);
            var result = await _commands.EditStepsAsync(row.Name, request);
            if (!result.Success)
            {
                var projected = Helper_WorkflowScreenshotManagementView.ProjectRefusal(result);
                StepDeleteError = projected;
                Error = null;
                return false;
            }

            StepDeleteError = null;
            Error = null;
            await ReloadAfterStepOperationAsync(row.Name, Math.Max(0, step.StepIndex - 1));
            StatusAnnouncement = "Step deleted.";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteResumeCapture))]
    private async Task ResumeCaptureAsync()
    {
        var name = SelectedWorkflow?.Name;
        if (name is null)
        {
            return;
        }

        await ExecuteManagementAsync(
            () => _commands.ResumeCaptureAsync(name),
            reload: true,
            refreshName: name,
            announcement: "Resume capture requested.");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteOpenReview))]
    private async Task OpenReviewAsync()
    {
        var name = SelectedWorkflow?.Name;
        if (name is null)
        {
            return;
        }

        await ExecuteManagementAsync(
            () => _commands.OpenReviewAsync(name),
            reload: true,
            refreshName: name,
            announcement: "Review opened.");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteOpenFolder))]
    private async Task OpenFolderAsync()
    {
        var name = SelectedWorkflow?.Name;
        if (name is null)
        {
            return;
        }

        await ExecuteManagementAsync(
            () => _commands.OpenFolderAsync(name),
            reload: true,
            refreshName: name,
            announcement: "Folder opened.");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteManageWorkflows))]
    private async Task ManageWorkflowsAsync()
    {
        await ExecuteManagementAsync(
            () => _commands.ManageWorkflowsAsync(),
            reload: true,
            refreshName: SelectedWorkflow?.Name,
            announcement: "Workflow list reloaded.");
    }

    [RelayCommand(CanExecute = nameof(CanExecuteSaveNotes))]
    private async Task SaveNotesAsync()
    {
        var name = SelectedWorkflow?.Name;
        if (name is null)
        {
            return;
        }

        if (TryGuardLocked(out var guard))
        {
            SetError(guard);
            return;
        }

        var notes = DraftNotes ?? string.Empty;
        IsBusy = true;
        try
        {
            var result = await _commands.EditDetailsAsync(name, null, notes, null);
            if (!result.Success)
            {
                SetError(result);
                return;
            }

            Error = null;
            await ReloadCoreAsync(result.WorkflowName ?? name, deletedName: null);
            IsEditingNotes = false;
            StatusAnnouncement = "Notes saved.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Opens the bordered notes editor without changing the saved notes.</summary>
    [RelayCommand(CanExecute = nameof(CanExecuteSaveNotes))]
    private void BeginEditNotes()
    {
        if (!HasUnsavedNotes)
        {
            DraftNotes = _savedNotes;
        }

        IsEditingNotes = true;
    }

    [RelayCommand(CanExecute = nameof(CanExecuteCancelNotes))]
    private void CancelNotes()
    {
        DraftNotes = _savedNotes;
        IsEditingNotes = false;
        OnPropertyChanged(nameof(HasUnsavedNotes));
    }

    [RelayCommand(CanExecute = nameof(CanExecuteOpenStepEditor))]
    private async Task OpenStepEditorAsync()
    {
        var row = SelectedWorkflow;
        if (row is null || row.IsVideo)
        {
            return;
        }

        if (TryGuardLocked(out var guard))
        {
            SetError(guard);
            return;
        }

        IsBusy = true;
        try
        {
            var listed = await _commands.ListStepsAsync(row.Name);
            if (!listed.Success)
            {
                SetError(Model_WorkflowScreenshotManagementResult.Fail(listed.ErrorCode, listed.ErrorMessage));
                return;
            }

            Error = null;
            PopulateSteps(listed.Steps);
            IsStepEditorOpen = true;
            SelectedStep = Steps.FirstOrDefault();
            DraftStepName = SelectedStep?.StepName ?? string.Empty;
            StatusAnnouncement = $"Editing steps for {row.Name}.";
            NotifyCommands();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteCloseStepEditor))]
    private void CloseStepEditor()
    {
        ClearSteps();
        StatusAnnouncement = "Step editor closed.";
    }

    [RelayCommand(CanExecute = nameof(CanExecuteSaveStepName))]
    private async Task SaveStepNameAsync()
    {
        var row = SelectedWorkflow;
        var step = SelectedStep;
        if (row is null || step is null)
        {
            return;
        }

        if (TryGuardLocked(out var guard))
        {
            SetError(guard);
            return;
        }

        var request = new Model_WorkflowScreenshotStepEditRequest(
            step.StepIndex,
            Model_WorkflowScreenshotStepEditRequest.RenameOperation,
            DraftStepName,
            Confirmed: false);
        IsBusy = true;
        try
        {
            var result = await _commands.EditStepsAsync(row.Name, request);
            if (!result.Success)
            {
                SetError(result);
                return;
            }

            Error = null;
            await ReloadAfterStepOperationAsync(row.Name, step.StepIndex);
            StatusAnnouncement = "Step name saved.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteMoveStepUp))]
    private async Task MoveStepUpAsync()
    {
        var row = SelectedWorkflow;
        var step = SelectedStep;
        if (row is null || step is null || !step.CanMoveUp)
        {
            return;
        }

        if (TryGuardLocked(out var guard))
        {
            SetError(guard);
            return;
        }

        var request = new Model_WorkflowScreenshotStepEditRequest(
            step.StepIndex,
            Model_WorkflowScreenshotStepEditRequest.MoveUpOperation,
            NewStepName: null,
            Confirmed: false);
        IsBusy = true;
        try
        {
            var result = await _commands.EditStepsAsync(row.Name, request);
            if (!result.Success)
            {
                SetError(result);
                return;
            }

            Error = null;
            await ReloadAfterStepOperationAsync(row.Name, step.StepIndex - 1);
            var position = SelectedStep?.StepNumber ?? Math.Max(1, step.StepNumber - 1);
            StatusAnnouncement = $"Step moved to position {position.ToString(CultureInfo.InvariantCulture)}.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExecuteMoveStepDown))]
    private async Task MoveStepDownAsync()
    {
        var row = SelectedWorkflow;
        var step = SelectedStep;
        if (row is null || step is null || !step.CanMoveDown)
        {
            return;
        }

        if (TryGuardLocked(out var guard))
        {
            SetError(guard);
            return;
        }

        var request = new Model_WorkflowScreenshotStepEditRequest(
            step.StepIndex,
            Model_WorkflowScreenshotStepEditRequest.MoveDownOperation,
            NewStepName: null,
            Confirmed: false);
        IsBusy = true;
        try
        {
            var result = await _commands.EditStepsAsync(row.Name, request);
            if (!result.Success)
            {
                SetError(result);
                return;
            }

            Error = null;
            await ReloadAfterStepOperationAsync(row.Name, step.StepIndex + 1);
            var position = SelectedStep?.StepNumber ?? step.StepNumber + 1;
            StatusAnnouncement = $"Step moved to position {position.ToString(CultureInfo.InvariantCulture)}.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanExecuteResumeCapture() => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.ResumeCapture);

    private bool CanExecuteOpenReview() => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.OpenReview);

    private bool CanExecuteOpenFolder() => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.OpenFolder);

    private bool CanExecuteManageWorkflows() => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.ManageWorkflows);

    private bool CanExecuteSaveNotes() => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.EditDetails);

    private bool CanExecuteOpenStepEditor() => IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand.EditSteps);

    private bool CanExecuteCancelNotes() => !IsSessionLocked && !IsBusy;

    private bool CanExecuteCloseStepEditor() => !IsSessionLocked && !IsBusy;

    private bool CanExecuteSaveStepName() =>
        IsStepEditorOpen && SelectedStep is not null && !IsSessionLocked && !IsBusy;

    private bool CanExecuteMoveStepUp() =>
        IsStepEditorOpen && SelectedStep?.CanMoveUp == true && !IsSessionLocked && !IsBusy;

    private bool CanExecuteMoveStepDown() =>
        IsStepEditorOpen && SelectedStep?.CanMoveDown == true && !IsSessionLocked && !IsBusy;

    private bool IsActionAllowed(Enum_WorkflowScreenshotToolbarMenuCommand command) =>
        Helper_WorkflowScreenshotManagementView.IsActionEnabled(command, SelectedWorkflow, IsSessionLocked, IsBusy);

    private async Task ExecuteManagementAsync(
        Func<Task<Model_WorkflowScreenshotManagementResult>> execute,
        bool reload,
        string? refreshName,
        string? announcement)
    {
        if (TryGuardLocked(out var guard))
        {
            SetError(guard);
            return;
        }

        IsBusy = true;
        try
        {
            var result = await execute();
            if (!result.Success)
            {
                SetError(result);
                return;
            }

            Error = null;
            if (reload)
            {
                await ReloadCoreAsync(result.WorkflowName ?? refreshName, deletedName: null);
            }

            if (!string.IsNullOrWhiteSpace(announcement))
            {
                StatusAnnouncement = announcement!;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<bool> ReloadCoreAsync(string? selectName, string? deletedName)
    {
        if (_disposed)
        {
            return false;
        }

        var previousRows = _allRows;
        var previousName = selectName ?? SelectedWorkflow?.Name;
        var list = _service.ListWorkflows();
        _listResult = list;
        _allRows = Helper_WorkflowScreenshotManagementView.ProjectRows(list.Workflows);
        RebuildVisibleRows();
        if (deletedName is not null)
        {
            var nearest = Helper_WorkflowScreenshotManagementView.ResolveSelectionAfterDelete(
                previousRows,
                _allRows,
                deletedName);
            SetSelectionByName(nearest?.Name);
        }
        else
        {
            SetSelectionByName(previousName);
        }

        ClearSteps();
        ReseedSelectionDetail();
        RaiseSelectionDerived();
        RefreshActions();
        NotifyCommands();
        await Task.CompletedTask;
        return true;
    }

    private void RebuildVisibleRows()
    {
        var visible = Helper_WorkflowScreenshotManagementView.FilterRows(_allRows, SearchQuery);
        _isRebuilding = true;
        try
        {
            Rows.Clear();
            foreach (var row in visible)
            {
                Rows.Add(row);
            }
        }
        finally
        {
            _isRebuilding = false;
        }

        OnPropertyChanged(nameof(ListMessage));
        OnPropertyChanged(nameof(ListMessageVisibility));
        OnPropertyChanged(nameof(ListSummary));
    }

    private void SetSelectionByName(string? name)
    {
        var row = Helper_WorkflowScreenshotManagementView.FindRow(Rows, name);
        if (row is not null)
        {
            SelectedWorkflow = row;
        }
        else if (SelectedWorkflow is not null)
        {
            SelectedWorkflow = null;
        }
    }

    private void ApplySelection(Model_WorkflowScreenshotManagementRow? row)
    {
        ClearSteps();
        ReseedSelectionDetail();
        RaiseSelectionDerived();
        RefreshActions();
        NotifyCommands();
    }

    private void ReseedSelectionDetail()
    {
        var row = SelectedWorkflow;
        // A reload of the workflow whose detail is already shown (reactivation, More actions > Manage
        // workflows, a step operation) must not throw away an open notes editor or its typed draft.
        var sameSelection = row is not null && string.Equals(row.Name, _detailWorkflowName, StringComparison.Ordinal);
        var keepNotesDraft = sameSelection && (IsEditingNotes || HasUnsavedNotes);
        if (!keepNotesDraft)
        {
            IsEditingNotes = false;
        }

        var summary = row is null ? null : FindSummary(row.Name);
        if (row is null || summary is null)
        {
            _detailWorkflowName = null;
            SelectedDetail = null;
            _savedNotes = string.Empty;
            if (DraftNotes.Length > 0 && !keepNotesDraft)
            {
                DraftNotes = string.Empty;
            }

            OnPropertyChanged(nameof(HasUnsavedNotes));
            return;
        }

        SelectedDetail = Helper_WorkflowScreenshotManagementView.ProjectDetail(summary, CreatePresenceProbe(summary));
        _savedNotes = summary.Notes ?? string.Empty;
        _detailWorkflowName = row.Name;
        if (!keepNotesDraft)
        {
            DraftNotes = _savedNotes;
        }

        OnPropertyChanged(nameof(HasUnsavedNotes));
        if (summary.CaptureMode == Enum_WorkflowScreenshotCaptureMode.Video)
        {
            ClearSteps();
        }
    }

    private async Task ReloadAfterStepOperationAsync(string workflowName, int selectStepIndex)
    {
        await ReloadCoreAsync(workflowName, deletedName: null);
        var row = SelectedWorkflow;
        if (row is null || row.IsVideo)
        {
            return;
        }

        var listed = await _commands.ListStepsAsync(workflowName);
        if (!listed.Success)
        {
            SetError(Model_WorkflowScreenshotManagementResult.Fail(listed.ErrorCode, listed.ErrorMessage));
            return;
        }

        PopulateSteps(listed.Steps);
        IsStepEditorOpen = true;
        if (Steps.Count > 0)
        {
            var index = Math.Clamp(selectStepIndex, 0, Steps.Count - 1);
            SelectedStep = Steps[index];
            DraftStepName = SelectedStep.StepName;
        }
        else
        {
            SelectedStep = null;
            DraftStepName = string.Empty;
        }

        NotifyCommands();
    }

    private void PopulateSteps(IReadOnlyList<Model_WorkflowScreenshotStepListRow> steps)
    {
        Steps.Clear();
        foreach (var step in Helper_WorkflowScreenshotManagementView.ProjectSteps(steps))
        {
            Steps.Add(step);
        }

        OnPropertyChanged(nameof(StepsMessageVisibility));
        OnPropertyChanged(nameof(StepPositionText));
    }

    private void ClearSteps()
    {
        Steps.Clear();
        SelectedStep = null;
        DraftStepName = string.Empty;
        IsStepEditorOpen = false;
        OnPropertyChanged(nameof(StepsMessageVisibility));
        OnPropertyChanged(nameof(StepPositionText));
    }

    private static string ElidePathMiddle(string path, int maxLength)
    {
        if (path.Length <= maxLength)
        {
            return path;
        }

        const string marker = "…";
        var available = maxLength - marker.Length;
        var headLength = Math.Max(8, available / 2 - 4);
        var tailLength = Math.Max(8, available - headLength);
        var head = path[..headLength].TrimEnd('\\', '/');
        var tailStart = path.Length - tailLength;
        var tail = path[tailStart..];
        var separator = tail.IndexOfAny(['\\', '/']);
        if (separator > 0)
        {
            tail = tail[separator..];
        }

        return head + marker + tail;
    }

    private Model_WorkflowScreenshotWorkflowSummary? FindSummary(string name) =>
        _listResult.Workflows.FirstOrDefault(
            workflow => string.Equals(workflow.Name, name, StringComparison.Ordinal));

    private static Func<string, bool> CreatePresenceProbe(Model_WorkflowScreenshotWorkflowSummary summary) =>
        fileName => !string.IsNullOrWhiteSpace(fileName)
            && !string.IsNullOrWhiteSpace(summary.DirectoryPath)
            && File.Exists(Path.Combine(summary.DirectoryPath, fileName));

    private bool TryGuardLocked(out Model_WorkflowScreenshotManagementResult refusal)
    {
        if (IsPaused || _service.IsCapturing)
        {
            refusal = Model_WorkflowScreenshotManagementResult.Fail(
                "SessionActive",
                Service_WorkflowScreenshotManagementCommands.SessionActiveMessage);
            return true;
        }

        if (IsBusy)
        {
            refusal = Model_WorkflowScreenshotManagementResult.Fail(
                "Busy",
                "Another workflow management operation is still running.");
            return true;
        }

        refusal = Model_WorkflowScreenshotManagementResult.Ok();
        return false;
    }

    private void SetError(Model_WorkflowScreenshotManagementResult result) =>
        Error = Helper_WorkflowScreenshotManagementView.ProjectRefusal(result);

    private void RefreshActions()
    {
        _actions = Helper_WorkflowScreenshotManagementView.BuildActions(SelectedWorkflow, IsSessionLocked, IsBusy);
        OnPropertyChanged(nameof(Actions));
        OnPropertyChanged(nameof(CanResumeCapture));
        OnPropertyChanged(nameof(CanOpenReview));
        OnPropertyChanged(nameof(CanRename));
        OnPropertyChanged(nameof(CanEditSteps));
        OnPropertyChanged(nameof(CanEditDetails));
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(CanOpenFolder));
        OnPropertyChanged(nameof(CanManageWorkflows));
        OnPropertyChanged(nameof(CanDeleteStep));
    }

    private void NotifyCommands()
    {
        ResumeCaptureCommand.NotifyCanExecuteChanged();
        OpenReviewCommand.NotifyCanExecuteChanged();
        OpenFolderCommand.NotifyCanExecuteChanged();
        ManageWorkflowsCommand.NotifyCanExecuteChanged();
        SaveNotesCommand.NotifyCanExecuteChanged();
        BeginEditNotesCommand.NotifyCanExecuteChanged();
        CancelNotesCommand.NotifyCanExecuteChanged();
        OpenStepEditorCommand.NotifyCanExecuteChanged();
        CloseStepEditorCommand.NotifyCanExecuteChanged();
        SaveStepNameCommand.NotifyCanExecuteChanged();
        MoveStepUpCommand.NotifyCanExecuteChanged();
        MoveStepDownCommand.NotifyCanExecuteChanged();
    }

    private void RaiseSelectionDerived()
    {
        OnPropertyChanged(nameof(SelectedName));
        OnPropertyChanged(nameof(SelectedSubtitleText));
        OnPropertyChanged(nameof(SelectedBreadcrumbText));
        OnPropertyChanged(nameof(DetailNotesText));
        OnPropertyChanged(nameof(DetailFolderPath));
        OnPropertyChanged(nameof(DetailFolderPathDisplay));
        OnPropertyChanged(nameof(StepEditorTitle));
        OnPropertyChanged(nameof(StepEditorSummaryText));
        OnPropertyChanged(nameof(DetailFiles));
        OnPropertyChanged(nameof(DetailDiagnosticsText));
        OnPropertyChanged(nameof(DetailVisibility));
        OnPropertyChanged(nameof(NoSelectionVisibility));
        OnPropertyChanged(nameof(DiagnosticsVisibility));
        OnPropertyChanged(nameof(RenameValidation));
        OnPropertyChanged(nameof(HasUnsavedNotes));
    }

    private void OnServiceStateChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _dispatch(ApplySessionState);
    }

    private void ApplySessionState()
    {
        if (_disposed)
        {
            return;
        }

        IsPaused = _service.IsCapturing;
        RefreshActions();
        NotifyCommands();
    }

    partial void OnSearchQueryChanged(string value)
    {
        var previous = SelectedWorkflow;
        RebuildVisibleRows();
        if (previous is null)
        {
            return;
        }

        var visible = Helper_WorkflowScreenshotManagementView.FindRow(Rows, previous.Name);
        _suppressSelectionSideEffects = true;
        try
        {
            SelectedWorkflow = visible;
        }
        finally
        {
            _suppressSelectionSideEffects = false;
        }

        if (visible is null)
        {
            ApplySelection(null);
        }
    }

    partial void OnSelectedWorkflowChanged(Model_WorkflowScreenshotManagementRow? value)
    {
        if (_isRebuilding || _suppressSelectionSideEffects)
        {
            return;
        }

        ApplySelection(value);
    }

    partial void OnSelectedStepChanged(Model_WorkflowScreenshotManagementStepRow? value)
    {
        DraftStepName = value?.StepName ?? string.Empty;
        OnPropertyChanged(nameof(StepsMessageVisibility));
        OnPropertyChanged(nameof(StepPositionText));
        OnPropertyChanged(nameof(CanDeleteStep));
        NotifyCommands();
    }

    partial void OnDraftNotesChanged(string value) => OnPropertyChanged(nameof(HasUnsavedNotes));

    partial void OnIsPausedChanged(bool value)
    {
        RefreshActions();
        NotifyCommands();
    }

    partial void OnIsBusyChanged(bool value)
    {
        RefreshActions();
        NotifyCommands();
    }

    partial void OnIsStepEditorOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(StepEditorVisibility));
        OnPropertyChanged(nameof(StepsMessageVisibility));
        OnPropertyChanged(nameof(ListPanelVisibility));
        OnPropertyChanged(nameof(WorkflowDetailCardVisibility));
        OnPropertyChanged(nameof(WorkflowFooterVisibility));
        OnPropertyChanged(nameof(StepEditorTitle));
        OnPropertyChanged(nameof(StepEditorSummaryText));
        OnPropertyChanged(nameof(StepPositionText));
        OnPropertyChanged(nameof(CanDeleteStep));
        NotifyCommands();
    }

    partial void OnIsEditingNotesChanged(bool value)
    {
        OnPropertyChanged(nameof(NotesDisplayVisibility));
        OnPropertyChanged(nameof(NotesEditorVisibility));
    }

    partial void OnErrorChanged(Model_WorkflowScreenshotManagementRefusal? value)
    {
        OnPropertyChanged(nameof(IsErrorOpen));
        OnPropertyChanged(nameof(ErrorTitle));
        OnPropertyChanged(nameof(ErrorText));
        OnPropertyChanged(nameof(ErrorDetailText));
        OnPropertyChanged(nameof(ErrorDetailVisibility));
        OnPropertyChanged(nameof(ErrorVisibility));
    }

    partial void OnRenameDraftChanged(string value) => OnPropertyChanged(nameof(RenameValidation));

    private static bool IsNameRefusal(string errorCode) =>
        errorCode is "InvalidName" or "SameName" or "RenameFailed" or "RenameInvalidMap"
            or "RenameRecoveryRequired" or "UnownedTarget";

    private static int CompletionToIndex(Enum_WorkflowScreenshotWorkflowCompletion completion) => completion switch
    {
        Enum_WorkflowScreenshotWorkflowCompletion.Completed => 1,
        Enum_WorkflowScreenshotWorkflowCompletion.Incomplete => 2,
        _ => 0,
    };
}
