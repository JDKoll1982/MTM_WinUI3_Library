using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

namespace MTM_WinUI3_Library.Workflow_Screenshots.ViewModels;

public partial class ViewModel_WorkflowScreenshots_Review : ObservableObject
{
    private readonly Service_WorkflowScreenshotReview _reviewService;
    private readonly string _workflowDirectory;
    private Model_WorkflowScreenshotReviewState? _state;
    private bool _isSyncingEditor;
    private bool _showOriginal;
    private bool _isActualSize;

    public ViewModel_WorkflowScreenshots_Review(
        Service_WorkflowScreenshotReview reviewService,
        string workflowDirectory)
    {
        _reviewService = reviewService ?? throw new ArgumentNullException(nameof(reviewService));
        _workflowDirectory = workflowDirectory ?? throw new ArgumentNullException(nameof(workflowDirectory));
        DecisionOptions = Enum.GetNames<Enum_WorkflowScreenshotReviewDecision>();
        Load();
    }

    public ObservableCollection<Model_WorkflowScreenshotReviewFrame> Frames { get; } = [];

    public IReadOnlyList<string> DecisionOptions { get; }

    [ObservableProperty]
    public partial Model_WorkflowScreenshotReviewFrame? SelectedFrame { get; set; }

    [ObservableProperty]
    public partial BitmapImage? PreviewImage { get; set; }

    [ObservableProperty]
    public partial Stretch PreviewStretch { get; set; } = Stretch.Uniform;

    [ObservableProperty]
    public partial string HeaderTitle { get; set; } = "Review a tutorial image";

    [ObservableProperty]
    public partial string HeaderSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectionSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReviewNotes { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BlockingIssuesText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ChecklistSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviewModeText { get; set; } = "Fit · Rendered";

    [ObservableProperty]
    public partial string PreviewAutomationName { get; set; } = "No frame selected";

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Draft only · Resolve flagged frames before export.";

    [ObservableProperty]
    public partial bool SelectedForReview { get; set; }

    [ObservableProperty]
    public partial string SelectedFrameVisibleState { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFrameAltText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFrameInstruction { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFramePrivacyDisposition { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedFrameIssue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool SelectedFrameBlocking { get; set; }

    [ObservableProperty]
    public partial int SelectedDecisionIndex { get; set; }

    [ObservableProperty]
    public partial bool HasUnsavedChanges { get; set; }

    [ObservableProperty]
    public partial string PreviewNotice { get; set; } = string.Empty;

    public Visibility PreviewNoticeVisibility => string.IsNullOrEmpty(PreviewNotice)
        ? Visibility.Collapsed : Visibility.Visible;

    public ScrollBarVisibility PreviewBars => _isActualSize ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

    public Visibility PreviewImageVisibility => PreviewImage is null ? Visibility.Collapsed : Visibility.Visible;

    public void Load()
    {
        _state = _reviewService.Load(_workflowDirectory);
        var previousSource = SelectedFrame?.SourceFileName;
        _isSyncingEditor = true;
        try
        {
            Frames.Clear();
            foreach (var frame in _state.Frames)
            {
                Frames.Add(frame);
            }

            SelectedFrame = Frames.FirstOrDefault(frame =>
                    string.Equals(frame.SourceFileName, previousSource, StringComparison.OrdinalIgnoreCase))
                ?? Frames.FirstOrDefault();
        }
        finally
        {
            _isSyncingEditor = false;
        }

        SyncEditorFromSelection();
        LoadPreview();
        HasUnsavedChanges = false;
        UpdateSummary();
    }

    public bool SaveDraft()
    {
        if (_state is null)
        {
            return false;
        }

        ApplyEditorToSelectedChoice();
        try
        {
            _reviewService.SaveSidecar(_state.WorkflowDirectory, _state.Sidecar);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusMessage = $"Save failed. {ex.Message}";
            return false;
        }

        HasUnsavedChanges = false;
        StatusMessage = "Draft saved.";
        UpdateSummary();
        return true;
    }

    public void SelectPrevious()
    {
        if (SelectedFrame is null || Frames.Count == 0)
        {
            return;
        }

        var index = Frames.IndexOf(SelectedFrame);
        SelectedFrame = Frames[(index - 1 + Frames.Count) % Frames.Count];
    }

    public void SelectNext()
    {
        if (SelectedFrame is null || Frames.Count == 0)
        {
            return;
        }

        var index = Frames.IndexOf(SelectedFrame);
        SelectedFrame = Frames[(index + 1) % Frames.Count];
    }

    public bool IsOriginalViewActive => _showOriginal;

    public bool IsAnnotatedViewActive => !_showOriginal;

    public void SetOriginalView()
    {
        _showOriginal = true;
        NotifyViewModeChanged();
        LoadPreview();
    }

    public void SetRenderedView()
    {
        _showOriginal = false;
        NotifyViewModeChanged();
        LoadPreview();
    }

    public void SetFitMode()
    {
        _isActualSize = false;
        PreviewStretch = Stretch.Uniform;
        UpdatePreviewModeText();
    }

    public void SetActualSizeMode()
    {
        _isActualSize = true;
        PreviewStretch = Stretch.None;
        UpdatePreviewModeText();
    }

    partial void OnSelectedFrameChanged(Model_WorkflowScreenshotReviewFrame? value)
    {
        SyncEditorFromSelection();
        LoadPreview();
        UpdateSummary();
    }

    partial void OnSelectedForReviewChanged(bool value) => OnChoiceEdited();

    partial void OnSelectedFrameVisibleStateChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameAltTextChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameInstructionChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFramePrivacyDispositionChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameIssueChanged(string value) => OnChoiceEdited();

    partial void OnSelectedFrameBlockingChanged(bool value) => OnChoiceEdited();

    partial void OnSelectedDecisionIndexChanged(int value) => OnChoiceEdited();

    private void OnChoiceEdited()
    {
        if (_isSyncingEditor)
        {
            return;
        }

        if (SelectedFrame is null)
        {
            return;
        }
        ApplyEditorToSelectedChoice();
        SelectedFrame.RefreshRow();
        HasUnsavedChanges = true;
        StatusMessage = "Unsaved changes";
        if (PreviewImage is not null)
        {
            PreviewAutomationName = SelectedFrame.Choice.AltText ?? SelectedFrame.StepName ?? SelectedFrame.SourceFileName;
        }
        UpdateSummary();
    }

    private void SyncEditorFromSelection()
    {
        _isSyncingEditor = true;
        try
        {
            if (SelectedFrame is null)
            {
                SelectedForReview = false;
                SelectedFrameVisibleState = string.Empty;
                SelectedFrameAltText = string.Empty;
                SelectedFrameInstruction = string.Empty;
                SelectedFramePrivacyDisposition = string.Empty;
                SelectedFrameIssue = string.Empty;
                SelectedFrameBlocking = false;
                SelectedDecisionIndex = 0;
                return;
            }

            var choice = SelectedFrame.Choice;
            SelectedForReview = choice.Selected;
            SelectedFrameVisibleState = choice.VisibleState ?? string.Empty;
            SelectedFrameAltText = choice.AltText ?? string.Empty;
            SelectedFrameInstruction = choice.Instruction ?? string.Empty;
            SelectedFramePrivacyDisposition = choice.PrivacyDisposition ?? string.Empty;
            SelectedFrameIssue = choice.Issue ?? string.Empty;
            SelectedFrameBlocking = choice.Blocking;
            var decisionIndex = Array.IndexOf(DecisionOptions.ToArray(), choice.Decision.ToString());
            SelectedDecisionIndex = Math.Max(0, decisionIndex);
        }
        finally
        {
            _isSyncingEditor = false;
        }
    }

    private void ApplyEditorToSelectedChoice()
    {
        if (SelectedFrame is null)
        {
            return;
        }

        var choice = SelectedFrame.Choice;
        choice.Selected = SelectedForReview;
        choice.VisibleState = NullIfBlank(SelectedFrameVisibleState);
        choice.AltText = NullIfBlank(SelectedFrameAltText);
        choice.Instruction = NullIfBlank(SelectedFrameInstruction);
        choice.PrivacyDisposition = NullIfBlank(SelectedFramePrivacyDisposition);
        choice.Issue = NullIfBlank(SelectedFrameIssue);
        choice.Blocking = SelectedFrameBlocking;
        if (SelectedDecisionIndex >= 0 && SelectedDecisionIndex < DecisionOptions.Count)
        {
            choice.Decision = Enum.Parse<Enum_WorkflowScreenshotReviewDecision>(
                DecisionOptions[SelectedDecisionIndex],
                ignoreCase: false);
        }
    }

    private void LoadPreview()
    {
        PreviewImage = null;
        PreviewNotice = SelectedFrame is null ? "No frame selected." : string.Empty;
        if (SelectedFrame is { } frame)
        {
            var path = _showOriginal ? frame.RawPath : frame.RenderedPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                PreviewNotice = _showOriginal
                    ? "Original file unavailable."
                    : "No annotated image. Choose Original to inspect the raw capture.";
            }
            else
            {
                var bitmap = new BitmapImage();
                bitmap.ImageFailed += (sender, _) =>
                {
                    if (ReferenceEquals(sender, PreviewImage))
                    {
                        ReportPreviewFailure();
                    }
                };
                PreviewImage = bitmap;
                bitmap.UriSource = new Uri(Path.GetFullPath(path));
            }
        }

        PreviewAutomationName = PreviewImage is null ? PreviewNotice
            : SelectedFrame!.Choice.AltText ?? SelectedFrame.StepName ?? SelectedFrame.SourceFileName;
        UpdatePreviewModeText();
        OnPropertyChanged(nameof(PreviewImageVisibility));
        OnPropertyChanged(nameof(PreviewNoticeVisibility));
    }

    private void ReportPreviewFailure()
    {
        PreviewImage = null;
        PreviewNotice = "Unable to decode this image. Check the file and try again.";
        PreviewAutomationName = PreviewNotice;
        OnPropertyChanged(nameof(PreviewImageVisibility));
        OnPropertyChanged(nameof(PreviewNoticeVisibility));
    }

    private void NotifyViewModeChanged()
    {
        OnPropertyChanged(nameof(IsOriginalViewActive));
        OnPropertyChanged(nameof(IsAnnotatedViewActive));
    }

    private void UpdatePreviewModeText()
    {
        var source = _showOriginal ? "Original • May contain private data" : "Annotated";
        PreviewModeText = $"{source} · {(_isActualSize ? "Actual size" : "Fit")}";
        OnPropertyChanged(nameof(PreviewBars));
    }

    private void UpdateSummary()
    {
        if (_state is null)
        {
            return;
        }

        var live = Service_WorkflowScreenshotReview.Evaluate(_state);
        var selectedCount = live.Frames.Count(frame => frame.Choice.Selected);
        HeaderSubtitle = SelectedFrame is null
            ? $"{_state.WorkflowName} / {_state.Frames.Count:000} captured frames"
            : $"{_state.WorkflowName} / {SelectedFrame.StepLabel}";
        SelectionSummary = $"{_state.Frames.Count} captured frames / {selectedCount} selected for review";
        BlockingIssuesText = string.Join("\n", live.BlockingIssues.Select(issue => "• " + issue));
        ReviewNotes = string.Join("\n", live.Warnings.Select(issue => "• " + issue));
        ChecklistSummary = live.BlockingIssues.Count + live.Warnings.Count == 0
            ? "No outstanding review checks"
            : $"Blocking issues: {live.BlockingIssues.Count}    Warnings: {live.Warnings.Count}";
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
